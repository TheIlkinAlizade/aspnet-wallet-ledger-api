using System.Net;
using System.Net.Http.Json;
using WalletLedger.Api.Contracts.Accounts;
using WalletLedger.Api.Contracts.Transfers;
using WalletLedger.Api.IntegrationTests.Infrastructure;
using WalletLedger.Application.Events;
using WalletLedger.Domain;

namespace WalletLedger.Api.IntegrationTests;

[Collection(VelocityCollection.Name)]
public sealed class VelocityTests(VelocityApiFixture fixture)
{
    private const int Concurrency = 12;

    [Fact]
    public async Task Transfers_UpToTheCountLimit_AllComplete()
    {
        var (alice, _, source, destination) = await SetUpAsync("500.00");

        var responses = await SendAsync(alice, source, destination, VelocityApiFixture.MaxTransfers, "1.00");

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
    }

    [Fact]
    public async Task TransferBeyondTheCountLimit_IsAcceptedForReviewAndHoldsFunds()
    {
        var (alice, bob, source, destination) = await SetUpAsync("500.00");
        var holdBefore = await HoldBalanceAsync();
        await SendAsync(alice, source, destination, VelocityApiFixture.MaxTransfers, "1.00");

        var response = await alice.TransferAsync(source.Id, destination.Id, "1.00");
        var transfer = await response.Content.ReadFromJsonAsync<TransferResponse>();

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal("PendingReview", transfer!.Status);
        Assert.Equal(50000 - 400, (await alice.GetAccountAsync(source.Id)).BalanceMinorUnits);
        Assert.Equal(300, (await bob.GetAccountAsync(destination.Id)).BalanceMinorUnits);
        Assert.Equal(holdBefore + 100, await HoldBalanceAsync());
        await LedgerAssertions.BooksBalanceAsync(fixture.Services);
    }

    [Fact]
    public async Task FlaggedTransfer_WritesFlaggedEventWithReasonAndNoCompletedEvent()
    {
        var (alice, _, source, destination) = await SetUpAsync("500.00");
        await SendAsync(alice, source, destination, VelocityApiFixture.MaxTransfers, "1.00");

        await alice.TransferAsync(source.Id, destination.Id, "1.00");
        var flagged = await FlaggedEventsAsync(source.Id);
        var completed = await CompletedEventsAsync(source.Id);

        var single = Assert.Single(flagged);
        Assert.Equal("TooManyTransfers", single.Reason);
        Assert.Equal(VelocityApiFixture.MaxTransfers, completed.Count);
    }

