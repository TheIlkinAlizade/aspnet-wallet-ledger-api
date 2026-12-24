using WalletLedger.Api.IntegrationTests.Infrastructure;

namespace WalletLedger.Api.IntegrationTests;

[Collection(StatementWorkerCollection.Name)]
public sealed class StatementWorkerTests(StatementWorkerApiFixture fixture)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(40);

    [Fact]
    public async Task Worker_BackfillsClosedDaysAndNeverGeneratesToday()
    {
        var day = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-3));
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenFundedAccountAsync("100.00");
        await LedgerTimeTravel.MoveEntryAsync(
            fixture.Services, account.Id, 10_000, LedgerTimeTravel.At(day, new TimeOnly(12, 0)));

        var generated = await Eventually.IsTrueAsync(
            async () => await StatementProbe.FindAsync(fixture.Services, account.Id, day) is not null, Timeout);
        var backfilled = await Eventually.IsTrueAsync(
            async () => await StatementProbe.MarkerAsync(fixture.Services, day.AddDays(1)) is not null, Timeout);

        var statement = await StatementProbe.FindAsync(fixture.Services, account.Id, day);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        Assert.True(generated);
        Assert.True(backfilled);
        Assert.Equal(0, statement!.OpeningMinorUnits);
        Assert.Equal(10_000, statement.CreditsMinorUnits);
        Assert.Equal(10_000, statement.ClosingMinorUnits);
        Assert.Null(await StatementProbe.MarkerAsync(fixture.Services, today));
    }
}