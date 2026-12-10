namespace MemberService.Pages.Manage;

using MemberService.Data;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

[Authorize]
public class ReceiptModel : PageModel
{
    private readonly MemberContext _memberContext;

    public ReceiptModel(MemberContext memberContext)
    {
        _memberContext = memberContext;
    }

    public Payment Payment { get; private set; }

    public string PayerName { get; private set; }

    public string PayerEmail { get; private set; }

    public string PaymentMethod { get; private set; }

    public IReadOnlyList<string> Items { get; private set; }

    public async Task<IActionResult> OnGetAsync(string id)
    {
        var userId = User.GetId();

        Payment = await _memberContext.Payments
            .Include(p => p.User)
            .Include(p => p.EventSignup)
                .ThenInclude(s => s.Event)
            .SingleOrDefaultAsync(p => p.Id == id && p.User.Id == userId);

        if (Payment == null)
        {
            return NotFound();
        }

        PayerName = Payment.User.FullName;
        PayerEmail = Payment.User.Email;

        PaymentMethod = Payment switch
        {
            { VippsOrderId: not null } => "Vipps",
            { StripeChargeId: not null } => "Kort",
            { ManualPayment: not null } => "Manuell registrering",
            _ => null
        };

        var items = new List<string>();
        if (Payment.IncludesMembership) items.Add("Medlemskap");
        if (Payment.IncludesTraining) items.Add("Treningsavgift");
        if (Payment.IncludesClasses) items.Add("Kursavgift");
        if (Payment.EventSignup?.Event is { } ev) items.Add($"Påmelding: {ev.Title}");
        Items = items;

        return Page();
    }
}
