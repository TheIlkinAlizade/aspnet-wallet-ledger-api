using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WalletLedger.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAuditLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FlagReason",
                table: "Transfers",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewNote",
                table: "Transfers",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReviewedAt",
                table: "Transfers",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReviewedByUserId",
                table: "Transfers",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SettlementLedgerTransactionId",
                table: "Transfers",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AuditLog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Action = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    EntityType = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    EntityId = table.Column<Guid>(type: "uuid", nullable: true),
                    IpAddress = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    UserAgent = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    CorrelationId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Details = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLog", x => x.Id);
                    table.CheckConstraint("CK_AuditLog_DetailsIsObject", "jsonb_typeof(\"Details\") = 'object'");
                });

            migrationBuilder.CreateTable(
                name: "IdempotencyKeys",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    RequestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ResponseStatusCode = table.Column<int>(type: "integer", nullable: false),
                    ResponseBody = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdempotencyKeys", x => new { x.UserId, x.Key });
                    table.ForeignKey(
                        name: "FK_IdempotencyKeys_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OutboxMessages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Type = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Payload = table.Column<string>(type: "jsonb", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ProcessedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Attempts = table.Column<int>(type: "integer", nullable: false),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastError = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DeadLetteredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessages", x => x.Id);
                    table.CheckConstraint("CK_OutboxMessages_NonNegativeAttempts", "\"Attempts\" >= 0");
                });

            migrationBuilder.CreateTable(
                name: "ReconciliationRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    FinishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    AccountsChecked = table.Column<int>(type: "integer", nullable: false),
                    EntriesChecked = table.Column<long>(type: "bigint", nullable: false),
                    DiscrepancyCount = table.Column<int>(type: "integer", nullable: false),
                    Details = table.Column<string>(type: "jsonb", nullable: false),
                    TriggeredByUserId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReconciliationRuns", x => x.Id);
                    table.CheckConstraint("CK_ReconciliationRuns_NonNegativeCounts", "\"AccountsChecked\" >= 0 AND \"EntriesChecked\" >= 0 AND \"DiscrepancyCount\" >= 0");
                    table.ForeignKey(
                        name: "FK_ReconciliationRuns_AspNetUsers_TriggeredByUserId",
                        column: x => x.TriggeredByUserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "StatementDays",
                columns: table => new
                {
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    GeneratedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    StatementCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StatementDays", x => x.Day);
                    table.CheckConstraint("CK_StatementDays_NonNegativeCount", "\"StatementCount\" >= 0");
                });

            migrationBuilder.CreateTable(
                name: "Statements",
                columns: table => new
                {
                    AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                    Day = table.Column<DateOnly>(type: "date", nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    OpeningMinorUnits = table.Column<long>(type: "bigint", nullable: false),
                    CreditsMinorUnits = table.Column<long>(type: "bigint", nullable: false),
                    DebitsMinorUnits = table.Column<long>(type: "bigint", nullable: false),
                    ClosingMinorUnits = table.Column<long>(type: "bigint", nullable: false),
                    EntryCount = table.Column<int>(type: "integer", nullable: false),
                    GeneratedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Statements", x => new { x.AccountId, x.Day });
                    table.CheckConstraint("CK_Statements_ClosingAddsUp", "\"ClosingMinorUnits\" = \"OpeningMinorUnits\" + \"CreditsMinorUnits\" - \"DebitsMinorUnits\"");
                    table.CheckConstraint("CK_Statements_HasEntries", "\"EntryCount\" > 0");
                    table.CheckConstraint("CK_Statements_NonNegativeFlows", "\"CreditsMinorUnits\" >= 0 AND \"DebitsMinorUnits\" >= 0");
                    table.ForeignKey(
                        name: "FK_Statements_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Statements_StatementDays_Day",
                        column: x => x.Day,
                        principalTable: "StatementDays",
                        principalColumn: "Day",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Transfers_PendingReview",
                table: "Transfers",
                column: "CreatedAt",
                filter: "\"Status\" = 'PendingReview'");

            migrationBuilder.CreateIndex(
                name: "IX_Transfers_ReviewedByUserId",
                table: "Transfers",
                column: "ReviewedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Transfers_SettlementLedgerTransactionId",
                table: "Transfers",
                column: "SettlementLedgerTransactionId",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transfers_DecisionIsComplete",
                table: "Transfers",
                sql: "\"Status\" = 'PendingReview' OR \"FlagReason\" IS NULL OR (\"ReviewedAt\" IS NOT NULL AND \"ReviewedByUserId\" IS NOT NULL AND \"SettlementLedgerTransactionId\" IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transfers_PendingIsUnsettled",
                table: "Transfers",
                sql: "\"Status\" <> 'PendingReview' OR (\"FlagReason\" IS NOT NULL AND \"ReviewedAt\" IS NULL AND \"ReviewedByUserId\" IS NULL AND \"SettlementLedgerTransactionId\" IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transfers_UnflaggedIsClean",
                table: "Transfers",
                sql: "\"FlagReason\" IS NOT NULL OR (\"Status\" = 'Completed' AND \"ReviewedAt\" IS NULL AND \"ReviewedByUserId\" IS NULL AND \"SettlementLedgerTransactionId\" IS NULL)");

            migrationBuilder.CreateIndex(
                name: "IX_LedgerEntries_AccountId_Id",
                table: "LedgerEntries",
                columns: new[] { "AccountId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLog_Action_Id",
                table: "AuditLog",
                columns: new[] { "Action", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLog_ActorUserId_Id",
                table: "AuditLog",
                columns: new[] { "ActorUserId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLog_EntityType_EntityId",
                table: "AuditLog",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_IdempotencyKeys_ExpiresAt",
                table: "IdempotencyKeys",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_Pending",
                table: "OutboxMessages",
                column: "NextAttemptAt",
                filter: "\"ProcessedAt\" IS NULL AND \"DeadLetteredAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationRuns_StartedAt",
                table: "ReconciliationRuns",
                column: "StartedAt");

            migrationBuilder.CreateIndex(
                name: "IX_ReconciliationRuns_TriggeredByUserId",
                table: "ReconciliationRuns",
                column: "TriggeredByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_Statements_Day",
                table: "Statements",
                column: "Day");

            migrationBuilder.AddForeignKey(
                name: "FK_Transfers_AspNetUsers_ReviewedByUserId",
                table: "Transfers",
                column: "ReviewedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Transfers_LedgerTransactions_SettlementLedgerTransactionId",
                table: "Transfers",
                column: "SettlementLedgerTransactionId",
                principalTable: "LedgerTransactions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Transfers_AspNetUsers_ReviewedByUserId",
                table: "Transfers");

            migrationBuilder.DropForeignKey(
                name: "FK_Transfers_LedgerTransactions_SettlementLedgerTransactionId",
                table: "Transfers");

            migrationBuilder.DropTable(
                name: "AuditLog");

            migrationBuilder.DropTable(
                name: "IdempotencyKeys");

            migrationBuilder.DropTable(
                name: "OutboxMessages");

            migrationBuilder.DropTable(
                name: "ReconciliationRuns");

            migrationBuilder.DropTable(
                name: "Statements");

            migrationBuilder.DropTable(
                name: "StatementDays");

            migrationBuilder.DropIndex(
                name: "IX_Transfers_PendingReview",
                table: "Transfers");

            migrationBuilder.DropIndex(
                name: "IX_Transfers_ReviewedByUserId",
                table: "Transfers");

            migrationBuilder.DropIndex(
                name: "IX_Transfers_SettlementLedgerTransactionId",
                table: "Transfers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transfers_DecisionIsComplete",
                table: "Transfers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transfers_PendingIsUnsettled",
                table: "Transfers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transfers_UnflaggedIsClean",
                table: "Transfers");

            migrationBuilder.DropIndex(
                name: "IX_LedgerEntries_AccountId_Id",
                table: "LedgerEntries");

            migrationBuilder.DropColumn(
                name: "FlagReason",
                table: "Transfers");

            migrationBuilder.DropColumn(
                name: "ReviewNote",
                table: "Transfers");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                table: "Transfers");

            migrationBuilder.DropColumn(
                name: "ReviewedByUserId",
                table: "Transfers");

            migrationBuilder.DropColumn(
                name: "SettlementLedgerTransactionId",
                table: "Transfers");
        }
    }
}
