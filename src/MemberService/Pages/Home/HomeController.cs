namespace MemberService.Pages.Home;
using Clave.ExtensionMethods;

using MemberService.Auth;
using MemberService.Data;
using MemberService.Data.ValueTypes;
using MemberService.Pages.Signup;
using MemberService.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

[Authorize]
public class HomeController : Controller
{
    private readonly MemberContext _database;
    private readonly IAuthorizationService _authorizationService;
    private readonly FeeService _feeService;

    public HomeController(
        MemberContext database,
        IAuthorizationService authorizationService,
        FeeService feeService)
    {
        _database = database;
        _authorizationService = authorizationService;
        _feeService = feeService;
    }

    public async Task<IActionResult> Signup()
    {
        var semester = await _database.Semesters
            .Current(s => new SignupInputModel
            {
                SignupOpensAt = s.SignupOpensAt,
                SignupHelpText = s.SignupHelpText
            });

        if (semester == null)
        {
            return View("NoSemester");
        }

        if (semester.SignupOpensAt > TimeProvider.UtcNow)
        {
            return View("NotOpenYet", new NotOpenYetModel { SignupOpensAt = semester.SignupOpensAt });
        }

        return View(semester);
    }

    [HttpPost]
    public IActionResult Signup([FromForm] SignupInputModel input)
    {
        if (!ModelState.IsValid)
        {
            return RedirectToAction(nameof(Signup));
        }

        return RedirectToAction(nameof(Courses));
    }

    public async Task<IActionResult> Courses()
    {
        var userId = User.GetId();

        var semester = await _database.Semesters.Current();

        if (semester == null)
        {
            return View("NoSemester");
        }

        var preview = Request.Query.ContainsKey("preview") && await _authorizationService.IsAuthorized(User, Policy.CanPreviewSemesterSignup);

        if (semester.SignupOpensAt > TimeProvider.UtcNow && !preview)
        {
            return View("NotOpenYet", new NotOpenYetModel { SignupOpensAt = semester.SignupOpensAt });
        }

        var courses = await _database.GetCourses(userId, e => e.HasOpened() || preview);

        var availableCourses = courses
            .Where(c => c.HasOpened || preview)
            .Where(c => c.Signup == null)
            .OrderBy(c => c.Title)
            .ToReadOnlyList();

        var sortable = courses
            .Select(c => c.Signup)
            .WhereNotNull()
            .NotAny(c => c.Status != Status.Pending);

        var prices = await _feeService.GetPrices();
        var user = await _database.Users
            .Include(u => u.Payments)
            .AsNoTracking()
            .SingleUser(userId);

        return View(new SignupModel
        {
            Courses = courses
                .OrderBy(c => c.Signup?.Priority)
                .ToReadOnlyList(),
            OpenedClasses = availableCourses,
            OpensAt = semester.SignupOpensAt,
            Sortable = sortable,
            SignupHelpText = semester.SignupHelpText,
            ExtraCoursePrice = prices.ExtraCoursePrice,
            SocialAmbassador = CanChooseSocialAmbassador(user, prices)
                ? new(
                    prices.SocialAmbassadorPrice,
                    prices.SocialAmbassadorText.OrEnglish(prices.SocialAmbassadorTextEn),
                    await _feeService.IsSocialAmbassador(userId, semester.Id))
                : null
        });
    }

    [HttpPost]
    public async Task<IActionResult> Courses(
        [FromForm] IReadOnlyList<Guid> classes,
        [FromForm] IReadOnlyList<RolePreference> roles,
        [FromForm] IReadOnlyList<string> partners,
        [FromForm] bool socialAmbassador)
    {
        var items = new List<ClassSignup>();
        for (int i = 0; i < classes.Count; i++)
        {
            items.Add(new ClassSignup(classes[i], roles[i], partners[i], i + 1));
        }

        var userId = User.GetId();
        var user = await _database.GetEditableUser(userId);

        var openedClasses = await _database.GetCourses(userId, e => e.HasOpened());

        var classesNotSignedUpFor = openedClasses
            .Where(c => c.Signup is null && !c.HasClosed)
            .Select(c => c.Id)
            .ToReadOnlyList();

        var newItems = items
            .Where(i => classesNotSignedUpFor.Contains(i.Id))
            .ToReadOnlyList();

        var addedSignups = newItems
            .Where(i => IsAllowed(openedClasses.First(c => c.Id == i.Id), i.Role))
            .ToReadOnlyList();

        if (addedSignups.Count != newItems.Count)
        {
            TempData.SetErrorMessage("Velg en danserolle som er tilgjengelig for kurset");
        }

        foreach (var signup in addedSignups)
        {
            var eventSignup = user.AddEventSignup(signup.Id, signup.Role.ToRole(), signup.PartnerEmail, false, signup.Priority);
            eventSignup.RolePreferences = signup.Role;
        }

        var changedSignups = openedClasses
            .WhereNotNull(c => c.Signup)
            .Join(items, c => c.Id, c => c.Id)
            .ToReadOnlyList();

        foreach (var (_, signup) in changedSignups)
        {
            var eventSignup = user.EventSignups.First(s => s.EventId == signup.Id);
            eventSignup.Priority = signup.Priority;
        }

        var removedSignups = openedClasses
            .WhereNotNull(c => c.Signup)
            .Where(c => items.NotAny(i => i.Id == c.Id))
            .ToReadOnlyList();

        await SetSocialAmbassador(user, socialAmbassador);

        await _database.SaveChangesAsync();

        return RedirectToPage("/Home/Survey");
    }

    [HttpPost]
    [AllowAnonymous]
    public IActionResult SetLanguage(string culture, string returnUrl)
    {
        Response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new (culture)),
            new() { Expires = DateTimeOffset.UtcNow.AddYears(1) }
        );

        return LocalRedirect(returnUrl);
    }

    /// <summary>Valget styrer prisen på kursavgiften, så det kan bare endres frem til den er betalt.</summary>
    private static bool CanChooseSocialAmbassador(User user, FeeSettings prices)
        => prices.SocialAmbassadorAvailable
        && !user.HasPayedClassesFeeThisSemester()
        && !user.ExemptFromClassesFee;

    private async Task SetSocialAmbassador(User user, bool selected)
    {
        if (!CanChooseSocialAmbassador(user, await _feeService.GetPrices())) return;

        var semester = await _database.Semesters.Current();

        if (semester is null || semester.SignupOpensAt > TimeProvider.UtcNow) return;

        var existing = await _database.SocialAmbassadors.FindAsync(semester.Id, user.Id);

        if (selected && existing is null)
        {
            _database.SocialAmbassadors.Add(new SocialAmbassador
            {
                SemesterId = semester.Id,
                UserId = user.Id,
                ChosenAt = TimeProvider.UtcNow
            });
        }
        else if (!selected && existing is not null)
        {
            _database.SocialAmbassadors.Remove(existing);
        }
    }

    private static bool IsAllowed(CourseModel course, RolePreference role)
        => !course.RoleSignup
            ? role == RolePreference.None
            : role.IsSingleChoice() && (role & ~course.AllowedRoles.OrDefault()) == RolePreference.None;

    private class ClassSignup
    {
        public ClassSignup(Guid id, RolePreference role, string partnerEmail, int priority)
        {
            Id = id;
            Role = role;
            PartnerEmail = partnerEmail;
            Priority = priority;
        }

        public Guid Id { get; }

        public RolePreference Role { get; }

        public string PartnerEmail { get; }

        public int Priority { get; }
    }
}
