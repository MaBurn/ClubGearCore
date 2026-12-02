# Plugin Development Quickstart

Diese Anleitung führt einen Einsteiger vom ersten Verständnis bis zum installierbaren Plugin. Für komplette Contract-Details folgen anschließend [The Plugin Contract](plugin-contract.md) und der [Plugin Authoring Guide](architecture/plugin-authoring-guide.md).

## Das wichtigste Modell

Ein Plugin ist ein separates .NET-Assembly in einem eigenen Repository. Es:

1. implementiert `IPluginModule`;
2. beschreibt sich in `plugin.json`;
3. registriert Navigationen, Seiten oder andere Contributions;
4. verwaltet plugin-eigene Tabellen über `IPluginHostContext.Persistence`;
5. wird als signiertes ZIP-Paket installiert und erst danach aktiviert.

Plugins dürfen keine Core-Namensräume wie `ClubGear.Controllers`, `ClubGear.Services`, `ClubGear.Models` oder `ApplicationDbContext` direkt verwenden. Die verbindliche Grenze ist `ClubGear.Plugin.Contracts` plus die bereitgestellten Host-Facades.

## Zusammenspiel als Ablaufdiagramm

Das Diagramm zeigt den Lebenszyklus vom Erzeugen des Projekts bis zur Laufzeit. Wichtig: Installieren
legt ein geprüftes Plugin zunächst nur inaktiv ab. Erst Aktivieren lädt das Modul, führt noch nicht
angewendete Plugin-Migrationen aus und registriert Contributions. Beim Seitenaufruf bleiben
Berechtigungsprüfung und Darstellung beim Host; der Provider liest oder ändert Plugin-Daten über die
Persistence-Fassade.

```mermaid
flowchart TD
  subgraph Dev["Entwicklung und Paket"]
    A["Entwickler"] --> B["Scaffold aus dem Tabellenbeispiel"]
    B --> C["Modul, Manifest und Contributions anpassen"]
    C --> D["Build gegen ClubGear.Plugin.Contracts"]
    D --> E["Paket erstellen und signieren"]
  end

  subgraph Install["Installation und Aktivierung"]
    F["Administrator installiert Paket"] --> G["Host prüft Paket, Manifest und Contract-Kompatibilität"]
    G --> H["Paket und Plugin-Status: installiert, inaktiv"]
    H --> I["Administrator aktiviert Plugin"]
    I --> J["Host lädt Modul und prüft Manifest und Contributions"]
    J --> K["Host ruft GetMigrations() auf"]
    K --> L["Migrationen erstellen Plugin-Tabellen mit Host-Präfix"]
    L --> M["Host speichert Migration-IDs und registriert Runtime"]
  end

  E --> F

  subgraph Runtime["Seitenaufruf und Datenzugriff"]
    N["Benutzer öffnet /plugin-pages/{moduleId}/{pageKey}"] --> O["Host löst PageKey auf und mietet Provider mit IPluginHostContext"]
    O --> P{"ListPermission erlaubt?"}
    P -->|"Nein"| Q["Host antwortet mit 403"]
    P -->|"Ja"| R["Host ruft GetPageDefinitionAsync() und GetRowsPageAsync() auf"]
    R --> S["Provider liest eigene Tabelle über context.Persistence"]
    S --> T["Host rendert die Plugin-Seite"]
    T --> U["Benutzer sendet optional einen Seitenbefehl"]
    U --> V{"ListPermission und RequiredPermission erlaubt?"}
    V -->|"Nein"| W["Host weist den Befehl ab"]
    V -->|"Ja"| X["Provider validiert und führt ExecuteCommandAsync() aus"]
    X --> Y["Plugin-Daten über Persistence ändern; Ergebnis an Host"]
    Y --> T
  end

  M --> N
```

## Lokales Beispiel

Das vollständige Tabellenbeispiel liegt unter [docs/examples/SampleTablePlugin](examples/SampleTablePlugin/README.md). Es erstellt eine plugin-eigene Tabelle, legt Startdaten an und bietet eine generische Seite mit Filter, Sortierung und einem Hinzufügen-Befehl.

```bash
dotnet restore docs/examples/SampleTablePlugin/SampleTable.Plugin.csproj
dotnet build docs/examples/SampleTablePlugin/SampleTable.Plugin.csproj --no-restore
```

