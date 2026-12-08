using System.Net;
using System.Net.Http.Json;
using WalletLedger.Api.Contracts.Accounts;
using WalletLedger.Api.Contracts.Transfers;
using WalletLedger.Api.IntegrationTests.Infrastructure;
using WalletLedger.Application.Events;

namespace WalletLedger.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class OutboxTests(ApiFixture fixture)
{
    [Fact]
    public async Task Transfer_WritesOneCompletedEventMatchingTheTransfer()
    {
        var (alice, source, destination) = await SetUpAsync("100.00");

        var response = await alice.TransferAsync(source.Id, destination.Id, "30.00");
        var transfer = (await response.Content.ReadFromJsonAsync<TransferResponse>())!;
        var events = await EventsForAsync(source.Id);

        var completed = Assert.Single(events);
        Assert.Equal(transfer.Id, completed.TransferId);
        Assert.Equal(source.Id, completed.SourceAccountId);
        Assert.Equal(destination.Id, completed.DestinationAccountId);
        Assert.Equal("USD", completed.Currency);
        Assert.Equal(3000, completed.AmountMinorUnits);
    }

    [Fact]
    public async Task RejectedTransfer_WritesNoEvent()
    {
        var (alice, source, destination) = await SetUpAsync("10.00");

        var response = await alice.TransferAsync(source.Id, destination.Id, "10.01");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Empty(await EventsForAsync(source.Id));
    }

    [Fact]
    public async Task ReplayedTransfer_DoesNotWriteSecondEvent()
    {
        var (alice, source, destination) = await SetUpAsync("100.00");
        var key = Guid.NewGuid().ToString();

        (await alice.TransferAsync(source.Id, destination.Id, "30.00", key)).EnsureSuccessStatusCode();
        var replay = await alice.TransferAsync(source.Id, destination.Id, "30.00", key);

        Assert.True(replay.IsReplay());
        Assert.Single(await EventsForAsync(source.Id));
    }

    [Fact]
    public async Task Events_MatchSuccessfulTransfersExactly()
    {
        var (alice, source, destination) = await SetUpAsync("100.00");
        var responses = new List<HttpResponseMessage>();

        for (var attempt = 0; attempt < 5; attempt++)
        {
            responses.Add(await alice.TransferAsync(source.Id, destination.Id, "30.00"));
        }

        var transferIds = new List<Guid>();
        foreach (var response in responses.Where(candidate => candidate.StatusCode == HttpStatusCode.Created))
        {
            transferIds.Add((await response.Content.ReadFromJsonAsync<TransferResponse>())!.Id);
        }

        var events = await EventsForAsync(source.Id);

        Assert.Equal(3, transferIds.Count);
        Assert.Equal(transferIds.Order(), events.Select(completed => completed.TransferId).Order());
    }

    private async Task<(TestUser Alice, AccountResponse Source, AccountResponse Destination)> SetUpAsync(
        string funds)
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var bob = await TestUser.RegisterAsync(fixture);
        var source = await alice.OpenFundedAccountAsync(funds);
        var destination = await bob.OpenAccountAsync();
        return (alice, source, destination);
    }

    private async Task<List<TransferCompleted>> EventsForAsync(Guid sourceAccountId)
    {
        var events = await OutboxProbe.ReadAsync<TransferCompleted>(fixture.Services, TransferCompleted.TypeName);
        return events.Where(completed => completed.SourceAccountId == sourceAccountId).ToList();
    }
}