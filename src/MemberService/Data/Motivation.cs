namespace MemberService.Data;

using System.ComponentModel.DataAnnotations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

/// <summary>Et svaralternativ i den korte undersøkelsen om hvorfor folk går på kurs.</summary>
public class MotivationOption : IEntityTypeConfiguration<MotivationOption>
{
    public Guid Id { get; set; }

    [Required]
    public string Title { get; set; }

    public string TitleEn { get; set; }

    public int Order { get; set; }

    /// <summary>Alternativer som er tatt i bruk slettes ikke, de skjules, slik at gamle svar beholdes.</summary>
    public bool Active { get; set; } = true;

    public ICollection<MotivationAnswer> Answers { get; set; } = new List<MotivationAnswer>();

    public void Configure(EntityTypeBuilder<MotivationOption> option)
        => option.HasData(
            Seed(1, "Bli bedre på sosialdansing", "Get better at social dancing"),
            Seed(2, "Møte og bli kjent med folk", "Meet and get to know people"),
            Seed(3, "Lære dansen", "Learn the dance"),
            Seed(4, "Få bedre teknikk", "Improve my technique"),
            Seed(5, "Danse sammen med partner eller venner", "Dance with my partner or friends"),
            Seed(6, "Forberede meg til workshop, camp, festival eller konkurranse", "Prepare for a workshop, camp, festival or competition"),
            Seed(7, "Trening og bevegelse", "Exercise and movement"));

    private static MotivationOption Seed(int number, string title, string titleEn) => new()
    {
        Id = new Guid($"6d6f7469-7661-7469-6f6e-00000000000{number}"),
        Title = title,
        TitleEn = titleEn,
        Order = number
    };
}

/// <summary>Svaret hører til medlemmet og året, ikke til et bestemt kurs.</summary>
public class MotivationAnswer : IEntityTypeConfiguration<MotivationAnswer>
{
    public string UserId { get; set; }

    public User User { get; set; }

    public int Year { get; set; }

    public Guid OptionId { get; set; }

    public MotivationOption Option { get; set; }

    public DateTime AnsweredAt { get; set; }

    public void Configure(EntityTypeBuilder<MotivationAnswer> answer)
        => answer.HasKey(a => new { a.UserId, a.Year, a.OptionId });
}
