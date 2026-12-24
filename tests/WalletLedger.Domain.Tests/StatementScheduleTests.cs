namespace WalletLedger.Domain.Tests;

public class StatementScheduleTests
{
    private static readonly TimeSpan Grace = TimeSpan.FromMinutes(5);

    [Fact]
    public void LastClosedDay_JustBeforeTheGracePeriodEnds_IsTwoDaysAgo()
    {
        var now = new DateTimeOffset(2026, 12, 2, 0, 4, 59, 999, TimeSpan.Zero);

        Assert.Equal(new DateOnly(2026, 11, 30), StatementSchedule.LastClosedDay(now, Grace));
    }

    [Fact]
    public void LastClosedDay_WhenTheGracePeriodEnds_IsYesterday()
    {
        var now = new DateTimeOffset(2026, 12, 2, 0, 5, 0, TimeSpan.Zero);

        Assert.Equal(new DateOnly(2026, 12, 1), StatementSchedule.LastClosedDay(now, Grace));
    }

    [Fact]
    public void LastClosedDay_DuringTheDay_IsYesterday()
    {
        var now = new DateTimeOffset(2026, 12, 2, 15, 30, 0, TimeSpan.Zero);

        Assert.Equal(new DateOnly(2026, 12, 1), StatementSchedule.LastClosedDay(now, Grace));
    }

    [Fact]
    public void LastClosedDay_NormalizesNonUtcOffsets()
    {
        var now = new DateTimeOffset(2026, 12, 2, 3, 4, 59, 999, TimeSpan.FromHours(3));

        Assert.Equal(new DateOnly(2026, 11, 30), StatementSchedule.LastClosedDay(now, Grace));
    }

    [Fact]
    public void LastClosedDay_WithoutGrace_ClosesAtMidnight()
    {
        var now = new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero);

        Assert.Equal(new DateOnly(2026, 12, 1), StatementSchedule.LastClosedDay(now, TimeSpan.Zero));
    }

    [Fact]
    public void Bounds_CoverExactlyOneUtcDay()
    {
        var (start, end) = StatementSchedule.Bounds(new DateOnly(2026, 12, 1));

        Assert.Equal(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), start);
        Assert.Equal(new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero), end);
        Assert.Equal(TimeSpan.FromHours(24), end - start);
    }

    [Fact]
    public void Bounds_AtTheEndOfTheYear_RollIntoJanuary()
    {
        var (_, end) = StatementSchedule.Bounds(new DateOnly(2026, 12, 31));

        Assert.Equal(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero), end);
    }

    [Fact]
    public void MissingDays_SkipsGeneratedDays()
    {
        var generated = new HashSet<DateOnly> { new(2026, 12, 2), new(2026, 12, 4) };

        var missing = StatementSchedule.MissingDays(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 5), generated, 10);

        Assert.Equal([new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 3), new DateOnly(2026, 12, 5)], missing);
    }

    [Fact]
    public void MissingDays_ReturnsTheOldestFirstAndRespectsTheMaximum()
    {
        var missing = StatementSchedule.MissingDays(
            new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), new HashSet<DateOnly>(), 3);

        Assert.Equal([new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 3)], missing);
    }

    [Fact]
    public void MissingDays_WhenLastIsBeforeFirst_IsEmpty()
    {
        var missing = StatementSchedule.MissingDays(
            new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 1), new HashSet<DateOnly>(), 10);

        Assert.Empty(missing);
    }

    [Fact]
    public void MissingDays_ForASingleDay_ReturnsThatDay()
    {
        var day = new DateOnly(2026, 12, 1);

        Assert.Equal([day], StatementSchedule.MissingDays(day, day, new HashSet<DateOnly>(), 10));
    }

    [Fact]
    public void MissingDays_IgnoresGeneratedDaysOutsideTheRange()
    {
        var generated = new HashSet<DateOnly> { new(2026, 11, 30) };

        var missing = StatementSchedule.MissingDays(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 2), generated, 10);

        Assert.Equal(2, missing.Count);
    }
}