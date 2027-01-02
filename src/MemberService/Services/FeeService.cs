namespace MemberService.Services;

using MemberService.Data;
using MemberService.Data.ValueTypes;

using Microsoft.EntityFrameworkCore;

/// <param name="SignupOpensAt">Når kurspåmeldingen åpner, eller null om det ikke er satt opp noe semester ennå.</param>
public record FeeQuote(FeeStatus Status, Fee Fee, FeeBlock Block, DateTime? SignupOpensAt)
{
    public bool CanPay => Status == FeeStatus.Unpaid && Block == FeeBlock.None;
}

public record SocialAmbassadorOffer(decimal Price, string Text);

/// <summary>Samler alt som avgjør hva et medlem skal betale, og om det kan betales nå.</summary>
public class FeeService
{
    private readonly MemberContext _database;

    public FeeService(MemberContext database)
    {
        _database = database;
    }

    public async Task<FeeSettings> GetPrices()
        => await _database.FeeSettings.AsNoTracking().FirstOrDefaultAsync() ?? new FeeSettings();

    /// <param name="user">Må være hentet med betalinger. Null for besøkende som ikke er logget inn.</param>
    /// <param name="eventId">Arrangementet avgiften betales for å delta på, om det er noe.</param>
    public async Task<FeeQuote> GetQuote(User user, string type, Guid? eventId = null)
    {
        var prices = await GetPrices();
        var semester = await _database.Semesters.Current(s => new { s.Id, s.SignupOpensAt });

        var ambassador = user is not null
            && semester is not null
            && await CourseSpots(user.Id, semester.Id).AnyAsync(s => s.SocialAmbassador);

        var (status, fee) = user.GetFee(type, prices, ambassador);

        if (fee is not null && user is not null && eventId is Guid id && await IsNeededForPartyOrWorkshop(user.Id, id, fee))
        {
            return new(status, fee, FeeBlock.None, semester?.SignupOpensAt);
        }

        var hasCourseSpot = fee?.IncludesClasses == true
            && user is not null
            && semester is not null
            && await CourseSpots(user.Id, semester.Id).AnyAsync();

        return new(status, fee, fee.GetBlock(semester?.SignupOpensAt, hasCourseSpot), semester?.SignupOpensAt);
    }

    /// <summary>
    /// Tilbudet om å være sosialambassadør, eller null om det er skrudd av under Priser. Det gjelder bare kurs med
    /// <see cref="EventSignupOptions.AllowSocialAmbassador"/>. Valget styrer kursavgiften, så det kan ikke tas etter at den er betalt.
    /// </summary>
    /// <param name="user">Må være hentet med betalinger.</param>
    public async Task<SocialAmbassadorOffer> GetSocialAmbassadorOffer(User user)
    {
        var prices = await GetPrices();

        return prices.SocialAmbassadorAvailable
            && !user.HasPayedClassesFeeThisSemester()
            && !user.ExemptFromClassesFee
                ? new(prices.SocialAmbassadorPrice, prices.SocialAmbassadorText.OrEnglish(prices.SocialAmbassadorTextEn))
                : null;
    }

    /// <summary>Tillegget for å godta plassen på dette kurset, 0 om kurset dekkes av kursavgiften.</summary>
    public async Task<decimal> GetExtraCoursePrice(User user, Guid eventId)
    {
        var prices = await GetPrices();

        if (prices.ExtraCoursePrice <= 0) return 0;

        var semesterId = await _database.Events
            .Where(e => e.Id == eventId && e.Type == EventType.Class && e.SignupOptions.RequiresClassesFee)
            .Select(e => e.SemesterId)
            .FirstOrDefaultAsync();

        if (semesterId is null) return 0;

        var acceptedCourses = await _database.EventSignups
            .Where(s => s.UserId == user.Id && s.EventId != eventId)
            .Where(s => s.Status == Status.AcceptedAndPayed)
            .Where(s => s.Event.SemesterId == semesterId && s.Event.Type == EventType.Class)
            .Where(s => s.Event.SignupOptions.RequiresClassesFee && !s.Event.Cancelled)
            .CountAsync();

        return user.GetExtraCoursePrice(prices, acceptedCourses);
    }

    /// <summary>Lagrer hvorfor medlemmet går på kurs i år, og erstatter det som eventuelt er svart tidligere i år.</summary>
    public async Task SaveMotivations(string userId, IReadOnlyCollection<Guid> optionIds)
    {
        var year = TimeProvider.UtcNow.Year;

        var existing = await _database.MotivationAnswers
            .Where(a => a.UserId == userId && a.Year == year)
            .Where(a => a.Option.Active)
            .ToListAsync();

        var selected = await _database.MotivationOptions
            .Where(o => o.Active && optionIds.Contains(o.Id))
            .Select(o => o.Id)
            .ToListAsync();

        _database.MotivationAnswers.RemoveRange(existing.Where(a => !selected.Contains(a.OptionId)));

        _database.MotivationAnswers.AddRange(selected
            .Except(existing.Select(a => a.OptionId))
            .Select(id => new MotivationAnswer
            {
                UserId = userId,
                Year = year,
                OptionId = id,
                AnsweredAt = TimeProvider.UtcNow
            }));

        await _database.SaveChangesAsync();
    }

    /// <summary>
    /// Registrerer en avgift det ikke er noe igjen å betale for, siden betalingsløsningene ikke godtar kr 0.
    /// Skjer når en sosialambassadør allerede har betalt minst like mye i treningsavgift.
    /// </summary>
    public async Task RegisterFreeFee(User user, Fee fee, EventSignup signup = null)
    {
        var payment = new Payment
        {
            User = user,
            Amount = 0,
            Description = fee.Description,
            IncludesMembership = fee.IncludesMembership,
            IncludesTraining = fee.IncludesTraining,
            IncludesClasses = fee.IncludesClasses,
            PayedAtUtc = TimeProvider.UtcNow,
            ManualPayment = "Ingenting å betale"
        };

        _database.Payments.Add(payment);

        if (signup is not null)
        {
            signup.Payment = payment;
            signup.Status = Status.AcceptedAndPayed;
            signup.AuditLog.Add("Paid", user);
        }

        await _database.SaveChangesAsync();
    }

    /// <summary>
    /// Sperrene gjelder ikke når man har fått plass på en fest eller workshop. Kursavgift kan da bare betales om arrangementet krever den.
    /// </summary>
    private Task<bool> IsNeededForPartyOrWorkshop(string userId, Guid eventId, Fee fee)
        => _database.EventSignups.AnyAsync(s => s.UserId == userId
            && s.EventId == eventId
            && s.Status == Status.Approved
            && (s.Event.Type == EventType.Party || s.Event.Type == EventType.Workshop)
            && (!fee.IncludesClasses || s.Event.SignupOptions.RequiresClassesFee)
            && !s.Event.Cancelled
            && !s.Event.Archived);

    /// <summary>Kursene medlemmet har fått plass på i semesteret.</summary>
    private IQueryable<EventSignup> CourseSpots(string userId, Guid semesterId)
        => _database.EventSignups.Where(s => s.UserId == userId
            && (s.Status == Status.Approved || s.Status == Status.AcceptedAndPayed)
            && s.Event.Type == EventType.Class
            && s.Event.SemesterId == semesterId
            && !s.Event.Cancelled);
}