    [Fact]
    public async Task TransferExactlyAtTheTotalLimit_Completes()
    {
        var (alice, _, source, destination) = await SetUpAsync("500.00");

        var response = await alice.TransferAsync(source.Id, destination.Id, "100.00");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task TransferAboveTheTotalLimit_IsFlaggedForTotalAmount()
    {
        var (alice, _, source, destination) = await SetUpAsync("500.00");

        var response = await alice.TransferAsync(source.Id, destination.Id, "100.01");
        var flagged = await FlaggedEventsAsync(source.Id);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal("TotalAmountExceeded", Assert.Single(flagged).Reason);
    }

    [Fact]
    public async Task ReplayedFlaggedTransfer_ReturnsSameResponseAndHoldsOnce()
    {
        var (alice, _, source, destination) = await SetUpAsync("500.00");
        await SendAsync(alice, source, destination, VelocityApiFixture.MaxTransfers, "1.00");
        var holdBefore = await HoldBalanceAsync();
        var key = Guid.NewGuid().ToString();

        var first = await alice.TransferAsync(source.Id, destination.Id, "1.00", key);
        var second = await alice.TransferAsync(source.Id, destination.Id, "1.00", key);

        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
        Assert.True(second.IsReplay());
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        Assert.Equal(50000 - 400, (await alice.GetAccountAsync(source.Id)).BalanceMinorUnits);
        Assert.Equal(holdBefore + 100, await HoldBalanceAsync());
        Assert.Single(await FlaggedEventsAsync(source.Id));
    }

    [Fact]
    public async Task FlaggedResponse_DoesNotRevealTheReason()
    {
        var (alice, _, source, destination) = await SetUpAsync("500.00");
        await SendAsync(alice, source, destination, VelocityApiFixture.MaxTransfers, "1.00");

        var response = await alice.TransferAsync(source.Id, destination.Id, "1.00");
        var body = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain("TooManyTransfers", body);
        Assert.DoesNotContain("reason", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task OtherAccountsAreNotAffectedByAnAccountsActivity()
    {
        var (alice, _, aliceSource, aliceDestination) = await SetUpAsync("500.00");
        var (carol, _, carolSource, carolDestination) = await SetUpAsync("500.00");
        await SendAsync(alice, aliceSource, aliceDestination, VelocityApiFixture.MaxTransfers + 1, "1.00");

        var response = await carol.TransferAsync(carolSource.Id, carolDestination.Id, "1.00");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task ConcurrentTransfers_FromOneAccount_NeverCompleteMoreThanTheLimit()
    {
        var (alice, bob, source, destination) = await SetUpAsync("500.00");
        var holdBefore = await HoldBalanceAsync();

        var responses = await ConcurrentRunner.RunTogetherAsync(
            Concurrency, _ => alice.TransferAsync(source.Id, destination.Id, "1.00"));

        var created = Count(responses, HttpStatusCode.Created);
        var flagged = Count(responses, HttpStatusCode.Accepted);
        var retryable = Count(responses, HttpStatusCode.Conflict);
        var accepted = created + flagged;

        Assert.Equal(Concurrency, created + flagged + retryable);
        Assert.True(accepted >= 1);
        Assert.Equal(Math.Min(accepted, VelocityApiFixture.MaxTransfers), created);
        Assert.Equal(50000 - accepted * 100L, (await alice.GetAccountAsync(source.Id)).BalanceMinorUnits);
        Assert.Equal(created * 100L, (await bob.GetAccountAsync(destination.Id)).BalanceMinorUnits);
        Assert.Equal(holdBefore + flagged * 100L, await HoldBalanceAsync());
        await LedgerAssertions.BooksBalanceAsync(fixture.Services);
    }

    private async Task<(TestUser Owner, TestUser Other, AccountResponse Source, AccountResponse Destination)>
        SetUpAsync(string funds)
    {
        var owner = await TestUser.RegisterAsync(fixture);
        var other = await TestUser.RegisterAsync(fixture);
        var source = await owner.OpenFundedAccountAsync(funds);
        var destination = await other.OpenAccountAsync();
        return (owner, other, source, destination);
    }

    private static async Task<List<HttpResponseMessage>> SendAsync(
        TestUser user, AccountResponse source, AccountResponse destination, int count, string amount)
    {
        var responses = new List<HttpResponseMessage>();

        for (var i = 0; i < count; i++)
        {
            responses.Add(await user.TransferAsync(source.Id, destination.Id, amount));
        }

        return responses;
    }

    private Task<long> HoldBalanceAsync() => SystemAccounts.HoldBalanceAsync(fixture.Services, Currency.Usd);

    private async Task<List<TransferFlagged>> FlaggedEventsAsync(Guid sourceAccountId)
    {
        var events = await OutboxProbe.ReadAsync<TransferFlagged>(fixture.Services, TransferFlagged.TypeName);
        return events.Where(flagged => flagged.SourceAccountId == sourceAccountId).ToList();
    }

    private async Task<List<TransferCompleted>> CompletedEventsAsync(Guid sourceAccountId)
    {
        var events = await OutboxProbe.ReadAsync<TransferCompleted>(fixture.Services, TransferCompleted.TypeName);
        return events.Where(completed => completed.SourceAccountId == sourceAccountId).ToList();
    }

    private static int Count(IEnumerable<HttpResponseMessage> responses, HttpStatusCode status) =>
        responses.Count(response => response.StatusCode == status);
}