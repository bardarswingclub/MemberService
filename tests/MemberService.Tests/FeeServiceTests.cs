namespace MemberService.Tests;

using Clave.Expressionify;

using MemberService.Data;
using MemberService.Data.ValueTypes;
using MemberService.Services;

using Microsoft.EntityFrameworkCore;

using NUnit.Framework;

using Shouldly;

[TestFixture]
public class FeeServiceTests
{
    private const string UserId = "user-1";

    private static readonly DateTime Now = new(2026, 9, 10, 12, 0, 0, DateTimeKind.Utc);

    private IDisposable _time;
    private MemberContext _database;
    private FeeService _service;
    private Semester _semester;
    private User _user;

    [SetUp]
    public async Task SetUp()
    {
        _time = TemporaryTime.Is(Now);

        _database = new MemberContext(new DbContextOptionsBuilder<MemberContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .UseExpressionify(o => o.WithEvaluationMode(ExpressionEvaluationMode.FullCompatibilityButSlow))
            .Options);

        _service = new FeeService(_database);
        _user = new User { Id = UserId, UserName = "test", Email = "test@example.com" };
        _semester = new Semester { Title = "Høsten 2026", SignupOpensAt = Now.AddDays(-1) };

        _database.AddRange(_user, _semester, new FeeSettings { SocialAmbassadorPrice = 900, ExtraCoursePrice = 250 });
        await _database.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown()
    {
        _database.Dispose();
        _time.Dispose();
    }

    [Test]
    public async Task Membership_CanBePaidAfterSignupHasOpened()
        => (await _service.GetQuote(_user, Fee.Membership)).CanPay.ShouldBeTrue();

    [TestCase(Fee.Membership)]
    [TestCase(Fee.Training)]
    public async Task Membership_IsBlockedBeforeSignupOpens(string type)
    {
        _semester.SignupOpensAt = Now.AddDays(1);
        await _database.SaveChangesAsync();

        var quote = await _service.GetQuote(_user, type);

        quote.CanPay.ShouldBeFalse();
        quote.Block.ShouldBe(FeeBlock.SignupNotStarted);
    }

    [Test]
    public async Task Membership_IsBlockedWithoutActiveSemester()
    {
        _semester.SignupOpensAt = Now.AddYears(-1);
        await _database.SaveChangesAsync();

        (await _service.GetQuote(_user, Fee.Membership)).Block.ShouldBe(FeeBlock.SignupNotStarted);
    }

    [Test]
    public async Task Training_IsNotBlockedForExistingMembers()
    {
        _semester.SignupOpensAt = Now.AddDays(1);
        _user.Payments.Add(new Payment { Amount = 300, Description = "x", IncludesMembership = true, PayedAtUtc = Now.AddMonths(-7) });
        await _database.SaveChangesAsync();

        (await _service.GetQuote(_user, Fee.Training)).CanPay.ShouldBeTrue();
    }

    [TestCase(Status.Pending, false)]
    [TestCase(Status.WaitingList, false)]
    [TestCase(Status.Recommended, false)]
    [TestCase(Status.Denied, false)]
    [TestCase(Status.Approved, true)]
    [TestCase(Status.AcceptedAndPayed, true)]
    public async Task Classes_RequiresCourseSpot(Status status, bool canPay)
    {
        await AddSignup(status);

        var quote = await _service.GetQuote(_user, Fee.Classes);

        quote.CanPay.ShouldBe(canPay);
        quote.Block.ShouldBe(canPay ? FeeBlock.None : FeeBlock.NoCourseSpot);
    }

    [Test]
    public async Task Classes_SpotOnPartyDoesNotCount()
    {
        await AddSignup(Status.Approved, type: EventType.Party);

        (await _service.GetQuote(_user, Fee.Classes)).Block.ShouldBe(FeeBlock.NoCourseSpot);
    }

    [TestCase(EventType.Party, Status.Approved, true)]
    [TestCase(EventType.Workshop, Status.Approved, true)]
    [TestCase(EventType.Workshop, Status.Pending, false)]
    [TestCase(EventType.Class, Status.Approved, false)]
    public async Task Membership_CanBePaidBeforeSignupOpensForPartyOrWorkshop(EventType type, Status status, bool canPay)
    {
        _semester.SignupOpensAt = Now.AddDays(1);
        var signup = await AddSignup(status, type);

        (await _service.GetQuote(_user, Fee.Membership, signup.EventId)).CanPay.ShouldBe(canPay);
        (await _service.GetQuote(_user, Fee.Membership)).CanPay.ShouldBeFalse();
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Classes_CanBePaidForWorkshopOnlyWhenRequired(bool required)
    {
        var signup = await AddSignup(Status.Approved, EventType.Workshop);
        signup.Event.SignupOptions.RequiresClassesFee = required;
        await _database.SaveChangesAsync();

        (await _service.GetQuote(_user, Fee.Classes, signup.EventId)).CanPay.ShouldBe(required);
    }

    [Test]
    public async Task Classes_AmbassadorPaysOwnPrice()
    {
        await AddSignup(Status.Approved, socialAmbassador: true);

        var fee = (await _service.GetQuote(_user, Fee.Classes)).Fee;

        fee.Amount.ShouldBe(300 + 900);
        fee.Description.ShouldBe("Medlemskap og kursavgift (sosialambassadør)");
    }

    [Test]
    public async Task Classes_AmbassadorChoiceDoesNotCarryOverToNextSemester()
    {
        var previous = new Semester { Title = "Våren 2026", SignupOpensAt = Now.AddMonths(-8) };
        var signup = await AddSignup(Status.AcceptedAndPayed, socialAmbassador: true);
        signup.Event.Semester = previous;
        await _database.SaveChangesAsync();

        (await _service.GetQuote(_user, Fee.Classes)).Fee.Amount.ShouldBe(300 + 1200);
    }

    [Test]
    public async Task Classes_AmbassadorPriceRequiresSpotAsAmbassador()
    {
        await AddSignup(Status.Approved);
        await AddSignup(Status.Pending, socialAmbassador: true);

        (await _service.GetQuote(_user, Fee.Classes)).Fee.Amount.ShouldBe(300 + 1200);
    }

    [TestCase(true, false, false, true)]
    [TestCase(false, false, false, false)]
    [TestCase(true, true, false, false)]
    [TestCase(true, false, true, false)]
    public async Task SocialAmbassadorOffer(bool enabled, bool paid, bool exempt, bool expected)
    {
        (await _database.FeeSettings.SingleAsync()).SocialAmbassadorEnabled = enabled;
        _user.ExemptFromClassesFee = exempt;
        if (paid) _user.Payments.Add(new Payment { Amount = 1200, Description = "x", IncludesClasses = true, PayedAtUtc = Now });
        await _database.SaveChangesAsync();

        (await _service.GetSocialAmbassadorOffer(_user) is not null).ShouldBe(expected);
    }

    [TestCase(0, 0)]
    [TestCase(1, 0)]
    [TestCase(2, 250)]
    [TestCase(3, 250)]
    public async Task ExtraCourse_IsChargedFromThirdCourse(int acceptedCourses, int expected)
    {
        for (var i = 0; i < acceptedCourses; i++) await AddSignup(Status.AcceptedAndPayed);

        var next = await AddSignup(Status.Approved);

        (await _service.GetExtraCoursePrice(_user, next.EventId)).ShouldBe(expected);
    }

    [Test]
    public async Task ExtraCourse_OnlyCountsAcceptedCoursesThatAreNotCancelled()
    {
        await AddSignup(Status.AcceptedAndPayed);
        await AddSignup(Status.Approved);
        await AddSignup(Status.AcceptedAndPayed, cancelled: true);
        await AddSignup(Status.AcceptedAndPayed, type: EventType.Workshop);

        var next = await AddSignup(Status.Approved);

        (await _service.GetExtraCoursePrice(_user, next.EventId)).ShouldBe(0);
    }

    [Test]
    public async Task ExtraCourse_IsFreeWhenExemptFromClassesFee()
    {
        _user.ExemptFromClassesFee = true;
        await AddSignup(Status.AcceptedAndPayed);
        await AddSignup(Status.AcceptedAndPayed);

        var next = await AddSignup(Status.Approved);

        (await _service.GetExtraCoursePrice(_user, next.EventId)).ShouldBe(0);
    }

    [Test]
    public async Task Motivations_AreReplacedWithinTheYearAndKeptBetweenYears()
    {
        var (a, b) = (new MotivationOption { Title = "A" }, new MotivationOption { Title = "B" });
        _database.AddRange(a, b);
        await _database.SaveChangesAsync();
        _database.Add(new MotivationAnswer { UserId = UserId, Year = 2025, OptionId = a.Id });
        await _database.SaveChangesAsync();

        await _service.SaveMotivations(UserId, new[] { a.Id });
        await _service.SaveMotivations(UserId, new[] { b.Id, b.Id, Guid.NewGuid() });

        var answers = await _database.MotivationAnswers.OrderBy(x => x.Year).ToListAsync();

        answers.Select(x => (x.Year, x.OptionId)).ShouldBe(new[] { (2025, a.Id), (2026, b.Id) });
    }

    [Test]
    public async Task RegisterFreeFee_PaysTheFeeAndAcceptsTheSpot()
    {
        var signup = await AddSignup(Status.Approved);

        await _service.RegisterFreeFee(_user, new Fee("Kursavgift", 0, includesClasses: true), signup);

        signup.Status.ShouldBe(Status.AcceptedAndPayed);
        _user.HasPayedClassesFeeThisSemester().ShouldBeTrue();
    }

    private async Task<EventSignup> AddSignup(Status status, EventType type = EventType.Class, bool cancelled = false, bool socialAmbassador = false)
    {
        var signup = new EventSignup
        {
            UserId = UserId,
            Status = status,
            SocialAmbassador = socialAmbassador,
            Event = new Data.Event
            {
                Title = "Kurs",
                Type = type,
                Cancelled = cancelled,
                SemesterId = _semester.Id,
                SignupOptions = new() { RequiresClassesFee = true }
            }
        };

        _database.Add(signup);
        await _database.SaveChangesAsync();

        return signup;
    }
}
