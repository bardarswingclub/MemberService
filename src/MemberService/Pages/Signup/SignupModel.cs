namespace MemberService.Pages.Signup;

using MemberService.Data.ValueTypes;
using MemberService.Services;

public class SignupModel
{
    public string Title { get; init; }

    public string Description { get; init; }

    public decimal PriceForMembers { get; init; }

    public decimal PriceForNonMembers { get; init; }

    public string SignupHelp { get; init; }

    public bool RoleSignup { get; init; }

    public bool CollectOrigin { get; init; }

    public bool CollectSpecialNeeds { get; init; }

    /// <summary>Null når valget ikke skal vises.</summary>
    public SocialAmbassadorOffer SocialAmbassador { get; init; }

    public string RoleSignupHelp { get; init; }

    public bool AllowPartnerSignup { get; init; }

    public string AllowPartnerSignupHelp { get; init; }

    public SignupInputModel Input { get; init; }

    public RolePreference AllowedRoles { get; init; } = RolePreferenceExtensions.LeadAndFollow;

    public RoleChoices RoleChoices => RoleChoices.For(AllowedRoles, Input?.Preference ?? RolePreference.None);

    public Guid? SurveyId { get; init; }

    public SignupRequirement Requirement { get; init; }
}
