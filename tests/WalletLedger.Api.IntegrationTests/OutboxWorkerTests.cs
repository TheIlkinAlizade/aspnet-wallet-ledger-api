using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using WalletLedger.Api.IntegrationTests.Infrastructure;
using WalletLedger.Infrastructure.Outbox;

namespace WalletLedger.Api.IntegrationTests;

[Collection(OutboxWorkerCollection.Name)]
public sealed class OutboxWorkerTests(ApiFixture fixture)
{
    private static readonly TimeSpan Tolerance = TimeSpan.FromMilliseconds(5);

    private IServiceProvider Services => fixture.Services;

    private OutboxOptions Options => Services.GetRequiredService<IOptions<OutboxOptions>>().Value;

    private HandlerProbe Probe => Services.GetRequiredService<HandlerProbe>();

    [Fact]
    public async Task ProcessBatch_DeliversDueMessageAndMarksItProcessed()
    {
        await OutboxTestData.ResetAsync(Services);
        var id = await OutboxTestData.SeedAsync(Services, ProbeHandler.TypeName, Payload(1));

        var processed = await OutboxTestData.ProcessBatchAsync(Services);
        var message = await OutboxTestData.GetAsync(Services, id);

        Assert.Equal(1, processed);
        Assert.NotNull(message.ProcessedAt);
        Assert.Equal(0, message.Attempts);
        Assert.Single(Probe.Handled);
    }

    [Fact]
    public async Task ProcessBatch_IgnoresMessagesThatAreAlreadyProcessed()
    {
        await OutboxTestData.ResetAsync(Services);
        await OutboxTestData.SeedAsync(Services, ProbeHandler.TypeName, Payload(1));
        await OutboxTestData.ProcessBatchAsync(Services);

        var second = await OutboxTestData.ProcessBatchAsync(Services);

        Assert.Equal(0, second);
        Assert.Single(Probe.Handled);
    }

    [Fact]
    public async Task FailingHandler_RecordsErrorAndSchedulesFirstBackoff()
    {
        await OutboxTestData.ResetAsync(Services);
        var id = await OutboxTestData.SeedAsync(Services, FailingHandler.TypeName);

        var before = DateTimeOffset.UtcNow;
        await OutboxTestData.ProcessBatchAsync(Services);
        var after = DateTimeOffset.UtcNow;
        var message = await OutboxTestData.GetAsync(Services, id);

        Assert.Equal(1, message.Attempts);
        Assert.Contains("boom", message.LastError);
        Assert.Null(message.ProcessedAt);
        Assert.Null(message.DeadLetteredAt);
        AssertNextAttemptBetween(message.NextAttemptAt, before, after, Options.BaseDelaySeconds);
    }

    [Fact]
    public async Task Backoff_DoublesOnTheSecondFailure()
    {
        await OutboxTestData.ResetAsync(Services);
        var id = await OutboxTestData.SeedAsync(Services, FailingHandler.TypeName);
        await OutboxTestData.ProcessBatchAsync(Services);
        await OutboxTestData.MakeDueAsync(Services, id);

        var before = DateTimeOffset.UtcNow;
        await OutboxTestData.ProcessBatchAsync(Services);
        var after = DateTimeOffset.UtcNow;
        var message = await OutboxTestData.GetAsync(Services, id);

        var expectedDelay = Math.Min(Options.BaseDelaySeconds * 2, Options.MaxDelaySeconds);
        Assert.Equal(2, message.Attempts);
        AssertNextAttemptBetween(message.NextAttemptAt, before, after, expectedDelay);
    }

    [Fact]
    public async Task FailedMessage_IsNotRetriedBeforeItIsDue()
    {
        await OutboxTestData.ResetAsync(Services);
        var id = await OutboxTestData.SeedAsync(Services, FailingHandler.TypeName);
        await OutboxTestData.ProcessBatchAsync(Services);

        var second = await OutboxTestData.ProcessBatchAsync(Services);
        var message = await OutboxTestData.GetAsync(Services, id);

        Assert.Equal(0, second);
        Assert.Equal(1, message.Attempts);
    }

    [Fact]
    public async Task Message_IsDeadLetteredAfterMaxAttempts()
    {
        await OutboxTestData.ResetAsync(Services);
        var id = await OutboxTestData.SeedAsync(Services, FailingHandler.TypeName);
        var maxAttempts = Options.MaxAttempts;

        for (var attempt = 1; attempt < maxAttempts; attempt++)
        {
            await OutboxTestData.ProcessBatchAsync(Services);
            await OutboxTestData.MakeDueAsync(Services, id);
        }

        var beforeLastAttempt = await OutboxTestData.GetAsync(Services, id);
        await OutboxTestData.ProcessBatchAsync(Services);
        var deadLettered = await OutboxTestData.GetAsync(Services, id);
        var afterDeadLetter = await OutboxTestData.ProcessBatchAsync(Services);

        Assert.Equal(maxAttempts - 1, beforeLastAttempt.Attempts);
        Assert.Null(beforeLastAttempt.DeadLetteredAt);
        Assert.Equal(maxAttempts, deadLettered.Attempts);
        Assert.NotNull(deadLettered.DeadLetteredAt);
        Assert.Null(deadLettered.ProcessedAt);
        Assert.Equal(0, afterDeadLetter);
    }

