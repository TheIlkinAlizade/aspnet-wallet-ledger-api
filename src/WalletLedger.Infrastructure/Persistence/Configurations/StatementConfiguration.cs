using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WalletLedger.Domain;
using WalletLedger.Infrastructure.Statements;

namespace WalletLedger.Infrastructure.Persistence.Configurations;

public sealed class StatementConfiguration : IEntityTypeConfiguration<Statement>
{
    public void Configure(EntityTypeBuilder<Statement> builder)
    {
        builder.ToTable("Statements", table =>
        {
            table.HasCheckConstraint(
                "CK_Statements_ClosingAddsUp",
                "\"ClosingMinorUnits\" = \"OpeningMinorUnits\" + \"CreditsMinorUnits\" - \"DebitsMinorUnits\"");
            table.HasCheckConstraint(
                "CK_Statements_NonNegativeFlows",
                "\"CreditsMinorUnits\" >= 0 AND \"DebitsMinorUnits\" >= 0");
            table.HasCheckConstraint("CK_Statements_HasEntries", "\"EntryCount\" > 0");
        });

        builder.HasKey(statement => new { statement.AccountId, statement.Day });

        builder.HasOne<Account>()
            .WithMany()
            .HasForeignKey(statement => statement.AccountId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<StatementDay>()
            .WithMany()
            .HasForeignKey(statement => statement.Day)
            .OnDelete(DeleteBehavior.Restrict);
    }
}