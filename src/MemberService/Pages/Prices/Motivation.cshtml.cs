namespace MemberService.Pages.Prices;

using MemberService.Auth;
using MemberService.Data;
using MemberService.Pages.Signup;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

[Authorize(nameof(Policy.CanEditPrices))]
public class MotivationModel : PageModel
{
    private readonly MemberContext _database;

    public MotivationModel(MemberContext database)
    {
        _database = database;
    }

    [BindProperty(SupportsGet = true)]
    public int? Year { get; set; }

    [BindProperty]
    public List<OptionInput> Options { get; set; } = new();

    public IReadOnlyList<int> Years { get; private set; }

    public int RespondentCount { get; private set; }

    public IReadOnlyList<Result> Results { get; private set; }

    public async Task<IActionResult> OnGet()
    {
        Options = await _database.MotivationOptions
            .OrderBy(o => o.Order)
            .Select(o => new OptionInput
            {
                Id = o.Id,
                Title = o.Title,
                TitleEn = o.TitleEn,
                Order = o.Order,
                Active = o.Active
            })
            .ToListAsync();

        // Tom rad for å legge til et nytt alternativ
        Options.Add(new() { Order = Options.Select(o => o.Order).DefaultIfEmpty().Max() + 1, Active = true });

        await LoadResults();

        return Page();
    }

    public async Task<IActionResult> OnPost()
    {
        for (var i = 0; i < Options.Count; i++)
        {
            if (Options[i].Id is not null && Options[i].Title.TrimToNull() is null)
            {
                ModelState.AddModelError($"Options[{i}].Title", "Alternativet må ha en tekst. Fjern krysset for «Vis» for å skjule det.");
            }
        }

        if (!ModelState.IsValid)
        {
            await LoadResults();
            return Page();
        }

        var existing = await _database.MotivationOptions.ToDictionaryAsync(o => o.Id);

        foreach (var input in Options.Where(o => o.Title.TrimToNull() is not null))
        {
            MotivationOption option;

            if (input.Id is Guid id)
            {
                if (!existing.TryGetValue(id, out option)) continue;
            }
            else
            {
                option = new MotivationOption();
                _database.MotivationOptions.Add(option);
            }

            option.Title = input.Title.TrimToNull();
            option.TitleEn = input.TitleEn.TrimToNull();
            option.Order = input.Order;
            option.Active = input.Active;
        }

        await _database.SaveChangesAsync();

        TempData.SetSuccessMessage("Undersøkelsen er lagret");

        return RedirectToPage(new { Year });
    }

    private async Task LoadResults()
    {
        var year = Year ??= TimeProvider.UtcNow.Year;

        // Svarene lagres når man går til betaling, så avbrutte betalinger må holdes utenfor
        var answers = _database.MotivationAnswers
            .Where(a => a.User.Payments.Any(p => p.IncludesClasses && !p.Refunded && p.PayedAtUtc.Year == a.Year));

        Years = (await answers.Select(a => a.Year).Distinct().ToListAsync())
            .Append(year)
            .Append(TimeProvider.UtcNow.Year)
            .Distinct()
            .OrderDescending()
            .ToList();

        RespondentCount = await answers
            .Where(a => a.Year == year)
            .Select(a => a.UserId)
            .Distinct()
            .CountAsync();

        var counts = await answers
            .Where(a => a.Year == year)
            .GroupBy(a => a.OptionId)
            .Select(g => new { OptionId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.OptionId, g => g.Count);

        var options = await _database.MotivationOptions
            .AsNoTracking()
            .OrderBy(o => o.Order)
            .ToListAsync();

        Results = options
            .Where(o => o.Active || counts.ContainsKey(o.Id))
            .Select(o => new Result(o.Title, counts.GetValueOrDefault(o.Id)))
            .ToList();
    }

    public class OptionInput
    {
        public Guid? Id { get; set; }

        public string Title { get; set; }

        public string TitleEn { get; set; }

        public int Order { get; set; }

        public bool Active { get; set; }
    }

    public record Result(string Title, int Count);
}
