using System.Net;
using WalletLedger.Api.IntegrationTests.Infrastructure;

namespace WalletLedger.Api.IntegrationTests;

[Collection(ConcurrencyCollection.Name)]
public sealed class ConcurrencyTests(ApiFixture fixture)
{
    private const int Attempts = 20;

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

    private static int CountCreated(IEnumerable<HttpResponseMessage> responses) =>
        responses.Count(response => response.StatusCode == HttpStatusCode.Created);

    private static void AssertNoServerErrors(IEnumerable<HttpResponseMessage> responses) =>
        Assert.All(responses, response => Assert.Contains(response.StatusCode, AcceptableOutcomes));
}