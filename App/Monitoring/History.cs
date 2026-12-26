using System.Globalization;

namespace AstralStation.Next;

internal record Interval(Session Record, bool Active);
internal record HistoryMonth(Interval[] Rows, int Skipped, DateOnly Earliest);

internal sealed class History
{
    private readonly Dictionary<string, Session> cache = new();
    private string month = "";
    public HistoryMonth Read(DateOnly date, DateOnly today)
    {
        var key = date.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        if (month != key) { cache.Clear(); month = key; }
        var directory = Path.Combine(LocalData.Root, "History", key);
        var rows = new Dictionary<Guid, Interval>();
        int skipped = 0;
        var earliest = FirstMonth(today);
        if (Directory.Exists(directory))
        foreach (var file in Directory.EnumerateFiles(directory, "*.json"))
        {
            try
            {
                if (!cache.TryGetValue(file, out var part))
                {
                    part = LocalData.Read<Session>(file) ?? throw new InvalidDataException();
                    Validate(part);
                    cache[file] = part;
                }
                rows[part.Id] = new(part, false);
            }
            catch (Exception) { skipped++; }
        }
        foreach (string file in new[] { "History/launch.json", "History/monitor.json" })
        {
            try
            {
                bool fresh = DateTime.UtcNow - File.GetLastWriteTimeUtc(Path.Combine(LocalData.Root, file)) < TimeSpan.FromSeconds(25);
                foreach (var part in LocalData.Read<Session[]>(file) ?? [])
                {
                    Validate(part);
                    if (part.Day < earliest) earliest = CalendarRange.Month(part.Day);
                    if (part.Day.Month == date.Month && part.Day.Year == date.Year)
                        rows.TryAdd(part.Id, new(part, fresh));
                }
            }
            catch (Exception) { skipped++; }
        }
        return new(Unique(rows.Values.Where(r => r.Record.Day <= today)).ToArray(), skipped, earliest);
    }

    private static DateOnly FirstMonth(DateOnly today)
    {
        var current = CalendarRange.Month(today);
        string root = Path.Combine(LocalData.Root, "History");
        if (!Directory.Exists(root)) return current;
        foreach (var folder in Directory.EnumerateDirectories(root).Order(StringComparer.Ordinal))
        {
            if (!DateOnly.TryParseExact(Path.GetFileName(folder) + "-01", "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var month) || month >= current) continue;
            foreach (var file in Directory.EnumerateFiles(folder, "*.json"))
            {
                try
                {
                    var part = LocalData.Read<Session>(file) ?? throw new InvalidDataException();
                    Validate(part);
                    if (CalendarRange.Month(part.Day) == month) return month;
                }
                catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException) { }
            }
        }
        return current;
    }

    private static void Validate(Session item)
    {
        if (item is null || item.End < item.Start || string.IsNullOrEmpty(item.Key)
            || string.IsNullOrEmpty(item.Name) || !Path.IsPathFullyQualified(item.File))
            throw new InvalidDataException();
    }

    // One process identity can be observed concurrently by the launcher and the monitor.
    public static IEnumerable<Interval> Unique(IEnumerable<Interval> rows)
    {
        foreach (var group in rows.GroupBy(x => (x.Record.Key, x.Record.Day, x.Record.File.ToUpperInvariant())))
        {
            Interval? current = null;
            foreach (var row in group.OrderBy(x => x.Record.Start))
            {
                if (current is null || current.Record.End < row.Record.Start)
                {
                    if (current != null) yield return current;
                    current = row;
                    continue;
                }
                var end = current.Record.End > row.Record.End ? current.Record.End : row.Record.End;
                current = new(current.Record with { End = end }, current.Active || row.Active);
            }
            if (current != null) yield return current;
        }
    }

    public static string Format(TimeSpan span) => $"{(int)span.TotalHours:00}:{span.Minutes:00}:{span.Seconds:00}";

    public static TimeSpan Duration(IEnumerable<Interval> rows)
    {
        var end = DateTimeOffset.MinValue;
        var total = TimeSpan.Zero;
        foreach (var row in rows.Select(x => x.Record).OrderBy(x => x.Start))
        {
            if (row.End <= end) continue;
            total += row.End - (row.Start > end ? row.Start : end);
            end = row.End;
        }
        return total;
    }
}
