using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WalletLedger.Application.Statements;
using WalletLedger.Domain;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Infrastructure.Statements;

internal sealed class StatementGenerator(
    WalletDbContext dbContext,
    TimeProvider timeProvider,
    IOptions<StatementOptions> options,
    ILogger<StatementGenerator> logger) : IStatementGenerator
{
    public async Task<int> GenerateDueAsync(CancellationToken cancellationToken)
    {
        var days = await FindMissingDaysAsync(cancellationToken);
        var generated = 0;

        foreach (var day in days)
        {
            var result = await GenerateDayAsync(day, cancellationToken);

            if (result.Generated)
            {
                generated++;
            }
        }

        return generated;
    }

    public async Task<StatementDayResult> GenerateDayAsync(DateOnly day, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        EnsureClosed(day, now);
        var (start, end) = StatementSchedule.Bounds(day);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        if (!await TryClaimDayAsync(day, now, cancellationToken))
        {
            return new StatementDayResult(day, false, 0);
        }

        var created = await InsertStatementsAsync(day, start, end, now, cancellationToken);
        await RecordCountAsync(day, created, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("Generated {Count} statements for {Day}", created, day);
        return new StatementDayResult(day, true, created);
    }

    private async Task<IReadOnlyList<DateOnly>> FindMissingDaysAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var firstEntry = await dbContext.LedgerEntries
            .MinAsync(entry => (DateTimeOffset?)entry.CreatedAt, cancellationToken);

        if (firstEntry is null)
        {
            return [];
        }

        var first = DateOnly.FromDateTime(firstEntry.Value.UtcDateTime);
        var last = StatementSchedule.LastClosedDay(
            timeProvider.GetUtcNow(), TimeSpan.FromMinutes(settings.GraceMinutes));

        if (last < first)
        {
            return [];
        }

        var generated = await dbContext.StatementDays
            .AsNoTracking()
            .Where(statementDay => statementDay.Day >= first && statementDay.Day <= last)
            .Select(statementDay => statementDay.Day)
            .ToListAsync(cancellationToken);

        return StatementSchedule.MissingDays(first, last, generated.ToHashSet(), settings.MaxDaysPerRun);
    }

    private void EnsureClosed(DateOnly day, DateTimeOffset now)
    {
        var grace = TimeSpan.FromMinutes(options.Value.GraceMinutes);

        if (day > StatementSchedule.LastClosedDay(now, grace))
        {
            throw new InvalidOperationException($"Day {day:yyyy-MM-dd} is not closed yet.");
        }
    }

    private async Task<bool> TryClaimDayAsync(DateOnly day, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var affected = await dbContext.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO "StatementDays" ("Day", "GeneratedAt", "StatementCount")
             VALUES ({day}, {now}, 0)
             ON CONFLICT ("Day") DO NOTHING
             """,
            cancellationToken);

        return affected == 1;
    }

    private Task<int> InsertStatementsAsync(
        DateOnly day, DateTimeOffset start, DateTimeOffset end, DateTimeOffset now, CancellationToken cancellationToken) =>
        dbContext.Database.ExecuteSqlAsync(
            $"""
             WITH activity AS (
                 SELECT e."AccountId",
                        COALESCE(SUM(e."AmountMinorUnits") FILTER (WHERE e."AmountMinorUnits" > 0), 0)::bigint AS credits,
                        COALESCE(-SUM(e."AmountMinorUnits") FILTER (WHERE e."AmountMinorUnits" < 0), 0)::bigint AS debits,
                        COUNT(*)::int AS entries
                 FROM "LedgerEntries" e
                 WHERE e."CreatedAt" >= {start} AND e."CreatedAt" < {end}
                 GROUP BY e."AccountId"
             ),
             opening AS (
                 SELECT e."AccountId", SUM(e."AmountMinorUnits")::bigint AS total
                 FROM "LedgerEntries" e
                 WHERE e."CreatedAt" < {start}
                   AND e."AccountId" IN (SELECT "AccountId" FROM activity)
                 GROUP BY e."AccountId"
             )
             INSERT INTO "Statements"
                 ("AccountId", "Day", "Currency", "OpeningMinorUnits", "CreditsMinorUnits", "DebitsMinorUnits",
                  "ClosingMinorUnits", "EntryCount", "GeneratedAt")
             SELECT a."Id", {day}, a."Currency",
                    COALESCE(o.total, 0),
                    act.credits,
                    act.debits,
                    COALESCE(o.total, 0) + act.credits - act.debits,
                    act.entries,
                    {now}
             FROM activity act
             JOIN "Accounts" a ON a."Id" = act."AccountId"
             LEFT JOIN opening o ON o."AccountId" = act."AccountId"
             WHERE a."Kind" = 'User'
             """,
            cancellationToken);

    private Task<int> RecordCountAsync(DateOnly day, int created, CancellationToken cancellationToken) =>
        dbContext.StatementDays
            .Where(statementDay => statementDay.Day == day)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(statementDay => statementDay.StatementCount, created),
                cancellationToken);
}