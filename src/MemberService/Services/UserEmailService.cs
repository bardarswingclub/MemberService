namespace MemberService.Services;

using Clave.ExtensionMethods;

using MemberService.Data;
using MemberService.Data.ValueTypes;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// Bytter e-postadressen til en bruker. Er adressen i bruk av en annen konto, kan den slås sammen med brukeren:
/// alt flyttes over, og den andre kontoen slettes.
/// </summary>
public class UserEmailService
{
    private readonly MemberContext _database;
    private readonly UserManager<User> _userManager;
    private readonly ILogger<UserEmailService> _logger;

    public UserEmailService(
        MemberContext database,
        UserManager<User> userManager,
        ILogger<UserEmailService> logger)
    {
        _database = database;
        _userManager = userManager;
        _logger = logger;
    }

    /// <param name="mergeWithUserId">Kontoen som har adressen fra før, og som skal slås inn i brukeren. Null om adressen er ledig.</param>
    public async Task<IdentityResult> ChangeEmail(string userId, string newEmail, string mergeWithUserId, string changedByUserId)
    {
        // Alt eller ingenting, en halvveis sammenslått bruker er verre enn en feilmelding
        await using var transaction = await _database.Database.BeginTransactionAsync();

        var user = await _userManager.FindByIdAsync(userId);
        var oldNormalizedEmail = user.NormalizedEmail;

        if (mergeWithUserId is not null)
        {
            await MoveEverything(mergeWithUserId, user);
        }

        user.Email = newEmail;
        user.UserName = newEmail;

        // Kontrollerer at adressen er gyldig og ledig, og oppdaterer de normaliserte feltene
        var result = await _userManager.UpdateAsync(user);

        if (!result.Succeeded) return result;

        // Logger ut gamle økter og gjør utsendte innloggingslenker ugyldige
        result = await _userManager.UpdateSecurityStampAsync(user);

        if (!result.Succeeded) return result;

        await UpdatePartnerEmails(oldNormalizedEmail, user.NormalizedEmail);

        await transaction.CommitAsync();

        _logger.LogWarning(
            "E-postadressen til bruker {UserId} ble byttet av {ChangedBy}. Sammenslått med {MergedUserId}",
            userId, changedByUserId, mergeWithUserId ?? "ingen");

        return result;
    }

    /// <summary>Andre deltakere viser til partneren sin med e-postadresse.</summary>
    private async Task UpdatePartnerEmails(string from, string to)
    {
        if (from is null || from == to) return;

        foreach (var signup in await _database.EventSignups.Where(s => s.PartnerEmail == from).ToListAsync())
        {
            signup.PartnerEmail = to;
        }

        await _database.SaveChangesAsync();
    }

    private async Task MoveEverything(string from, User to)
    {
        // Først det som bare kan finnes én gang per bruker, så ingenting blir dobbelt
        await MergeResponses(from, to.Id);
        await MergeSignups(from, to.Id);
        await MergeAnnualMeetingAttendance(from, to.Id);
        await MergeConsents(from, to.Id);
        await MergeRoles(from, to.Id);
        await MergeSemesterRoles(from, to.Id);
        await MergeOrganizers(from, to.Id);
        await MergeMotivations(from, to.Id);
        await _database.SaveChangesAsync();

        await MoveReferences(from, to.Id);
        await _database.SaveChangesAsync();

        var source = await _database.Users.SingleAsync(u => u.Id == from);

        to.FullName = to.FullName.ToNullIfEmpty() ?? source.FullName;
        to.FriendlyName = to.FriendlyName.ToNullIfEmpty() ?? source.FriendlyName;
        to.ExemptFromTrainingFee |= source.ExemptFromTrainingFee;
        to.ExemptFromClassesFee |= source.ExemptFromClassesFee;

        _database.Users.Remove(source);
        await _database.SaveChangesAsync();
    }