Das Beispiel ist Dokumentationsquelltext und kein produktives Plugin-Untermodul. Produktive Plugins liegen in unabhängigen Git-Repositories. Niemals Plugincode als Teil des Core-Arbeitsbaums erzeugen oder committen.

## Eigenes Plugin aus dem Beispiel erstellen

Das Scaffold-Script kopiert die Beispielstruktur in ein neues Verzeichnis, benennt Projektdatei,
Namespaces und Klassen um, setzt Module-ID und Permission-Präfix und passt den relativen Verweis
auf `ClubGear.Plugin.Contracts` an. Es überschreibt keine existierenden Ordner und erstellt
absichtlich weder ein Git-Repository noch ein Core-Submodul.

```bash
scripts/create-plugin-from-sample.py ClubLibrary clubgear.plugin.clublibrary
```

Standardmäßig wird `../ClubLibrary` neben dem Core-Checkout angelegt. Einen anderen Elternordner
und einen lesbaren Anzeigenamen kannst du explizit setzen:

```bash
scripts/create-plugin-from-sample.py ClubLibrary clubgear.plugin.clublibrary \
  "$HOME/Code" --display-name "Club Library"
```

Das generierte Plugin bleibt zunächst ein Tabellenbeispiel. Prüfe danach insbesondere
`plugin.json`, Permissions, Startdaten und den Contract-Floor, erstelle im Zielordner das eigene
Git-Repository und baue das Projekt:

```bash
cd "$HOME/Code/ClubLibrary"
dotnet build ClubLibrary.Plugin.csproj
```

## Vom Beispiel zum eigenen Plugin

### 1. Projektstruktur

```text
plugin.json
Your.Plugin.csproj
YourPluginModule.cs
YourPageProvider.cs
```

Referenziere die öffentliche Contract-Assembly:

```xml
<ItemGroup>
  <ProjectReference Include="../ClubGear/Contracts/Plugin/ClubGear.Plugin.Contracts.csproj" />
</ItemGroup>
```

