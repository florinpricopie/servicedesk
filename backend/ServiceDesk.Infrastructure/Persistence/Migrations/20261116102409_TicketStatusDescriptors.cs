using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ServiceDesk.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class TicketStatusDescriptors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TicketStatuses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    Code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketStatuses", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "TicketStatuses",
                columns: new[] { "Id", "Code", "Name" },
                values: new object[,]
                {
                    { 1, "Open", "Open" },
                    { 2, "InProgress", "In progress" },
                    { 3, "Resolved", "Resolved" }
                });

            // One-time conversion belongs to this migration, not API startup.
            // Also accepts the integer Status column from the unshipped 5L prototype.
            migrationBuilder.Sql("""
                LOCK TABLE "Tickets" IN ACCESS EXCLUSIVE MODE;
                DO $$
                DECLARE kind text;
                BEGIN
                    SELECT data_type INTO kind FROM information_schema.columns
                    WHERE table_schema = current_schema() AND table_name = 'Tickets' AND column_name = 'Status';
                    IF kind IN ('text', 'character varying') THEN
                        IF EXISTS (SELECT 1 FROM "Tickets" WHERE "Status" IS NULL OR "Status" NOT IN ('Open','InProgress','Resolved')) THEN
                            RAISE EXCEPTION 'Unknown legacy ticket status: migration aborted';
                        END IF;
                    ELSIF kind = 'integer' THEN
                        IF EXISTS (SELECT 1 FROM "Tickets" WHERE "Status" IS NULL OR "Status" NOT IN (1,2,3)) THEN
                            RAISE EXCEPTION 'Unknown ticket status ID: migration aborted';
                        END IF;
                    ELSE
                        RAISE EXCEPTION 'Unsupported legacy ticket status column type: %', kind;
                    END IF;
                END $$;
                ALTER TABLE "Tickets" DROP CONSTRAINT IF EXISTS "CK_Tickets_Status";
                ALTER TABLE "Tickets" ALTER COLUMN "Status" DROP DEFAULT;
                ALTER TABLE "Tickets" ALTER COLUMN "Status" TYPE integer USING
                    CASE "Status"::text WHEN 'Open' THEN 1 WHEN 'InProgress' THEN 2 WHEN 'Resolved' THEN 3
                                        WHEN '1' THEN 1 WHEN '2' THEN 2 WHEN '3' THEN 3 END;
                """);
            migrationBuilder.RenameColumn(name: "Status", table: "Tickets", newName: "StatusId");
            migrationBuilder.RenameIndex(name: "IX_Tickets_Status_AssignedToId", table: "Tickets", newName: "IX_Tickets_StatusId_AssignedToId");

            migrationBuilder.CreateIndex(
                name: "IX_TicketStatuses_Code",
                table: "TicketStatuses",
                column: "Code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Tickets_TicketStatuses_StatusId",
                table: "Tickets",
                column: "StatusId",
                principalTable: "TicketStatuses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Tickets_TicketStatuses_StatusId",
                table: "Tickets");

            migrationBuilder.Sql("""
                LOCK TABLE "Tickets" IN ACCESS EXCLUSIVE MODE;
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM "Tickets" WHERE "StatusId" NOT IN (1,2,3) OR "StatusId" IS NULL) THEN
                        RAISE EXCEPTION 'Unknown ticket status ID: rollback aborted';
                    END IF;
                END $$;
                ALTER TABLE "Tickets" ALTER COLUMN "StatusId" TYPE text USING
                    CASE "StatusId" WHEN 1 THEN 'Open' WHEN 2 THEN 'InProgress' WHEN 3 THEN 'Resolved' END;
                """);
            migrationBuilder.RenameColumn(name: "StatusId", table: "Tickets", newName: "Status");
            migrationBuilder.RenameIndex(name: "IX_Tickets_StatusId_AssignedToId", table: "Tickets", newName: "IX_Tickets_Status_AssignedToId");
            migrationBuilder.DropTable(name: "TicketStatuses");
        }
    }
}
