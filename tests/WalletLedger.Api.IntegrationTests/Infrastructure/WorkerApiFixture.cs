namespace WalletLedger.Api.IntegrationTests.Infrastructure;

public sealed class WorkerApiFixture : ApiFixture
{
    protected override bool WorkerEnabled => true;
}