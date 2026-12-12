using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WalletLedger.Domain;
using WalletLedger.Infrastructure.Identity;

namespace WalletLedger.Infrastructure.Persistence.Configurations;

public sealed class TransferConfiguration : IEntityTypeConfiguration<Transfer>
{
    private const string PendingIsUnsettled =
        "\"Status\" <> 'PendingReview' OR (\"FlagReason\" IS NOT NULL AND \"ReviewedAt\" IS NULL " +
        "AND \"ReviewedByUserId\" IS NULL AND \"SettlementLedgerTransactionId\" IS NULL)";

    private const string DecisionIsComplete =
        "\"Status\" = 'PendingReview' OR \"FlagReason\" IS NULL OR (\"ReviewedAt\" IS NOT NULL " +
        "AND \"ReviewedByUserId\" IS NOT NULL AND \"SettlementLedgerTransactionId\" IS NOT NULL)";

    private const string UnflaggedIsClean =
        "\"FlagReason\" IS NOT NULL OR (\"Status\" = 'Completed' AND \"ReviewedAt\" IS NULL " +
        "AND \"ReviewedByUserId\" IS NULL AND \"SettlementLedgerTransactionId\" IS NULL)";

    public void Configure(EntityTypeBuilder<Transfer> builder)
    {
        builder.ToTable("Transfers", table =>
        {
            table.HasCheckConstraint("CK_Transfers_PositiveAmount", "\"AmountMinorUnits\" > 0");
            table.HasCheckConstraint("CK_Transfers_DifferentAccounts", "\"SourceAccountId\" <> \"DestinationAccountId\"");
            table.HasCheckConstraint("CK_Transfers_PendingIsUnsettled", PendingIsUnsettled);
            table.HasCheckConstraint("CK_Transfers_DecisionIsComplete", DecisionIsComplete);
            table.HasCheckConstraint("CK_Transfers_UnflaggedIsClean", UnflaggedIsClean);
        });

        builder.HasKey(transfer => transfer.Id);
        builder.Property(transfer => transfer.Id).ValueGeneratedNever();
        builder.Property(transfer => transfer.Status).HasConversion<string>().HasMaxLength(32);
        builder.Property(transfer => transfer.FlagReason).HasMaxLength(Transfer.MaxReasonLength);
        builder.Property(transfer => transfer.ReviewNote).HasMaxLength(Transfer.MaxNoteLength);

        builder.Ignore(transfer => transfer.Amount);
        builder.Ignore(transfer => transfer.IsPendingReview);

        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(transfer => transfer.SourceAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(transfer => transfer.DestinationAccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<LedgerTransaction>()
            .WithOne()
            .HasForeignKey<Transfer>(transfer => transfer.LedgerTransactionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<LedgerTransaction>()
            .WithOne()
            .HasForeignKey<Transfer>(transfer => transfer.SettlementLedgerTransactionId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(transfer => transfer.ReviewedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(transfer => new { transfer.SourceAccountId, transfer.CreatedAt });
        builder.HasIndex(transfer => new { transfer.DestinationAccountId, transfer.CreatedAt });

        builder.HasIndex(transfer => transfer.CreatedAt)
            .HasDatabaseName("IX_Transfers_PendingReview")
            .HasFilter("\"Status\" = 'PendingReview'");
    }
}