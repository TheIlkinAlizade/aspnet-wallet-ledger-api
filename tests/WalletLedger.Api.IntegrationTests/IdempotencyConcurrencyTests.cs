using System.Net;
using WalletLedger.Api.IntegrationTests.Infrastructure;
using WalletLedger.Application.Events;

namespace WalletLedger.Api.IntegrationTests;

[Collection(ConcurrencyCollection.Name)]
public sealed class IdempotencyConcurrencyTests(ApiFixture fixture)
{
    private const int Attempts = 20;
    
    [Fact]
    public async Task ConcurrentDuplicateTransfers_WriteExactlyOneEvent()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var bob = await TestUser.RegisterAsync(fixture);
        var source = await alice.OpenFundedAccountAsync("100.00");
        var destination = await bob.OpenAccountAsync();
        var key = Guid.NewGuid().ToString();

        await ConcurrentRunner.RunTogetherAsync(
            Attempts, _ => alice.TransferAsync(source.Id, destination.Id, "1.00", key));
        var events = await OutboxProbe.ReadAsync<TransferCompleted>(fixture.Services, TransferCompleted.TypeName);

        Assert.Single(events.Where(completed => completed.SourceAccountId == source.Id));
    }

    [Fact]
    public async Task ConcurrentDuplicateTransfers_ExecuteExactlyOnce()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var bob = await TestUser.RegisterAsync(fixture);
        var source = await alice.OpenFundedAccountAsync("100.00");
        var destination = await bob.OpenAccountAsync();
        var key = Guid.NewGuid().ToString();

        var responses = await ConcurrentRunner.RunTogetherAsync(
            Attempts, _ => alice.TransferAsync(source.Id, destination.Id, "1.00", key));
        var bodies = await Task.WhenAll(responses.Select(response => response.Content.ReadAsStringAsync()));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        Assert.Equal(1, responses.Count(response => !response.IsReplay()));
        Assert.Single(bodies.Distinct());
        Assert.Equal(9900, (await alice.GetAccountAsync(source.Id)).BalanceMinorUnits);
        Assert.Equal(100, (await bob.GetAccountAsync(destination.Id)).BalanceMinorUnits);
        await LedgerAssertions.BooksBalanceAsync(fixture.Services);
    }

    [Fact]
    public async Task ConcurrentDuplicates_WithDifferentPayloads_ExecuteOnlyTheWinner()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenAccountAsync();
        var key = Guid.NewGuid().ToString();

        var responses = await ConcurrentRunner.RunTogetherAsync(
            Attempts,
            index => alice.DepositAsync(account.Id, index % 2 == 0 ? "1.00" : "2.00", key));

        var created = responses.Where(response => response.StatusCode == HttpStatusCode.Created).ToList();
        var rejected = responses.Where(response => response.StatusCode == HttpStatusCode.UnprocessableEntity).ToList();
        var createdBodies = await Task.WhenAll(created.Select(response => response.Content.ReadAsStringAsync()));
        var balance = (await alice.GetAccountAsync(account.Id)).BalanceMinorUnits;

        Assert.Equal(Attempts / 2, created.Count);
        Assert.Equal(Attempts / 2, rejected.Count);
        Assert.Equal(1, created.Count(response => !response.IsReplay()));
        Assert.Single(createdBodies.Distinct());
        Assert.Contains(balance, new long[] { 100, 200 });
        await LedgerAssertions.BooksBalanceAsync(fixture.Services);
    }
}