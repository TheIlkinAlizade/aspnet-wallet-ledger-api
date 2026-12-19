namespace WalletLedger.Api.Contracts.Admin;

public sealed record DiscrepancyResponse(string Check, string Subject, long Expected, long Actual);