namespace WalletLedger.Api.IntegrationTests.Infrastructure;

public static class HttpResponseExtensions
{
    public static bool IsReplay(this HttpResponseMessage response) =>
        response.Headers.TryGetValues("Idempotent-Replayed", out var values) && values.Contains("true");
}