namespace MemberService.Pages.Corona;

using MemberService.Data;
using MemberService.Services;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using Stripe;

// Koronarefusjonen er sperret, og sidene svarer 404. Fjern [NonController] for å åpne den igjen.
[NonController]
public class CoronaController : Controller
{
    private readonly MemberContext _database;
    private readonly RefundService _refundService;
    private readonly FeeService _feeService;

    public CoronaController(
        MemberContext database,
        RefundService refundService,
        FeeService feeService)
    {
        _database = database;
        _refundService = refundService;
        _feeService = feeService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (User.Identity.IsAuthenticated)
        {
            var user = await _database.Users
                .Include(u => u.Payments)
                .SingleUser(User);

            var refund = user.GetCoronaRefundablePayments(await _feeService.GetPrices());

            var model = new CoronaModel
            {
                Refund = refund,
                Authenticated = true
            };

            return View(model);
        }

        return View(new CoronaModel());
    }

    [HttpPost]
    [Authorize]
    public async Task<IActionResult> Refund()
    {
        var user = await _database.Users
            .Include(u => u.Payments)
            .SingleUser(User);

        var payments = user.GetCoronaRefundablePayments(await _feeService.GetPrices());

        foreach (var (payment, amount) in payments)
        {
            try
            {
                await _refundService.CreateAsync(new RefundCreateOptions
                {
                    Amount = (long?)(amount * 100),
                    Charge = payment.StripeChargeId,
                    Reason = "requested_by_customer",
                    Metadata = new Dictionary<string, string>
                    {
                        ["Description"] = "Korona"
                    }
                });

                payment.IncludesTraining = false;
                payment.IncludesClasses = false;

                await _database.SaveChangesAsync();
            }
            catch (Exception)
            {
                return RedirectToAction(nameof(Failure));
            }
        }

        return RedirectToAction(nameof(Success));
    }

    [HttpGet]
    public IActionResult Success() => View();

    [HttpGet]
    public IActionResult Failure() => View();
}
