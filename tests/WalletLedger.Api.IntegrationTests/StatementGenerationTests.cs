using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WalletLedger.Api.IntegrationTests.Infrastructure;
using WalletLedger.Application.Statements;
using WalletLedger.Domain;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Api.IntegrationTests;

[Collection(StatementCollection.Name)]
public sealed class StatementGenerationTests(ApiFixture fixture)
{
    private const int Concurrency = 8;

    private IServiceProvider Services => fixture.Services;

    [Fact]
    public async Task GenerateDay_SummarizesEachAccountsActivity()
    {
        var day = DaysAgo(20);
        var alice = await TestUser.RegisterAsync(fixture);
        var bob = await TestUser.RegisterAsync(fixture);
        var source = await alice.OpenFundedAccountAsync("100.00");
        var destination = await bob.OpenAccountAsync();
        (await alice.WithdrawAsync(source.Id, "20.00")).EnsureSuccessStatusCode();
        (await alice.TransferAsync(source.Id, destination.Id, "30.00")).EnsureSuccessStatusCode();
        await MoveAsync(source.Id, 10_000, day, 9);
        await MoveAsync(source.Id, -2_000, day, 10);
        await MoveAsync(source.Id, -3_000, day, 11);
        await MoveAsync(destination.Id, 3_000, day, 11);

        var result = await GenerateAsync(day);
        var aliceStatement = await StatementProbe.FindAsync(Services, source.Id, day);
        var bobStatement = await StatementProbe.FindAsync(Services, destination.Id, day);

        Assert.True(result.Generated);
        Assert.Equal(2, result.StatementCount);
        Assert.Equal(Currency.Usd, aliceStatement!.Currency);
        Assert.Equal(0, aliceStatement.OpeningMinorUnits);
        Assert.Equal(10_000, aliceStatement.CreditsMinorUnits);
        Assert.Equal(5_000, aliceStatement.DebitsMinorUnits);
        Assert.Equal(5_000, aliceStatement.ClosingMinorUnits);
        Assert.Equal(3, aliceStatement.EntryCount);
        Assert.Equal(0, bobStatement!.OpeningMinorUnits);
        Assert.Equal(3_000, bobStatement.CreditsMinorUnits);
        Assert.Equal(0, bobStatement.DebitsMinorUnits);
        Assert.Equal(3_000, bobStatement.ClosingMinorUnits);
        Assert.Equal(1, bobStatement.EntryCount);
        Assert.Equal(0, await StatementProbe.CountForSystemAccountsAsync(Services));
    }

    [Fact]
    public async Task GenerateDay_Twice_DoesNotDuplicateStatements()
    {
        var day = DaysAgo(21);
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenFundedAccountAsync("10.00");
        await MoveAsync(account.Id, 1_000, day, 12);

        var first = await GenerateAsync(day);
        var second = await GenerateAsync(day);

        Assert.True(first.Generated);
        Assert.False(second.Generated);
        Assert.Equal(0, second.StatementCount);
        Assert.Single(await StatementProbe.ForAccountAsync(Services, account.Id));
    }

    [Fact]
    public async Task GenerateDay_DerivesTheOpeningBalanceFromTheLedgerAndChainsAcrossDays()
    {
        var firstDay = DaysAgo(23);
        var secondDay = DaysAgo(22);
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenFundedAccountAsync("100.00");
        (await alice.WithdrawAsync(account.Id, "20.00")).EnsureSuccessStatusCode();
        await MoveAsync(account.Id, 10_000, firstDay, 12);
        await MoveAsync(account.Id, -2_000, secondDay, 12);

        await GenerateAsync(secondDay);
        await GenerateAsync(firstDay);
        var first = await StatementProbe.FindAsync(Services, account.Id, firstDay);
        var second = await StatementProbe.FindAsync(Services, account.Id, secondDay);
        var ledgerBalance = await StatementProbe.LedgerBalanceBeforeAsync(
            Services, account.Id, StatementSchedule.Bounds(secondDay).End);

        Assert.Equal(0, first!.OpeningMinorUnits);
        Assert.Equal(10_000, first.ClosingMinorUnits);
        Assert.Equal(first.ClosingMinorUnits, second!.OpeningMinorUnits);
        Assert.Equal(8_000, second.ClosingMinorUnits);
        Assert.Equal(ledgerBalance, second.ClosingMinorUnits);
    }

