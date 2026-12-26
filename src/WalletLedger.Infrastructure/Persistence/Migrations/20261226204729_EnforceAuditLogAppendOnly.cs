using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WalletLedger.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EnforceAuditLogAppendOnly : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE FUNCTION audit_log_forbid_change() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'AuditLog is append-only' USING ERRCODE = '55000';
                END;
                $$;
                """);

            migrationBuilder.Sql("""
                CREATE TRIGGER trg_audit_log_no_update_delete
                BEFORE UPDATE OR DELETE ON "AuditLog"
                FOR EACH ROW EXECUTE FUNCTION audit_log_forbid_change();
                """);

            migrationBuilder.Sql("""
                CREATE TRIGGER trg_audit_log_no_truncate
                BEFORE TRUNCATE ON "AuditLog"
                FOR EACH STATEMENT EXECUTE FUNCTION audit_log_forbid_change();
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""DROP TRIGGER trg_audit_log_no_truncate ON "AuditLog";""");
            migrationBuilder.Sql("""DROP TRIGGER trg_audit_log_no_update_delete ON "AuditLog";""");
            migrationBuilder.Sql("DROP FUNCTION audit_log_forbid_change();");
        }
    }
}
