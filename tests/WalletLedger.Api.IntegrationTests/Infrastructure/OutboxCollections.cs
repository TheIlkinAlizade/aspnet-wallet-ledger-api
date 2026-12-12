namespace WalletLedger.Api.IntegrationTests.Infrastructure;

[CollectionDefinition(Name)]
public sealed class OutboxWorkerCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "outbox-worker";
}

[CollectionDefinition(Name)]
public sealed class OutboxEndToEndCollection : ICollectionFixture<WorkerApiFixture>
{
    public const string Name = "outbox-end-to-end";
}