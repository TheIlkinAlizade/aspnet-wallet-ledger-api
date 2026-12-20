using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WalletLedger.Api.IntegrationTests.Infrastructure;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Api.IntegrationTests;

[Collection(ReconciliationWorkerCollection.Name)]
public sealed class ReconciliationWorkerTests(ReconciliationWorkerApiFixture fixture)
{
    [Fact]
    public async Task ScheduledWorker_RecordsACleanRunWithoutATriggeringUser()
    {
        var recorded = await Eventually.IsTrueAsync(HasScheduledRunAsync, TimeSpan.FromSeconds(40));

        Assert.True(recorded);

        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
        var run = await dbContext.ReconciliationRuns
            .AsNoTracking()
            .Where(candidate => candidate.TriggeredByUserId == null)
            .OrderBy(candidate => candidate.StartedAt)
            .FirstAsync();

        Assert.Equal(0, run.DiscrepancyCount);
        Assert.True(run.AccountsChecked >= 6);
    }

    private async Task<bool> HasScheduledRunAsync()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
        return await dbContext.ReconciliationRuns.AnyAsync(run => run.TriggeredByUserId == null);
    }
}