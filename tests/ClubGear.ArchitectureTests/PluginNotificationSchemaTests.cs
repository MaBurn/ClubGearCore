using ClubGear.Data;
using ClubGear.Data.Migrations;
using ClubGear.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>CORE-04 (K-02). The idempotent upgrade step <see cref="AddPluginNotifications_202611180101"/>.</summary>
public sealed class PluginNotificationSchemaTests
{
    [Fact]
    public async Task Step_IsANoOp_WhenNotificationKindsJsonAlreadyExists()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await using var dbContext = CreateContext(connection);

        await AddPluginNotifications_202611180101.ApplyAsync(dbContext);
        await AddPluginNotifications_202611180101.ApplyAsync(dbContext);

        Assert.Equal(1, await CountColumnAsync(connection, "PluginStatusRecords", "NotificationKindsJson"));
    }

    [Fact]
    public async Task Step_AddsNotificationKindsJson_WithEmptyArrayDefault_ToAnOlderDatabase()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await using var dbContext = CreateContext(connection);

        // Rebuild the table as it was before K-02, with one installed plugin.
        await dbContext.Database.ExecuteSqlRawAsync("ALTER TABLE PluginStatusRecords DROP COLUMN NotificationKindsJson;");
        await dbContext.Database.ExecuteSqlRawAsync(
            @"INSERT INTO PluginStatusRecords (Key, DisplayName, Version, Author, License, Category, EntryPoint,
                RequiredCoreVersion, InstallSource, PackageHash, PackagePath, IsActive, PermissionsJson,
                ExtensionPointsJson, DependenciesJson, InstalledAtUtc, UpdatedAtUtc)
              VALUES ('old.plugin', 'Old', '1.0.0', 'a', 'l', 'General', 'E', '>=1.13.0', 'zip', 'H', 'P', 0,
                '[]', '[]', '[]', '2026-01-01', '2026-01-01');");
        Assert.Equal(0, await CountColumnAsync(connection, "PluginStatusRecords", "NotificationKindsJson"));

        await AddPluginNotifications_202611180101.ApplyAsync(dbContext);
        await AddPluginNotifications_202611180101.ApplyAsync(dbContext);

        var stored = await dbContext.PluginStatusRecords.AsNoTracking().SingleAsync();
        Assert.Equal("[]", stored.NotificationKindsJson);
    }

    [Fact]
    public async Task Step_AddsDeliveryColumns_AndLegacyRowsWithNullDeliveryId_CoexistUnderTheUniqueIndex()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await using var dbContext = CreateContext(connection);

        // Rebuild NotificationRecords as it was before K-02, with two delivery rows.
        await dbContext.Database.ExecuteSqlRawAsync("DROP INDEX IX_NotificationRecords_DeliveryId;");
        await dbContext.Database.ExecuteSqlRawAsync("DROP INDEX IX_NotificationRecords_SourceModuleId_CreatedAtUtc;");
        await dbContext.Database.ExecuteSqlRawAsync("ALTER TABLE NotificationRecords DROP COLUMN DeliveryId;");
        await dbContext.Database.ExecuteSqlRawAsync("ALTER TABLE NotificationRecords DROP COLUMN MessageId;");
        await dbContext.Database.ExecuteSqlRawAsync("ALTER TABLE NotificationRecords DROP COLUMN SourceModuleId;");
        await dbContext.Database.ExecuteSqlRawAsync("ALTER TABLE NotificationRecords DROP COLUMN MemberId;");
        foreach (var column in DeliveryColumns)
        {
            Assert.Equal(0, await CountColumnAsync(connection, "NotificationRecords", column));
        }

        await dbContext.Database.ExecuteSqlRawAsync(
            @"INSERT INTO NotificationRecords (CreatedAtUtc, Channel, Recipient, Subject, Body, Status)
              VALUES ('2026-01-01', 'email', 'a@example.org', 'S', 'B', 'Sent'),
                     ('2026-01-02', 'email', 'b@example.org', 'S', 'B', 'Sent');");

        await AddPluginNotifications_202611180101.ApplyAsync(dbContext);
        await AddPluginNotifications_202611180101.ApplyAsync(dbContext);

        foreach (var column in DeliveryColumns)
        {
            Assert.Equal(1, await CountColumnAsync(connection, "NotificationRecords", column));
        }

        Assert.Equal(1, await CountIndexAsync(connection, "IX_NotificationRecords_DeliveryId"));
        Assert.Equal(1, await CountIndexAsync(connection, "IX_NotificationRecords_SourceModuleId_CreatedAtUtc"));

        var legacy = await dbContext.NotificationRecords.AsNoTracking().ToListAsync();
        Assert.Equal(2, legacy.Count);
        Assert.All(legacy, row => Assert.Null(row.DeliveryId));

        // The index is unique for real ids.
        dbContext.NotificationRecords.Add(new NotificationRecord { Channel = "email", DeliveryId = "d-1" });
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();
        dbContext.NotificationRecords.Add(new NotificationRecord { Channel = "email", DeliveryId = "d-1" });
        await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
    }

    [Fact]
    public async Task Step_AddsMessagesLinkUrl_ToAnOlderDatabase_AndAReRunIsANoOp()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await using var dbContext = CreateContext(connection);

        await dbContext.Database.ExecuteSqlRawAsync("ALTER TABLE Messages DROP COLUMN LinkUrl;");
        Assert.Equal(0, await CountColumnAsync(connection, "Messages", "LinkUrl"));

        await AddPluginNotifications_202611180101.ApplyAsync(dbContext);
        await AddPluginNotifications_202611180101.ApplyAsync(dbContext);

        Assert.Equal(1, await CountColumnAsync(connection, "Messages", "LinkUrl"));
    }

    [Fact]
    public async Task Step_CreatesPreferences_AndSeedsTheEmailBaselineOnce_FromNotifyViaEmailZero()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await using var dbContext = CreateContext(connection);

        // A database from before K-02: no preference table, one opted-out and one opted-in member.
        await dbContext.Database.ExecuteSqlRawAsync("DROP TABLE MemberNotificationPreferences;");
        var optedOut = await AddMemberAsync(dbContext, notifyViaEmail: false);
        var optedIn = await AddMemberAsync(dbContext, notifyViaEmail: true);

        await AddPluginNotifications_202611180101.ApplyAsync(dbContext);

        var seeded = await dbContext.MemberNotificationPreferences.AsNoTracking().SingleAsync();
        Assert.Equal(optedOut, seeded.MemberId);
        Assert.Equal(("*", "*", "email", false), (seeded.SourceModuleId, seeded.Kind, seeded.Channel, seeded.Enabled));
        Assert.Equal(1, await CountIndexAsync(connection, "IX_MemberNotificationPreferences_MemberId_SourceModuleId_Kind_Channel"));
        Assert.Equal(1, await CountIndexAsync(connection, "IX_MemberNotificationPreferences_SourceModuleId"));

        // The member changes their mind and another flag flips; a re-run must not seed again.
        await dbContext.Database.ExecuteSqlRawAsync("UPDATE MemberNotificationPreferences SET Enabled = 1;");
        await dbContext.Database.ExecuteSqlRawAsync($"UPDATE Members SET NotifyViaEmail = 0 WHERE Id = {optedIn};");

        await AddPluginNotifications_202611180101.ApplyAsync(dbContext);

        var after = await dbContext.MemberNotificationPreferences.AsNoTracking().SingleAsync();
        Assert.Equal(optedOut, after.MemberId);
        Assert.True(after.Enabled);

        // Cascade: deleting the member deletes its preferences.
        await dbContext.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys = ON;");
        await dbContext.Database.ExecuteSqlRawAsync($"DELETE FROM Members WHERE Id = {optedOut};");
        Assert.Equal(0, await dbContext.MemberNotificationPreferences.AsNoTracking().CountAsync());
    }

    [Fact]
    public async Task Step_SeedsNothing_WhenEnsureCreatedAlreadyMadeThePreferenceTable()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await using var dbContext = CreateContext(connection);
        await AddMemberAsync(dbContext, notifyViaEmail: false);

        await AddPluginNotifications_202611180101.ApplyAsync(dbContext);

        Assert.Equal(0, await dbContext.MemberNotificationPreferences.AsNoTracking().CountAsync());
    }

    [Fact]
    public async Task RetiredNotifyFlags_StayMapped_SoMemberInsertsSucceedOnOldNotNullColumns()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await using var dbContext = CreateContext(connection);

        // EnsureCreated before K-02 made both columns NOT NULL without a default; it still does.
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT \"notnull\", dflt_value FROM pragma_table_info('Members') WHERE name IN ('NotifyViaEmail', 'NotifyViaMatrix');";
        await using (var reader = await command.ExecuteReaderAsync())
        {
            var columns = 0;
            while (await reader.ReadAsync())
            {
                columns++;
                Assert.Equal(1L, reader.GetInt64(0));
                Assert.True(reader.IsDBNull(1));
            }

            Assert.Equal(2, columns);
        }

        dbContext.Members.Add(new Member { MemberNumber = "M-1", FirstName = "A", LastName = "B" });
        await dbContext.SaveChangesAsync();
    }

    private static async Task<int> AddMemberAsync(ApplicationDbContext dbContext, bool notifyViaEmail)
    {
        var member = new Member { MemberNumber = $"M-{Guid.NewGuid():N}", FirstName = "A", LastName = "B" };
        dbContext.Members.Add(member);
        dbContext.Entry(member).Property("NotifyViaEmail").CurrentValue = notifyViaEmail;
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();
        return member.Id;
    }

    private static readonly string[] DeliveryColumns = ["DeliveryId", "MessageId", "SourceModuleId", "MemberId"];

    private static async Task<long> CountIndexAsync(SqliteConnection connection, string index)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'index' AND name = $name;";
        command.Parameters.AddWithValue("$name", index);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    private static ApplicationDbContext CreateContext(SqliteConnection connection)
    {
        connection.Open();
        var dbContext = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        dbContext.Database.EnsureCreated();
        return dbContext;
    }

    private static async Task<long> CountColumnAsync(SqliteConnection connection, string table, string column)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name = $column;";
        command.Parameters.AddWithValue("$column", column);
        return (long)(await command.ExecuteScalarAsync())!;
    }
}
