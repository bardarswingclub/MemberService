namespace MemberService.Pages.Prices;

using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

using MemberService.Auth;
using MemberService.Data;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

[Authorize(nameof(Policy.CanEditPrices))]
public class IndexModel : PageModel
{
    private readonly MemberContext _database;

    public IndexModel(MemberContext database)
    {
        _database = database;
    }

    [BindProperty]
    public InputModel Input { get; set; }

    public async Task<IActionResult> OnGet()
    {
        var settings = await _database.FeeSettings.AsNoTracking().FirstOrDefaultAsync() ?? new FeeSettings();

        Input = new()
        {
            MembershipPrice = (int)settings.MembershipPrice,
            TrainingPrice = (int)settings.TrainingPrice,
            ClassesPrice = (int)settings.ClassesPrice,
            ExtraCoursePrice = (int)settings.ExtraCoursePrice,
            SocialAmbassadorPrice = (int)settings.SocialAmbassadorPrice,
            SocialAmbassadorEnabled = settings.SocialAmbassadorEnabled,
            SocialAmbassadorText = settings.SocialAmbassadorText,
            SocialAmbassadorTextEn = settings.SocialAmbassadorTextEn
        };

        return Page();
    }

    public async Task<IActionResult> OnPost()
    {
        if (!ModelState.IsValid) return Page();

        var settings = await _database.FeeSettings.FirstOrDefaultAsync();

        if (settings is null)
        {
            settings = new FeeSettings();
            _database.FeeSettings.Add(settings);
        }

        settings.MembershipPrice = Input.MembershipPrice;
        settings.TrainingPrice = Input.TrainingPrice;
        settings.ClassesPrice = Input.ClassesPrice;
        settings.ExtraCoursePrice = Input.ExtraCoursePrice;
        settings.SocialAmbassadorPrice = Input.SocialAmbassadorPrice;
        settings.SocialAmbassadorEnabled = Input.SocialAmbassadorEnabled;
        settings.SocialAmbassadorText = Input.SocialAmbassadorText;
        settings.SocialAmbassadorTextEn = Input.SocialAmbassadorTextEn;

        await _database.SaveChangesAsync();

        TempData.SetSuccessMessage("Prisene er lagret");

        return RedirectToPage();
    }

    public class InputModel : IValidatableObject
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

        [DisplayName("Vis valget under kurspåmelding")]
        public bool SocialAmbassadorEnabled { get; set; }

        [DisplayName("Les mer-tekst på norsk")]
        public string SocialAmbassadorText { get; set; }

        [DisplayName("Les mer-tekst på engelsk")]
        public string SocialAmbassadorTextEn { get; set; }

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
