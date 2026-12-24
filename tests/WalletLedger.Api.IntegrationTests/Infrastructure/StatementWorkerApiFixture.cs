namespace WalletLedger.Api.IntegrationTests.Infrastructure;

public sealed class StatementWorkerApiFixture : ApiFixture
{
    protected override IReadOnlyDictionary<string, string> Settings { get; } = new Dictionary<string, string>
    {
        ["Statements:WorkerEnabled"] = "true",
        ["Statements:InitialDelaySeconds"] = "0",
        ["Statements:IntervalSeconds"] = "5"
    };
}