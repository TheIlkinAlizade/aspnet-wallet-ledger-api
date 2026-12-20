namespace WalletLedger.Api.IntegrationTests.Infrastructure;

public static class Eventually
{
    public static async Task<bool> IsTrueAsync(Func<Task<bool>> condition, TimeSpan timeout)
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