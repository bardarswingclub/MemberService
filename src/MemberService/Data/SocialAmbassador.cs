namespace MemberService.Data;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

/// <summary>Et medlem som har valgt å være sosialambassadør i et semester.</summary>
public class SocialAmbassador : IEntityTypeConfiguration<SocialAmbassador>
{
    public Guid SemesterId { get; set; }

    public Semester Semester { get; set; }

    public string UserId { get; set; }

    public User User { get; set; }

    public DateTime ChosenAt { get; set; }

    public void Configure(EntityTypeBuilder<SocialAmbassador> ambassador)
        => ambassador.HasKey(a => new { a.SemesterId, a.UserId });
}
