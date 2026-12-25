using Microsoft.Extensions.DependencyInjection;
using WalletLedger.Application.Statements;

namespace WalletLedger.Api.IntegrationTests.Infrastructure;

public static class StatementRunner
{
    public static async Task<StatementDayResult> GenerateAsync(IServiceProvider services, DateOnly day)
    {
        await using var scope = services.CreateAsyncScope();
        var generator = scope.ServiceProvider.GetRequiredService<IStatementGenerator>();
        return await generator.GenerateDayAsync(day, CancellationToken.None);
    }
}