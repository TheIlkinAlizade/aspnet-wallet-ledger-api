using System.Net;
using System.Net.Http.Json;
using WalletLedger.Api.Contracts.History;
using WalletLedger.Api.IntegrationTests.Infrastructure;

namespace WalletLedger.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class HistoryTests(ApiFixture fixture)
{
    [Fact]
    public async Task History_ListsEntriesNewestFirstWithTypeDirectionAndSignedAmount()
    {
        var (alice, _, source, _) = await ActiveAccountAsync();

        var page = await GetPageAsync(alice, source.Id);

        Assert.Equal(["Transfer", "Withdrawal", "Deposit"], page.Items.Select(item => item.Type));
        Assert.Equal(["Debit", "Debit", "Credit"], page.Items.Select(item => item.Direction));
        Assert.Equal([-3000L, -2000L, 10000L], page.Items.Select(item => item.AmountMinorUnits));
        Assert.Equal("-30.00", page.Items[0].Amount);
        Assert.Equal("USD", page.Items[0].Currency);
        Assert.Null(page.NextCursor);
        Assert.Equal(5000, page.Items.Sum(item => item.AmountMinorUnits));
    }

    [Fact]
    public async Task History_ForTheReceiver_ShowsTheTransferAsACredit()
    {
        var (_, bob, _, destination) = await ActiveAccountAsync();

        var page = await GetPageAsync(bob, destination.Id);

        var item = Assert.Single(page.Items);
        Assert.Equal("Transfer", item.Type);
        Assert.Equal("Credit", item.Direction);
        Assert.Equal(3000, item.AmountMinorUnits);
    }

    [Fact]
    public async Task Filter_ByType_ReturnsOnlyThatType()
    {
        var (alice, _, source, _) = await ActiveAccountAsync();

        var page = await GetPageAsync(alice, source.Id, "type=Withdrawal");

        var item = Assert.Single(page.Items);
        Assert.Equal(-2000, item.AmountMinorUnits);
    }

    [Fact]
    public async Task Filter_ByDirection_SplitsCreditsAndDebits()
    {
        var (alice, _, source, _) = await ActiveAccountAsync();

        var credits = await GetPageAsync(alice, source.Id, "direction=Credit");
        var debits = await GetPageAsync(alice, source.Id, "direction=Debit");

        Assert.Equal([10000L], credits.Items.Select(item => item.AmountMinorUnits));
        Assert.Equal([-3000L, -2000L], debits.Items.Select(item => item.AmountMinorUnits));
    }

    [Fact]
    public async Task Pagination_WalksEveryEntryOnceInNewestFirstOrder()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenAccountAsync();

        for (var number = 1; number <= 5; number++)
        {
            (await alice.DepositAsync(account.Id, $"{number}.00")).EnsureSuccessStatusCode();
        }

        var pages = new List<HistoryResponse>();
        Guid? cursor = null;

        do
        {
            var query = cursor is null ? "limit=2" : $"limit=2&after={cursor}";
            var page = await GetPageAsync(alice, account.Id, query);
            pages.Add(page);
            cursor = page.NextCursor;
        }
        while (cursor is not null);

        var amounts = pages.SelectMany(page => page.Items).Select(item => item.AmountMinorUnits).ToList();

