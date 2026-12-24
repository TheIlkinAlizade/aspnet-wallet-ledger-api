using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Api.IntegrationTests.Infrastructure;

public static class LedgerTimeTravel
{
    public static DateTimeOffset At(DateOnly day, TimeOnly time) => new(day.ToDateTime(time), TimeSpan.Zero);

    public static async Task MoveEntryAsync(
        IServiceProvider services, Guid accountId, long amountMinorUnits, DateTimeOffset to)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();

        var affected = await dbContext.Database.ExecuteSqlAsync(
            $"""
             UPDATE "LedgerEntries" SET "CreatedAt" = {to}
             WHERE "AccountId" = {accountId} AND "AmountMinorUnits" = {amountMinorUnits}
             """);

        Assert.Equal(1, affected);
    }
}