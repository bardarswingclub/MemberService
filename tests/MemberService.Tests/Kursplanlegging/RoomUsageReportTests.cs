namespace MemberService.Tests.Kursplanlegging;

using MemberService.Data.CoursePlanning;
using MemberService.Pages.Kursplanlegging;

using NUnit.Framework;

using Shouldly;

[TestFixture]
public class RoomUsageReportTests
{
    private static readonly DateOnly First = new(2027, 4, 27);

    private static List<DateOnly> Weeks(int from, int count)
        => Enumerable.Range(from, count).Select(w => First.AddDays(7 * w)).ToList();

    private static Room Room(string id, string name, string venue, int weeks = 4) => new()
    {
        Id = id,
        Name = name,
        Venue = venue,
        Slots = [new() { Id = id + "-slot", Day = 2, Start = "19:00", End = "22:30", Dates = Weeks(0, weeks) }],
    };

    private static PlannedCourse Course(string roomId, string start, string end, List<DateOnly> dates) => new()
    {
        Title = "Balboa Basic",
        RoomId = roomId,
        SlotId = roomId + "-slot",
        StartTime = start,
        EndTime = end,
        Dates = dates,
    };

    private static List<RoomUsageReport.VenueReport> Create(List<Room> rooms, params PlannedCourse[] courses)
        => RoomUsageReport.Create(new CoursePlan
        {
            Title = "Våren 2027",
            RoomsJson = RoomsJson.Serialize(rooms),
            Courses = courses.ToList(),
        });

    [Test]
    public void ListsReservedUsedAndUnusedDates()
    {
        var report = Create(
            [Room("r1", "Storsalen", "BLS")],
            Course("r1", "19:00", "20:30", Weeks(0, 3)),
            Course("r1", "20:30", "22:00", Weeks(0, 2))).ShouldHaveSingleItem();

        report.Venue.ShouldBe("BLS");
        report.Text.ShouldBe(string.Join('\n',
            "Bårdar Swing Club – bruk av saler Våren 2027",
            "Sted: BLS",
            "",
            "Storsalen",
            "  Tirsdag 19:00 - 22:30",
            "    Reservert 4 ganger: 27.4, 4.5, 11.5, 18.5",
            "    Brukt 19:00 - 22:00, 2 ganger: 27.4, 4.5",
            "    Brukt 19:00 - 20:30, 1 gang: 11.5",
            "    Ikke brukt 1 gang: 18.5",
            "",
            "Totalt reservert: 4 ganger, 14 timer",
            "Totalt brukt: 3 ganger, 7,5 timer",
            ""));
    }

    [Test]
    public void OverlappingCourses_AreCountedOnce_AndGapsAreKept()
    {
        var text = Create(
            [Room("r1", "Storsalen", "BLS", weeks: 1)],
            Course("r1", "19:00", "20:00", Weeks(0, 1)),
            Course("r1", "19:30", "20:30", Weeks(0, 1)),
            Course("r1", "21:00", "22:00", Weeks(0, 1))).Single().Text;

        text.ShouldContain("Brukt 19:00 - 20:30 og 21:00 - 22:00, 1 gang: 27.4");
        text.ShouldContain("Totalt brukt: 1 gang, 2,5 timer");
    }

    [Test]
    public void FlagsDatesUsedWithoutReservation()
        => Create([Room("r1", "Storsalen", "BLS", weeks: 1)], Course("r1", "19:00", "20:30", Weeks(0, 2)))
            .Single().Text.ShouldContain("OBS: brukt uten reservasjon 1 gang: 4.5");

    [Test]
    public void MakesOneReportPerVenue_AndSkipsRoomsWithoutDates()
    {
        var reports = Create([
            Room("r1", "Kjelleren", null),
            Room("r2", "Storsalen", "BLS"),
            Room("r3", "Storsalfoaje", "bls"),
            Room("r4", "Sal 3", "Bårdar", weeks: 0),
        ]);

        reports.Select(r => r.Venue).ShouldBe(["BLS", "Uten sted"]);
        reports[0].Text.ShouldContain("Storsalen");
        reports[0].Text.ShouldContain("Storsalfoaje");
        reports[0].Text.ShouldNotContain("Kjelleren");
    }

    [Test]
    public void UnplacedCourses_DoNotCountAsUse()
        => Create([Room("r1", "Storsalen", "BLS")], new PlannedCourse { Title = "Shag" })
            .Single().Text.ShouldContain("Totalt brukt: 0 ganger, 0 timer");
}