    /// <summary>
    /// Flytter alle fremmednøkler til brukeren, også fra tabeller som kommer til senere. Der brukeren er en del av
    /// primærnøkkelen kan den ikke endres, så de tabellene må håndteres for seg.
    /// </summary>
    private async Task MoveReferences(string from, string to)
    {
        var references = _database.Model.GetEntityTypes()
            .SelectMany(e => e.GetForeignKeys())
            .Where(k => k.PrincipalEntityType.ClrType == typeof(User))
            .Select(k => (Type: k.DeclaringEntityType.ClrType, Property: k.Properties.Single()))
            .Where(r => !r.Property.IsPrimaryKey());

        var move = GetType().GetMethod(nameof(MoveReference), System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        foreach (var (type, property) in references)
        {
            await (Task)move.MakeGenericMethod(type).Invoke(this, new object[] { property.Name, from, to });
        }
    }

    private async Task MoveReference<T>(string property, string from, string to)
        where T : class
    {
        var rows = await _database.Set<T>()
            .Where(e => EF.Property<string>(e, property) == from)
            .ToListAsync();

        foreach (var row in rows)
        {
            _database.Entry(row).Property(property).CurrentValue = to;
        }
    }

    private async Task MergeResponses(string from, string to)
    {
        var responses = await _database.Set<Response>()
            .Where(r => r.UserId == from || r.UserId == to)
            .ToListAsync();

        foreach (var duplicate in responses.Where(r => r.UserId == from))
        {
            if (responses.FirstOrDefault(r => r.UserId == to && r.SurveyId == duplicate.SurveyId) is not Response kept) continue;

            foreach (var signup in await _database.EventSignups.Where(s => s.ResponseId == duplicate.Id).ToListAsync())
            {
                signup.ResponseId = kept.Id;
            }

            _database.Remove(duplicate);
        }

        await _database.SaveChangesAsync();
    }

    private async Task MergeSignups(string from, string to)
    {
        var signups = await _database.EventSignups
            .Include(s => s.AuditLog)
            .Include(s => s.Presence)
            .Where(s => s.UserId == from || s.UserId == to)
            .ToListAsync();

        foreach (var sameEvent in signups.GroupBy(s => s.EventId).Where(g => g.Select(s => s.UserId).Distinct().Count() > 1))
        {
            // Behold påmeldingen som er kommet lengst
            var ordered = sameEvent
                .OrderByDescending(s => Rank(s.Status))
                .ThenBy(s => s.SignedUpAt)
                .ToList();

            var kept = ordered.First();

            foreach (var duplicate in ordered.Skip(1))
            {
                var paymentId = duplicate.PaymentId;
                duplicate.PaymentId = null;

                foreach (var entry in duplicate.AuditLog.ToList())
                {
                    entry.EventSignupId = kept.Id;
                }

                foreach (var presence in duplicate.Presence.ToList())
                {
                    var existing = kept.Presence.FirstOrDefault(p => p.Lesson == presence.Lesson);

                    if (existing is { Present: true } || (existing is not null && !presence.Present)) continue;

                    if (existing is not null) _database.Remove(existing);

                    presence.SignupId = kept.Id;
                }

                // Lagres før slettingen, så det som er flyttet ikke slettes sammen med påmeldingen
                await _database.SaveChangesAsync();

                kept.PaymentId ??= paymentId;
                kept.ResponseId ??= duplicate.ResponseId;
                kept.SocialAmbassador |= duplicate.SocialAmbassador;

                _database.Remove(duplicate);
                await _database.SaveChangesAsync();
            }
        }
    }

    private static int Rank(Status status) => status switch
    {
        Status.AcceptedAndPayed => 7,
        Status.Approved => 6,
        Status.Recommended => 5,
        Status.WaitingList => 4,
        Status.Pending => 3,
        Status.RejectedOrNotPayed => 2,
        Status.Denied => 1,
        _ => 0
    };

    private async Task MergeAnnualMeetingAttendance(string from, string to)
    {
        var attendances = await _database.Set<AnnualMeetingAttendee>()
            .Where(a => a.UserId == from || a.UserId == to)
            .ToListAsync();

        foreach (var duplicate in attendances.Where(a => a.UserId == from))
        {
            if (attendances.FirstOrDefault(a => a.UserId == to && a.AnnualMeetingId == duplicate.AnnualMeetingId) is not AnnualMeetingAttendee kept) continue;

            kept.Visits += duplicate.Visits;
            kept.CreatedAt = kept.CreatedAt < duplicate.CreatedAt ? kept.CreatedAt : duplicate.CreatedAt;
            kept.LastVisited = kept.LastVisited > duplicate.LastVisited ? kept.LastVisited : duplicate.LastVisited;

            _database.Remove(duplicate);
        }
    }

    private async Task MergeConsents(string from, string to)
    {
        var existing = await _database.SomeConsentRecords.Where(c => c.UserId == to).Select(c => c.ChangedAtUtc).ToListAsync();
        var duplicates = await _database.SomeConsentRecords.Where(c => c.UserId == from && existing.Contains(c.ChangedAtUtc)).ToListAsync();

        _database.RemoveRange(duplicates);
    }

    private async Task MergeRoles(string from, string to)
    {
        var existing = await _database.UserRoles.Where(r => r.UserId == to).Select(r => r.RoleId).ToListAsync();

        foreach (var role in await _database.UserRoles.Where(r => r.UserId == from).ToListAsync())
        {
            _database.Remove(role);

            if (!existing.Contains(role.RoleId))
            {
                _database.Add(new UserRole { UserId = to, RoleId = role.RoleId });
            }
        }
    }

    private async Task MergeSemesterRoles(string from, string to)
    {
        var existing = await _database.SemesterRoles.Where(r => r.UserId == to).ToDictionaryAsync(r => r.SemesterId);

        foreach (var role in await _database.SemesterRoles.Where(r => r.UserId == from).ToListAsync())
        {
            _database.Remove(role);

            if (existing.TryGetValue(role.SemesterId, out var kept))
            {
                if (role.Role == SemesterRole.RoleType.Coordinator) kept.Role = role.Role;
                continue;
            }

            _database.Add(new SemesterRole
            {
                SemesterId = role.SemesterId,
                UserId = to,
                Role = role.Role,
                UpdatedAt = role.UpdatedAt,
                UpdatedBy = role.UpdatedBy
            });
        }
    }

    private async Task MergeOrganizers(string from, string to)
    {
        var existing = await _database.EventOrganizers.Where(o => o.UserId == to).ToDictionaryAsync(o => o.EventId);

        foreach (var organizer in await _database.EventOrganizers.Where(o => o.UserId == from).ToListAsync())
        {
            _database.Remove(organizer);

            if (!existing.TryGetValue(organizer.EventId, out var kept))
            {
                kept = new EventOrganizer
                {
                    EventId = organizer.EventId,
                    UserId = to,
                    UpdatedAt = organizer.UpdatedAt,
                    UpdatedBy = organizer.UpdatedBy
                };
                _database.Add(kept);
            }

            kept.CanEdit |= organizer.CanEdit;
            kept.CanEditSignup |= organizer.CanEditSignup;
            kept.CanSetSignupStatus |= organizer.CanSetSignupStatus;
            kept.CanEditOrganizers |= organizer.CanEditOrganizers;
            kept.CanSetPresence |= organizer.CanSetPresence;
            kept.CanAddPresenceLesson |= organizer.CanAddPresenceLesson;
        }
    }

    private async Task MergeMotivations(string from, string to)
    {
        var existing = await _database.MotivationAnswers.Where(a => a.UserId == to).ToListAsync();

        foreach (var answer in await _database.MotivationAnswers.Where(a => a.UserId == from).ToListAsync())
        {
            _database.Remove(answer);

            if (existing.Any(a => a.Year == answer.Year && a.OptionId == answer.OptionId)) continue;

            _database.Add(new MotivationAnswer
            {
                UserId = to,
                Year = answer.Year,
                OptionId = answer.OptionId,
                AnsweredAt = answer.AnsweredAt
            });
        }
    }
}
