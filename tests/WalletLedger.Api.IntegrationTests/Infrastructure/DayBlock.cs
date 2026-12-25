namespace WalletLedger.Api.IntegrationTests.Infrastructure;

public static class DayBlock
{
    private static int reservedDaysAgo = 100;

    public static DateOnly Anchor { get; } = DateOnly.FromDateTime(DateTime.UtcNow);

    public static DateOnly Allocate(int count)
    {
        var daysAgo = Interlocked.Add(ref reservedDaysAgo, count + 1);
        return Anchor.AddDays(-daysAgo);
    }
}