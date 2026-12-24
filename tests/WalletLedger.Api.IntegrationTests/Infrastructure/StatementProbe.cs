using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WalletLedger.Domain;
using WalletLedger.Infrastructure.Persistence;
using WalletLedger.Infrastructure.Statements;

namespace WalletLedger.Api.IntegrationTests.Infrastructure;

public static class StatementProbe
{
    public static Task<Statement?> FindAsync(IServiceProvider services, Guid accountId, DateOnly day) =>
        QueryAsync(services, dbContext => dbContext.Statements
            .AsNoTracking()
            .FirstOrDefaultAsync(statement => statement.AccountId == accountId && statement.Day == day));

    public static Task<List<Statement>> ForAccountAsync(IServiceProvider services, Guid accountId) =>
        QueryAsync(services, dbContext => dbContext.Statements
            .AsNoTracking()
            .Where(statement => statement.AccountId == accountId)
            .OrderBy(statement => statement.Day)
            .ToListAsync());

    public static Task<StatementDay?> MarkerAsync(IServiceProvider services, DateOnly day) =>
        QueryAsync(services, dbContext => dbContext.StatementDays
            .AsNoTracking()
            .FirstOrDefaultAsync(statementDay => statementDay.Day == day));

    public static Task<int> CountForSystemAccountsAsync(IServiceProvider services) =>
        QueryAsync(services, dbContext => dbContext.Statements
            .Join(dbContext.Accounts, statement => statement.AccountId, account => account.Id, (_, account) => account.Kind)
            .CountAsync(kind => kind != AccountKind.User));

    public static Task<long> LedgerBalanceBeforeAsync(IServiceProvider services, Guid accountId, DateTimeOffset before) =>
        QueryAsync(services, dbContext => dbContext.LedgerEntries
            .Where(entry => entry.AccountId == accountId && entry.CreatedAt < before)
            .SumAsync(entry => entry.AmountMinorUnits));

    private static async Task<T> QueryAsync<T>(IServiceProvider services, Func<WalletDbContext, Task<T>> query)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
        return await query(dbContext);
    }
}