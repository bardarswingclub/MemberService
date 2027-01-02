namespace MemberService.Data;

using System.ComponentModel.DataAnnotations.Schema;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

/// <summary>Prisene styret setter. Tabellen har alltid nøyaktig én rad.</summary>
public class FeeSettings : IEntityTypeConfiguration<FeeSettings>
{
    public const int SingletonId = 1;

    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int Id { get; set; } = SingletonId;

    [Precision(18, 2)]
    public decimal MembershipPrice { get; set; } = 300;

    [Precision(18, 2)]
    public decimal TrainingPrice { get; set; } = 600;

    [Precision(18, 2)]
    public decimal ClassesPrice { get; set; } = 1200;

    /// <summary>Kursavgift for sosialambassadører, erstatter <see cref="ClassesPrice"/>. 0 betyr ikke satt.</summary>
    [Precision(18, 2)]
    public decimal SocialAmbassadorPrice { get; set; }

    /// <summary>Tillegg per kurs fra og med kurs nummer 3. 0 betyr at ekstra kurs er gratis.</summary>
    [Precision(18, 2)]
    public decimal ExtraCoursePrice { get; set; }

    public bool SocialAmbassadorEnabled { get; set; }

    public string SocialAmbassadorText { get; set; }

    public string SocialAmbassadorTextEn { get; set; }

    public bool SocialAmbassadorAvailable => SocialAmbassadorEnabled && SocialAmbassadorPrice > 0;

    public void Configure(EntityTypeBuilder<FeeSettings> settings)
        => settings.HasData(new FeeSettings());
}
