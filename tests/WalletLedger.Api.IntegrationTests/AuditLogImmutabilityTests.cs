using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using WalletLedger.Api.IntegrationTests.Infrastructure;
using WalletLedger.Infrastructure.Audit;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Api.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class AuditLogImmutabilityTests(ApiFixture fixture)
{
    private const string AppendOnlyState = "55000";
    private const string CheckViolationState = "23514";

    [Fact]
    public async Task Update_IsRejectedAndTheRowStaysUnchanged()
    {
        var id = await InsertAsync();

        var failure = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            $"""UPDATE "AuditLog" SET "Action" = 'Tampered' WHERE "Id" = {id}"""));

        Assert.Equal(AppendOnlyState, failure.SqlState);
        Assert.Equal("Seeded", (await ReadAsync(id))!.Action);
    }

    [Fact]
    public async Task Delete_IsRejectedAndTheRowSurvives()
    {
        var id = await InsertAsync();

        var failure = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            $"""DELETE FROM "AuditLog" WHERE "Id" = {id}"""));

        Assert.Equal(AppendOnlyState, failure.SqlState);
        Assert.NotNull(await ReadAsync(id));
    }

    [Fact]
    public async Task Truncate_IsRejectedAndTheRowSurvives()
    {
        var id = await InsertAsync();
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();

        var failure = await Assert.ThrowsAsync<PostgresException>(
            () => dbContext.Database.ExecuteSqlRawAsync("TRUNCATE TABLE \"AuditLog\""));

        Assert.Equal(AppendOnlyState, failure.SqlState);
        Assert.NotNull(await ReadAsync(id));
    }

    [Fact]
    public async Task Details_MustBeAJsonObject()
    {
        var failure = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(
            $"""
             INSERT INTO "AuditLog" ("Id", "OccurredAt", "Action", "Details")
             VALUES ({Guid.CreateVersion7()}, {DateTimeOffset.UtcNow}, 'Invalid', '[]'::jsonb)
             """));

        Assert.Equal(CheckViolationState, failure.SqlState);
        Assert.Equal("CK_AuditLog_DetailsIsObject", failure.ConstraintName);
    }

    private async Task<Guid> InsertAsync()
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
        var entry = new AuditEntry
        {
            Id = Guid.CreateVersion7(),
            OccurredAt = DateTimeOffset.UtcNow,
            Action = "Seeded"
        };

        dbContext.AuditLog.Add(entry);
        await dbContext.SaveChangesAsync();
        return entry.Id;
    }

    private async Task<AuditEntry?> ReadAsync(Guid id)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
        return await dbContext.AuditLog.AsNoTracking().FirstOrDefaultAsync(entry => entry.Id == id);
    }

    private async Task ExecuteAsync(FormattableString sql)
    {
        await using var scope = fixture.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
        await dbContext.Database.ExecuteSqlAsync(sql);
    }
}