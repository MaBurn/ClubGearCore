using ClubGear.Plugin.Contracts;

namespace ClubGear.Plugin.SampleTable;

public sealed class SampleTablePageProvider : IPluginPageProvider
{
    public SampleTablePageProvider(IPluginHostContext hostContext)
    {
        HostContext = hostContext;
    }

    public IPluginHostContext HostContext { get; }

    public Task<PluginPageDefinition> GetPageDefinitionAsync(
        IPluginHostContext context,
        CancellationToken ct = default)
    {
        var columns = new[]
        {
            new PluginPageColumn("Id", "ID") { Sortable = true, Locked = true },
            new PluginPageColumn("Name", "Name") { Sortable = true },
            new PluginPageColumn("Category", "Kategorie") { Sortable = true },
            new PluginPageColumn("Status", "Status")
            {
                Sortable = true,
                StatusBadges = new Dictionary<string, PluginBadgeTone>
                {
                    ["Verfügbar"] = PluginBadgeTone.Success,
                    ["Im Einsatz"] = PluginBadgeTone.Warning
                }
            },
            new PluginPageColumn("CreatedAtUtc", "Erstellt")
            {
                Sortable = true,
                IsDateColumn = true
            }
        };

        var commands = new[]
        {
            new PluginPageCommand(
                Key: "item.add",
                Label: "Eintrag hinzufügen",
                Icon: "bi-plus-circle",
                RequiredPermission: "sampletable.items.manage",
                Schema:
                [
                    new PluginFieldSchema("Name", "Name", Required: true, Order: 10),
                    new PluginFieldSchema("Category", "Kategorie", Required: true, Order: 20),
                    new PluginFieldSchema(
                        "Status",
                        "Status",
                        PluginSchemaFieldType.Select,
                        Required: true,
                        Order: 30,
                        Options:
                        [
                            new PluginFieldSchemaOption("Verfügbar", "Verfügbar"),
                            new PluginFieldSchemaOption("Im Einsatz", "Im Einsatz")
                        ])
                    {
                        Searchable = true
                    }
                ],
                RequiresEntityKey: false)
        };

        return Task.FromResult(new PluginPageDefinition(
            PageKey: "items",
            Title: "Beispieltabelle",
            EntityKeyColumn: "Id",
            Columns: columns,
            Commands: commands,
            ListPermission: "sampletable.items.read",
            FilterPlaceholder: "Name oder Kategorie suchen")
        {
            DefaultPageSize = 25
        });
    }

    public async Task<IReadOnlyList<IReadOnlyDictionary<string, string?>>> GetRowsAsync(
        IPluginHostContext context,
        string? filterValue,
        string? entityKey,
        CancellationToken ct = default)
    {
        var table = context.Persistence.GetTableName("items");
        var parameters = new Dictionary<string, string?>();
        var where = string.Empty;

        if (!string.IsNullOrWhiteSpace(entityKey))
        {
            where = " WHERE Id = @entity";
            parameters["entity"] = entityKey;
        }
        else if (!string.IsNullOrWhiteSpace(filterValue))
        {
            where = " WHERE Name LIKE @filter OR Category LIKE @filter";
            parameters["filter"] = $"%{filterValue.Trim()}%";
        }

        var rows = await context.Persistence.QueryAsync(
            $"SELECT Id, Name, Category, Status, CreatedAtUtc FROM {table}{where} ORDER BY Id;",
            parameters,
            ct);

        return rows.Select(row =>
            (IReadOnlyDictionary<string, string?>)new Dictionary<string, string?>(row.Values)
        ).ToArray();
    }

    public async Task<PluginCommandResult> ExecuteCommandAsync(
        IPluginHostContext context,
        string commandKey,
        string? entityKey,
        IReadOnlyDictionary<string, string> arguments,
        CancellationToken ct = default)
    {
        if (!string.Equals(commandKey, "item.add", StringComparison.Ordinal))
        {
            return new PluginCommandResult(false, "unknown-command", "Unbekannter Befehl.");
        }

        if (!await context.Permissions.HasPermissionAsync("sampletable.items.manage", ct))
        {
            return new PluginCommandResult(false, "forbidden", "Keine Berechtigung.");
        }

        var name = arguments.GetValueOrDefault("Name")?.Trim();
        var category = arguments.GetValueOrDefault("Category")?.Trim();
        var status = arguments.GetValueOrDefault("Status")?.Trim();

        var errors = new List<PluginFieldError>();
        if (string.IsNullOrWhiteSpace(name))
        {
            errors.Add(new PluginFieldError("Name", "Bitte einen Namen eingeben."));
        }
        if (string.IsNullOrWhiteSpace(category))
        {
            errors.Add(new PluginFieldError("Category", "Bitte eine Kategorie eingeben."));
        }
        if (status is not ("Verfügbar" or "Im Einsatz"))
        {
            errors.Add(new PluginFieldError("Status", "Bitte einen gültigen Status wählen."));
        }
        if (errors.Count > 0)
        {
            return new PluginCommandResult(false, "validation", "Bitte Eingaben prüfen.", errors);
        }

        var table = context.Persistence.GetTableName("items");
        await context.Persistence.ExecuteAsync(
            $"INSERT INTO {table} (Name, Category, Status, CreatedAtUtc) VALUES (@name, @category, @status, @created);",
            new Dictionary<string, string?>
            {
                ["name"] = name,
                ["category"] = category,
                ["status"] = status,
                ["created"] = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'")
            },
            ct);

        return new PluginCommandResult(true, "ok", "Eintrag hinzugefügt.");
    }
}
