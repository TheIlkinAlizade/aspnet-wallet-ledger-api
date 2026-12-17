using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Api.IntegrationTests.Infrastructure;

public sealed class Corruption : IAsyncDisposable
{
    private readonly IServiceProvider services;
    private readonly FormattableString restore;

    private Corruption(IServiceProvider services, FormattableString restore)
    {
        this.services = services;
        this.restore = restore;
    }

    public static async Task<Corruption> ApplyAsync(
        IServiceProvider services, FormattableString apply, FormattableString restore)
    {
        await ExecuteAsync(services, apply);
        return new Corruption(services, restore);
    }

    public ValueTask DisposeAsync() => new(ExecuteAsync(services, restore));

    private static async Task ExecuteAsync(IServiceProvider services, FormattableString sql)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();

        var affected = await dbContext.Database.ExecuteSqlAsync(sql);

        Assert.Equal(1, affected);
    }
}