using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WalletLedger.Api.Contracts.Accounts;
using WalletLedger.Api.Contracts.Transfers;
using WalletLedger.Api.IntegrationTests.Infrastructure;
using WalletLedger.Application.Reconciliation;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Api.IntegrationTests;

[Collection(ReconciliationCollection.Name)]
public sealed class ReconciliationTests(VelocityApiFixture fixture)
{
    private const string FlaggedAmount = "100.01";
    private const int InFlightTransfers = 20;

    [Fact]
    public async Task Run_AfterMixedActivity_IsCleanAndReportsWhatItCovered()
    {
        var admin = await TestUser.RegisterAdminAsync(fixture);
        await NormalActivityAsync();
        var approved = await FlagTransferAsync();
        var rejected = await FlagTransferAsync();
        await FlagTransferAsync();
        (await admin.ApproveTransferAsync(approved)).EnsureSuccessStatusCode();
        (await admin.RejectTransferAsync(rejected)).EnsureSuccessStatusCode();

        var report = await RunAsync();

        Assert.True(report.IsClean, report.Describe());
        Assert.True(report.AccountsChecked >= 6);
        Assert.True(report.EntriesChecked > 0);
        Assert.True(report.FinishedAt >= report.StartedAt);
    }

    [Fact]
    public async Task BalanceDrift_IsReportedWithLedgerAndColumnValues()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenFundedAccountAsync("100.00");

        await using var corruption = await Corruption.ApplyAsync(
            fixture.Services,
            $"""UPDATE "Accounts" SET "BalanceMinorUnits" = "BalanceMinorUnits" + 1 WHERE "Id" = {account.Id}""",
            $"""UPDATE "Accounts" SET "BalanceMinorUnits" = "BalanceMinorUnits" - 1 WHERE "Id" = {account.Id}""");
        var report = await RunAsync();

