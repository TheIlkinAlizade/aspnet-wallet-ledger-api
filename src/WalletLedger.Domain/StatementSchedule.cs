namespace WalletLedger.Domain;

public static class StatementSchedule
{
    public static DateOnly LastClosedDay(DateTimeOffset now, TimeSpan grace) =>
        DateOnly.FromDateTime((now - grace).UtcDateTime).AddDays(-1);

    public static (DateTimeOffset Start, DateTimeOffset End) Bounds(DateOnly day)
    {
        var start = new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        return (start, start.AddDays(1));
    }

    public static IReadOnlyList<DateOnly> MissingDays(
        DateOnly first, DateOnly last, IReadOnlySet<DateOnly> generated, int max)
    {
        var missing = new List<DateOnly>();

        for (var day = first; day <= last && missing.Count < max; day = day.AddDays(1))
        {
            if (!generated.Contains(day))
            {
                missing.Add(day);
            }
        }

        return missing;
    }
}