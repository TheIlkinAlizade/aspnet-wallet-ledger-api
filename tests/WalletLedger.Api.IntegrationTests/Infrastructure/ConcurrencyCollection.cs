namespace WalletLedger.Api.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class ConcurrencyCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "concurrency";
}