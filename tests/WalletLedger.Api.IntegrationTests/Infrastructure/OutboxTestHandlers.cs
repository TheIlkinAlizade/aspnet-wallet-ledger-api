using System.Collections.Concurrent;
using WalletLedger.Application.Outbox;

namespace WalletLedger.Api.IntegrationTests.Infrastructure;

public sealed class HandlerProbe
{
    private readonly ConcurrentQueue<string> handled = new();

    public IReadOnlyCollection<string> Handled => handled;

    public void Record(string payload) => handled.Enqueue(payload);

    public void Clear() => handled.Clear();
}

public sealed class HandlerGate
{
    private TaskCompletionSource entered = Create();
    private TaskCompletionSource release = Create();

    public Task Entered => entered.Task;

    public void Reset()
    {
        entered = Create();
        release = Create();
    }

    public void SignalEntered() => entered.TrySetResult();

    public void Release() => release.TrySetResult();

    public Task WaitForReleaseAsync(CancellationToken cancellationToken) =>
        release.Task.WaitAsync(cancellationToken);

    private static TaskCompletionSource Create() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}

internal sealed class ProbeHandler(HandlerProbe probe) : IOutboxHandler
{
    public const string TypeName = "Test.Probe";

    public string Type => TypeName;

    public async Task HandleAsync(string payload, CancellationToken cancellationToken)
    {
        await Task.Delay(TimeSpan.FromMilliseconds(15), cancellationToken);
        probe.Record(payload);
    }
}

internal sealed class FailingHandler : IOutboxHandler
{
    public const string TypeName = "Test.Fail";

    public string Type => TypeName;

    public Task HandleAsync(string payload, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("boom");
}

internal sealed class BlockingHandler(HandlerGate gate) : IOutboxHandler
{
    public const string TypeName = "Test.Block";

    public string Type => TypeName;

    public async Task HandleAsync(string payload, CancellationToken cancellationToken)
    {
        gate.SignalEntered();
        await gate.WaitForReleaseAsync(cancellationToken);
    }
}