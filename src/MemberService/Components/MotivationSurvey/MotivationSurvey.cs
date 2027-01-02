namespace MemberService.Components.MotivationSurvey;

using MemberService.Data;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

/// <summary>Avkrysningsbokser for hvorfor man går på kurs. Må ligge inne i skjemaet som betaler kursavgiften.</summary>
public class MotivationSurvey : ViewComponent
{
    private readonly MemberContext _database;

    public MotivationSurvey(MemberContext database)
    {
        _database = database;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var userId = UserClaimsPrincipal.GetId();
        var year = TimeProvider.UtcNow.Year;

        var options = await _database.MotivationOptions
            .Where(o => o.Active)
            .OrderBy(o => o.Order)
            .Select(o => new Option(
                o.Id,
                o.Title,
                o.TitleEn,
                o.Answers.Any(a => a.UserId == userId && a.Year == year)))
            .ToListAsync();

        return View(options);
    }

    public record Option(Guid Id, string Title, string TitleEn, bool Selected);
}
