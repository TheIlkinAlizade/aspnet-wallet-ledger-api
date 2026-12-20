namespace WalletLedger.Api.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class ReconciliationWorkerCollection : ICollectionFixture<ReconciliationWorkerApiFixture>
{
    public const string Name = "reconciliation-worker";
}