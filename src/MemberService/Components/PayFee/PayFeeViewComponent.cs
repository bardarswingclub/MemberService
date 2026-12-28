namespace MemberService.Components.PayFee;

using MemberService.Data;
using MemberService.Services;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

public class PayFeeViewComponent : ViewComponent
{
    private readonly MemberContext _database;
    private readonly FeeService _feeService;

    public PayFeeViewComponent(MemberContext database, FeeService feeService)
    {
        _database = database;
        _feeService = feeService;
    }

    public async Task<IViewComponentResult> InvokeAsync(string type, string label, Guid? eventId = null)
    {
        var user = await _database.Users
            .Include(x => x.Payments)
            .SingleUser(UserClaimsPrincipal);

        var quote = await _feeService.GetQuote(user, type, eventId);

        return View(new Model(type, label, quote, eventId));
    }

    public record Model(string Type, string Label, FeeQuote Quote, Guid? EventId)
    {
        public decimal Amount => Quote.Fee.Amount;

        public bool OffersNewsletter => Quote.Fee.IncludesMembership;

        public bool AsksForMotivation => Quote.Fee.IncludesClasses;
    }
}
