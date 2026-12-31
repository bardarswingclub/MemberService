namespace MemberService.Tests;

using Clave.Expressionify;

using MemberService.Data;
using MemberService.Data.ValueTypes;
using MemberService.Services;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

using NUnit.Framework;

using Shouldly;

using Course = MemberService.Data.Event;

[TestFixture]
public class UserEmailServiceTests
{
    private static readonly DateTime Now = new(2026, 9, 10);

    private ServiceProvider _services;
    private MemberContext _database;
    private UserEmailService _service;
    private User _user;
    private User _other;
    private Course _event;

    [SetUp]
    public async Task SetUp()
    {
        var name = Guid.NewGuid().ToString();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<MemberContext>(o => o
            .UseInMemoryDatabase(name)
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .UseExpressionify(e => e.WithEvaluationMode(ExpressionEvaluationMode.FullCompatibilityButSlow)));
        services.AddIdentityCore<User>(o => o.User.RequireUniqueEmail = true)
            .AddRoles<MemberRole>()
            .AddEntityFrameworkStores<MemberContext>();
        services.AddScoped<UserEmailService>();

        _services = services.BuildServiceProvider();
        _database = _services.GetRequiredService<MemberContext>();
        _service = _services.GetRequiredService<UserEmailService>();

        _user = NewUser("gammel@example.com", "Kari");
        _other = NewUser("ny@example.com", "Kari N");
        _event = new Course { Title = "Kurs", CreatedAt = Now };
        _database.AddRange(_user, _other, _event);
        await _database.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown() => _services.Dispose();

    [Test]
    public async Task ChangesEmailAndPartnerReferences()
    {
        var partner = new EventSignup { UserId = _other.Id, EventId = _event.Id, PartnerEmail = "GAMMEL@EXAMPLE.COM" };
        _database.Add(partner);
        await _database.SaveChangesAsync();
        var stamp = _user.SecurityStamp;

        (await _service.ChangeEmail(_user.Id, "helt.ny@example.com", null, "admin")).Succeeded.ShouldBeTrue();

        _user.Email.ShouldBe("helt.ny@example.com");
        _user.NormalizedEmail.ShouldBe("HELT.NY@EXAMPLE.COM");
        _user.NormalizedUserName.ShouldBe("HELT.NY@EXAMPLE.COM");
        _user.SecurityStamp.ShouldNotBe(stamp);
        partner.PartnerEmail.ShouldBe("HELT.NY@EXAMPLE.COM");
    }

    [Test]
    public async Task RefusesEmailInUseWithoutMerge()
    {
        (await _service.ChangeEmail(_user.Id, "ny@example.com", null, "admin")).Succeeded.ShouldBeFalse();

        (await _database.Users.CountAsync()).ShouldBe(2);
    }

    [Test]
    public async Task Merge_KeepsUserAndMovesEverything()
    {
        _other.ExemptFromClassesFee = true;
        _database.AddRange(
            new Payment { User = _other, Amount = 300, Description = "x", IncludesMembership = true, PayedAtUtc = Now },
            new VippsReservation { UserId = _other.Id, Description = "x" },
            new EventSignup { UserId = _other.Id, EventId = _event.Id, Status = Status.Pending });
        await _database.SaveChangesAsync();

        await Merge();

        (await _database.Users.SingleAsync()).Id.ShouldBe(_user.Id);
        _user.Email.ShouldBe("ny@example.com");
        _user.FullName.ShouldBe("Kari");
        _user.ExemptFromClassesFee.ShouldBeTrue();
        (await _database.Payments.Include(p => p.User).SingleAsync()).User.Id.ShouldBe(_user.Id);
        (await _database.VippsReservations.SingleAsync()).UserId.ShouldBe(_user.Id);
        (await _database.EventSignups.SingleAsync()).UserId.ShouldBe(_user.Id);
    }

    [TestCase(Status.Pending, Status.AcceptedAndPayed)]
    [TestCase(Status.AcceptedAndPayed, Status.Pending)]
    [TestCase(Status.RejectedOrNotPayed, Status.AcceptedAndPayed)]
    public async Task Merge_KeepsBestSignupForSameEvent(Status mine, Status others)
    {
        var payment = new Payment { User = _other, Amount = 100, Description = "x", PayedAtUtc = Now };
        var a = new EventSignup { UserId = _user.Id, EventId = _event.Id, Status = mine };
        var b = new EventSignup { UserId = _other.Id, EventId = _event.Id, Status = others, Payment = payment };
        a.AuditLog.Add("a", _user);
        b.AuditLog.Add("b", _other);
        a.Presence.Add(new Presence { Lesson = 0, Present = false });
        b.Presence.Add(new Presence { Lesson = 0, Present = true });
        b.Presence.Add(new Presence { Lesson = 1, Present = true });
        _database.AddRange(a, b);
        await _database.SaveChangesAsync();

        await Merge();
        _database.ChangeTracker.Clear();

        var kept = await _database.EventSignups.Include(s => s.AuditLog).Include(s => s.Presence).SingleAsync();
        kept.UserId.ShouldBe(_user.Id);
        kept.Status.ShouldBe(Status.AcceptedAndPayed);
        kept.PaymentId.ShouldBe(payment.Id);
        kept.AuditLog.Select(l => l.Message).OrderBy(m => m).ShouldBe(new[] { "a", "b" });
        kept.Presence.OrderBy(p => p.Lesson).Select(p => (p.Lesson, p.Present)).ShouldBe(new[] { (0, true), (1, true) });
    }

    [Test]
    public async Task Merge_CombinesRowsKeyedOnUser()
    {
        var (shared, extra) = (new MemberRole { Name = "A" }, new MemberRole { Name = "B" });
        var semester = new Semester { Title = "H26" };
        var option = new MotivationOption { Title = "x" };
        _database.AddRange(shared, extra, semester, option);
        await _database.SaveChangesAsync();
        foreach (var id in new[] { _user.Id, _other.Id })
        {
            _database.Add(new UserRole { UserId = id, RoleId = shared.Id });
            _database.Add(new MotivationAnswer { UserId = id, OptionId = option.Id, Year = 2026 });
            _database.Add(new EventOrganizer { UserId = id, EventId = _event.Id, CanEdit = id == _other.Id, CanSetPresence = id == _user.Id });
            _database.Add(new SemesterRole { UserId = id, SemesterId = semester.Id, Role = id == _other.Id ? SemesterRole.RoleType.Coordinator : SemesterRole.RoleType.Instructor });
        }
        _database.Add(new UserRole { UserId = _other.Id, RoleId = extra.Id });
        await _database.SaveChangesAsync();

        await Merge();

        (await _database.UserRoles.Where(r => r.UserId == _user.Id).CountAsync()).ShouldBe(2);
        (await _database.UserRoles.CountAsync()).ShouldBe(2);
        (await _database.MotivationAnswers.SingleAsync()).UserId.ShouldBe(_user.Id);
        (await _database.SemesterRoles.SingleAsync()).Role.ShouldBe(SemesterRole.RoleType.Coordinator);
        var organizer = await _database.EventOrganizers.SingleAsync();
        (organizer.UserId, organizer.CanEdit, organizer.CanSetPresence).ShouldBe((_user.Id, true, true));
    }

    [Test]
    public async Task Merge_KeepsOneResponsePerSurvey()
    {
        var (shared, single) = (new Survey { Title = "A" }, new Survey { Title = "B" });
        var kept = new Response { Survey = shared, UserId = _user.Id };
        _database.AddRange(kept, new Response { Survey = shared, UserId = _other.Id }, new Response { Survey = single, UserId = _other.Id });
        await _database.SaveChangesAsync();

        await Merge();

        var responses = await _database.Set<Response>().ToListAsync();
        responses.Count.ShouldBe(2);
        responses.ShouldAllBe(r => r.UserId == _user.Id);
        responses.ShouldContain(kept);
    }

    /// <summary>
    /// Feiler denne har noen laget en ny tabell der brukeren er en del av primærnøkkelen. Den må slås sammen i
    /// UserEmailService, ellers mistes radene når den andre brukeren slettes.
    /// </summary>
    [Test]
    public void AllTablesKeyedOnUserAreHandled()
        => _database.Model.GetEntityTypes()
            .SelectMany(e => e.GetForeignKeys())
            .Where(k => k.PrincipalEntityType.ClrType == typeof(User) && k.Properties.Any(p => p.IsPrimaryKey()))
            .Select(k => k.DeclaringEntityType.ClrType)
            .ShouldBe(
                new[]
                {
                    typeof(UserRole), typeof(SemesterRole), typeof(EventOrganizer), typeof(MotivationAnswer),
                    typeof(IdentityUserToken<string>) // Brukes ikke, og slettes sammen med kontoen
                },
                ignoreOrder: true);

    private async Task Merge()
        => (await _service.ChangeEmail(_user.Id, "ny@example.com", _other.Id, "admin")).Succeeded.ShouldBeTrue();

    private static User NewUser(string email, string name) => new()
    {
        Email = email,
        UserName = email,
        NormalizedEmail = email.ToUpperInvariant(),
        NormalizedUserName = email.ToUpperInvariant(),
        FullName = name,
        SecurityStamp = "stamp"
    };
}
