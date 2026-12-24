using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using WalletLedger.Application.Outbox;

namespace WalletLedger.Api.IntegrationTests.Infrastructure;

internal sealed class TestApiFactory(
    string connectionString,
    bool workerEnabled,
    IReadOnlyDictionary<string, string> settings) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Wallet", connectionString);
        builder.UseSetting("Jwt:Issuer", "wallet-ledger-tests");
        builder.UseSetting("Jwt:Audience", "wallet-ledger-tests");
        builder.UseSetting("Jwt:SigningKey", Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)));
        builder.UseSetting("Outbox:WorkerEnabled", workerEnabled ? "true" : "false");
        builder.UseSetting("Outbox:PollIntervalSeconds", "1");
        builder.UseSetting("Reconciliation:WorkerEnabled", "false");
        builder.UseSetting("Statements:WorkerEnabled", "false");
        
        foreach (var (key, value) in settings)
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<HandlerProbe>();
            services.AddSingleton<HandlerGate>();
            services.AddScoped<IOutboxHandler, ProbeHandler>();
            services.AddScoped<IOutboxHandler, FailingHandler>();
            services.AddScoped<IOutboxHandler, BlockingHandler>();
        });
    }
}