using ClubGear.Data;
using ClubGear.Data.Migrations;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ClubGear.ArchitectureTests;

/// <summary>
/// Startup builds the schema with EnsureCreated, which does nothing on an existing database, plus
/// the idempotent steps in Data/Migrations that ApplicationSeeder runs. A table that reaches the
/// model any other way, such as through a generated EF migration the host never executes, exists
/// in new databases only. PluginPageColumnPreferences did exactly that: every generic plugin list
/// page failed with "no such table" on databases older than 2026-10-08.
/// </summary>
public class SchemaUpgradeCoverageTests
{
    // Tables of the first schema (2cb1d59, 2026-05-30). Every database was created with them.
    private static readonly HashSet<string> BaselineTables = new(StringComparer.Ordinal)
    {
        "AspNetRoleClaims", "AspNetRoles", "AspNetUserClaims", "AspNetUserLogins", "AspNetUserRoles",
        "AspNetUserTokens", "AspNetUsers", "AuditLogs", "Members", "NotificationRecords", "Permissions",
        "RolePermissions", "SystemEventLogs",
    };

    [Fact]
    public void Every_Table_Added_After_The_Baseline_Has_An_Idempotent_Create_Step()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        using var dbContext = CreateContext(connection);

        var upgradeSql = string.Concat(
            Directory.EnumerateFiles(GetProjectFilePath("Data", "Migrations"), "*.cs")
                .Append(GetProjectFilePath("Services", "Core", "ApplicationSeeder.cs"))
                .Select(File.ReadAllText));

        var uncovered = dbContext.Model.GetEntityTypes()
            .Select(entity => entity.GetTableName())
            .OfType<string>()
            .Distinct()
            .Where(table => !BaselineTables.Contains(table))
            .Where(table => !upgradeSql.Contains($"CREATE TABLE IF NOT EXISTS {table} ", StringComparison.Ordinal)
                && !upgradeSql.Contains($"CREATE TABLE IF NOT EXISTS {table}(", StringComparison.Ordinal)
                && !upgradeSql.Contains($"CREATE TABLE IF NOT EXISTS \"{table}\"", StringComparison.Ordinal))
            .ToList();

        Assert.True(uncovered.Count == 0,
            "Existing databases never get these tables; add an idempotent step in Data/Migrations and call it from ApplicationSeeder: "
            + string.Join(", ", uncovered));
    }

    [Fact]
    public async Task Database_Without_PluginPageColumnPreferences_Gains_A_Working_Table()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await using var dbContext = CreateContext(connection);
        await dbContext.Database.ExecuteSqlRawAsync("DROP TABLE PluginPageColumnPreferences;");

        await AddPluginPageColumnPreferences_202610080101.ApplyAsync(dbContext);
        await AddPluginPageColumnPreferences_202610080101.ApplyAsync(dbContext);
        // ApplicationSeeder runs the 2026-11-20 column step right after, as here.
        await AddPluginPageColumnOrder_202611200101.ApplyAsync(dbContext);

        dbContext.PluginPageColumnPreferences.Add(new() { UserId = "u", ModuleId = "m", PageKey = "p" });
        await dbContext.SaveChangesAsync();
        Assert.Equal(1, await dbContext.PluginPageColumnPreferences.CountAsync());

        dbContext.PluginPageColumnPreferences.Add(new() { UserId = "u", ModuleId = "m", PageKey = "p" });
        await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
    }

    [Fact]
    public async Task PluginPageColumnPreferences_Without_ColumnOrderJson_Gains_The_Column()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await using var dbContext = CreateContext(connection);
        // The table exactly as the 2026-10-08 step creates it, holding one legacy preference.
        await dbContext.Database.ExecuteSqlRawAsync("DROP TABLE PluginPageColumnPreferences;");
        await AddPluginPageColumnPreferences_202610080101.ApplyAsync(dbContext);
        await dbContext.Database.ExecuteSqlRawAsync(
            "INSERT INTO PluginPageColumnPreferences (UserId, ModuleId, PageKey, HiddenColumnsJson, UpdatedAtUtc) VALUES ('u', 'm', 'p', '[\"A\"]', '2026-10-08 00:00:00');");

        await AddPluginPageColumnOrder_202611200101.ApplyAsync(dbContext);
        await AddPluginPageColumnOrder_202611200101.ApplyAsync(dbContext);

        var legacy = await dbContext.PluginPageColumnPreferences.SingleAsync();
        Assert.Equal("[\"A\"]", legacy.HiddenColumnsJson);
        Assert.Null(legacy.ColumnOrderJson);

        legacy.ColumnOrderJson = "[\"A\",\"B\"]";
        await dbContext.SaveChangesAsync();
        dbContext.ChangeTracker.Clear();
        Assert.Equal("[\"A\",\"B\"]", (await dbContext.PluginPageColumnPreferences.SingleAsync()).ColumnOrderJson);
    }

    [Fact]
    public async Task Database_Without_MemberNotificationPreferences_Gains_A_Working_Table()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        await using var dbContext = CreateContext(connection);
        await dbContext.Database.ExecuteSqlRawAsync("DROP TABLE MemberNotificationPreferences;");
        var member = new ClubGear.Models.Member { MemberNumber = "M-1", FirstName = "A", LastName = "B" };
        dbContext.Members.Add(member);
        await dbContext.SaveChangesAsync();

        await AddPluginNotifications_202611180101.ApplyAsync(dbContext);
        await AddPluginNotifications_202611180101.ApplyAsync(dbContext);

        // The seeded e-mail baseline (NotifyViaEmail = 0) already holds ('*', '*', 'email').
        dbContext.MemberNotificationPreferences.Add(new() { MemberId = member.Id, SourceModuleId = "*", Kind = "*", Channel = "email" });
        await Assert.ThrowsAsync<DbUpdateException>(() => dbContext.SaveChangesAsync());
    }

    private static ApplicationDbContext CreateContext(SqliteConnection connection)
    {
        connection.Open();
        var dbContext = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(connection).Options);
        dbContext.Database.EnsureCreated();
        return dbContext;
    }

    private static string GetProjectFilePath(params string[] segments)
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "ClubGear.csproj")))
            {
                return Path.Combine(new[] { current.FullName }.Concat(segments).ToArray());
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Projektwurzel mit ClubGear.csproj wurde nicht gefunden.");
    }
}
