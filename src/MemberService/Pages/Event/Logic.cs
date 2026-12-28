namespace MemberService.Pages.Event;

using MemberService.Data;
using MemberService.Data.ValueTypes;

using Microsoft.EntityFrameworkCore;

public static class Logic
{
    /// <summary>Den som oppretter et arrangement blir arrangør med alle rettigheter.</summary>
    public static EventOrganizer CreatorOrganizer(User user) => new()
    {
        User = user,
        UpdatedByUser = user,
        UpdatedAt = TimeProvider.UtcNow,
        CanEdit = true,
        CanEditOrganizers = true,
        CanSetSignupStatus = true,
        CanSetPresence = true,
        CanAddPresenceLesson = true
    };

    public static Task<List<EventEntry>> GetEvents(this MemberContext context, string userId, bool archived)
        => context.Events
            .AsNoTracking()
            .Where(e => archived || e.Archived == false)
            .Where(e => e.SemesterId == null)
            .OrderByDescending(e => e.CreatedAt)
            .Select(e => EventEntry.Create(e, userId))
            .ToListAsync();

    public static Event ToEntity(this EventInputModel model, User user)
        => new()
        {
            Title = model.Title,
            Description = model.Description,
            Type = model.SemesterId.HasValue ? EventType.Class : model.Type,
            CreatedAt = TimeProvider.UtcNow,
            CreatedByUser = user,
            SignupOptions = new()
            {
                RequiresMembershipFee = model.RequiresMembershipFee,
                RequiresTrainingFee = model.RequiresTrainingFee,
                RequiresClassesFee = model.RequiresClassesFee,
                PriceForMembers = model.PriceForMembers,
                PriceForNonMembers = model.PriceForNonMembers,
                IncludedInTrainingFee = model.IncludedInTrainingFee,
                IncludedInClassesFee = model.IncludedInClassesFee,
                SignupOpensAt = model.EnableSignupOpensAt ? GetUtc(model.SignupOpensAtDate, model.SignupOpensAtTime) : null,
                SignupClosesAt = model.EnableSignupClosesAt ? GetUtc(model.SignupClosesAtDate, model.SignupClosesAtTime) : null,
                SignupHelp = model.SignupHelp,
                RoleSignup = model.RoleSignup,
                RoleSignupHelp = model.RoleSignupHelp,
                AllowedRoles = model.AllowedRoles.Combine().OrDefault(),
                AllowPartnerSignup = model.AllowPartnerSignup,
                AllowPartnerSignupHelp = model.AllowPartnerSignupHelp,
                AutoAcceptedSignups = model.AutoAcceptedSignups,
                ExcludeOrigin = model.ExcludeOrigin,
                ExcludeSpecialNeeds = model.ExcludeSpecialNeeds,
                AllowSocialAmbassador = model.AllowSocialAmbassador
            },
            Organizers = { CreatorOrganizer(user) }
        };

    public static void UpdateEvent(this Event entity, EventInputModel model)
    {
        entity.Title = model.Title;
        entity.Description = model.Description;
        entity.Type = model.Type;
        entity.SignupOptions.RequiresMembershipFee = model.RequiresMembershipFee;
        entity.SignupOptions.RequiresTrainingFee = model.RequiresTrainingFee;
        entity.SignupOptions.RequiresClassesFee = model.RequiresClassesFee;
        entity.SignupOptions.PriceForMembers = model.PriceForMembers;
        entity.SignupOptions.PriceForNonMembers = model.PriceForNonMembers;
        entity.SignupOptions.IncludedInTrainingFee = model.IncludedInTrainingFee;
        entity.SignupOptions.IncludedInClassesFee = model.IncludedInClassesFee;
        entity.SignupOptions.SignupOpensAt = model.EnableSignupOpensAt ? GetUtc(model.SignupOpensAtDate, model.SignupOpensAtTime) : null;
        entity.SignupOptions.SignupClosesAt = model.EnableSignupClosesAt ? GetUtc(model.SignupClosesAtDate, model.SignupClosesAtTime) : null;
        entity.SignupOptions.SignupHelp = model.SignupHelp;
        entity.SignupOptions.RoleSignup = model.RoleSignup;
        entity.SignupOptions.RoleSignupHelp = model.RoleSignupHelp;
        entity.SignupOptions.AllowedRoles = model.AllowedRoles.Combine().OrDefault();
        entity.SignupOptions.AllowPartnerSignup = model.AllowPartnerSignup;
        entity.SignupOptions.AllowPartnerSignupHelp = model.AllowPartnerSignupHelp;
        entity.SignupOptions.AutoAcceptedSignups = model.AutoAcceptedSignups;
        entity.SignupOptions.ExcludeOrigin = model.ExcludeOrigin;
        entity.SignupOptions.ExcludeSpecialNeeds = model.ExcludeSpecialNeeds;
        entity.SignupOptions.AllowSocialAmbassador = model.AllowSocialAmbassador;
    }

