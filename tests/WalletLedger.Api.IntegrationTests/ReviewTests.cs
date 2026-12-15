using System.Net;
using System.Net.Http.Json;
using WalletLedger.Api.Contracts.Accounts;
using WalletLedger.Api.Contracts.Admin;
using WalletLedger.Api.Contracts.Transfers;
using WalletLedger.Api.IntegrationTests.Infrastructure;
using WalletLedger.Application.Events;
using WalletLedger.Domain;

namespace WalletLedger.Api.IntegrationTests;

[Collection(VelocityCollection.Name)]
public sealed class ReviewTests(VelocityApiFixture fixture)
{
    private const string FlaggedAmount = "100.01";
    private const long FlaggedMinorUnits = 10_001;
    private const long Funds = 50_000;
    private const int Concurrency = 12;
    private const string UnknownTransfer = "0191a3c0-0000-7000-8000-000000000001";

    private sealed record Scenario(
        TestUser Sender,
        TestUser Receiver,
        AccountResponse Source,
        AccountResponse Destination,
        Guid TransferId);

    [Fact]
    public async Task Queue_ShowsFlaggedTransferWithReason()
    {
        var scenario = await FlagAsync();
        var admin = await TestUser.RegisterAdminAsync(fixture);

        var items = await ListAllPendingAsync(admin);
        var item = Assert.Single(items, candidate => candidate.Id == scenario.TransferId);

        Assert.Equal("TotalAmountExceeded", item.FlagReason);
        Assert.Equal("PendingReview", item.Status);
        Assert.Equal(FlaggedMinorUnits, item.AmountMinorUnits);
        Assert.Equal(scenario.Source.Id, item.SourceAccountId);
        Assert.Equal(scenario.Destination.Id, item.DestinationAccountId);
    }

    [Fact]
    public async Task Queue_DoesNotShowCompletedTransfers()
    {
        var sender = await TestUser.RegisterAsync(fixture);
        var receiver = await TestUser.RegisterAsync(fixture);
        var source = await sender.OpenFundedAccountAsync("500.00");
        var destination = await receiver.OpenAccountAsync();
        var response = await sender.TransferAsync(source.Id, destination.Id, "10.00");
        var transfer = (await response.Content.ReadFromJsonAsync<TransferResponse>())!;
        var admin = await TestUser.RegisterAdminAsync(fixture);

        var items = await ListAllPendingAsync(admin);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.DoesNotContain(items, item => item.Id == transfer.Id);
    }

    [Fact]
    public async Task Queue_PagesThroughEveryTransferWithoutDuplicates()
    {
        var first = await FlagAsync();
        var second = await FlagAsync();
        var third = await FlagAsync();
        var admin = await TestUser.RegisterAdminAsync(fixture);
        var pages = new List<PendingTransfersResponse>();
        Guid? cursor = null;

        do
        {
            var response = await admin.ListPendingAsync(2, cursor);
            response.EnsureSuccessStatusCode();
            var page = (await response.Content.ReadFromJsonAsync<PendingTransfersResponse>())!;
            pages.Add(page);
            cursor = page.NextCursor;
        }
        while (cursor is not null);

        var ids = pages.SelectMany(page => page.Items).Select(item => item.Id).ToList();

        Assert.All(pages, page => Assert.True(page.Items.Count <= 2));
        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.Contains(first.TransferId, ids);
        Assert.Contains(second.TransferId, ids);
        Assert.Contains(third.TransferId, ids);
    }

