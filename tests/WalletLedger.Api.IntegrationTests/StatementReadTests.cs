using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using WalletLedger.Api.Contracts.Accounts;
using WalletLedger.Api.Contracts.Statements;
using WalletLedger.Api.IntegrationTests.Infrastructure;

namespace WalletLedger.Api.IntegrationTests;

[Collection(StatementCollection.Name)]
public sealed class StatementReadTests(ApiFixture fixture)
{
    private sealed record Scenario(TestUser Owner, AccountResponse Account, DateOnly First)
    {
        public DateOnly Day(int offset) => First.AddDays(offset);
    }

    [Fact]
    public async Task List_ReturnsStatementsNewestFirstAndTheBalancesChain()
    {
        var scenario = await ScenarioAsync();

        var page = await ListAsync(scenario, $"from={Iso(scenario.Day(0))}&to={Iso(scenario.Day(3))}");

        Assert.Equal([scenario.Day(3), scenario.Day(1), scenario.Day(0)], page.Items.Select(item => item.Day));
        Assert.Null(page.NextCursor);
        Assert.Equal(page.Items[1].ClosingMinorUnits, page.Items[0].OpeningMinorUnits);
        Assert.Equal(page.Items[2].ClosingMinorUnits, page.Items[1].OpeningMinorUnits);
        Assert.Equal(8_000, page.Items[0].OpeningMinorUnits);
        Assert.Equal("85.00", page.Items[0].Closing);
        Assert.Equal("USD", page.Items[0].Currency);
    }

    [Fact]
    public async Task Get_ReturnsTheStatementForThatDay()
    {
        var scenario = await ScenarioAsync();

        var response = await scenario.Owner.GetStatementAsync(scenario.Account.Id, Iso(scenario.Day(1)));
        var statement = await response.Content.ReadFromJsonAsync<StatementResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(scenario.Account.Id, statement!.AccountId);
        Assert.Equal(scenario.Day(1), statement.Day);
        Assert.Equal(10_000, statement.OpeningMinorUnits);
        Assert.Equal("100.00", statement.Opening);
        Assert.Equal(0, statement.CreditsMinorUnits);
        Assert.Equal(2_000, statement.DebitsMinorUnits);
        Assert.Equal("20.00", statement.Debits);
        Assert.Equal(8_000, statement.ClosingMinorUnits);
        Assert.Equal(1, statement.EntryCount);
    }

