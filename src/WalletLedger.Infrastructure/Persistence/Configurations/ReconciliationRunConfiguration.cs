using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WalletLedger.Infrastructure.Identity;
using WalletLedger.Infrastructure.Reconciliation;

namespace WalletLedger.Infrastructure.Persistence.Configurations;

public sealed class ReconciliationRunConfiguration : IEntityTypeConfiguration<ReconciliationRun>
{
    public void Configure(EntityTypeBuilder<ReconciliationRun> builder)
    {
        builder.ToTable("ReconciliationRuns", table => table.HasCheckConstraint(
            "CK_ReconciliationRuns_NonNegativeCounts",
            "\"AccountsChecked\" >= 0 AND \"EntriesChecked\" >= 0 AND \"DiscrepancyCount\" >= 0"));

        builder.HasKey(run => run.Id);
        builder.Property(run => run.Id).ValueGeneratedNever();
        builder.Property(run => run.Details).HasColumnType("jsonb").IsRequired();

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(run => run.TriggeredByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(run => run.StartedAt);
    }
}