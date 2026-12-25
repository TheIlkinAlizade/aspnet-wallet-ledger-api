using Microsoft.EntityFrameworkCore;
using WalletLedger.Application.Exceptions;
using WalletLedger.Application.Statements;
using WalletLedger.Domain;
using WalletLedger.Infrastructure.Accounts;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Infrastructure.Statements;

internal sealed class StatementService(WalletDbContext dbContext, TimeProvider timeProvider) : IStatementService
{
    public async Task<StatementView> GetAsync(
        Guid userId, Guid accountId, DateOnly day, CancellationToken cancellationToken)
    {
        await dbContext.GetOwnedCurrencyAsync(userId, accountId, cancellationToken);

        var statement = await dbContext.Statements
                            .AsNoTracking()
                            .FirstOrDefaultAsync(
                                candidate => candidate.AccountId == accountId && candidate.Day == day,
                                cancellationToken)
                        ?? throw new NotFoundException("Statement not found.");

        return ToView(statement);
    }

    public async Task<StatementPage> ListAsync(Guid userId, StatementQuery query, CancellationToken cancellationToken)
    {
        await dbContext.GetOwnedCurrencyAsync(userId, query.AccountId, cancellationToken);

        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        var (start, end) = StatementWindow.Resolve(query.From, query.To, today);

        var statements = dbContext.Statements
            .AsNoTracking()
            .Where(statement => statement.AccountId == query.AccountId
                                && statement.Day >= start
                                && statement.Day <= end);

        if (query.After is { } after)
        {
            statements = statements.Where(statement => statement.Day < after);
        }

        var rows = await statements
            .OrderByDescending(statement => statement.Day)
            .Take(query.Limit + 1)
            .ToListAsync(cancellationToken);

        var items = rows.Take(query.Limit).Select(ToView).ToList();
        var nextCursor = rows.Count > query.Limit ? items[^1].Day : (DateOnly?)null;

        return new StatementPage(items, nextCursor);
    }

    private static StatementView ToView(Statement statement)
    {
        var currency = statement.Currency;

        return new StatementView(
            statement.AccountId,
            statement.Day,
            Money.Of(statement.OpeningMinorUnits, currency),
            Money.Of(statement.CreditsMinorUnits, currency),
            Money.Of(statement.DebitsMinorUnits, currency),
            Money.Of(statement.ClosingMinorUnits, currency),
            statement.EntryCount,
            statement.GeneratedAt);
    }
}