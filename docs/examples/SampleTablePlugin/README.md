# Beispiel: Sample Table Plugin

Dieses Beispiel zeigt ein kleines ClubGear-Plugin mit:

- einer eigenen, per Migration erzeugten Plugin-Tabelle;
- initialen Beispieldaten;
- einem Eintrag in der Hauptnavigation;
- einer generischen Plugin-Seite mit Tabelle, Filter, Sortierung und Paging;
- einem berechtigungsgeprüften `Eintrag hinzufügen`-Befehl.

Das Projekt liegt unter `docs/examples/` und ist kein Git-Untermodul. Als eigenständiges
Plugin gehört der Quellordner in ein separates Git-Repository.

## Build

```bash
dotnet build docs/examples/SampleTablePlugin/SampleTable.Plugin.csproj
```

Die Migration erstellt die Tabelle über `IPluginDataStore.GetTableName("items")`, damit der
Host den vorgeschriebenen Plugin-Präfix verwendet. Initial werden Hammer und Wasserkocher
über idempotente `INSERT ... WHERE NOT EXISTS`-Abfragen angelegt.

Der `SampleTablePageProvider` liest und filtert Zeilen über `IPluginHostContext.Persistence`,
definiert Status-Badges und validiert sowie prüft Berechtigungen beim Hinzufügen.

Das Plugin verlangt Contract `>=1.23.0` und deklariert:

- `sampletable.items.read`
- `sampletable.items.manage`
