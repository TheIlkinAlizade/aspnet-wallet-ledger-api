using System.ComponentModel.DataAnnotations;

namespace WalletLedger.Infrastructure.Statements;

public sealed class StatementOptions
{
    public const string SectionName = "Statements";
    public const string WorkerEnabledKey = "Statements:WorkerEnabled";

    [Range(5, 86_400)]
    public int IntervalSeconds { get; init; } = 900;

    [Range(0, 3_600)]
    public int InitialDelaySeconds { get; init; } = 20;

    [Range(1, 1_440)]
    public int GraceMinutes { get; init; } = 5;

    [Range(1, 366)]
    public int MaxDaysPerRun { get; init; } = 31;
}