using System.ComponentModel.DataAnnotations;

namespace WalletLedger.Api.Contracts.Admin;

public sealed record RecentRunsQuery
{
    [Range(1, 50)]
    public int Limit { get; init; } = 20;
}