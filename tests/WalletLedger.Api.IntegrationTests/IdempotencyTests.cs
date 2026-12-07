using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WalletLedger.Api.Contracts.Accounts;
using WalletLedger.Api.IntegrationTests.Infrastructure;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class IdempotencyTests(ApiFixture fixture)
{
    [Fact]
    public async Task Deposit_WithSameKeyAndPayload_ReplaysOriginalResponse()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenAccountAsync();
        var key = NewKey();

        var first = await alice.DepositAsync(account.Id, "10.00", key);
        var second = await alice.DepositAsync(account.Id, "10.00", key);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.False(first.IsReplay());
        Assert.True(second.IsReplay());
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        Assert.Equal(1000, (await alice.GetAccountAsync(account.Id)).BalanceMinorUnits);
    }

    [Fact]
    public async Task Transfer_WithSameKeyAndPayload_MovesMoneyOnlyOnce()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var bob = await TestUser.RegisterAsync(fixture);
        var source = await alice.OpenFundedAccountAsync("100.00");
        var destination = await bob.OpenAccountAsync();
        var key = NewKey();

        var first = await alice.TransferAsync(source.Id, destination.Id, "30.00", key);
        var second = await alice.TransferAsync(source.Id, destination.Id, "30.00", key);

        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.True(second.IsReplay());
        Assert.Equal(await first.Content.ReadAsStringAsync(), await second.Content.ReadAsStringAsync());
        Assert.Equal(7000, (await alice.GetAccountAsync(source.Id)).BalanceMinorUnits);
        Assert.Equal(3000, (await bob.GetAccountAsync(destination.Id)).BalanceMinorUnits);
        await LedgerAssertions.BooksBalanceAsync(fixture.Services);
    }

    [Fact]
    public async Task Replay_ReturnsOriginalSnapshotNotCurrentBalance()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenAccountAsync();
        var key = NewKey();
        (await alice.DepositAsync(account.Id, "10.00", key)).EnsureSuccessStatusCode();
        (await alice.DepositAsync(account.Id, "5.00")).EnsureSuccessStatusCode();

        var replay = await alice.DepositAsync(account.Id, "10.00", key);
        var body = await replay.Content.ReadFromJsonAsync<MovementResponse>();

        Assert.True(replay.IsReplay());
        Assert.Equal(1000, body!.Account.BalanceMinorUnits);
        Assert.Equal(1500, (await alice.GetAccountAsync(account.Id)).BalanceMinorUnits);
    }

    [Fact]
    public async Task SameKey_WithDifferentAmount_Returns422AndDoesNotExecute()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenAccountAsync();
        var key = NewKey();
        (await alice.DepositAsync(account.Id, "10.00", key)).EnsureSuccessStatusCode();

        var response = await alice.DepositAsync(account.Id, "11.00", key);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(1000, (await alice.GetAccountAsync(account.Id)).BalanceMinorUnits);
    }

    [Fact]
    public async Task SameKey_ForDifferentAccount_Returns422AndDoesNotExecute()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var firstAccount = await alice.OpenAccountAsync();
        var secondAccount = await alice.OpenAccountAsync();
        var key = NewKey();
        (await alice.DepositAsync(firstAccount.Id, "10.00", key)).EnsureSuccessStatusCode();

        var response = await alice.DepositAsync(secondAccount.Id, "10.00", key);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(0, (await alice.GetAccountAsync(secondAccount.Id)).BalanceMinorUnits);
    }

    [Fact]
    public async Task SameKey_ForDifferentEndpoint_Returns422AndDoesNotExecute()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenFundedAccountAsync("50.00");
        var key = NewKey();
        (await alice.DepositAsync(account.Id, "10.00", key)).EnsureSuccessStatusCode();

        var response = await alice.WithdrawAsync(account.Id, "10.00", key);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(6000, (await alice.GetAccountAsync(account.Id)).BalanceMinorUnits);
    }

    [Fact]
    public async Task SameKeyValue_FromDifferentUsers_IsIndependent()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var bob = await TestUser.RegisterAsync(fixture);
        var aliceAccount = await alice.OpenAccountAsync();
        var bobAccount = await bob.OpenAccountAsync();
        var key = NewKey();

        var aliceResponse = await alice.DepositAsync(aliceAccount.Id, "10.00", key);
        var bobResponse = await bob.DepositAsync(bobAccount.Id, "10.00", key);

        Assert.Equal(HttpStatusCode.Created, aliceResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Created, bobResponse.StatusCode);
        Assert.False(bobResponse.IsReplay());
        Assert.Equal(1000, (await alice.GetAccountAsync(aliceAccount.Id)).BalanceMinorUnits);
        Assert.Equal(1000, (await bob.GetAccountAsync(bobAccount.Id)).BalanceMinorUnits);
    }

    [Fact]
    public async Task MissingKey_Returns400AndDoesNotExecute()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenAccountAsync();

        var response = await alice.Client.PostAsJsonAsync(
            $"/api/accounts/{account.Id}/deposits", new { amount = "10.00" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, (await alice.GetAccountAsync(account.Id)).BalanceMinorUnits);
    }

    [Theory]
    [InlineData("short")]
    [InlineData("0123456789abcde")]
    [InlineData("contains/slash/and-more-chars")]
    [InlineData("contains spaces in this key")]
    public async Task MalformedKey_Returns400AndDoesNotExecute(string key)
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenAccountAsync();

        var response = await alice.DepositAsync(account.Id, "10.00", key);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, (await alice.GetAccountAsync(account.Id)).BalanceMinorUnits);
    }

    [Fact]
    public async Task TooLongKey_Returns400()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenAccountAsync();

        var response = await alice.DepositAsync(account.Id, "10.00", new string('a', 129));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task FailedRequest_DoesNotConsumeKey()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenFundedAccountAsync("10.00");
        var key = NewKey();

        var rejected = await alice.WithdrawAsync(account.Id, "20.00", key);
        (await alice.DepositAsync(account.Id, "50.00")).EnsureSuccessStatusCode();
        var retried = await alice.WithdrawAsync(account.Id, "20.00", key);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, rejected.StatusCode);
        Assert.Equal(HttpStatusCode.Created, retried.StatusCode);
        Assert.False(retried.IsReplay());
        Assert.Equal(4000, (await alice.GetAccountAsync(account.Id)).BalanceMinorUnits);
    }

    [Fact]
    public async Task ExpiredKey_CanBeReusedWithDifferentRequest()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var account = await alice.OpenAccountAsync();
        var key = NewKey();
        (await alice.DepositAsync(account.Id, "10.00", key)).EnsureSuccessStatusCode();
        await ExpireKeyAsync(key);

        var reused = await alice.DepositAsync(account.Id, "25.00", key);
        var replayed = await alice.DepositAsync(account.Id, "25.00", key);

        Assert.Equal(HttpStatusCode.Created, reused.StatusCode);
        Assert.False(reused.IsReplay());
        Assert.True(replayed.IsReplay());
        Assert.Equal(3500, (await alice.GetAccountAsync(account.Id)).BalanceMinorUnits);
    }

    private async Task ExpireKeyAsync(string key)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
        var expiredAt = DateTimeOffset.UtcNow.AddHours(-1);

        var updated = await dbContext.IdempotencyKeys
            .Where(record => record.Key == key)
            .ExecuteUpdateAsync(setters => setters.SetProperty(record => record.ExpiresAt, expiredAt));

        Assert.Equal(1, updated);
    }

    private static string NewKey() => Guid.NewGuid().ToString();
}