        var drift = Assert.Single(report.Discrepancies);
        Assert.Equal(ReconciliationCheck.BalanceDrift, drift.Check);
        Assert.Equal(account.Id.ToString(), drift.Subject);
        Assert.Equal(10_000, drift.Expected);
        Assert.Equal(10_001, drift.Actual);
    }

    [Fact]
    public async Task AlteredLedgerEntry_IsReportedByThreeChecks()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenFundedAccountAsync("100.00");
        var entry = await FirstEntryAsync(account.Id);

        await using var corruption = await Corruption.ApplyAsync(
            fixture.Services,
            $"""UPDATE "LedgerEntries" SET "AmountMinorUnits" = "AmountMinorUnits" + 5 WHERE "Id" = {entry.Id}""",
            $"""UPDATE "LedgerEntries" SET "AmountMinorUnits" = "AmountMinorUnits" - 5 WHERE "Id" = {entry.Id}""");
        var report = await RunAsync();

        var currency = Assert.Single(report.Discrepancies, FindBy(ReconciliationCheck.CurrencyImbalance, "USD"));
        var transaction = Assert.Single(
            report.Discrepancies, FindBy(ReconciliationCheck.TransactionImbalance, entry.TransactionId.ToString()));
        var drift = Assert.Single(report.Discrepancies, FindBy(ReconciliationCheck.BalanceDrift, account.Id.ToString()));

        Assert.Equal(3, report.Discrepancies.Count);
        Assert.Equal(5, currency.Actual);
        Assert.Equal(5, transaction.Actual);
        Assert.Equal(10_005, drift.Expected);
        Assert.Equal(10_000, drift.Actual);
    }

    [Fact]
    public async Task EntryInTheWrongCurrency_IsReported()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenFundedAccountAsync("100.00");
        var entry = await FirstEntryAsync(account.Id);

        await using var corruption = await Corruption.ApplyAsync(
            fixture.Services,
            $"""UPDATE "LedgerEntries" SET "Currency" = 'EUR' WHERE "Id" = {entry.Id}""",
            $"""UPDATE "LedgerEntries" SET "Currency" = 'USD' WHERE "Id" = {entry.Id}""");
        var report = await RunAsync();

        var mismatch = Assert.Single(
            report.Discrepancies, FindBy(ReconciliationCheck.EntryCurrencyMismatch, account.Id.ToString()));
        var usd = Assert.Single(report.Discrepancies, FindBy(ReconciliationCheck.CurrencyImbalance, "USD"));
        var eur = Assert.Single(report.Discrepancies, FindBy(ReconciliationCheck.CurrencyImbalance, "EUR"));

        Assert.Equal(3, report.Discrepancies.Count);
        Assert.Equal(1, mismatch.Actual);
        Assert.Equal(-10_000, usd.Actual);
        Assert.Equal(10_000, eur.Actual);
    }

    [Fact]
    public async Task HoldBalanceThatDisagreesWithPendingTransfers_IsReported()
    {
        await FlagTransferAsync();

        await using var corruption = await Corruption.ApplyAsync(
            fixture.Services,
            $"""UPDATE "Accounts" SET "BalanceMinorUnits" = "BalanceMinorUnits" + 1 WHERE "Kind" = 'SystemHold' AND "Currency" = 'USD'""",
            $"""UPDATE "Accounts" SET "BalanceMinorUnits" = "BalanceMinorUnits" - 1 WHERE "Kind" = 'SystemHold' AND "Currency" = 'USD'""");
        var report = await RunAsync();

        var hold = Assert.Single(
            report.Discrepancies, discrepancy => discrepancy.Check == ReconciliationCheck.HoldMismatch);
        var drift = Assert.Single(
            report.Discrepancies, discrepancy => discrepancy.Check == ReconciliationCheck.BalanceDrift);

        Assert.Equal(2, report.Discrepancies.Count);
        Assert.Equal("USD", hold.Subject);
        Assert.True(hold.Expected > 0);
        Assert.Equal(1, hold.Actual - hold.Expected);
        Assert.Equal(1, drift.Actual - drift.Expected);
    }

    [Fact]
    public async Task Run_WhileTransfersAreInFlight_NeverReportsFalseDiscrepancies()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var bob = await TestUser.RegisterAsync(fixture);
        var source = await alice.OpenFundedAccountAsync("500.00");
        var destination = await bob.OpenAccountAsync();
        var reports = new List<ReconciliationReport>();

        var transfers = ConcurrentRunner.RunTogetherAsync(
            InFlightTransfers, _ => alice.TransferAsync(source.Id, destination.Id, "1.00"));

        while (!transfers.IsCompleted)
        {
            reports.Add(await RunAsync());
        }

        await transfers;
        reports.Add(await RunAsync());

        Assert.All(reports, report => Assert.True(report.IsClean, report.Describe()));
    }

    private static Predicate<ReconciliationDiscrepancy> FindBy(ReconciliationCheck check, string subject) =>
        discrepancy => discrepancy.Check == check && discrepancy.Subject == subject;

    private async Task<ReconciliationReport> RunAsync()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IReconciliationService>();
        return await service.RunAsync(CancellationToken.None);
    }

    private async Task<(Guid Id, Guid TransactionId)> FirstEntryAsync(Guid accountId)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();

        var entry = await dbContext.LedgerEntries
            .AsNoTracking()
            .Where(candidate => candidate.AccountId == accountId)
            .OrderBy(candidate => candidate.Id)
            .Select(candidate => new { candidate.Id, candidate.TransactionId })
            .FirstAsync();

        return (entry.Id, entry.TransactionId);
    }

    private async Task NormalActivityAsync()
    {
        var sender = await TestUser.RegisterAsync(fixture);
        var receiver = await TestUser.RegisterAsync(fixture);
        var source = await sender.OpenFundedAccountAsync("300.00");
        var destination = await receiver.OpenAccountAsync();

        (await sender.TransferAsync(source.Id, destination.Id, "10.00")).EnsureSuccessStatusCode();
        (await sender.WithdrawAsync(source.Id, "5.00")).EnsureSuccessStatusCode();
    }

    private async Task<Guid> FlagTransferAsync()
    {
        var sender = await TestUser.RegisterAsync(fixture);
        var receiver = await TestUser.RegisterAsync(fixture);
        var source = await sender.OpenFundedAccountAsync("500.00");
        var destination = await receiver.OpenAccountAsync();

        var response = await sender.TransferAsync(source.Id, destination.Id, FlaggedAmount);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TransferResponse>())!.Id;
    }
}