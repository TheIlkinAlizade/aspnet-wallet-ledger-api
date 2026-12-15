using System.ComponentModel.DataAnnotations;

namespace WalletLedger.Api.Contracts.Admin;

public sealed record PendingTransfersQuery
{
    [Range(1, 100)]
    public int Limit { get; init; } = 50;

    public Guid? After { get; init; }
}