    [Fact]
    public async Task Queue_WithLimitAboveMaximum_Returns400()
    {
        var admin = await TestUser.RegisterAdminAsync(fixture);

        var response = await admin.ListPendingAsync(101);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/admin/transfers/pending")]
    [InlineData("POST", $"/api/admin/transfers/{UnknownTransfer}/approve")]
    [InlineData("POST", $"/api/admin/transfers/{UnknownTransfer}/reject")]
    public async Task AdminEndpoints_WithoutToken_Return401(string method, string path)
    {
        var response = await fixture.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("GET", "/api/admin/transfers/pending")]
    [InlineData("POST", $"/api/admin/transfers/{UnknownTransfer}/approve")]
    [InlineData("POST", $"/api/admin/transfers/{UnknownTransfer}/reject")]
    public async Task AdminEndpoints_AsRegularUser_Return403(string method, string path)
    {
        var user = await TestUser.RegisterAsync(fixture);

        var response = await user.Client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Sender_CannotApproveTheirOwnFlaggedTransfer()
    {
        var scenario = await FlagAsync();

        var response = await scenario.Sender.ApproveTransferAsync(scenario.TransferId);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(0, (await scenario.Receiver.GetAccountAsync(scenario.Destination.Id)).BalanceMinorUnits);
    }

    [Fact]
    public async Task Approve_ReleasesHeldFundsToTheDestination()
    {
        var scenario = await FlagAsync();
        var admin = await TestUser.RegisterAdminAsync(fixture);
        var holdBefore = await HoldBalanceAsync();

        var response = await admin.ApproveTransferAsync(scenario.TransferId, "Verified with the customer");
        var decided = await response.Content.ReadFromJsonAsync<AdminTransferResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Completed", decided!.Status);
        Assert.Equal("Verified with the customer", decided.ReviewNote);
        Assert.NotNull(decided.ReviewedAt);
        Assert.Equal(Funds - FlaggedMinorUnits, await BalanceAsync(scenario.Sender, scenario.Source));
        Assert.Equal(FlaggedMinorUnits, await BalanceAsync(scenario.Receiver, scenario.Destination));
        Assert.Equal(holdBefore - FlaggedMinorUnits, await HoldBalanceAsync());
        Assert.Single(await CompletedEventsAsync(scenario.TransferId));
        Assert.DoesNotContain(await ListAllPendingAsync(admin), item => item.Id == scenario.TransferId);
        await LedgerAssertions.BooksBalanceAsync(fixture.Services);
    }

    [Fact]
    public async Task Reject_ReturnsHeldFundsToTheSource()
    {
        var scenario = await FlagAsync();
        var admin = await TestUser.RegisterAdminAsync(fixture);
        var holdBefore = await HoldBalanceAsync();

        var response = await admin.RejectTransferAsync(scenario.TransferId, "Pattern looks fraudulent");
        var decided = await response.Content.ReadFromJsonAsync<AdminTransferResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Rejected", decided!.Status);
        Assert.Equal(Funds, await BalanceAsync(scenario.Sender, scenario.Source));
        Assert.Equal(0, await BalanceAsync(scenario.Receiver, scenario.Destination));
        Assert.Equal(holdBefore - FlaggedMinorUnits, await HoldBalanceAsync());
        Assert.Single(await RejectedEventsAsync(scenario.TransferId));
        Assert.Empty(await CompletedEventsAsync(scenario.TransferId));
        await LedgerAssertions.BooksBalanceAsync(fixture.Services);
    }

    [Fact]
    public async Task Approve_Twice_SecondReturns409AndMovesMoneyOnce()
    {
        var scenario = await FlagAsync();
        var admin = await TestUser.RegisterAdminAsync(fixture);
        var holdBefore = await HoldBalanceAsync();

        var first = await admin.ApproveTransferAsync(scenario.TransferId);
        var second = await admin.ApproveTransferAsync(scenario.TransferId);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(FlaggedMinorUnits, await BalanceAsync(scenario.Receiver, scenario.Destination));
        Assert.Equal(holdBefore - FlaggedMinorUnits, await HoldBalanceAsync());
        Assert.Single(await CompletedEventsAsync(scenario.TransferId));
    }

    [Fact]
    public async Task Reject_AfterApproval_Returns409AndKeepsTheApproval()
    {
        var scenario = await FlagAsync();
        var admin = await TestUser.RegisterAdminAsync(fixture);
        (await admin.ApproveTransferAsync(scenario.TransferId)).EnsureSuccessStatusCode();

        var response = await admin.RejectTransferAsync(scenario.TransferId);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(Funds - FlaggedMinorUnits, await BalanceAsync(scenario.Sender, scenario.Source));
        Assert.Equal(FlaggedMinorUnits, await BalanceAsync(scenario.Receiver, scenario.Destination));
    }

    [Fact]
    public async Task Approve_UnknownTransfer_Returns404()
    {
        var admin = await TestUser.RegisterAdminAsync(fixture);

        var response = await admin.ApproveTransferAsync(Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Approve_TransferThatWasNeverFlagged_Returns409()
    {
        var sender = await TestUser.RegisterAsync(fixture);
        var receiver = await TestUser.RegisterAsync(fixture);
        var source = await sender.OpenFundedAccountAsync("500.00");
        var destination = await receiver.OpenAccountAsync();
        var created = await sender.TransferAsync(source.Id, destination.Id, "10.00");
        var transfer = (await created.Content.ReadFromJsonAsync<TransferResponse>())!;
        var admin = await TestUser.RegisterAdminAsync(fixture);

        var response = await admin.ApproveTransferAsync(transfer.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Admin_CannotReviewTransferFromTheirOwnAccount_ButAnotherAdminCan()
    {
        var admin = await TestUser.RegisterAdminAsync(fixture);
        var receiver = await TestUser.RegisterAsync(fixture);
        var source = await admin.OpenFundedAccountAsync("500.00");
        var destination = await receiver.OpenAccountAsync();
        var transferId = await FlagTransferAsync(admin, source, destination);
        var otherAdmin = await TestUser.RegisterAdminAsync(fixture);

        var own = await admin.ApproveTransferAsync(transferId);
        var other = await otherAdmin.ApproveTransferAsync(transferId);

        Assert.Equal(HttpStatusCode.Forbidden, own.StatusCode);
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);
        Assert.Equal(FlaggedMinorUnits, await BalanceAsync(receiver, destination));
    }

    [Fact]
    public async Task Admin_CannotReviewTransferIntoTheirOwnAccount()
    {
        var sender = await TestUser.RegisterAsync(fixture);
        var admin = await TestUser.RegisterAdminAsync(fixture);
        var source = await sender.OpenFundedAccountAsync("500.00");
        var destination = await admin.OpenAccountAsync();
        var transferId = await FlagTransferAsync(sender, source, destination);

        var response = await admin.RejectTransferAsync(transferId);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(Funds - FlaggedMinorUnits, await BalanceAsync(sender, source));
    }

    [Fact]
    public async Task Approve_WithOverlongNote_Returns400AndLeavesTransferPending()
    {
        var scenario = await FlagAsync();
        var admin = await TestUser.RegisterAdminAsync(fixture);
        var note = new string('x', Transfer.MaxNoteLength + 1);

        var response = await admin.ApproveTransferAsync(scenario.TransferId, note);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, await BalanceAsync(scenario.Receiver, scenario.Destination));
        Assert.Contains(await ListAllPendingAsync(admin), item => item.Id == scenario.TransferId);
    }

    [Fact]
    public async Task ConcurrentDecisions_ApplyExactlyOne()
    {
        var scenario = await FlagAsync();
        var approver = await TestUser.RegisterAdminAsync(fixture);
        var rejecter = await TestUser.RegisterAdminAsync(fixture);
        var holdBefore = await HoldBalanceAsync();

        var responses = await ConcurrentRunner.RunTogetherAsync(
            Concurrency,
            index => index % 2 == 0
                ? approver.ApproveTransferAsync(scenario.TransferId)
                : rejecter.RejectTransferAsync(scenario.TransferId));

        var winners = responses.Where(response => response.StatusCode == HttpStatusCode.OK).ToList();
        var losers = responses.Count(response => response.StatusCode == HttpStatusCode.Conflict);

        Assert.Single(winners);
        Assert.Equal(Concurrency - 1, losers);

        var decided = (await winners[0].Content.ReadFromJsonAsync<AdminTransferResponse>())!;
        var approved = decided.Status == "Completed";

        Assert.Equal(approved ? Funds - FlaggedMinorUnits : Funds, await BalanceAsync(scenario.Sender, scenario.Source));
        Assert.Equal(approved ? FlaggedMinorUnits : 0, await BalanceAsync(scenario.Receiver, scenario.Destination));
        Assert.Equal(holdBefore - FlaggedMinorUnits, await HoldBalanceAsync());
        await LedgerAssertions.BooksBalanceAsync(fixture.Services);
    }

    private async Task<Scenario> FlagAsync()
    {
        var sender = await TestUser.RegisterAsync(fixture);
        var receiver = await TestUser.RegisterAsync(fixture);
        var source = await sender.OpenFundedAccountAsync("500.00");
        var destination = await receiver.OpenAccountAsync();
        var transferId = await FlagTransferAsync(sender, source, destination);

        return new Scenario(sender, receiver, source, destination, transferId);
    }

    private static async Task<Guid> FlagTransferAsync(
        TestUser sender, AccountResponse source, AccountResponse destination)
    {
        var response = await sender.TransferAsync(source.Id, destination.Id, FlaggedAmount);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TransferResponse>())!.Id;
    }

    private static async Task<List<AdminTransferResponse>> ListAllPendingAsync(TestUser admin)
    {
        var all = new List<AdminTransferResponse>();
        Guid? cursor = null;

        do
        {
            var response = await admin.ListPendingAsync(100, cursor);
            response.EnsureSuccessStatusCode();
            var page = (await response.Content.ReadFromJsonAsync<PendingTransfersResponse>())!;
            all.AddRange(page.Items);
            cursor = page.NextCursor;
        }
        while (cursor is not null);

        return all;
    }

    private static async Task<long> BalanceAsync(TestUser owner, AccountResponse account) =>
        (await owner.GetAccountAsync(account.Id)).BalanceMinorUnits;

    private Task<long> HoldBalanceAsync() => SystemAccounts.HoldBalanceAsync(fixture.Services, Currency.Usd);

    private async Task<List<TransferCompleted>> CompletedEventsAsync(Guid transferId)
    {
        var events = await OutboxProbe.ReadAsync<TransferCompleted>(fixture.Services, TransferCompleted.TypeName);
        return events.Where(completed => completed.TransferId == transferId).ToList();
    }

    private async Task<List<TransferRejected>> RejectedEventsAsync(Guid transferId)
    {
        var events = await OutboxProbe.ReadAsync<TransferRejected>(fixture.Services, TransferRejected.TypeName);
        return events.Where(rejected => rejected.TransferId == transferId).ToList();
    }
}