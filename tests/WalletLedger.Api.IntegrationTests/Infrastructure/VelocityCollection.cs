namespace WalletLedger.Api.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class VelocityCollection : ICollectionFixture<VelocityApiFixture>
{
    public const string Name = "velocity";
}