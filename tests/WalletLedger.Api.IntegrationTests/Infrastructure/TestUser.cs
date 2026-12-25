using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using WalletLedger.Api.Contracts.Accounts;
using WalletLedger.Api.Contracts.Auth;
using WalletLedger.Application.Auth;
using WalletLedger.Infrastructure.Identity;

namespace WalletLedger.Api.IntegrationTests.Infrastructure;

public sealed class TestUser
{
    public const string Password = "Test-Passw0rd-Strong";

    private TestUser(HttpClient client, string email, TokenResponse tokens)
    {
        Client = client;
        Email = email;
        Tokens = tokens;
    }

    public HttpClient Client { get; }
    public string Email { get; }
    public TokenResponse Tokens { get; }

    public static Task<TestUser> RegisterAsync(ApiFixture fixture) => CreateAsync(fixture, grantAdmin: false);

    public static Task<TestUser> RegisterAdminAsync(ApiFixture fixture) => CreateAsync(fixture, grantAdmin: true);

    public async Task<AccountResponse> OpenAccountAsync(string currency = "USD")
    {
        var response = await Client.PostAsJsonAsync("/api/accounts", new { currency });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AccountResponse>())!;
    }

    public async Task<AccountResponse> OpenFundedAccountAsync(string amount, string currency = "USD")
    {
        var account = await OpenAccountAsync(currency);
        (await DepositAsync(account.Id, amount)).EnsureSuccessStatusCode();
        return await GetAccountAsync(account.Id);
    }

    public async Task<AccountResponse> GetAccountAsync(Guid accountId)
    {
        var response = await Client.GetAsync($"/api/accounts/{accountId}");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AccountResponse>())!;
    }

    public Task<HttpResponseMessage> DepositAsync(Guid accountId, string amount, string? idempotencyKey = null) =>
        PostAsync($"/api/accounts/{accountId}/deposits", new { amount }, idempotencyKey);

    public Task<HttpResponseMessage> WithdrawAsync(Guid accountId, string amount, string? idempotencyKey = null) =>
        PostAsync($"/api/accounts/{accountId}/withdrawals", new { amount }, idempotencyKey);

    public Task<HttpResponseMessage> TransferAsync(
        Guid sourceAccountId, Guid destinationAccountId, string amount, string? idempotencyKey = null) =>
        PostAsync("/api/transfers", new { sourceAccountId, destinationAccountId, amount }, idempotencyKey);

    public Task<HttpResponseMessage> PostAsync<TBody>(string path, TBody body, string? idempotencyKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        request.Headers.Add("Idempotency-Key", idempotencyKey ?? Guid.NewGuid().ToString());
        return Client.SendAsync(request);
    }

    public Task<HttpResponseMessage> ListPendingAsync(int? limit = null, Guid? after = null)
    {
        var parts = new List<string>();

        if (limit is not null)
        {
            parts.Add($"limit={limit}");
        }

        if (after is not null)
        {
            parts.Add($"after={after}");
        }

        var suffix = parts.Count == 0 ? string.Empty : "?" + string.Join("&", parts);
        return Client.GetAsync($"/api/admin/transfers/pending{suffix}");
    }

    public Task<HttpResponseMessage> ApproveTransferAsync(Guid transferId, string? note = null) =>
        Client.PostAsJsonAsync($"/api/admin/transfers/{transferId}/approve", new { note });

    public Task<HttpResponseMessage> RejectTransferAsync(Guid transferId, string? note = null) =>
        Client.PostAsJsonAsync($"/api/admin/transfers/{transferId}/reject", new { note });

    public Task<HttpResponseMessage> GetHistoryAsync(Guid accountId, string query = "") =>
        Client.GetAsync($"/api/accounts/{accountId}/transactions" + (query.Length == 0 ? string.Empty : "?" + query));
    public Task<HttpResponseMessage> GetStatementsAsync(Guid accountId, string query = "") =>
        Client.GetAsync($"/api/accounts/{accountId}/statements" + (query.Length == 0 ? string.Empty : "?" + query));

    public Task<HttpResponseMessage> GetStatementAsync(Guid accountId, string day) =>
        Client.GetAsync($"/api/accounts/{accountId}/statements/{day}");
    private static async Task<TestUser> CreateAsync(ApiFixture fixture, bool grantAdmin)
    {
        var client = fixture.CreateClient();
        var email = $"user-{Guid.NewGuid():N}@example.test";
        var credentials = new { email, password = Password };

        (await client.PostAsJsonAsync("/api/auth/register", credentials)).EnsureSuccessStatusCode();

        if (grantAdmin)
        {
            await GrantAdminAsync(fixture.Services, email);
        }

        var login = await client.PostAsJsonAsync("/api/auth/login", credentials);
        login.EnsureSuccessStatusCode();
        var tokens = (await login.Content.ReadFromJsonAsync<TokenResponse>())!;

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return new TestUser(client, email, tokens);
    }

    private static async Task GrantAdminAsync(IServiceProvider services, string email)
    {
        await using var scope = services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = await users.FindByEmailAsync(email);
        var result = await users.AddToRoleAsync(user!, Roles.Admin);

        Assert.True(result.Succeeded);
    }
}