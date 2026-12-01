using System.Net;
using WalletLedger.Api.IntegrationTests.Infrastructure;

namespace WalletLedger.Api.IntegrationTests;

[Collection(ConcurrencyCollection.Name)]
public sealed class ConcurrencyTests(ApiFixture fixture)
{
    private const int Attempts = 20;
    private const int RandomSeed = 42;
    private const int RandomAccountCount = 4;
    private const int RandomTransferCount = 100;
    private const string StartingFunds = "100.00";
    private const long StartingMinorUnits = 10_000;

    private static readonly HttpStatusCode[] AcceptableOutcomes =
    [
        HttpStatusCode.Created,
        HttpStatusCode.UnprocessableEntity,
        HttpStatusCode.Conflict
    ];

    [Fact]
    public async Task ConcurrentWithdrawals_NeverOverdrawAccount()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenFundedAccountAsync("100.00");

        var responses = await ConcurrentRunner.RunTogetherAsync(
            Attempts, _ => alice.WithdrawAsync(account.Id, "60.00"));

        AssertNoServerErrors(responses);
        Assert.Equal(1, CountCreated(responses));
        Assert.Equal(4000, (await alice.GetAccountAsync(account.Id)).BalanceMinorUnits);
        await LedgerAssertions.BooksBalanceAsync(fixture.Services);
    }

    [Fact]
    public async Task ConcurrentTransfers_NeverOverdrawSourceAccount()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var bob = await TestUser.RegisterAsync(fixture);
        var source = await alice.OpenFundedAccountAsync("100.00");
        var destination = await bob.OpenAccountAsync();

        var responses = await ConcurrentRunner.RunTogetherAsync(
            Attempts, _ => alice.TransferAsync(source.Id, destination.Id, "60.00"));

        AssertNoServerErrors(responses);
        Assert.Equal(1, CountCreated(responses));
        Assert.Equal(4000, (await alice.GetAccountAsync(source.Id)).BalanceMinorUnits);
        Assert.Equal(6000, (await bob.GetAccountAsync(destination.Id)).BalanceMinorUnits);
        await LedgerAssertions.BooksBalanceAsync(fixture.Services);
    }

    [Fact]
    public async Task ConcurrentDeposits_NeverLoseAcceptedAmounts()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenAccountAsync();

        var responses = await ConcurrentRunner.RunTogetherAsync(
            Attempts, _ => alice.DepositAsync(account.Id, "1.00"));

        var accepted = CountCreated(responses);
        AssertNoServerErrors(responses);
        Assert.True(accepted > 0);
        Assert.Equal(accepted * 100L, (await alice.GetAccountAsync(account.Id)).BalanceMinorUnits);
        await LedgerAssertions.BooksBalanceAsync(fixture.Services);
    }

    [Fact]
    public async Task OppositeTransfers_DoNotDeadlock()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var bob = await TestUser.RegisterAsync(fixture);
        var aliceAccount = await alice.OpenFundedAccountAsync("500.00");
        var bobAccount = await bob.OpenFundedAccountAsync("500.00");

        var responses = await ConcurrentRunner.RunTogetherAsync(
            Attempts * 2,
            index => index % 2 == 0
                ? alice.TransferAsync(aliceAccount.Id, bobAccount.Id, "1.00")
                : bob.TransferAsync(bobAccount.Id, aliceAccount.Id, "1.00"));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        Assert.Equal(50000, (await alice.GetAccountAsync(aliceAccount.Id)).BalanceMinorUnits);
        Assert.Equal(50000, (await bob.GetAccountAsync(bobAccount.Id)).BalanceMinorUnits);
        await LedgerAssertions.BooksBalanceAsync(fixture.Services);
    }

    [Fact]
    public async Task RandomConcurrentTransfers_KeepEveryInvariant()
    {
        var accounts = await OpenFundedAccountsAsync(RandomAccountCount);
        var plan = PlanTransfers(accounts);

        var responses = await ConcurrentRunner.RunTogetherAsync(
            plan.Count,
            index => plan[index].Owner.TransferAsync(
                plan[index].SourceId, plan[index].DestinationId, plan[index].Amount));

        var balances = await Task.WhenAll(
            accounts.Select(account => account.Owner.GetAccountAsync(account.AccountId)));

        AssertNoServerErrors(responses);
        Assert.True(CountCreated(responses) > 0);
        Assert.All(balances, balance => Assert.True(balance.BalanceMinorUnits >= 0));
        Assert.Equal(RandomAccountCount * StartingMinorUnits, balances.Sum(balance => balance.BalanceMinorUnits));
        await LedgerAssertions.BooksBalanceAsync(fixture.Services);
    }

    private async Task<List<(TestUser Owner, Guid AccountId)>> OpenFundedAccountsAsync(int count)
    {
        var accounts = new List<(TestUser Owner, Guid AccountId)>();

        for (var i = 0; i < count; i++)
        {
            var owner = await TestUser.RegisterAsync(fixture);
            var account = await owner.OpenFundedAccountAsync(StartingFunds);
            accounts.Add((owner, account.Id));
        }

        return accounts;
    }

    private static List<PlannedTransfer> PlanTransfers(IReadOnlyList<(TestUser Owner, Guid AccountId)> accounts)
    {
        var random = new Random(RandomSeed);
        var plan = new List<PlannedTransfer>();

        for (var i = 0; i < RandomTransferCount; i++)
        {
            var source = random.Next(accounts.Count);
            var destination = (source + 1 + random.Next(accounts.Count - 1)) % accounts.Count;
            var amount = FormatAmount(random.Next(1, 4001));

            plan.Add(new PlannedTransfer(
                accounts[source].Owner, accounts[source].AccountId, accounts[destination].AccountId, amount));
        }

        return plan;
    }

    private static string FormatAmount(int minorUnits) => $"{minorUnits / 100}.{minorUnits % 100:D2}";

    private static int CountCreated(IEnumerable<HttpResponseMessage> responses) =>
        responses.Count(response => response.StatusCode == HttpStatusCode.Created);

    private static void AssertNoServerErrors(IEnumerable<HttpResponseMessage> responses) =>
        Assert.All(responses, response => Assert.Contains(response.StatusCode, AcceptableOutcomes));

    private sealed record PlannedTransfer(TestUser Owner, Guid SourceId, Guid DestinationId, string Amount);
}