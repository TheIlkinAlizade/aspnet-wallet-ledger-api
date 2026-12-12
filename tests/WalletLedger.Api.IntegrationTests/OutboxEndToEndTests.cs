using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WalletLedger.Api.Contracts.Transfers;
using WalletLedger.Api.IntegrationTests.Infrastructure;
using WalletLedger.Application.Events;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Api.IntegrationTests;

[Collection(OutboxEndToEndCollection.Name)]
public sealed class OutboxEndToEndTests(WorkerApiFixture fixture)
{
    [Fact]
    public async Task BackgroundWorker_DeliversTransferCompletedEvent()
    {
        var alice = await TestUser.RegisterAsync(fixture);
        var bob = await TestUser.RegisterAsync(fixture);
        var source = await alice.OpenFundedAccountAsync("100.00");
        var destination = await bob.OpenAccountAsync();

        var response = await alice.TransferAsync(source.Id, destination.Id, "5.00");
        var transfer = (await response.Content.ReadFromJsonAsync<TransferResponse>())!;

        var delivered = await WaitUntilAsync(() => IsDeliveredAsync(transfer.Id), TimeSpan.FromSeconds(20));

        Assert.True(delivered);
    }

    private async Task<bool> IsDeliveredAsync(Guid transferId)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();

        var messages = await dbContext.OutboxMessages
            .AsNoTracking()
            .Where(message => message.Type == TransferCompleted.TypeName)
            .Select(message => new { message.Payload, message.ProcessedAt })
            .ToListAsync();

        return messages.Any(message =>
            message.ProcessedAt is not null && message.Payload.Contains(transferId.ToString()));
    }

    private static async Task<bool> WaitUntilAsync(Func<Task<bool>> condition, TimeSpan timeout)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;

        while (DateTimeOffset.UtcNow < deadline)
        {
            if (await condition())
            {
                return true;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250));
        }

        return await condition();
    }
}