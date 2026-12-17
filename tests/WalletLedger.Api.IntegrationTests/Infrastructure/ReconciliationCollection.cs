namespace WalletLedger.Api.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class ReconciliationCollection : ICollectionFixture<VelocityApiFixture>
{
    public const string Name = "reconciliation";
}