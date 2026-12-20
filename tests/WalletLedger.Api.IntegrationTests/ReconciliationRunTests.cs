using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WalletLedger.Api.Contracts.Admin;
using WalletLedger.Api.Contracts.Auth;
using WalletLedger.Api.IntegrationTests.Infrastructure;
using WalletLedger.Infrastructure.Persistence;
using WalletLedger.Infrastructure.Reconciliation;

namespace WalletLedger.Api.IntegrationTests;

[Collection(ReconciliationCollection.Name)]
public sealed class ReconciliationRunTests(VelocityApiFixture fixture)
{
    private const string Base = "/api/admin/reconciliation";
    private const string UnknownRun = "0191a3c0-0000-7000-8000-000000000002";
    private const int ParallelTriggers = 8;

    [Fact]
    public async Task TriggeredRun_IsStoredWithItsTriggererAndReadableAsLatest()
    {
        var admin = await TestUser.RegisterAdminAsync(fixture);
        var adminId = await UserIdAsync(admin);

        var run = await TriggerAsync(admin);
        var latest = await admin.Client.GetFromJsonAsync<ReconciliationRunResponse>($"{Base}/latest");

        Assert.True(run.IsClean);
        Assert.Equal(0, run.DiscrepancyCount);
        Assert.Equal(adminId, run.TriggeredByUserId);
        Assert.Equal(run.Id, latest!.Id);
    }

    [Fact]
    public async Task RunWithBalanceDrift_StoresTheDiscrepancyWithLedgerAndColumnValues()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenFundedAccountAsync("100.00");
        var admin = await TestUser.RegisterAdminAsync(fixture);

        await using var corruption = await Corruption.ApplyAsync(
            fixture.Services,
            $"""UPDATE "Accounts" SET "BalanceMinorUnits" = "BalanceMinorUnits" + 1 WHERE "Id" = {account.Id}""",
            $"""UPDATE "Accounts" SET "BalanceMinorUnits" = "BalanceMinorUnits" - 1 WHERE "Id" = {account.Id}""");
        var run = await TriggerAsync(admin);
        var fetched = await admin.Client.GetFromJsonAsync<ReconciliationRunResponse>($"{Base}/runs/{run.Id}");
        var summaries = await admin.Client.GetFromJsonAsync<List<ReconciliationRunSummaryResponse>>($"{Base}/runs?limit=1");

        var drift = Assert.Single(fetched!.Discrepancies);
        var summary = Assert.Single(summaries!);
        Assert.False(run.IsClean);
        Assert.Equal("BalanceDrift", drift.Check);
        Assert.Equal(account.Id.ToString(), drift.Subject);
        Assert.Equal(10_000, drift.Expected);
        Assert.Equal(10_001, drift.Actual);
        Assert.Equal(run.Id, summary.Id);
        Assert.False(summary.IsClean);
        Assert.Equal(1, summary.DiscrepancyCount);
    }

    [Fact]
    public async Task List_ReturnsNewestFirstAndRespectsTheLimit()
    {
        var admin = await TestUser.RegisterAdminAsync(fixture);
        var first = await TriggerAsync(admin);
        var second = await TriggerAsync(admin);

        var summaries = await admin.Client.GetFromJsonAsync<List<ReconciliationRunSummaryResponse>>($"{Base}/runs?limit=2");

        Assert.Equal([second.Id, first.Id], summaries!.Select(summary => summary.Id));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public async Task List_WithLimitOutsideTheBounds_Returns400(int limit)
    {
        var admin = await TestUser.RegisterAdminAsync(fixture);

        var response = await admin.Client.GetAsync($"{Base}/runs?limit={limit}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Get_UnknownRun_Returns404()
    {
        var admin = await TestUser.RegisterAdminAsync(fixture);

        var response = await admin.Client.GetAsync($"{Base}/runs/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Trigger_WhileAnotherRunHoldsTheLock_Returns409AndStoresNothing()
    {
        var admin = await TestUser.RegisterAdminAsync(fixture);
        var before = await CountRunsAsync();

        await using (var scope = fixture.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
            await using var transaction = await dbContext.Database.BeginTransactionAsync();
            await dbContext.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({ReconciliationLock.Key})");

            var blocked = await admin.Client.PostAsync($"{Base}/runs", null);

            Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
            Assert.Equal(before, await CountRunsAsync());
        }

        var allowed = await admin.Client.PostAsync($"{Base}/runs", null);

        Assert.Equal(HttpStatusCode.Created, allowed.StatusCode);
        Assert.Equal(before + 1, await CountRunsAsync());
    }

    [Fact]
    public async Task ParallelTriggers_StoreExactlyOneRunPerAcceptedRequest()
    {
        var admin = await TestUser.RegisterAdminAsync(fixture);
        var before = await CountRunsAsync();

        var responses = await ConcurrentRunner.RunTogetherAsync(
            ParallelTriggers, _ => admin.Client.PostAsync($"{Base}/runs", null));

        var created = responses.Count(response => response.StatusCode == HttpStatusCode.Created);
        var conflicts = responses.Count(response => response.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(ParallelTriggers, created + conflicts);
        Assert.True(created >= 1);
        Assert.Equal(before + created, await CountRunsAsync());
    }

    [Theory]
    [InlineData("GET", $"{Base}/latest")]
    [InlineData("GET", $"{Base}/runs")]
    [InlineData("GET", $"{Base}/runs/{UnknownRun}")]
    [InlineData("POST", $"{Base}/runs")]
    public async Task ReconciliationEndpoints_WithoutToken_Return401(string method, string path)
    {
        var response = await fixture.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("GET", $"{Base}/latest")]
    [InlineData("GET", $"{Base}/runs")]
    [InlineData("GET", $"{Base}/runs/{UnknownRun}")]
    [InlineData("POST", $"{Base}/runs")]
    public async Task ReconciliationEndpoints_AsRegularUser_Return403(string method, string path)
    {
        var user = await TestUser.RegisterAsync(fixture);
        var before = await CountRunsAsync();

        var response = await user.Client.SendAsync(new HttpRequestMessage(new HttpMethod(method), path));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(before, await CountRunsAsync());
    }

    private static async Task<ReconciliationRunResponse> TriggerAsync(TestUser admin)
    {
        var response = await admin.Client.PostAsync($"{Base}/runs", null);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ReconciliationRunResponse>())!;
    }

    private static async Task<Guid> UserIdAsync(TestUser user)
    {
        var me = await user.Client.GetFromJsonAsync<MeResponse>("/api/auth/me");
        return Guid.Parse(me!.UserId!);
    }

    private async Task<int> CountRunsAsync()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
        return await dbContext.ReconciliationRuns.CountAsync();
    }
}