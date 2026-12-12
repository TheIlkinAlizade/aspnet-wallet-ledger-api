namespace WalletLedger.Application.Idempotency;

public sealed record StoredResponse(int StatusCode, string Body);