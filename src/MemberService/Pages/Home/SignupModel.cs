namespace MemberService.Pages.Home;

using MemberService.Services;

public class SignupModel
{
    public IReadOnlyCollection<CourseModel> Courses { get; set; }

    public IReadOnlyCollection<CourseModel> OpenedClasses { get; set; }

    public DateTime? OpensAt { get; set; }

    public bool Sortable { get; set; }

    public string SignupHelpText { get; set; }

    public decimal ExtraCoursePrice { get; set; }

    /// <summary>Null når valget ikke skal vises på noen kurs.</summary>
    public SocialAmbassadorOffer SocialAmbassador { get; set; }
}
