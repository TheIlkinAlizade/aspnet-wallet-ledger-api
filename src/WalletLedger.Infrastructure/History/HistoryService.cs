using Microsoft.EntityFrameworkCore;
using WalletLedger.Application.History;
using WalletLedger.Domain;
using WalletLedger.Infrastructure.Accounts;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Infrastructure.History;

internal sealed class HistoryService(WalletDbContext dbContext, TimeProvider timeProvider) : IHistoryService
{
    private static readonly Guid NoCursor = new("ffffffff-ffff-ffff-ffff-ffffffffffff");

    private sealed class Row
    {
        public Guid EntryId { get; init; }
        public Guid TransactionId { get; init; }
        public LedgerTransactionType Type { get; init; }
        public long AmountMinorUnits { get; init; }
        public DateTimeOffset CreatedAt { get; init; }
    }

    public async Task<HistoryPage> GetAsync(Guid userId, HistoryQuery query, CancellationToken cancellationToken)
    {
        var currency = await dbContext.GetOwnedCurrencyAsync(userId, query.AccountId, cancellationToken);
        var (from, to) = HistoryWindow.Resolve(query.From, query.To, timeProvider.GetUtcNow());

        var rows = await Filter(Rows(query, from, to), query)
            .OrderByDescending(row => row.EntryId)
            .Take(query.Limit + 1)
            .ToListAsync(cancellationToken);

        var items = rows.Take(query.Limit).Select(row => ToItem(row, currency)).ToList();
        var nextCursor = rows.Count > query.Limit ? items[^1].EntryId : (Guid?)null;

        return new HistoryPage(items, nextCursor);
    }

    private IQueryable<Row> Rows(HistoryQuery query, DateTimeOffset from, DateTimeOffset to)
    {
        var before = query.After ?? NoCursor;

        var entries = dbContext.LedgerEntries
            .FromSql($"""SELECT * FROM "LedgerEntries" WHERE "AccountId" = {query.AccountId} AND "Id" < {before}""")
            .AsNoTracking()
            .Where(entry => entry.CreatedAt >= from && entry.CreatedAt < to);

        return from entry in entries
               join ledgerTransaction in dbContext.LedgerTransactions.AsNoTracking()
                   on entry.TransactionId equals ledgerTransaction.Id
               select new Row
               {
                   EntryId = entry.Id,
                   TransactionId = entry.TransactionId,
                   Type = ledgerTransaction.Type,
                   AmountMinorUnits = entry.AmountMinorUnits,
                   CreatedAt = entry.CreatedAt
               };
    }

    private static IQueryable<Row> Filter(IQueryable<Row> rows, HistoryQuery query)
    {
        if (query.Type is { } type)
        {
            rows = rows.Where(row => row.Type == type);
        }

        if (query.Direction == HistoryDirection.Credit)
        {
            rows = rows.Where(row => row.AmountMinorUnits > 0);
        }

        if (query.Direction == HistoryDirection.Debit)
        {
            rows = rows.Where(row => row.AmountMinorUnits < 0);
        }

        return rows;
    }

    private static HistoryItem ToItem(Row row, Currency currency) => new(
        row.EntryId,
        row.TransactionId,
        row.Type,
        Money.Of(row.AmountMinorUnits, currency),
        row.CreatedAt);
}