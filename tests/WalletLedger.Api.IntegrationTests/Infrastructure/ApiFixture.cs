using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Api.IntegrationTests.Infrastructure;

public class ApiFixture : IAsyncLifetime
{
    private static readonly IReadOnlyDictionary<string, string> RelaxedVelocity = new Dictionary<string, string>
    {
        ["Velocity:MaxTransfers"] = "1000",
        ["Velocity:WindowMinutes"] = "10",
        ["Velocity:MaxTotalMinorUnits:AZN"] = "1000000000000",
        ["Velocity:MaxTotalMinorUnits:USD"] = "1000000000000",
        ["Velocity:MaxTotalMinorUnits:EUR"] = "1000000000000"
    };

    private readonly PostgreSqlContainer postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private TestApiFactory? factory;

    protected virtual bool WorkerEnabled => false;

    protected virtual IReadOnlyDictionary<string, string> Settings => RelaxedVelocity;

    public IServiceProvider Services => factory!.Services;

    public HttpClient CreateClient() => factory!.CreateClient();

    public async Task InitializeAsync()
    {
        await postgres.StartAsync();
        factory = new TestApiFactory(postgres.GetConnectionString(), WorkerEnabled, Settings);
        await ApplyMigrationsAsync();
    }

    public async Task DisposeAsync()
    {
        if (factory is not null)
        {
            await factory.DisposeAsync();
        }

        await postgres.DisposeAsync();
    }

    private async Task ApplyMigrationsAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
        await dbContext.Database.MigrateAsync();
    }
}