namespace MemberService.Pages.Home;

public class SignupModel
{
    public IReadOnlyCollection<CourseModel> Courses { get; set; }

    public IReadOnlyCollection<CourseModel> OpenedClasses { get; set; }

    public DateTime? OpensAt { get; set; }

    public bool Sortable { get; set; }

    public string SignupHelpText { get; set; }

    public decimal ExtraCoursePrice { get; set; }

    /// <summary>Null når valget ikke skal vises.</summary>
    public SocialAmbassadorModel SocialAmbassador { get; set; }

    public record SocialAmbassadorModel(decimal Price, string Text, bool Selected);
}
