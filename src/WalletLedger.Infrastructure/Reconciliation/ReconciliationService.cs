using System.Data;
using Microsoft.EntityFrameworkCore;
using WalletLedger.Application.Reconciliation;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Infrastructure.Reconciliation;

internal sealed class ReconciliationService(WalletDbContext dbContext, TimeProvider timeProvider)
    : IReconciliationService
{
    private const int MaxPerCheck = 100;

    public async Task<ReconciliationReport> RunAsync(CancellationToken cancellationToken)
    {
        var startedAt = timeProvider.GetUtcNow();

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY", cancellationToken);

        var discrepancies = new List<ReconciliationDiscrepancy>();
        discrepancies.AddRange(await FindAsync(ReconciliationCheck.CurrencyImbalance, CurrencyImbalance(), cancellationToken));
        discrepancies.AddRange(await FindAsync(ReconciliationCheck.TransactionImbalance, TransactionImbalance(), cancellationToken));
        discrepancies.AddRange(await FindAsync(ReconciliationCheck.BalanceDrift, BalanceDrift(), cancellationToken));
        discrepancies.AddRange(await FindAsync(ReconciliationCheck.EntryCurrencyMismatch, EntryCurrencyMismatch(), cancellationToken));
        discrepancies.AddRange(await FindAsync(ReconciliationCheck.HoldMismatch, HoldMismatch(), cancellationToken));

        var accounts = await dbContext.Accounts.CountAsync(cancellationToken);
        var entries = await dbContext.LedgerEntries.LongCountAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return new ReconciliationReport(startedAt, timeProvider.GetUtcNow(), accounts, entries, discrepancies);
    }

    private async Task<List<ReconciliationDiscrepancy>> FindAsync(
        ReconciliationCheck check, FormattableString sql, CancellationToken cancellationToken)
    {
        var rows = await dbContext.Database.SqlQuery<DiscrepancyRow>(sql).ToListAsync(cancellationToken);

        return rows
            .Select(row => new ReconciliationDiscrepancy(check, row.Subject, row.Expected, row.Actual))
            .ToList();
    }

    private static FormattableString CurrencyImbalance() =>
        $"""
         SELECT "Currency" AS "Subject", 0::bigint AS "Expected", SUM("AmountMinorUnits")::bigint AS "Actual"
         FROM "LedgerEntries"
         GROUP BY "Currency"
         HAVING SUM("AmountMinorUnits") <> 0
         ORDER BY "Currency"
         LIMIT {MaxPerCheck}
         """;

    private static FormattableString TransactionImbalance() =>
        $"""
         SELECT "TransactionId"::text AS "Subject", 0::bigint AS "Expected", SUM("AmountMinorUnits")::bigint AS "Actual"
         FROM "LedgerEntries"
         GROUP BY "TransactionId"
         HAVING SUM("AmountMinorUnits") <> 0
         ORDER BY "TransactionId"
         LIMIT {MaxPerCheck}
         """;

    private static FormattableString BalanceDrift() =>
        $"""
         SELECT a."Id"::text AS "Subject",
                COALESCE(SUM(e."AmountMinorUnits"), 0)::bigint AS "Expected",
                a."BalanceMinorUnits" AS "Actual"
         FROM "Accounts" a
         LEFT JOIN "LedgerEntries" e ON e."AccountId" = a."Id"
         GROUP BY a."Id", a."BalanceMinorUnits"
         HAVING a."BalanceMinorUnits" <> COALESCE(SUM(e."AmountMinorUnits"), 0)
         ORDER BY a."Id"
         LIMIT {MaxPerCheck}
         """;

    private static FormattableString EntryCurrencyMismatch() =>
        $"""
         SELECT a."Id"::text AS "Subject", 0::bigint AS "Expected", COUNT(*)::bigint AS "Actual"
         FROM "LedgerEntries" e
         JOIN "Accounts" a ON a."Id" = e."AccountId"
         WHERE e."Currency" <> a."Currency"
         GROUP BY a."Id"
         ORDER BY a."Id"
         LIMIT {MaxPerCheck}
         """;

    private static FormattableString HoldMismatch() =>
        $"""
         SELECT h."Currency" AS "Subject",
                COALESCE(p."Total", 0)::bigint AS "Expected",
                h."BalanceMinorUnits" AS "Actual"
         FROM "Accounts" h
         LEFT JOIN (
             SELECT "Currency", SUM("AmountMinorUnits") AS "Total"
             FROM "Transfers"
             WHERE "Status" = 'PendingReview'
             GROUP BY "Currency"
         ) p ON p."Currency" = h."Currency"
         WHERE h."Kind" = 'SystemHold'
           AND h."BalanceMinorUnits" <> COALESCE(p."Total", 0)
         ORDER BY h."Currency"
         LIMIT {MaxPerCheck}
         """;
}