using System.ComponentModel.DataAnnotations;

namespace WalletLedger.Infrastructure.Reconciliation;

public sealed class ReconciliationOptions
{
    public const string SectionName = "Reconciliation";
    public const string WorkerEnabledKey = "Reconciliation:WorkerEnabled";

    [Range(5, 604_800)]
    public int IntervalSeconds { get; init; } = 3_600;

    [Range(0, 3_600)]
    public int InitialDelaySeconds { get; init; } = 30;
}