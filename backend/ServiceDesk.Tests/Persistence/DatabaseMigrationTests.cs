using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using ServiceDesk.Domain;
using ServiceDesk.Infrastructure;
using ServiceDesk.Infrastructure.StaticData;
using ServiceDesk.Tests.Support;
using Xunit;

namespace ServiceDesk.Tests.Persistence;

[Collection(PostgresIntegrationCollection.Name)]
[Trait("Category", "PostgresIntegration")]
public sealed class DatabaseMigrationTests(PostgresApiFixture fixture)
{
    private static string Baseline(AppDbContext db) => db.Database.GetMigrations().First();

    [Fact]
    public async Task Fresh_database_seeds_descriptors_once_and_enforces_foreign_keys()
    {
        await InSchema(async db =>
        {
            await db.Database.MigrateAsync();
            await db.Database.MigrateAsync();
            var descriptors = await db.TicketStatuses.OrderBy(item => item.Id).ToListAsync();
            Assert.Equal(DescriptorData.TicketStatuses.Select(item => (item.Id, item.Code, item.Name)), descriptors.Select(item => (item.Id, item.Code, item.Name)));
            await SeedLegacyOwner(db);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO "Tickets" ("Title","Description","Category","Priority","StatusId","CreatedAt","CreatedById")
                VALUES ('Example','Help','General','Medium',1,now(),1)
                """);
            var invalid = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync("UPDATE \"Tickets\" SET \"StatusId\" = 999"));
            Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, invalid.SqlState);
            var used = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync("DELETE FROM \"TicketStatuses\" WHERE \"Id\" = 1"));
            Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, used.SqlState);
            Assert.False(db.Database.HasPendingModelChanges());
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Legacy_schema_is_adopted_without_data_loss_and_can_be_reversed(bool numericPrototype)
    {
        await InSchema(async db =>
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync(Baseline(db));
            await SeedLegacyOwner(db);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO "Tickets" ("Id","Title","Description","Category","Priority","Status","CreatedAt","CreatedById")
                VALUES (1,'First','Help','General','Medium','Open',now(),1),
                       (2,'Second','Help','General','Medium','InProgress',now(),1),
                       (3,'Third','Help','General','Medium','Resolved',now(),1);
                INSERT INTO "Messages" ("TicketId","AuthorId","Content","CreatedAt") VALUES (2,1,'Preserved conversation',now());
                """);
            // Simulate a real EnsureCreated database, which has no EF history.
            await db.Database.ExecuteSqlRawAsync("DELETE FROM \"__EFMigrationsHistory\"");
            if (numericPrototype) await db.Database.ExecuteSqlRawAsync("""
                ALTER TABLE "Tickets" ALTER COLUMN "Status" TYPE integer USING
                    CASE "Status" WHEN 'Open' THEN 1 WHEN 'InProgress' THEN 2 WHEN 'Resolved' THEN 3 END;
                ALTER TABLE "Tickets" ADD CONSTRAINT "CK_Tickets_Status" CHECK ("Status" IN (1,2,3));
                """);
            await db.Database.MigrateAsync();
            Assert.Equal(new[] { TicketStatus.Open, TicketStatus.InProgress, TicketStatus.Resolved }, await db.Tickets.OrderBy(ticket => ticket.Id).Select(ticket => ticket.StatusId).ToArrayAsync());
            Assert.Equal("Preserved conversation", await db.Messages.Select(message => message.Content).SingleAsync());
            Assert.Equal(1, await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM pg_indexes WHERE schemaname = current_schema() AND indexname = 'IX_Tickets_StatusId_AssignedToId'").SingleAsync());
            await migrator.MigrateAsync(Baseline(db));
            Assert.Equal(new[] { "Open", "InProgress", "Resolved" }, await db.Database.SqlQueryRaw<string>("SELECT \"Status\" AS \"Value\" FROM \"Tickets\" ORDER BY \"Id\"").ToArrayAsync());
            Assert.Equal(1, await db.Messages.CountAsync());
            await db.Database.MigrateAsync();
            Assert.Equal(3, await db.TicketStatuses.CountAsync());
        });
    }

    [Fact]
    public async Task Unknown_legacy_values_abort_the_migration_transaction()
    {
        await InSchema(async db =>
        {
            await db.GetService<IMigrator>().MigrateAsync(Baseline(db));
            await SeedLegacyOwner(db);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO "Tickets" ("Title","Description","Category","Priority","Status","CreatedAt","CreatedById")
                VALUES ('Unknown','Help','General','Medium','Unknown',now(),1)
                """);
            var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.MigrateAsync());
            Assert.Contains("Unknown legacy ticket status", error.MessageText);
            Assert.Equal("Unknown", await db.Database.SqlQueryRaw<string>("SELECT \"Status\" AS \"Value\" FROM \"Tickets\"").SingleAsync());
            Assert.Single(await db.Database.GetAppliedMigrationsAsync());
            Assert.Null(await db.Database.SqlQueryRaw<string?>("SELECT to_regclass('\"TicketStatuses\"')::text AS \"Value\"").SingleAsync());
        });
    }

    private static Task<int> SeedLegacyOwner(AppDbContext db) => db.Database.ExecuteSqlRawAsync("""
        INSERT INTO "Users" ("Id","Name","Email","PasswordHash","Role","SupportCredits")
        VALUES (1,'Demo','demo@example.com','test-only','Client',3)
        """);

    private async Task InSchema(Func<AppDbContext, Task> test)
    {
        var schema = "migration_" + Guid.NewGuid().ToString("N");
        await using var admin = new NpgsqlConnection(fixture.ConnectionString);
        await admin.OpenAsync();
        await new NpgsqlCommand($"CREATE SCHEMA {schema}", admin).ExecuteNonQueryAsync();
        var connection = new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { SearchPath = schema }.ConnectionString;
        try
        {
            await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
            await test(db);
        }
        finally { await new NpgsqlCommand($"DROP SCHEMA {schema} CASCADE", admin).ExecuteNonQueryAsync(); }
    }
}