    [Fact]
    public async Task UnknownType_IsRecordedAsFailure()
    {
        await OutboxTestData.ResetAsync(Services);
        var id = await OutboxTestData.SeedAsync(Services, "Test.Unknown");

        await OutboxTestData.ProcessBatchAsync(Services);
        var message = await OutboxTestData.GetAsync(Services, id);

        Assert.Equal(1, message.Attempts);
        Assert.Contains("No handler is registered", message.LastError);
        Assert.Null(message.ProcessedAt);
    }

    [Fact]
    public async Task FailingMessage_DoesNotBlockOtherMessagesInTheBatch()
    {
        await OutboxTestData.ResetAsync(Services);
        var failingId = await OutboxTestData.SeedAsync(Services, FailingHandler.TypeName);
        var healthyId = await OutboxTestData.SeedAsync(Services, ProbeHandler.TypeName, Payload(1));

        var processed = await OutboxTestData.ProcessBatchAsync(Services);
        var failing = await OutboxTestData.GetAsync(Services, failingId);
        var healthy = await OutboxTestData.GetAsync(Services, healthyId);

        Assert.Equal(2, processed);
        Assert.Equal(1, failing.Attempts);
        Assert.NotNull(healthy.ProcessedAt);
    }

    [Fact]
    public async Task ConcurrentProcessor_SkipsLockedRowsInsteadOfWaiting()
    {
        await OutboxTestData.ResetAsync(Services);
        var gate = Services.GetRequiredService<HandlerGate>();
        var blockedId = await OutboxTestData.SeedAsync(Services, BlockingHandler.TypeName);

        var blockedRun = Task.Run(() => OutboxTestData.ProcessBatchAsync(Services));
        await gate.Entered.WaitAsync(TimeSpan.FromSeconds(10));

        try
        {
            var freeId = await OutboxTestData.SeedAsync(Services, ProbeHandler.TypeName, Payload(1));
            var freeRun = await OutboxTestData.ProcessBatchAsync(Services).WaitAsync(TimeSpan.FromSeconds(10));
            var free = await OutboxTestData.GetAsync(Services, freeId);
            var blocked = await OutboxTestData.GetAsync(Services, blockedId);

            Assert.Equal(1, freeRun);
            Assert.NotNull(free.ProcessedAt);
            Assert.Null(blocked.ProcessedAt);
        }
        finally
        {
            gate.Release();
        }

        Assert.Equal(1, await blockedRun);
        Assert.NotNull((await OutboxTestData.GetAsync(Services, blockedId)).ProcessedAt);
    }

    [Fact]
    public async Task ConcurrentProcessors_HandleEveryMessageExactlyOnce()
    {
        const int messageCount = 40;
        await OutboxTestData.ResetAsync(Services);

        for (var number = 0; number < messageCount; number++)
        {
            await OutboxTestData.SeedAsync(Services, ProbeHandler.TypeName, Payload(number));
        }

        var firstRound = await ConcurrentRunner.RunTogetherAsync(
            2, _ => OutboxTestData.ProcessBatchAsync(Services));
        var drained = await DrainAsync();
        var handled = Probe.Handled.ToList();

        Assert.Equal(messageCount, firstRound.Sum() + drained);
        Assert.Equal(messageCount, handled.Count);
        Assert.Equal(messageCount, handled.Distinct().Count());
        Assert.Equal(messageCount, await OutboxTestData.CountProcessedAsync(Services, ProbeHandler.TypeName));
    }

    private async Task<int> DrainAsync()
    {
        var total = 0;
        int batch;

        do
        {
            batch = await OutboxTestData.ProcessBatchAsync(Services);
            total += batch;
        }
        while (batch > 0);

        return total;
    }

    private static void AssertNextAttemptBetween(
        DateTimeOffset nextAttemptAt, DateTimeOffset before, DateTimeOffset after, int delaySeconds)
    {
        var delay = TimeSpan.FromSeconds(delaySeconds);
        Assert.InRange(nextAttemptAt, before + delay - Tolerance, after + delay + Tolerance);
    }

    private static string Payload(int number) => $"{{\"n\":{number}}}";
}