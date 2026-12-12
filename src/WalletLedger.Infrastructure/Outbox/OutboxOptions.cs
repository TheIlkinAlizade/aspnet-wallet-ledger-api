using System.ComponentModel.DataAnnotations;

namespace WalletLedger.Infrastructure.Outbox;

public sealed class OutboxOptions
{
    public const string SectionName = "Outbox";
    public const string WorkerEnabledKey = "Outbox:WorkerEnabled";

    [Range(1, 500)]
    public int BatchSize { get; init; } = 20;

    [Range(1, 100)]
    public int MaxAttempts { get; init; } = 10;

    [Range(1, 3600)]
    public int BaseDelaySeconds { get; init; } = 5;

    [Range(1, 86400)]
    public int MaxDelaySeconds { get; init; } = 300;

    [Range(1, 60)]
    public int PollIntervalSeconds { get; init; } = 2;
}