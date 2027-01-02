namespace MemberService.Auth.Requirements;

using System.Security.Claims;

using MemberService.Data;

using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

using R = Data.SemesterRole.RoleType;
using EventType = Data.ValueTypes.EventType;
using Roles = Data.ValueTypes.Roles;

public class SemesterRequirementsHandler : IAuthorizationHandler
{
    private readonly MemberContext _database;

    public SemesterRequirementsHandler(MemberContext database)
    {
        _database = database;
    }

    public async Task HandleAsync(AuthorizationHandlerContext context)
    {
        var pendingRequirements = context.PendingRequirements.OfType<Requirement>().ToList();
        var user = context.User;

        if (!user.Identity.IsAuthenticated) return;

        var id = context.GetGuidResource();

        foreach (var requirement in pendingRequirements)
        {
            if (await IsAuthorized(user, id, requirement))
            {
                context.Succeed(requirement);
            }
        }
    }

    // Instruktørkoordinatorer kan gjøre alt med kurs i aktive semestre. Kurs i tidligere semestre,
    // andre arrangementer, semesterroller og avgiftsfritak har de ikke tilgang til.
    private static readonly Policy[] ClassAdministrationPolicies =
    [
        Policy.CanViewEvent,
        Policy.CanEditEvent,
        Policy.CanSetEventSignupStatus,
        Policy.CanSendEventEmail,
        Policy.CanEditEventSignup,
        Policy.CanEditEventOrganizers,
        Policy.CanSetPresence,
        Policy.CanAddPresenceLesson,
        Policy.CanCreateSurvey,
        Policy.CanViewSurvey,
    ];

    private async Task<bool> IsAuthorized(ClaimsPrincipal user, Guid? id, Requirement requirement)
    {
        if (id is Guid eventId
            && ClassAdministrationPolicies.Contains(requirement.Policy)
            && user.IsInRole(Roles.INSTRUKTORKOORDINATOR)
            && await IsClassInActiveSemester(eventId))
        {
            return true;
        }

        return await IsAuthorizedBySemesterRole(user, id, requirement);
    }

    // Id-en er et kurs, eller en påmelding til et kurs (redigering av påmelding bruker påmeldingens id)
    private async Task<bool> IsClassInActiveSemester(Guid id)
        => await _database.Events.AnyAsync(e => e.Id == id && e.Type == EventType.Class && e.Semester != null && e.Semester.IsActive())
        || await _database.EventSignups.AnyAsync(s => s.Id == id && s.Event.Type == EventType.Class && s.Event.Semester != null && s.Event.Semester.IsActive());

    private async Task<bool> IsAuthorizedBySemesterRole(ClaimsPrincipal user, Guid? id, Requirement requirement)
        => requirement.Policy switch
        {
            Policy.CanCreateSemesterEvent => await CheckCurrentSemesterRole(user, R.Coordinator),

            Policy.CanToggleUserFeeExemption => await CheckCurrentSemesterRole(user, R.Coordinator),

            Policy.CanViewEvent when id is Guid eventId => await CheckEventSemesterRole(eventId, user, R.Instructor, R.Coordinator),
            Policy.CanEditEvent when id is Guid eventId => await CheckEventSemesterRole(eventId, user, R.Coordinator),
            Policy.CanSetEventSignupStatus when id is Guid eventId => await CheckEventSemesterRole(eventId, user, R.Coordinator),
            Policy.CanSendEventEmail when id is Guid eventId => await CheckEventSemesterRole(eventId, user, R.Instructor, R.Coordinator),

            Policy.CanSetPresence when id is Guid eventId => await CheckEventSemesterRole(eventId, user, R.Instructor, R.Coordinator),
            Policy.CanAddPresenceLesson when id is Guid eventId => await CheckEventSemesterRole(eventId, user, R.Instructor, R.Coordinator),

            Policy.CanViewSurvey when id is Guid eventId => await CheckSemesterRole(eventId, user, R.Instructor, R.Coordinator),

            Policy.CanViewMembers => await CheckCurrentSemesterRole(user, R.Instructor, R.Coordinator),

            Policy.CanViewSemester when id is Guid semesterId => await CheckSemesterRole(semesterId, user, R.Instructor, R.Coordinator),
            Policy.CanViewSemester => await CheckCurrentSemesterRole(user, R.Instructor, R.Coordinator),
            Policy.CanEditSemesterRoles => await CheckCurrentSemesterRole(user, R.Coordinator),
            Policy.CanPreviewSemesterSignup => await CheckCurrentSemesterRole(user, R.Coordinator),
            Policy.CanEditSocialAmbassador => await CheckCurrentSemesterRole(user, R.Coordinator),

            _ => false,
        };

    private async Task<bool> CheckEventSemesterRole(Guid eventId, ClaimsPrincipal user, params SemesterRole.RoleType[] roleTypes)
    {
        var @event = await _database.Events.FindAsync(eventId);

        if (@event?.SemesterId is not Guid semesterId) return false;

        return await CheckSemesterRole(semesterId, user, roleTypes);
    }

    private async Task<bool> CheckSemesterRole(Guid semesterId, ClaimsPrincipal user, params SemesterRole.RoleType[] roleTypes)
    {
        var userId = user.GetId();
        var permissions = await _database.SemesterRoles.FindAsync(semesterId, userId);

        if (permissions is null) return false;

        return roleTypes.Contains(permissions.Role);
    }

    private async Task<bool> CheckCurrentSemesterRole(ClaimsPrincipal user, params SemesterRole.RoleType[] roleTypes)
    {
        var userId = user.GetId();
        var semesterRole = await _database.Semesters
            .Where(s => s.IsActive())
            .OrderByDescending(s => s.SignupOpensAt)
            .SelectMany(s => s.Roles.Where(r => r.UserId == userId))
            .FirstOrDefaultAsync();

        if (semesterRole is null) return false;

        return roleTypes.Contains(semesterRole.Role);
    }
}
