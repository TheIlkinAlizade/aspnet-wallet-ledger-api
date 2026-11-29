namespace WalletLedger.Api.IntegrationTests.Infrastructure;

public static class ConcurrentRunner
{
    public static async Task<IReadOnlyList<T>> RunTogetherAsync<T>(int count, Func<int, Task<T>> action)
    {
        var startGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var tasks = Enumerable.Range(0, count)
            .Select(index => Task.Run(async () =>
            {
                await startGate.Task;
                return await action(index);
            }))
            .ToList();

        startGate.SetResult();
        return await Task.WhenAll(tasks);
    }
}