    public static void SetEventStatus(this Event model, string status, string date = null)
    {
        switch (status)
        {
            case "open":
                model.SignupOptions.SignupOpensAt = TimeProvider.UtcNow;
                model.SignupOptions.SignupClosesAt = null;
                break;
            case "opens-at":
                model.SignupOptions.SignupOpensAt = date.ToOsloDateTime();
                if (model.SignupOptions.SignupClosesAt < model.SignupOptions.SignupOpensAt)
                {
                    model.SignupOptions.SignupClosesAt = null;
                }
                break;
            case "close":
                model.SignupOptions.SignupClosesAt = TimeProvider.UtcNow;
                if (model.SignupOptions.SignupClosesAt < model.SignupOptions.SignupOpensAt)
                {
                    model.SignupOptions.SignupOpensAt = null;
                }
                break;
            case "closes-at":
                model.SignupOptions.SignupClosesAt = date.ToOsloDateTime();
                if (model.SignupOptions.SignupClosesAt < model.SignupOptions.SignupOpensAt)
                {
                    model.SignupOptions.SignupOpensAt = null;
                }
                break;
            case "archive":
                model.SignupOptions.SignupClosesAt ??= TimeProvider.UtcNow;
                model.Archived = true;
                break;
            case "cancel":
                model.SignupOptions.SignupClosesAt ??= TimeProvider.UtcNow;
                model.Cancelled = true;
                break;
            case "uncancel":
                model.Cancelled = false;
                break;
            case "publish":
                model.Published = true;
                break;
            case "unpublish":
                model.Published = false;
                break;
        }
    }

    public static Task<Data.Event> EditEvent(this MemberContext context, Guid id, Action<Data.Event> action)
        => context.EditEvent(id, e =>
        {
            action(e);
            return Task.CompletedTask;
        });

    public static async Task<Data.Event> EditEvent(this MemberContext context, Guid id, Func<Data.Event, Task> action)
    {
        var entry = await context.Events
            .Include(e => e.SignupOptions)
            .Include(e => e.Signups)
            .ThenInclude(s => s.User)
            .Include(e => e.Signups)
            .ThenInclude(s => s.AuditLog)
            .FirstOrDefaultAsync(e => e.Id == id);

        if (entry == null) return null;

        await action(entry);

        await context.SaveChangesAsync();

        return entry;
    }

    public static async Task<Data.Event> CloneEvent(this MemberContext context, Guid id, User user)
    {
        var entry = await context.Events
            .Include(e => e.SignupOptions)
            .Include(e => e.Survey)
            .ThenInclude(s => s.Questions)
            .ThenInclude(q => q.Options)
            .FirstOrDefaultAsync(e => e.Id == id);

        if (entry == null) return null;

        var signupOptions = entry.SignupOptions;
        var survey = entry.Survey;

        var newEntry = context.Events.Add(new Data.Event
        {
            Title = entry.Title + " copy",
            Description = entry.Description,
            Type = entry.Type,
            CreatedByUser = user,
            SemesterId = entry.SemesterId,
            CreatedAt = TimeProvider.UtcNow,
            SignupOptions = new EventSignupOptions
            {
                SignupOpensAt = signupOptions.SignupOpensAt,
                SignupClosesAt = signupOptions.SignupClosesAt,
                AllowPartnerSignup = signupOptions.AllowPartnerSignup,
                AllowPartnerSignupHelp = signupOptions.AllowPartnerSignupHelp,
                AutoAcceptedSignups = signupOptions.AutoAcceptedSignups,
                ExcludeOrigin = signupOptions.ExcludeOrigin,
                ExcludeSpecialNeeds = signupOptions.ExcludeSpecialNeeds,
                AllowSocialAmbassador = signupOptions.AllowSocialAmbassador,
                IncludedInClassesFee = signupOptions.IncludedInClassesFee,
                IncludedInTrainingFee = signupOptions.IncludedInTrainingFee,
                PriceForMembers = signupOptions.PriceForMembers,
                PriceForNonMembers = signupOptions.PriceForNonMembers,
                RequiresClassesFee = signupOptions.RequiresClassesFee,
                RequiresMembershipFee = signupOptions.RequiresMembershipFee,
                RequiresTrainingFee = signupOptions.RequiresTrainingFee,
                RoleSignup = signupOptions.RoleSignup,
                RoleSignupHelp = signupOptions.RoleSignupHelp,
                AllowedRoles = signupOptions.AllowedRoles,
                SignupHelp = signupOptions.SignupHelp
            },
            Survey = survey == null
                ? null
                : new Data.Survey
                {
                    Title = survey.Title,
                    Description = survey.Description,
                    Questions = survey.Questions.Select(q => new Question
                    {
                        Title = q.Title,
                        Description = q.Description,
                        Type = q.Type,
                        Order = q.Order,
                        Options = q.Options.Select(o => new QuestionOption
                        {
                            Title = o.Title,
                            Description = o.Description
                        }).ToList()
                    }).ToList()
                },
            Organizers = { CreatorOrganizer(user) }
        });

        await context.SaveChangesAsync();

        return newEntry.Entity;
    }

    internal static DateTime GetUtc(this string date, string time)
    {
        var dateTime = $"{date}T{time}";

        return dateTime.ToOsloDateTime();
    }

    internal static DateTime? GetUtcMaybe(this string date, string time)
    {
        if (date is null) return default;
        if (time is null) return default;
        return GetUtc(date, time);
    }
}
