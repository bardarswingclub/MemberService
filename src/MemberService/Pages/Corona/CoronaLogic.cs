namespace MemberService.Pages.Corona;




using Clave.ExtensionMethods;

using MemberService.Data;

public static class CoronaLogic
{
    public static decimal CalculateCoronaRefund(this User user, FeeSettings prices)
    {
        var payments = user.GetCoronaRefundablePayments(prices);

        return payments.Sum(p => p.Amount);
    }

    public static IReadOnlyCollection<(Payment payment, decimal Amount)> GetCoronaRefundablePayments(this User user, FeeSettings prices)
    {
        var paymentsThisSemester = user.Payments
            .Where(p => p.PayedAtUtc > TimeProvider.ThisSemesterUtc && p.PayedAtUtc < TimeProvider.NextSemesterUtc)
            .Where(p => p.IncludesClasses || p.IncludesTraining)
            .WhereNot(p => p.Refunded);

        return paymentsThisSemester
            .Select(p => GetRefund(p, prices))
            .ToList();
    }

    private static (Payment Payment, decimal Amount) GetRefund(Payment p, FeeSettings prices)
    {
        var amount = p.Amount;
        if (p.IncludesMembership)
        {
            amount -= prices.MembershipPrice;
        }

        return (Payment: p, Amount: amount / 2);
    }
}
