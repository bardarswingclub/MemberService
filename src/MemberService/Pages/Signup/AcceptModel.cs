namespace MemberService.Pages.Signup;

using MemberService.Services;

public record AcceptModel
{
    public Guid Id { get; init; }

    public string Title { get; init; }

    public string Description { get; init; }

    public SignupRequirement Requirement { get; init; }

    public decimal MustPayAmount { get; init; }
    public decimal MembersPrice { get; init; }

    /// <summary>Tillegg for kurs utover det kursavgiften dekker, 0 om det ikke gjelder.</summary>
    public decimal ExtraCoursePrice { get; init; }

    public decimal TotalAmount => MustPayAmount + ExtraCoursePrice;

    /// <summary>Avgiften som må betales, eller null om plassen ikke krever noen avgift.</summary>
    public FeeQuote Quote { get; init; }

    /// <summary>Avgiften skulle vært betalt sammen med at plassen godtas, men kan ikke betales ennå.</summary>
    public bool IsBlocked => Requirement.GetFeeType() is not null && Quote is { CanPay: false };
}
