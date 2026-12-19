using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using WalletLedger.Application.Exceptions;
using WalletLedger.Application.Reconciliation;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Infrastructure.Reconciliation;

internal sealed class ReconciliationRunService(
    WalletDbContext dbContext,
    IServiceScopeFactory scopeFactory,
    ILogger<ReconciliationRunService> logger) : IReconciliationRunService
{
    public async Task<ReconciliationRunView?> RunAndRecordAsync(
        Guid? triggeredByUserId, CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        if (!await TryAcquireLockAsync(cancellationToken))
        {
            logger.LogInformation("Reconciliation skipped because another run is in progress");
            return null;
        }

        var report = await RunChecksAsync(cancellationToken);
        var run = ToEntity(report, triggeredByUserId);

        dbContext.ReconciliationRuns.Add(run);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var view = ToView(run);
        LogOutcome(view);
        return view;
    }

    public async Task<ReconciliationRunView> GetLatestAsync(CancellationToken cancellationToken)
    {
        var run = await dbContext.ReconciliationRuns
                      .AsNoTracking()
                      .OrderByDescending(candidate => candidate.StartedAt)
                      .ThenByDescending(candidate => candidate.Id)
                      .FirstOrDefaultAsync(cancellationToken)
                  ?? throw new NotFoundException("No reconciliation run exists yet.");

        return ToView(run);
    }

    public async Task<ReconciliationRunView> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var run = await dbContext.ReconciliationRuns
                      .AsNoTracking()
                      .FirstOrDefaultAsync(candidate => candidate.Id == id, cancellationToken)
                  ?? throw new NotFoundException("Reconciliation run not found.");

        return ToView(run);
    }

    public async Task<IReadOnlyList<ReconciliationRunSummary>> ListRecentAsync(
        int limit, CancellationToken cancellationToken) =>
        await dbContext.ReconciliationRuns
            .AsNoTracking()
            .OrderByDescending(run => run.StartedAt)
            .ThenByDescending(run => run.Id)
            .Take(limit)
            .Select(run => new ReconciliationRunSummary(
                run.Id,
                run.StartedAt,
                run.FinishedAt,
                run.AccountsChecked,
                run.EntriesChecked,
                run.DiscrepancyCount,
                run.TriggeredByUserId))
            .ToListAsync(cancellationToken);

    private Task<bool> TryAcquireLockAsync(CancellationToken cancellationToken) =>
        dbContext.Database
            .SqlQuery<bool>($"""
                             SELECT pg_try_advisory_xact_lock({ReconciliationLock.Key}) AS "Value"
                             """)
            .SingleAsync(cancellationToken);

    private async Task<ReconciliationReport> RunChecksAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var reconciliation = scope.ServiceProvider.GetRequiredService<IReconciliationService>();
        return await reconciliation.RunAsync(cancellationToken);
    }

    private void LogOutcome(ReconciliationRunView run)
    {
        if (run.IsClean)
        {
            logger.LogInformation(
                "Reconciliation run {RunId} clean: {Accounts} accounts, {Entries} entries",
                run.Id, run.AccountsChecked, run.EntriesChecked);
            return;
        }

        var checks = string.Join(",", run.Discrepancies.Select(discrepancy => discrepancy.Check).Distinct());
        logger.LogError(
            "Reconciliation run {RunId} found {Count} discrepancies in checks {Checks}",
            run.Id, run.Discrepancies.Count, checks);
    }

    private static ReconciliationRun ToEntity(ReconciliationReport report, Guid? triggeredByUserId) => new()
    {
        Id = Guid.CreateVersion7(),
        StartedAt = report.StartedAt,
        FinishedAt = report.FinishedAt,
        AccountsChecked = report.AccountsChecked,
        EntriesChecked = report.EntriesChecked,
        DiscrepancyCount = report.Discrepancies.Count,
        Details = JsonSerializer.Serialize(report.Discrepancies, ReconciliationJson.Options),
        TriggeredByUserId = triggeredByUserId
    };

    private static ReconciliationRunView ToView(ReconciliationRun run) => new(
        run.Id,
        run.StartedAt,
        run.FinishedAt,
        run.AccountsChecked,
        run.EntriesChecked,
        JsonSerializer.Deserialize<List<ReconciliationDiscrepancy>>(run.Details, ReconciliationJson.Options) ?? [],
        run.TriggeredByUserId);
}