        Assert.Equal([2, 2, 1], pages.Select(page => page.Items.Count));
        Assert.Equal([500L, 400L, 300L, 200L, 100L], amounts);
    }

    [Fact]
    public async Task Window_ExcludingNow_ReturnsNothing()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenFundedAccountAsync("10.00");
        var from = Iso(DateTimeOffset.UtcNow.AddDays(-2));
        var to = Iso(DateTimeOffset.UtcNow.AddDays(-1));

        var page = await GetPageAsync(alice, account.Id, $"from={from}&to={to}");

        Assert.Empty(page.Items);
        Assert.Null(page.NextCursor);
    }

    [Fact]
    public async Task Window_IncludingNow_ReturnsTheEntry()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenFundedAccountAsync("10.00");
        var from = Iso(DateTimeOffset.UtcNow.AddHours(-1));
        var to = Iso(DateTimeOffset.UtcNow.AddHours(1));

        var page = await GetPageAsync(alice, account.Id, $"from={from}&to={to}");

        Assert.Single(page.Items);
    }

    [Fact]
    public async Task Window_GivenWithANonUtcOffset_IsAccepted()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenFundedAccountAsync("10.00");
        var offset = TimeSpan.FromHours(3);
        var from = Iso(DateTimeOffset.UtcNow.ToOffset(offset).AddHours(-1));
        var to = Iso(DateTimeOffset.UtcNow.ToOffset(offset).AddHours(1));

        var page = await GetPageAsync(alice, account.Id, $"from={from}&to={to}");

        Assert.Single(page.Items);
    }

    [Fact]
    public async Task Window_WithFromAfterTo_Returns400()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenAccountAsync();
        var from = Iso(DateTimeOffset.UtcNow);
        var to = Iso(DateTimeOffset.UtcNow.AddDays(-1));

        var response = await alice.GetHistoryAsync(account.Id, $"from={from}&to={to}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Window_LongerThanTheMaximum_Returns400()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenAccountAsync();
        var from = Iso(DateTimeOffset.UtcNow.AddDays(-400));
        var to = Iso(DateTimeOffset.UtcNow);

        var response = await alice.GetHistoryAsync(account.Id, $"from={from}&to={to}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Window_WithOnlyAnAncientFrom_Returns400()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenAccountAsync();
        var from = Iso(DateTimeOffset.UtcNow.AddDays(-400));

        var response = await alice.GetHistoryAsync(account.Id, $"from={from}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Window_WithOnlyAFutureFrom_Returns400()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenAccountAsync();
        var from = Iso(DateTimeOffset.UtcNow.AddDays(1));

        var response = await alice.GetHistoryAsync(account.Id, $"from={from}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("limit=0")]
    [InlineData("limit=101")]
    [InlineData("type=Banana")]
    [InlineData("type=99")]
    [InlineData("direction=Sideways")]
    [InlineData("from=yesterday")]
    [InlineData("after=not-a-guid")]
    public async Task InvalidQuery_Returns400(string query)
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenAccountAsync();

        var response = await alice.GetHistoryAsync(account.Id, query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task History_OfAnotherUsersAccount_Returns404LikeAnUnknownAccount()
    {
        var victim = await TestUser.RegisterAsync(fixture);
        var attacker = await TestUser.RegisterAsync(fixture);
        var victimAccount = await victim.OpenFundedAccountAsync("100.00");

        var foreign = await attacker.GetHistoryAsync(victimAccount.Id);
        var unknown = await attacker.GetHistoryAsync(Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(unknown.StatusCode, foreign.StatusCode);
    }

    [Fact]
    public async Task History_WithoutToken_Returns401()
    {
        var response = await fixture.CreateClient().GetAsync($"/api/accounts/{Guid.NewGuid()}/transactions");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<(TestUser Alice, TestUser Bob, Contracts.Accounts.AccountResponse Source, Contracts.Accounts.AccountResponse Destination)>
        ActiveAccountAsync()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var bob = await TestUser.RegisterAsync(fixture);
        var source = await alice.OpenFundedAccountAsync("100.00");
        var destination = await bob.OpenAccountAsync();

        (await alice.WithdrawAsync(source.Id, "20.00")).EnsureSuccessStatusCode();
        (await alice.TransferAsync(source.Id, destination.Id, "30.00")).EnsureSuccessStatusCode();

        return (alice, bob, source, destination);
    }

    private static async Task<HistoryResponse> GetPageAsync(TestUser user, Guid accountId, string query = "")
    {
        var response = await user.GetHistoryAsync(accountId, query);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<HistoryResponse>())!;
    }

    private static string Iso(DateTimeOffset value) => Uri.EscapeDataString(value.ToString("O"));
}