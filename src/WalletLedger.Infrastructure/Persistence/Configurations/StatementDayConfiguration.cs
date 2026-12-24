using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using WalletLedger.Infrastructure.Statements;

namespace WalletLedger.Infrastructure.Persistence.Configurations;

public sealed class StatementDayConfiguration : IEntityTypeConfiguration<StatementDay>
{
    public void Configure(EntityTypeBuilder<StatementDay> builder)
    {
        builder.ToTable("StatementDays", table =>
            table.HasCheckConstraint("CK_StatementDays_NonNegativeCount", "\"StatementCount\" >= 0"));

        builder.HasKey(statementDay => statementDay.Day);
        builder.Property(statementDay => statementDay.Day).ValueGeneratedNever();
    }
}