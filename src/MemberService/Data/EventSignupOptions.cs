namespace MemberService.Data;


using System.ComponentModel.DataAnnotations.Schema;

using MemberService.Data.ValueTypes;

using Microsoft.EntityFrameworkCore;

public class EventSignupOptions
{
    public Guid Id { get; set; }

    [ForeignKey(nameof(Id))]
    public Event Event { get; set; }

    public DateTime? SignupOpensAt { get; set; }

    public DateTime? SignupClosesAt { get; set; }

    public bool RequiresMembershipFee { get; set; }

    public bool RequiresTrainingFee { get; set; }

    public bool RequiresClassesFee { get; set; }

    [Precision(18,2)]
    public decimal PriceForMembers { get; set; }

    [Precision(18, 2)]
    public decimal PriceForNonMembers { get; set; }

    public bool IncludedInTrainingFee { get; set; }

    public bool IncludedInClassesFee { get; set; }

    public string SignupHelp { get; set; }

    public bool RoleSignup { get; set; }

    public string RoleSignupHelp { get; set; }

    public RolePreference AllowedRoles { get; set; } = RolePreference.Lead | RolePreference.Follow;

    public bool AllowPartnerSignup { get; set; }

    public string AllowPartnerSignupHelp { get; set; }

    public int AutoAcceptedSignups { get; set; }

    /// <summary>Skrur av spørsmålet "hvor kommer du fra" (på som standard).</summary>
    public bool ExcludeOrigin { get; set; }

    /// <summary>Skrur av spørsmålet om allergier og andre behov (på som standard).</summary>
    public bool ExcludeSpecialNeeds { get; set; }

    /// <summary>Lar deltakere velge å være sosialambassadør på kurset, så lenge det også er på under Priser.</summary>
    public bool AllowSocialAmbassador { get; set; }
}
