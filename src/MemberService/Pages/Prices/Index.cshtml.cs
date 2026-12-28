namespace MemberService.Pages.Prices;

using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

using MemberService.Auth;
using MemberService.Data;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

/// <summary>Koordinatorer styrer sosialambassadør, men bare styret kan sette priser. Derfor lagres de hver for seg.</summary>
[Authorize(nameof(Policy.CanEditSocialAmbassador))]
public class IndexModel : PageModel
{
    private readonly MemberContext _database;
    private readonly IAuthorizationService _authorizationService;

    public IndexModel(MemberContext database, IAuthorizationService authorizationService)
    {
        _database = database;
        _authorizationService = authorizationService;
    }

    public PricesInput Prices { get; private set; }

    public SocialAmbassadorInput SocialAmbassador { get; private set; }

    public bool CanEditPrices { get; private set; }

    public async Task<IActionResult> OnGet()
    {
        await Load();

        return Page();
    }

    public async Task<IActionResult> OnPostPrices([FromForm(Name = nameof(Prices))] PricesInput input)
    {
        if (!await _authorizationService.IsAuthorized(User, Policy.CanEditPrices)) return Forbid();

        if (!ModelState.IsValid)
        {
            await Load();
            Prices = input;
            return Page();
        }

        var settings = await GetSettings();

        settings.MembershipPrice = input.MembershipPrice;
        settings.TrainingPrice = input.TrainingPrice;
        settings.ClassesPrice = input.ClassesPrice;
        settings.ExtraCoursePrice = input.ExtraCoursePrice;
        settings.SocialAmbassadorPrice = input.SocialAmbassadorPrice;

        await _database.SaveChangesAsync();

        TempData.SetSuccessMessage("Prisene er lagret");

        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostSocialAmbassador([FromForm(Name = nameof(SocialAmbassador))] SocialAmbassadorInput input)
    {
        if (!ModelState.IsValid)
        {
            await Load();
            SocialAmbassador = input;
            return Page();
        }

        var settings = await GetSettings();

        settings.SocialAmbassadorEnabled = input.Enabled;
        settings.SocialAmbassadorText = input.Text;
        settings.SocialAmbassadorTextEn = input.TextEn;

        await _database.SaveChangesAsync();

        TempData.SetSuccessMessage("Sosialambassadør er lagret");

        return RedirectToPage();
    }

    private async Task Load()
    {
        var settings = await _database.FeeSettings.AsNoTracking().FirstOrDefaultAsync() ?? new FeeSettings();

        CanEditPrices = await _authorizationService.IsAuthorized(User, Policy.CanEditPrices);

        Prices = new()
        {
            MembershipPrice = (int)settings.MembershipPrice,
            TrainingPrice = (int)settings.TrainingPrice,
            ClassesPrice = (int)settings.ClassesPrice,
            ExtraCoursePrice = (int)settings.ExtraCoursePrice,
            SocialAmbassadorPrice = (int)settings.SocialAmbassadorPrice
        };

        SocialAmbassador = new()
        {
            Enabled = settings.SocialAmbassadorEnabled,
            Text = settings.SocialAmbassadorText,
            TextEn = settings.SocialAmbassadorTextEn
        };
    }

    private async Task<FeeSettings> GetSettings()
        => await _database.FeeSettings.FirstOrDefaultAsync()
            ?? _database.FeeSettings.Add(new FeeSettings()).Entity;

    public class SocialAmbassadorInput
    {
        [DisplayName("Sosialambassadør er på")]
        public bool Enabled { get; set; }

        [DisplayName("Les mer-tekst på norsk")]
        public string Text { get; set; }

        [DisplayName("Les mer-tekst på engelsk")]
        public string TextEn { get; set; }
    }

    public class PricesInput : IValidatableObject
    {
        private const int Max = 100_000;

        [DisplayName("Årsmedlemskap (per kalenderår)")]
        [Range(1, Max, ErrorMessage = "Prisen må være større enn 0")]
        public int MembershipPrice { get; set; }

        [DisplayName("Treningsavgift (per semester)")]
        [Range(1, Max, ErrorMessage = "Prisen må være større enn 0")]
        public int TrainingPrice { get; set; }

        [DisplayName("Kursmedlemskap/kursavgift (per semester)")]
        [Range(1, Max, ErrorMessage = "Prisen må være større enn 0")]
        public int ClassesPrice { get; set; }

        [DisplayName("Ekstra kurs (per kurs fra og med det tredje)")]
        [Range(0, Max, ErrorMessage = "Prisen kan ikke være negativ")]
        public int ExtraCoursePrice { get; set; }

        [DisplayName("Kursmedlemskap for sosialambassadør (per semester)")]
        [Range(0, Max, ErrorMessage = "Prisen kan ikke være negativ")]
        public int SocialAmbassadorPrice { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            // Kursavgiften inkluderer treningsavgiften, og den som alt har betalt trening betaler bare forskjellen
            if (ClassesPrice <= TrainingPrice)
            {
                yield return new ValidationResult(
                    "Kursavgiften inkluderer treningsavgiften, og må være høyere enn den",
                    new[] { nameof(ClassesPrice) });
            }
        }
    }
}
