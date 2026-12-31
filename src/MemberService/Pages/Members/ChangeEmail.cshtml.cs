namespace MemberService.Pages.Members;

using System.ComponentModel.DataAnnotations;

using Clave.ExtensionMethods;

using MemberService.Auth;
using MemberService.Data;
using MemberService.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

/// <summary>Bekreftelsessteget for å bytte e-postadresse. Ingenting endres før skjemaet her er sendt inn.</summary>
[Authorize(nameof(Policy.CanChangeUserEmail))]
public class ChangeEmailModel : PageModel
{
    private readonly MemberContext _database;
    private readonly UserManager<User> _userManager;
    private readonly UserEmailService _userEmailService;

    public ChangeEmailModel(
        MemberContext database,
        UserManager<User> userManager,
        UserEmailService userEmailService)
    {
        _database = database;
        _userManager = userManager;
        _userEmailService = userEmailService;
    }

    [BindProperty(SupportsGet = true)]
    public string NewEmail { get; set; }

    public Account Current { get; private set; }

    /// <summary>Kontoen som allerede bruker den nye adressen, eller null om adressen er ledig.</summary>
    public Account Existing { get; private set; }

    public async Task<IActionResult> OnGet(string id)
        => await Load(id) ?? Page();

    /// <param name="currentEmail">Adressen brukeren hadde da administratoren så bekreftelsen.</param>
    /// <param name="mergeWithId">Kontoen administratoren bekreftet å slå sammen med.</param>
    public async Task<IActionResult> OnPost(string id, [FromForm] string currentEmail, [FromForm] string mergeWithId)
    {
        if (await Load(id) is IActionResult error) return error;

        if (Current.Email != currentEmail || Existing?.Id != mergeWithId.ToNullIfEmpty())
        {
            TempData.SetErrorMessage("Noe har endret seg siden du åpnet siden. Se over og bekreft på nytt.");
            return RedirectToPage(new { id, NewEmail });
        }

        var result = await _userEmailService.ChangeEmail(id, NewEmail, Existing?.Id, User.GetId());

        if (result.Succeeded)
        {
            TempData.SetSuccessMessage(Existing is null
                ? $"E-postadressen er byttet til {NewEmail}"
                : $"Brukerne er slått sammen, og e-postadressen er byttet til {NewEmail}");
        }
        else
        {
            TempData.SetErrorMessage(string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        return RedirectToPage("/Members/Details", new { id });
    }

    private async Task<IActionResult> Load(string id)
    {
        Current = await GetAccount(id);

        if (Current is null) return NotFound();

        NewEmail = NewEmail?.Trim();

        if (string.IsNullOrEmpty(NewEmail) || !new EmailAddressAttribute().IsValid(NewEmail))
        {
            return Reject(id, "Skriv inn en gyldig e-postadresse");
        }

        if (NewEmail == Current.Email)
        {
            return Reject(id, "Brukeren har allerede denne e-postadressen");
        }

        if (await _userManager.FindByEmailAsync(NewEmail) is User existing && existing.Id != id)
        {
            if (existing.Id == User.GetId())
            {
                return Reject(id, "Dette er din egen konto. Gå til din egen side og slå sammen derfra, ellers slettes kontoen du er logget inn med.");
            }

            Existing = await GetAccount(existing.Id);
        }

        return null;
    }

    private IActionResult Reject(string id, string message)
    {
        TempData.SetErrorMessage(message);
        return RedirectToPage("/Members/Details", new { id });
    }

    private async Task<Account> GetAccount(string id)
        => await _database.Users
            .Where(u => u.Id == id)
            .Select(u => new Account(
                u.Id,
                u.FullName,
                u.Email,
                u.Payments.Count(),
                u.EventSignups.Count(),
                u.UserRoles.Select(r => r.Role.Name).ToList()))
            .FirstOrDefaultAsync();

    public record Account(string Id, string FullName, string Email, int Payments, int Signups, IReadOnlyList<string> Roles);
}
