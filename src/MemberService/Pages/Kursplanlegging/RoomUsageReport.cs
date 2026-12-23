namespace MemberService.Pages.Kursplanlegging;

using System.Globalization;
using System.Text;

using MemberService.Data.CoursePlanning;

/// <summary>
/// Tekstlig oversikt over når salene er reservert og når de er brukt til kurs, til dem vi leier av.
/// En reservert dato regnes som brukt når minst ett kurs er plassert i salen den datoen.
/// </summary>
public static class RoomUsageReport
{
    public record VenueReport(string Venue, string Text);

    private const string NoVenue = "Uten sted";

    /// <summary>Én rapport per sted, siden hver utleier bare skal ha oversikten over sine egne saler.</summary>
    public static List<VenueReport> Create(CoursePlan plan)
    {
        var rooms = RoomsJson.Parse(plan.RoomsJson);
        var bySlot = plan.Courses
            .Select(c => (Course: c, rooms.FindPlacement(c).Slot))
            .Where(x => x.Slot is not null)
            .ToLookup(x => x.Slot, x => x.Course, ReferenceEqualityComparer.Instance);

        return rooms
            .GroupBy(r => CoursePlanLogic.SingleLine(r.Venue) ?? NoVenue, StringComparer.OrdinalIgnoreCase)
            .Select(venue => (
                Venue: venue.Key,
                Rooms: venue
                    .Select(r => (
                        Name: r.Name ?? "Uten navn",
                        Slots: r.Slots
                            .OrderBy(s => s.Day)
                            .ThenBy(s => s.Start)
                            .Select(s => SlotUsage.Create(s, bySlot[s]))
                            .Where(u => u.Reserved.Count > 0 || u.Used.Count > 0)
                            .ToList()))
                    .Where(r => r.Slots.Count > 0)
                    .ToList()))
            .Where(v => v.Rooms.Count > 0)
            .OrderBy(v => v.Venue == NoVenue)
            .ThenBy(v => v.Venue, StringComparer.OrdinalIgnoreCase)
            .Select(v => new VenueReport(v.Venue, Write(plan, v.Venue, v.Rooms)))
            .ToList();
    }

    private static string Write(CoursePlan plan, string venue, List<(string Name, List<SlotUsage> Slots)> rooms)
    {
        var text = new StringBuilder();
        void Line(string line = "") => text.Append(line).Append('\n');

        Line($"Bårdar Swing Club – bruk av saler {plan.Title}");
        if (venue != NoVenue) Line($"Sted: {venue}");

        foreach (var (name, slots) in rooms)
        {
            Line();
            Line(name);

            foreach (var usage in slots)
            {
                var slot = usage.Slot;
                Line($"  {CoursePlanLogic.DayNames[slot.Day]} {slot.Start} - {slot.End}");
                Line($"    Reservert {Times(usage.Reserved)}");

                // Datoer der vi har brukt salen til de samme klokkeslettene står på samme linje
                foreach (var group in usage.Used.GroupBy(u => FormatIntervals(u.Value)))
                {
                    Line($"    Brukt {group.Key}, {Times(group.Select(u => u.Key).ToList())}");
                }

                if (usage.Unused.Count > 0) Line($"    Ikke brukt {Times(usage.Unused)}");
                if (usage.NotReserved.Count > 0) Line($"    OBS: brukt uten reservasjon {Times(usage.NotReserved)}");
            }
        }

        var all = rooms.SelectMany(r => r.Slots).ToList();
        Line();
        Line($"Totalt reservert: {Count(all.Sum(s => s.Reserved.Count))}, {Hours(all.Sum(s => s.ReservedMinutes))}");
        Line($"Totalt brukt: {Count(all.Sum(s => s.Used.Count))}, {Hours(all.Sum(s => s.UsedMinutes))}");

        return text.ToString();
    }

    private static string Count(int count) => count == 1 ? "1 gang" : $"{count} ganger";

    private static string Times(IReadOnlyCollection<DateOnly> dates)
        => dates.Count == 0
            ? Count(0)
            : $"{Count(dates.Count)}: {string.Join(", ", dates.Select(d => d.ToString("d.M", CultureInfo.InvariantCulture)))}";

    private static string Hours(int minutes)
        => $"{(minutes / 60m).ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',')} timer";

    private static string FormatIntervals(IEnumerable<(int Start, int End)> intervals)
        => string.Join(" og ", intervals.Select(i => $"{CoursePlanLogic.FromMinutes(i.Start)} - {CoursePlanLogic.FromMinutes(i.End)}"));

    private record SlotUsage(RoomSlot Slot, List<DateOnly> Reserved, SortedDictionary<DateOnly, List<(int Start, int End)>> Used)
    {
        public List<DateOnly> Unused => Reserved.Where(d => !Used.ContainsKey(d)).ToList();

        public List<DateOnly> NotReserved => Used.Keys.Where(d => !Reserved.Contains(d)).ToList();

        public int ReservedMinutes => Reserved.Count * Math.Max(0, CoursePlanLogic.ToMinutes(Slot.End) - CoursePlanLogic.ToMinutes(Slot.Start));

        public int UsedMinutes => Used.Values.SelectMany(i => i).Sum(i => i.End - i.Start);

        public static SlotUsage Create(RoomSlot slot, IEnumerable<PlannedCourse> courses)
        {
            var used = courses
                .SelectMany(c => c.Dates.Distinct().Select(date => (
                    Date: date,
                    Start: CoursePlanLogic.ToMinutes(c.StartTime),
                    End: CoursePlanLogic.ToMinutes(c.EndTime))))
                .Where(x => x.End > x.Start)
                .GroupBy(x => x.Date)
                .ToDictionary(g => g.Key, g => Merge(g.Select(x => (x.Start, x.End))));

            return new(slot, slot.Dates.Distinct().OrderBy(d => d).ToList(), new(used));
        }

        /// <summary>Slår sammen kurs som overlapper eller følger rett etter hverandre.</summary>
        private static List<(int Start, int End)> Merge(IEnumerable<(int Start, int End)> intervals)
        {
            var result = new List<(int Start, int End)>();
            foreach (var (start, end) in intervals.OrderBy(i => i.Start))
            {
                if (result.Count > 0 && start <= result[^1].End)
                {
                    result[^1] = (result[^1].Start, Math.Max(result[^1].End, end));
                }
                else
                {
                    result.Add((start, end));
                }
            }
            return result;
        }
    }
}
