namespace WalletLedger.Api.IntegrationTests.Infrastructure;

public sealed class ReconciliationWorkerApiFixture : ApiFixture
{
    protected override IReadOnlyDictionary<string, string> Settings { get; } = new Dictionary<string, string>
    {
        ["Reconciliation:WorkerEnabled"] = "true",
        ["Reconciliation:InitialDelaySeconds"] = "0",
        ["Reconciliation:IntervalSeconds"] = "5"
    };
}