    [Fact]
    public async Task GenerateDay_SkipsAccountsWithoutActivityAndStillMarksTheDay()
    {
        var activeDay = DaysAgo(26);
        var quietDay = DaysAgo(25);
        var laterDay = DaysAgo(24);
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenFundedAccountAsync("100.00");
        (await alice.WithdrawAsync(account.Id, "20.00")).EnsureSuccessStatusCode();
        await MoveAsync(account.Id, 10_000, activeDay, 12);
        await MoveAsync(account.Id, -2_000, laterDay, 12);

        await GenerateAsync(activeDay);
        await GenerateAsync(quietDay);
        await GenerateAsync(laterDay);
        var statements = await StatementProbe.ForAccountAsync(Services, account.Id);
        var quietMarker = await StatementProbe.MarkerAsync(Services, quietDay);

        Assert.Equal([activeDay, laterDay], statements.Select(statement => statement.Day));
        Assert.Equal(statements[0].ClosingMinorUnits, statements[1].OpeningMinorUnits);
        Assert.Equal(8_000, statements[1].ClosingMinorUnits);
        Assert.NotNull(quietMarker);
        Assert.Equal(0, quietMarker.StatementCount);
    }

    [Fact]
    public async Task GenerateDay_IncludesTheLastMillisecondAndExcludesMidnightOfTheNextDay()
    {
        var day = DaysAgo(28);
        var nextDay = DaysAgo(27);
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenFundedAccountAsync("10.00");
        (await alice.DepositAsync(account.Id, "5.00")).EnsureSuccessStatusCode();
        await MoveAsync(account.Id, 1_000, day, new TimeOnly(23, 59, 59, 999));
        await MoveAsync(account.Id, 500, nextDay, TimeOnly.MinValue);

        await GenerateAsync(day);
        await GenerateAsync(nextDay);
        var first = await StatementProbe.FindAsync(Services, account.Id, day);
        var second = await StatementProbe.FindAsync(Services, account.Id, nextDay);

        Assert.Equal(1_000, first!.CreditsMinorUnits);
        Assert.Equal(1, first.EntryCount);
        Assert.Equal(1_000, second!.OpeningMinorUnits);
        Assert.Equal(500, second.CreditsMinorUnits);
        Assert.Equal(1_500, second.ClosingMinorUnits);
    }

    [Fact]
    public async Task GenerateDay_RunByManyWorkersAtOnce_GeneratesTheDayExactlyOnce()
    {
        var day = DaysAgo(29);
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenFundedAccountAsync("10.00");
        await MoveAsync(account.Id, 1_000, day, 12);

        var results = await ConcurrentRunner.RunTogetherAsync(Concurrency, _ => GenerateAsync(day));

        Assert.Single(results, result => result.Generated);
        Assert.Single(await StatementProbe.ForAccountAsync(Services, account.Id));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task GenerateDay_ForADayThatIsNotClosed_IsRefusedAndLeavesNoMarker(int daysAhead)
    {
        var day = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(daysAhead));

        await Assert.ThrowsAsync<InvalidOperationException>(() => GenerateAsync(day));

        Assert.Null(await StatementProbe.MarkerAsync(Services, day));
    }

    [Fact]
    public async Task Database_RejectsAStatementWhoseClosingBalanceDoesNotAddUp()
    {
        var day = DaysAgo(30);
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenAccountAsync();
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
        var now = DateTimeOffset.UtcNow;
        await dbContext.Database.ExecuteSqlAsync(
            $"""INSERT INTO "StatementDays" ("Day", "GeneratedAt", "StatementCount") VALUES ({day}, {now}, 0)""");

        var failure = await Assert.ThrowsAsync<PostgresException>(() => dbContext.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO "Statements"
                 ("AccountId", "Day", "Currency", "OpeningMinorUnits", "CreditsMinorUnits", "DebitsMinorUnits",
                  "ClosingMinorUnits", "EntryCount", "GeneratedAt")
             VALUES ({account.Id}, {day}, 'USD', 0, 100, 0, 99, 1, {now})
             """));

        Assert.Equal("23514", failure.SqlState);
        Assert.Equal("CK_Statements_ClosingAddsUp", failure.ConstraintName);
    }

    private static DateOnly DaysAgo(int days) => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-days));

    private Task MoveAsync(Guid accountId, long amountMinorUnits, DateOnly day, int hour) =>
        MoveAsync(accountId, amountMinorUnits, day, new TimeOnly(hour, 0));

    private Task MoveAsync(Guid accountId, long amountMinorUnits, DateOnly day, TimeOnly time) =>
        LedgerTimeTravel.MoveEntryAsync(Services, accountId, amountMinorUnits, LedgerTimeTravel.At(day, time));

    private async Task<StatementDayResult> GenerateAsync(DateOnly day)
    {
        await using var scope = Services.CreateAsyncScope();
        var generator = scope.ServiceProvider.GetRequiredService<IStatementGenerator>();
        return await generator.GenerateDayAsync(day, CancellationToken.None);
    }
}