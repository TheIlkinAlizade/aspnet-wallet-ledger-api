using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Api.IntegrationTests.Infrastructure;

public static class OutboxProbe
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public static async Task<List<TEvent>> ReadAsync<TEvent>(IServiceProvider services, string type)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();

        var payloads = await dbContext.OutboxMessages
            .AsNoTracking()
            .Where(message => message.Type == type)
            .Select(message => message.Payload)
            .ToListAsync();

        return payloads.Select(payload => JsonSerializer.Deserialize<TEvent>(payload, SerializerOptions)!).ToList();
    }
}