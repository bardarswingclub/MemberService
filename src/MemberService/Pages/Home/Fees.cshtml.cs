namespace MemberService.Pages.Home;

using MemberService.Data;
using MemberService.Services;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

public class FeesModel : PageModel
{
    public FeeQuote MembershipFee { get; set; }

    public FeeQuote TrainingFee { get; set; }

    public FeeQuote ClassesFee { get; set; }

    public async Task<IActionResult> OnGet(
        [FromServices] MemberContext database,
        [FromServices] FeeService feeService)
    {
        var user = await database.Users
            .Include(x => x.Payments)
            .SingleUser(User);

        MembershipFee = await feeService.GetQuote(user, Fee.Membership);
        TrainingFee = await feeService.GetQuote(user, Fee.Training);
        ClassesFee = await feeService.GetQuote(user, Fee.Classes);

        return Page();
    }
}
