using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WalletLedger.Application.Accounts;
using WalletLedger.Application.Auth;
using WalletLedger.Application.Idempotency;
using WalletLedger.Application.Ledger;
using WalletLedger.Application.Outbox;
using WalletLedger.Application.Transfers;
using WalletLedger.Application.Review;
using WalletLedger.Application.Reconciliation;
using WalletLedger.Application.History;
using WalletLedger.Application.Statements;
using WalletLedger.Infrastructure.Statements;
using WalletLedger.Infrastructure.History;
using WalletLedger.Infrastructure.Review;
using WalletLedger.Infrastructure.Reconciliation;
using WalletLedger.Infrastructure.Accounts;
using WalletLedger.Infrastructure.Identity;
using WalletLedger.Infrastructure.Idempotency;
using WalletLedger.Infrastructure.Ledger;
using WalletLedger.Infrastructure.Outbox;
using WalletLedger.Infrastructure.Outbox.Handlers;
using WalletLedger.Infrastructure.Persistence;
using WalletLedger.Infrastructure.Transfers;
using WalletLedger.Infrastructure.Velocity;


namespace WalletLedger.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Wallet")
            ?? throw new InvalidOperationException("ConnectionStrings:Wallet is not configured.");

        services.AddDbContext<WalletDbContext>(options => options.UseNpgsql(connectionString));
        services.AddSingleton(TimeProvider.System);

        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddIdentityCore<ApplicationUser>(ConfigureIdentity)
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<WalletDbContext>();

        services.AddSingleton<TokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IAccountService, AccountService>();
        services.AddScoped<IHistoryService, HistoryService>();
        services.AddScoped<IMoneyMovementService, MoneyMovementService>();
        services.AddScoped<ITransferService, TransferService>();
        services.AddScoped<ITransferReviewService, TransferReviewService>();
        services.AddScoped<IReconciliationService, ReconciliationService>();
                
        services.AddScoped<IReconciliationRunService, ReconciliationRunService>();

        services.AddOptions<ReconciliationOptions>()
            .BindConfiguration(ReconciliationOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        if (configuration.GetValue(ReconciliationOptions.WorkerEnabledKey, true))
        {
            services.AddHostedService<ReconciliationWorker>();
        }
        
        services.AddScoped<IStatementGenerator, StatementGenerator>();
        services.AddScoped<IStatementService, StatementService>();

        services.AddOptions<StatementOptions>()
            .BindConfiguration(StatementOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        if (configuration.GetValue(StatementOptions.WorkerEnabledKey, true))
        {
            services.AddHostedService<StatementWorker>();
        }

        services.AddScoped<IIdempotencyService, IdempotencyService>();

        services.AddOptions<OutboxOptions>()
            .BindConfiguration(OutboxOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddScoped<IOutboxHandler, TransferCompletedHandler>();
        services.AddScoped<IOutboxHandler, TransferFlaggedHandler>();
        services.AddScoped<IOutboxHandler, TransferRejectedHandler>();

        services.AddOptions<VelocityOptions>()
            .BindConfiguration(VelocityOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        
        services.AddScoped<IOutboxProcessor, OutboxProcessor>();

        if (configuration.GetValue(OutboxOptions.WorkerEnabledKey, true))
        {
            services.AddHostedService<OutboxWorker>();
        }

        return services;
    }

    private static void ConfigureIdentity(IdentityOptions options)
    {
        options.User.RequireUniqueEmail = true;

        options.Password.RequiredLength = 10;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = false;

        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    }
}