Für bestehende Submodule siehe [Projektbeispiel](architecture/plugin-authoring-guide.md#2-minimales-plugin-projekt); der Pfad kann je nach Repository-Layout variieren.

### 2. Manifest

Erforderlich sind `key`, `name`, `version`, `requiredCoreVersion` und `entryPoint`. `permissions` und `extensionPoints` werden ergänzt, wenn das Plugin sie verwendet.

```json
{
  "key": "clubgear.plugin.sampletable",
  "name": "Sample Table Plugin",
  "version": "1.0.0",
  "requiredCoreVersion": ">=1.23.0",
  "entryPoint": "ClubGear.Plugin.SampleTable.SampleTablePluginModule",
  "permissions": ["sampletable.items.read", "sampletable.items.manage"],
  "extensionPoints": ["nav.main", "page.generic"]
}
```

Der aktuelle Contract ist 1.23.0. Die Mindeststütze bleibt 1.13.0. Ein Plugin muss nur die niedrigste tatsächlich benötigte Contract-Version deklarieren.

### 3. Modul und Contributions

Die Klasse aus `entryPoint` implementiert `IPluginModule` und behält einen parameterlosen Konstruktor. Sie liefert die Manifestdaten und registriert Navigation und Seiten:

```csharp
sink.AddNavEntries(
[
    new PluginNavEntry(
        "Beispieltabelle",
        "bi-table",
        "/plugin-pages/clubgear.plugin.sampletable/items",
        "sampletable.items.read",
        SortOrder: 900)
]);

sink.AddPageProvider(new PluginPageProviderContribution(
    typeof(SampleTablePageProvider).FullName!)
{
    PageKey = "items"
});
```

Alle weiteren Contribution-Klassen erhalten genau einen öffentlichen Konstruktor `T(IPluginHostContext)`. Dieses Muster gilt für Seiten-Provider, Member-Provider, Admin-Panels und technische Contributions.

### 4. Plugin-Daten

Eigene Tabellen werden per Migration angelegt. Verwende immer `GetTableName("localName")`, damit der Host den verbindlichen Plugin-Präfix setzt:

```csharp
var table = context.GetTableName("items");
await context.ExecuteAsync(
    $"CREATE TABLE IF NOT EXISTS {table} (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL);");
```

Implementiere dazu `IPluginMigration` mit einer stabilen `MigrationId` und registriere die Migration über `IPluginModule.GetMigrations()`. Plugin-Migrations und Daten sind getrennt von Core-Migrations.

### 5. Generische Seite

Implementiere `IPluginPageProvider`:

- `GetPageDefinitionAsync` liefert Titel, Spalten, Befehle und Berechtigungen;
- `GetRowsAsync` oder `GetRowsPageAsync` liefert Zeilen;
- `ExecuteCommandAsync` verarbeitet Befehle und führt Validierung aus.

Der ausführliche Einstiegscode steht in [SampleTablePageProvider.cs](examples/SampleTablePlugin/SampleTablePageProvider.cs). Die vollständigen UI-Regeln stehen im [Plugin Contract](plugin-contract.md).

### 6. Berechtigungen

Sichtbarkeit ist keine Autorisierung. Deklariere getrennte Read-/Write-Rechte und prüfe Server-seitig:

```csharp
if (!await context.Permissions.HasPermissionAsync("sampletable.items.manage", ct))
{
    return new PluginCommandResult(false, "forbidden", "Keine Berechtigung.");
}
```

## Paketieren und installieren

Für ein echtes Plugin-Projekt:

```bash
dotnet build -c Release
scripts/package-plugin.sh /absolute/path/to/your-plugin
python3 scripts/generate-plugin-activation-values.py /absolute/path/to/your-plugin
```

Das Host-Paket enthält `plugin.json`, die Plugin-Assembly und benötigte Abhängigkeiten. SHA-256 und RSA-Signatur werden getrennt davon erzeugt und bei der Installation geprüft.

Installation und Aktivierung sind getrennt:

- Installation überprüft Paket, Manifest und Contract-Kompatibilität;
- Aktivierung lädt das Plugin und führt Lifecycle-/Migration-Arbeit aus;
- Deaktivierung beendet und entlässt das Plugin, löscht aber keine Daten;
- Datenlöschung ist ein eigener, expliziter Vorgang.

## Lokal prüfen

```bash
dotnet restore
dotnet build -c Release --no-restore /warnaserror
dotnet run --launch-profile http
```

Öffne in der Entwicklung `http://localhost:5007` und verwende Plugin Administration zum Prüfen von Manifest, Status und Aktivierung.

## Erste Tests

Ein Plugin sollte mindestens testen:

- Manifest und Contract-Floor;
- Migration gegen eine frische SQLite-Datenbank;
- Permission-Prüfungen;
- Lesen und Filtern von Zeilen;
- erfolgreiche Befehle und Feldvalidierung;
- Plugin-Grenzen und verbotene Core-Abhängigkeiten.

Neue nutzerseitige Features brauchen zusätzlich einen Selenium-Happy-Path und die Autorisierungsgrenze. Plugins mit ausschließlichen externen Abhängigkeiten können laut Repository-Regel manuell getestet werden; Unit-Tests bleiben erforderlich.

## Häufige Fehler

- Direkte Abhängigkeit von Core-Namespaces oder `ApplicationDbContext`.
- Parameterloser Konstruktor auf einer Contribution-Klasse statt `T(IPluginHostContext)`.
- Einträge in `plugin.json` und Code-Manifest stimmen nicht überein.
- Plugindaten werden in Core-Tabellen gespeichert.
- UI wird versteckt, aber der Handler prüft keine Permission.
- Disable oder Uninstall wird fälschlich als Datenlöschung verstanden.
- Der erforderliche Contract-Floor ist nicht höher als die tatsächlich verwendeten neuen API-Mitglieder.

## Weiterführende Dokumente

- [Plugin Authoring Guide](architecture/plugin-authoring-guide.md): ausführliche Extension-Point-Beispiele.
- [The Plugin Contract](plugin-contract.md): Contract-Versionen, Binary-Kompatibilität und Rendering-Regeln.
- [Plugin Boundary and Compliance](architecture/plugin-boundary-and-compliance.md): erlaubte und verbotene Zugriffe.
- [ADR 0001](../ADRs/0001-plugin-development-guardrails.md): Plugin/Core-Klassifizierung und Freigabeprozess.
- [ADR 0003](../ADRs/0003-plugin-submodule-hygiene.md): Submodule-Repository und URL-Regeln.
- [Beispiel-Plugin](examples/SampleTablePlugin/README.md): Quelltext und Build.