    [Fact]
    public async Task Get_ForAQuietDay_Returns404()
    {
        var scenario = await ScenarioAsync();

        var response = await scenario.Owner.GetStatementAsync(scenario.Account.Id, Iso(scenario.Day(2)));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Get_ForADayNobodyGeneratedYet_Returns404()
    {
        var scenario = await ScenarioAsync();

        var response = await scenario.Owner.GetStatementAsync(scenario.Account.Id, "2999-01-01");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("not-a-date")]
    [InlineData("2026-13-45")]
    [InlineData("2026-02-30")]
    public async Task Get_WithAnInvalidDate_Returns400(string day)
    {
        var owner = await TestUser.RegisterAsync(fixture);
        var account = await owner.OpenAccountAsync();

        var response = await owner.GetStatementAsync(account.Id, day);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Pagination_WalksEveryStatementOnceUsingTheDayAsCursor()
    {
        var scenario = await ScenarioAsync();
        var window = $"from={Iso(scenario.Day(0))}&to={Iso(scenario.Day(3))}&limit=2";

        var first = await ListAsync(scenario, window);
        var second = await ListAsync(scenario, $"{window}&after={Iso(first.NextCursor!.Value)}");

        Assert.Equal([scenario.Day(3), scenario.Day(1)], first.Items.Select(item => item.Day));
        Assert.Equal(scenario.Day(1), first.NextCursor);
        Assert.Equal([scenario.Day(0)], second.Items.Select(item => item.Day));
        Assert.Null(second.NextCursor);
    }

    [Fact]
    public async Task Window_CoveringOnlyAQuietDay_ReturnsNothing()
    {
        var scenario = await ScenarioAsync();

        var page = await ListAsync(scenario, $"from={Iso(scenario.Day(2))}&to={Iso(scenario.Day(2))}");

        Assert.Empty(page.Items);
        Assert.Null(page.NextCursor);
    }

    [Fact]
    public async Task Window_IsInclusiveOnBothEnds()
    {
        var scenario = await ScenarioAsync();

        var page = await ListAsync(scenario, $"from={Iso(scenario.Day(1))}&to={Iso(scenario.Day(3))}");

        Assert.Equal([scenario.Day(3), scenario.Day(1)], page.Items.Select(item => item.Day));
    }

    [Fact]
    public async Task List_WithoutParameters_CoversOnlyTheLastThirtyOneDays()
    {
        var recent = DayBlock.Anchor.AddDays(-5);
        var old = DayBlock.Allocate(1);
        var owner = await TestUser.RegisterAsync(fixture);
        var account = await owner.OpenFundedAccountAsync("100.00");
        (await owner.WithdrawAsync(account.Id, "20.00")).EnsureSuccessStatusCode();
        await MoveAsync(account.Id, 10_000, old);
        await MoveAsync(account.Id, -2_000, recent);
        await StatementRunner.GenerateAsync(fixture.Services, old);
        await StatementRunner.GenerateAsync(fixture.Services, recent);

        var response = await owner.GetStatementsAsync(account.Id);
        var page = await response.Content.ReadFromJsonAsync<StatementListResponse>();

        var item = Assert.Single(page!.Items);
        Assert.Equal(recent, item.Day);
        Assert.Equal(10_000, item.OpeningMinorUnits);
        Assert.Equal(8_000, item.ClosingMinorUnits);
    }

    [Fact]
    public async Task Window_OfExactlyTheMaximumLength_IsAccepted()
    {
        var owner = await TestUser.RegisterAsync(fixture);
        var account = await owner.OpenAccountAsync();

        var response = await owner.GetStatementsAsync(account.Id, "from=2025-12-31&to=2026-12-31");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Window_AtTheSmallestDate_DoesNotFail()
    {
        var owner = await TestUser.RegisterAsync(fixture);
        var account = await owner.OpenAccountAsync();

        var response = await owner.GetStatementsAsync(account.Id, "to=0001-01-01");
        var page = await response.Content.ReadFromJsonAsync<StatementListResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(page!.Items);
    }

    [Theory]
    [InlineData("limit=0")]
    [InlineData("limit=101")]
    [InlineData("from=yesterday")]
    [InlineData("to=2026-13-01")]
    [InlineData("after=nope")]
    [InlineData("from=2026-12-05&to=2026-12-01")]
    [InlineData("from=2025-12-30&to=2026-12-31")]
    public async Task List_WithAnInvalidQuery_Returns400(string query)
    {
        var owner = await TestUser.RegisterAsync(fixture);
        var account = await owner.OpenAccountAsync();

        var response = await owner.GetStatementsAsync(account.Id, query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task List_WithOnlyAnAncientFrom_Returns400()
    {
        var owner = await TestUser.RegisterAsync(fixture);
        var account = await owner.OpenAccountAsync();

        var response = await owner.GetStatementsAsync(account.Id, $"from={Iso(DayBlock.Anchor.AddDays(-400))}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Statements_OfAnotherUsersAccount_Return404LikeAnUnknownAccount()
    {
        var victim = await ScenarioAsync();
        var attacker = await TestUser.RegisterAsync(fixture);
        var window = $"from={Iso(victim.Day(0))}&to={Iso(victim.Day(3))}";

        var foreignList = await attacker.GetStatementsAsync(victim.Account.Id, window);
        var foreignGet = await attacker.GetStatementAsync(victim.Account.Id, Iso(victim.Day(0)));
        var unknownList = await attacker.GetStatementsAsync(Guid.NewGuid(), window);
        var unknownGet = await attacker.GetStatementAsync(Guid.NewGuid(), Iso(victim.Day(0)));

        Assert.Equal(HttpStatusCode.NotFound, foreignList.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreignGet.StatusCode);
        Assert.Equal(unknownList.StatusCode, foreignList.StatusCode);
        Assert.Equal(unknownGet.StatusCode, foreignGet.StatusCode);
    }

    [Theory]
    [InlineData("/statements")]
    [InlineData("/statements/2026-12-01")]
    public async Task Statements_WithoutToken_Return401(string suffix)
    {
        var response = await fixture.CreateClient().GetAsync($"/api/accounts/{Guid.NewGuid()}{suffix}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<Scenario> ScenarioAsync()
    {
        var first = DayBlock.Allocate(4);
        var owner = await TestUser.RegisterAsync(fixture);
        var account = await owner.OpenFundedAccountAsync("100.00");
        (await owner.WithdrawAsync(account.Id, "20.00")).EnsureSuccessStatusCode();
        (await owner.DepositAsync(account.Id, "5.00")).EnsureSuccessStatusCode();

        await MoveAsync(account.Id, 10_000, first);
        await MoveAsync(account.Id, -2_000, first.AddDays(1));
        await MoveAsync(account.Id, 500, first.AddDays(3));

        for (var offset = 0; offset < 4; offset++)
        {
            await StatementRunner.GenerateAsync(fixture.Services, first.AddDays(offset));
        }

        return new Scenario(owner, account, first);
    }

    private async Task<StatementListResponse> ListAsync(Scenario scenario, string query)
    {
        var response = await scenario.Owner.GetStatementsAsync(scenario.Account.Id, query);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<StatementListResponse>())!;
    }

    private Task MoveAsync(Guid accountId, long amountMinorUnits, DateOnly day) =>
        LedgerTimeTravel.MoveEntryAsync(
            fixture.Services, accountId, amountMinorUnits, LedgerTimeTravel.At(day, new TimeOnly(12, 0)));

    private static string Iso(DateOnly day) => day.ToString("O", CultureInfo.InvariantCulture);
}