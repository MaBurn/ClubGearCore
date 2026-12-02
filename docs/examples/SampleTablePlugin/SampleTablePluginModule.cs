using ClubGear.Plugin.Contracts;

namespace ClubGear.Plugin.SampleTable;

public sealed class SampleTablePluginModule : IPluginModule
{
    public PluginManifest Manifest => new(
        Key: "clubgear.plugin.sampletable",
        Name: "Beispieltabelle",
        Version: new Version(1, 0, 0),
        Author: "ClubGear",
        License: "MIT",
        EntryPoint: typeof(SampleTablePluginModule).FullName!,
        RequiredCoreVersion: ">=1.23.0",
        Permissions: ["sampletable.items.read", "sampletable.items.manage"],
        ExtensionPoints: ["nav.main", "page.generic"]);

    public void RegisterContributions(IPluginContributionSink sink)
    {
        sink.AddNavEntries(
        [
            new PluginNavEntry(
                Label: "Beispieltabelle",
                Icon: "bi-table",
                Route: "/plugin-pages/clubgear.plugin.sampletable/items",
                RequiredPermission: "sampletable.items.read",
                SortOrder: 900)
        ]);

        sink.AddPageProvider(new PluginPageProviderContribution(
            typeof(SampleTablePageProvider).FullName!,
            Order: 10)
        {
            PageKey = "items"
        });
    }

    public IReadOnlyList<IPluginMigration> GetMigrations()
        => [new CreateItemsTableMigration()];
}

public sealed class CreateItemsTableMigration : IPluginMigration
{
    public string MigrationId => "sampletable.001-create-items";

    public async Task ApplyAsync(
        IPluginMigrationContext context,
        CancellationToken cancellationToken = default)
    {
        var table = context.GetTableName("items");

        await context.ExecuteAsync(
            $"""
             CREATE TABLE IF NOT EXISTS {table} (
                 Id INTEGER PRIMARY KEY AUTOINCREMENT,
                 Name TEXT NOT NULL,
                 Category TEXT NOT NULL,
                 Status TEXT NOT NULL,
                 CreatedAtUtc TEXT NOT NULL
             );
             """,
            cancellationToken: cancellationToken);

        foreach (var seed in new[]
        {
            (Name: "Hammer", Category: "Werkzeug", Status: "Verfügbar"),
            (Name: "Wasserkocher", Category: "Haushalt", Status: "Im Einsatz")
        })
        {
            await context.ExecuteAsync(
                $"""
                 INSERT INTO {table} (Name, Category, Status, CreatedAtUtc)
                 SELECT @name, @category, @status, @created
                 WHERE NOT EXISTS (SELECT 1 FROM {table} WHERE Name = @name);
                 """,
                new Dictionary<string, string?>
                {
                    ["name"] = seed.Name,
                    ["category"] = seed.Category,
                    ["status"] = seed.Status,
                    ["created"] = "2026-12-02T00:00:00Z"
                },
                cancellationToken);
        }
    }
}
