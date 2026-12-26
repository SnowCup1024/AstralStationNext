namespace AstralStation.Next;

internal static class CalendarRange
{
    public static DateOnly Month(DateOnly day) => new(day.Year, day.Month, 1);

    public static bool CanSelect(DateOnly day, DateOnly today, IReadOnlySet<DateOnly> recorded) =>
        day == today || (day < today && recorded.Contains(day));

    public static DateOnly? Selection(DateOnly month, DateOnly today, DateOnly? requested, IReadOnlySet<DateOnly> recorded)
    {
        if (requested is { } day && Month(day) == month && CanSelect(day, today, recorded)) return day;
        if (month == Month(today)) return today;
        return recorded.Where(d => Month(d) == month && d <= today).Max(d => (DateOnly?)d);
    }
}
