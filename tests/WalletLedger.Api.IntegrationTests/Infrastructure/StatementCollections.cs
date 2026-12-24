namespace WalletLedger.Api.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class StatementCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "statements";
}

[CollectionDefinition(Name)]
public sealed class StatementWorkerCollection : ICollectionFixture<StatementWorkerApiFixture>
{
    public const string Name = "statement-worker";
}