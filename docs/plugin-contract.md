# The Plugin Contract

`Contracts/Plugin` is a separate assembly with its own SemVer, declared in
`Contracts/Plugin/ContractVersion.cs`. It is unrelated to the core's CalVer in `ClubGear.csproj` —
do not sync the two.

```csharp
ContractVersion.Current           // what this host implements
ContractVersion.MinimumSupported  // the oldest plugin build this host still loads
```

A plugin records the contract version it was built against in its manifest. The host compares the
two on load: a plugin newer in major version than the host is rejected, a plugin older than
`MinimumSupported` is rejected, anything in between loads.

## What "additive" means here, and why it matters

Plugins are distributed as compiled, signed packages. They are **not** recompiled when the core
changes. A contract change is therefore only safe if already-compiled plugin assemblies keep
resolving every member they reference at runtime.

That rules out some things that look harmless in source:

| Change | Source-compatible | Binary-compatible |
|---|---|---|
| New interface member **with** a default implementation | yes | yes |
| New interface member without one | no | no |
| New `init`-only property on a record | yes | yes |
| New parameter on a record's primary constructor, even with a default value | yes | **no** |
| Reordering constructor parameters | no | no |
| Removing or renaming anything | no | no |

The fourth row is the trap. Adding an optional parameter to a positional record changes the
constructor arity, and a plugin compiled against the old arity fails at load time with a
`MissingMethodException`. Add an init-only property instead.

`MinimumSupported` moves only when an old shape is actually **removed**. Adding never moves it.

## Host rendering rules (CORE-31)

These are host behaviour, not contract shape, so they carry no contract version. They apply from
core 2026.11.x.

**Plugin HTML is sanitised.** `MemberEditTabSlot.Content` and `SelfServiceProfileSection.HtmlBody`
pass a strict allowlist (`Services/Core/PluginHtml.cs`) before any view renders them.

- Text, layout, tables, lists, links (http/https/mailto/relative), images and form controls survive,
  together with `class`, `id`, `data-*` and `aria-*`.
- `<script>` (including `type="application/json"`), `<style>`, frames, `on*` attributes, `style`
  attributes and `javascript:`/`data:` URLs are removed.
- A plugin that needs behaviour uses host-rendered surfaces: member actions with schemas, generic
  plugin pages, admin panels.
- **Edit tabs have no form controls.** `MemberEditTabSlot.Content` renders inside the host's member
  edit form, so `form`, `input`, `select`, `option`, `textarea`, `datalist` and `output` are
  removed there. `<button>` stays, forced to `type="button"` and without `name`/`value`, for host
  action buttons (`data-plugin-member-action`). A button inside plugin content always acts for the
  plugin that rendered the tab. Form controls are allowed only in self-service sections.
- **Ids are prefixed.** Every `id` becomes `plugin-content-<id>`, together with the attributes that
  reference ids (`for`, `list`, `aria-labelledby`/`-describedby`/…, `href="#…"`). References within
  plugin markup keep working; plugin markup cannot shadow host elements.
- **Host-reserved attributes are removed:** `data-selfservice-*`, `data-module-id`, `data-host-*`,
  `data-plugin-content-*`, `data-plugin-action-endpoint`, `data-plugin-module-id` and
  `data-plugin-member-id`. For an action button inside plugin content, the host takes the module,
  the member and the endpoint from its own wrapper around the content. A plugin button therefore
  sets only `data-plugin-member-action`, `data-plugin-action-key` and optionally
  `-schema`/`-arguments`/`-label`/`-confirm`.

**Encoding stays the plugin's job.** Sanitising removes active content, but it cannot tell a value
a member typed from markup the plugin meant. HTML-encode every user- or database-derived value you
interpolate.

**Host-handled self-service forms.** Inside a self-service section, the host submits
`<form data-action-key="KEY">` as JSON
`{ moduleId, actionKey: KEY, arguments: { <input name>: <value> } }` to
`POST /api/self-service/plugin-self-service-actions`. That ends up in the provider's
`ExecuteSelfServiceActionAsync`.

- On success the host shows the result message and reloads.
- `PluginFieldError.FieldKey` must equal an input `name` for the error to appear next to that input.
- No plugin script is needed.

**Navigation routes must be app-relative.** A `PluginNavEntry.Route` that does not start with a
single `/` is not shown.

## Page rows: reserved row keys

A row returned by a page provider maps column keys to cell text. A few keys are reserved: they
are not columns and are never rendered as cells. From 1.20.0 their names are constants in
`PluginPageRowKeys`; the values are stable (CORE-48), so a plugin that still sends the literal
strings keeps working.

- **`AvailableCommands`** — the comma-separated keys of the row commands (`RequiresEntityKey`)
  offered for this row. Keys are trimmed and compared ignoring case.
  - A missing key or a `null` value means every row command.
  - An empty or whitespace value means **no** row command, but only for a plugin whose manifest
    declares `requiredCoreVersion` `>=1.20.0`. For a plugin that declares less, the host keeps the
    old meaning, every row command, so a shipped plugin renders exactly as before.
  - The list only narrows what the row offers. A command the member lacks the
    `RequiredPermission` for is never shown, whatever the row says (see 1.20.0).
- **`CommandArguments`** — a JSON object of preset arguments the host sends with this row's
  commands. From 1.20.0 they also prefill the command form's fields with a matching key and fill
  the `{Key}` placeholders of its confirmation (see "Page commands: confirmation and prefill").
- **`GroupTitle`** — a non-empty value starts a new table titled with it. The group holds that
  row and every following row up to the next row with a `GroupTitle` (grouping by adjacency).
  Sorting and paging stay global.
- **`GroupKey`** (1.20.0) — a stable group id, for example `clubaccount:12`. Rows with the same key
  form one group; the first row of each key is the group's **header row**. Without a
  `GroupLayout` the header row renders as today's styled first data row (its `GroupTitle`, if any,
  titles the table); with a `GroupLayout` it feeds the group's card header instead and is not a
  data row. As soon as any row carries a `GroupKey`, `GroupTitle` adjacency no longer applies.
  - **Sorting.** `PluginPageRows.SortAndPageInMemory` keeps the groups in first-appearance order
    and each header row on top, and sorts only the rows below it. A row without a `GroupKey` is
    its own group and keeps its place.
  - **Overriding providers.** A provider that overrides `GetRowsPageAsync` must return each group
    contiguously, header row first; the host groups contiguous runs and does not reorder.
- **`DisabledCommands`** (1.20.0) — a JSON object `{ "commandKey": "reason" }`. The command is
  shown disabled with the reason as visible text (row button, or group dropdown entry on a header
  row). Invalid JSON is ignored, non-string values are ignored, and a reason is cut at 200
  characters and HTML-encoded by the host.
  - **Display only.** A disabled command can still be posted by hand: the plugin must reject it in
    `ExecuteCommandAsync` itself.
  - **Precedence.** A command the member lacks the permission for is hidden; a command missing
    from `AvailableCommands` is hidden; only then can it be disabled.
- **`GroupDepth`** (1.23.0) — on a group's header row: how deep the group sits in the plugin's
  hierarchy, a non-negative integer (`0` = top level). With a `GroupLayout` the host indents the
  group's card by it and marks it with a rule on the left, capped at three levels (smaller steps on
  narrow screens, no sideways scrolling). A missing, negative or non-numeric value means `0`. Layout
  only: return the groups in tree order (parent before its children); the host does not reorder.

## Grouped tables: `GroupLayout`

`PluginPageDefinition.GroupLayout` (1.20.0, `PluginPageGroupLayout?`, default `null`) turns every
`GroupKey` group into a card:

- **Card header.** The header row's `GroupTitle` on the left, followed by the `HeaderFields` as
  label/value pairs (rendered like list cells: text, icon or file column; empty values are
  skipped). On the right, an "Aktionen" dropdown (`dropdown-menu-end`, accessible name
  "Aktionen für {GroupTitle}") lists the `GroupCommandKeys`.
- **Group dropdown entries** run with the header row's entity key and `CommandArguments`. They
  are filtered by the member's permissions and by the header row's `AvailableCommands`, and shown
  disabled by the header row's `DisabledCommands`. Without any entry, no dropdown is shown.
- **One surface per command.** Commands named in `GroupCommandKeys` or `InlineCreateCommandKey`
  are not also rendered as page-header or row buttons.
- **Empty group.** A group that has only its header row shows `EmptyGroupText`, or
  "Keine Einträge vorhanden." when it is `null`.
- **Not paged.** The host never pages a `GroupLayout` page, so no group is split across pages
  (it ignores `DefaultPageSize` and the `size` query). A very large page needs a provider-side
  `GetRowsPageAsync` override.
- **Inline create row.** `InlineCreateCommandKey` names a declared command with a schema. Each
  group's table ends in a `<tfoot>` row: every field with `PluginFieldSchema.ColumnKey` (1.20.0,
  `string?`) is a compact control in the cell of that column (its accessible name is the column
  label), and the actions cell holds a submit button with the command's label. Enter submits.
  - The group context is the header row's `CommandArguments`: they are sent as preset arguments
    and prefill the fields (same rule as the modal, see "Page commands: confirmation and
    prefill"). The entity key is sent only when the command `RequiresEntityKey`, and then it is
    the header row's.
  - The command runs through the normal command endpoint, with the same permission checks and
    `Confirmation` dialog. Field errors show in their cells and the input stays. After success
    the page reloads with the result message, the row is empty again and focus returns to the
    first control of that group's inline row.
  - Columns that host an inline field stay visible in the group, also when the group has no data
    rows. An empty group then shows a table with `EmptyGroupText` and the inline row.
  - Shown only when the member holds the command's `RequiredPermission` and the header row's
    `AvailableCommands` offer it.
  - **Fallback.** If a field has no `ColumnKey`, names an undeclared column or a column the member
    does not show (`DefaultVisible = false` or hidden in the picker), or is a `File` field, the
    group shows a "+ {Label}" button instead that opens the prefilled modal. If the header row's
    `DisabledCommands` names the command, the button is disabled and shows the reason.
- Rows without a `GroupKey` and pages that only set `GroupTitle` render as before.

```csharp
new PluginPageDefinition("accounts", "Konten", "id", columns, commands, "finance.read", null)
{
    GroupLayout = new PluginPageGroupLayout
    {
        HeaderFields = [new PluginPageColumn("iban", "IBAN"), new PluginPageColumn("saldo", "Saldo")],
        GroupCommandKeys = ["account.edit", "account.delete"],
        InlineCreateCommandKey = "booking.create",
        EmptyGroupText = "Noch keine Buchungen."
    }
};
// booking.create schema: new PluginFieldSchema("valuta", "Valuta", PluginSchemaFieldType.Date) { ColumnKey = "datum" },
//                        new PluginFieldSchema("betrag", "Betrag", PluginSchemaFieldType.Number) { ColumnKey = "betrag" }
// rows: { GroupKey = "clubaccount:12", GroupTitle = "Kasse", iban = "…", saldo = "…",
//         DisabledCommands = "{\"account.delete\":\"Das Konto hat Buchungen.\"}" }, then its bookings
```

## Page commands: confirmation and prefill

- **Confirmation.** `PluginPageCommand.Confirmation` (1.20.0, `PluginCommandConfirmation?`,
  default `null`) makes the host ask before it runs the command, and before it opens the command's
  form. The dialog shows `Title ?? Label`, the `Message`, an "Abbrechen" button, which takes the
  focus, and a confirm button labelled `ConfirmLabel ?? Label`. `IsDestructive` styles the confirm
  button and the command's row buttons as dangerous. Cancelling sends nothing.
- **Placeholders.** `{Key}` in `Message` is replaced by the row's cell `Key`, else by the value
  `Key` of the row's `CommandArguments` (argument keys ignore case). An unknown placeholder stays
  as written. The values are inserted as plain text: no markup, no second round of placeholders.
  A page-header command has no row, so only literal text applies there.
- **Prefill.** When a command form opens, each field gets the value of the row's
  `CommandArguments` entry with the same key (ignoring case), else `PluginFieldSchema.DefaultValue`
  (1.20.0, `string?`), else stays empty. `Secret` and `File` fields are never prefilled; `Secret`
  renders as a password input. A `Boolean` field is checked for `true`. A `Date` value must be ISO
  `yyyy-MM-dd`, the format of `<input type="date">`; the host does not convert it. Prefill is a
  convenience only: the plugin validates every argument in `ExecuteCommandAsync`.
- **Result message.** After a successful command the host reloads the page and shows the result's
  `Message`, or "Aktion ausgeführt." when it is empty, as plain text in a status region. A file
  result downloads and shows the message without reloading.

```csharp
new PluginPageCommand("account.delete", "Löschen", "bi-trash", "finance.write", null, true)
{
    Confirmation = new PluginCommandConfirmation("Konto {Name} wirklich löschen?")
    {
        ConfirmLabel = "Endgültig löschen",
        IsDestructive = true
    }
};
new PluginFieldSchema("valuta", "Valuta", PluginSchemaFieldType.Date) { DefaultValue = "2026-11-20" };
```

## Page cells: dates, status badges and text

The host renders a cell as the plugin's text unless the column opts in. Plugin text is always
HTML-encoded.

- **Text.** A plain cell keeps its line breaks and wraps long words (`white-space: pre-wrap`) in the
  list and on the detail page. Send line breaks as `\n`, never as markup.
- **Dates.** `PluginPageColumn.IsDateColumn` (1.20.0, default `false`):
  - an ISO 8601 date (`2026-11-20`) shows as `20.11.2026`;
  - an ISO 8601 date-time shows in Europe/Berlin as `dd.MM.yyyy HH:mm`; without an offset it is
    read as UTC (`2026-11-20T09:30:00` and `2026-11-20T09:30:00Z` both show `20.11.2026 10:30`);
  - both render inside `<time datetime>`; any other value (including `dd.MM.yyyy`) shows verbatim.
  Send instants as UTC ISO strings and let the host convert them; do not convert to local time in
  the plugin.
- **Date sort.** Sorting by a sortable date column sets `PluginPageQuery.SortAsDate` (1.20.0, set
  by the host only for a declared date column). `SortAndPageInMemory` then orders by instant: ISO
  date or date-time (no offset = UTC) or `dd.MM.yyyy[ HH:mm]` (read as UTC), unparseable values
  after the parsed ones in their original order, empty values last, in both directions and inside
  `GroupKey` groups. A provider overriding `GetRowsPageAsync` honours `SortAsDate` in its own store.
- **Signed amounts.** `PluginPageColumn.IsSignedAmountColumn` (1.21.0, default `false`):
  - the cell holds an invariant decimal: an optional leading `-` or `+`, a `.` decimal point, no
    thousands separator (`-1234.5`, `3`, `0.00`). `PluginPageRows.TryParseAmount` is the one parser;
  - the host renders it German with the plugin's decimal places: `+3` in green, `−1.234,5` (U+2212)
    in red, `0,00` without sign or colour. The sign is the non-colour signal;
  - a value that does not parse (`1,5`, `12 €`) renders verbatim as text;
  - the unit belongs in the column label (`Betrag (€)`), never in the cell;
  - sorting by a sortable amount column sets `PluginPageQuery.SortAsNumber` (1.21.0, set by the
    host only). `SortAndPageInMemory` then orders by value, unparseable values after the parsed ones,
    empty values last, in both directions and inside `GroupKey` groups. A provider overriding
    `GetRowsPageAsync` honours `SortAsNumber` in its own store;
  - a column that sets both `IsDateColumn` and `IsSignedAmountColumn` is a date column.
- **Status badges.** `PluginPageColumn.StatusBadges` (1.20.0,
  `IReadOnlyDictionary<string, PluginBadgeTone>?`, default `null`) makes the column a status
  column. Each non-empty cell renders as a badge that always shows the cell text, so colour is never
  the only signal. The value is looked up ignoring case; an unmapped value is `Neutral`; an empty
  value renders nothing. Plugins pick a `PluginBadgeTone`, never a CSS class:

  | Tone | Bootstrap 5.1 class |
  |---|---|
  | `Neutral` | `bg-secondary` |
  | `Info` | `bg-info text-dark` |
  | `Success` | `bg-success` |
  | `Warning` | `bg-warning text-dark` |
  | `Danger` | `bg-danger` |

- **Phones.** Below 576 px the host shows each row as a card of label/value lines in column order
  and the sortable headers as sort chips. The plugin does nothing for this.

```csharp
new PluginPageColumn("faellig", "Fällig") { Sortable = true, IsDateColumn = true },
new PluginPageColumn("betrag", "Betrag (€)") { Sortable = true, IsSignedAmountColumn = true },
new PluginPageColumn("status", "Status")
{
    StatusBadges = new Dictionary<string, PluginBadgeTone>
    {
        ["Offen"] = PluginBadgeTone.Warning,
        ["Bezahlt"] = PluginBadgeTone.Success,
        ["Storniert"] = PluginBadgeTone.Danger
    }
}
```

## Roles: `context.Roles`

Contract 1.21.0 (CORE-54). `IPluginHostContext.Roles` tells a plugin which roles the acting user
holds, for example to scope administration of a store to a role.

```csharp
if (await context.Roles.IsInRoleAsync("Vorstand", ct)
    || await context.Permissions.HasPermissionAsync("example.stores.manage", ct))
{
    // role-scoped administration
}

var options = await context.Roles.GetRolesAsync(ct); // for a role picker
```

- **Literal membership of the acting user.** The role set is the user's role claims merged with
  the roles stored for the user, compared ignoring case.
- **Key = the host's role name** (the Identity role name). `PluginRoleOption.DisplayName` equals the
  key for now; real display names are CORE-59. Store the key, never the display name.
- **Master-admin is no override.** The master-admin claim does not imply any role. Where an
  administrator must pass too, combine the role check with a permission check, as above.
- **Jobs and API keys hold no roles.** A background job, an API-key call and an unauthenticated
  caller get `false`. `GetRolesAsync` still lists the roles.
- `GetRolesAsync` lists every role ordered by key. It never says who holds a role.
- A role check is an authorization input, so make it server-side, in the provider or command
  handler. Hiding a button is not enough.
- The default implementation answers `false` and an empty list, so plugin test doubles written
  against 1.20.0 keep compiling. A plugin that calls `Roles` declares
  `requiredCoreVersion: ">=1.21.0"`.

## Member search and the Member field

Contract 1.21.0 (CORE-56). `IPluginHostContext.MemberSearch` is the least-data way to find a
member, for example to fill a picker. A schema field of type `PluginSchemaFieldType.Member` gets a
host-rendered search picker on plugin page commands and inline create rows.

```csharp
var options = await context.MemberSearch.SearchAsync("Berg", 10, ct); // PluginMemberOption(MemberId, DisplayName)

new PluginFieldSchema("MemberId", "Mitglied", PluginSchemaFieldType.Member, Required: true);

// In ExecuteCommandAsync: the argument is the member id as a string, so validate it.
if (!int.TryParse(arguments["MemberId"], out var memberId)
    || !(await context.MemberSearch.GetDisplayNamesAsync([memberId], ct)).ContainsKey(memberId))
{
    return new PluginCommandResult(false, "validation", "Unbekanntes Mitglied.",
        [new PluginFieldError("MemberId", "Bitte ein Mitglied auswählen.")]);
}
```

- **Least data.** A result carries the member id and the display name (`Member.FullName`, so the
  company name for a Firma). There is no member number, e-mail, phone or address.
- **Minimum length and cap.** `SearchAsync` answers empty unless one term has at least 3
  characters. Every term must match the first name, last name or member number. Only active, not
  deceased members are found, ordered by last name, then first name. `limit` is clamped to 1..20.
- **Validate ids with `GetDisplayNamesAsync`.** It covers every member status, omits unknown ids
  and takes at most 200 ids per call; more throw `ArgumentOutOfRangeException`. The browser
  controls the argument, so the plugin must check it.
- **The picker endpoint is bound to a declared field.** The browser searches through
  `POST /api/plugin/page-member-search` with `{moduleId, pageKey, commandKey, fieldKey, query}`.
  The host answers only when `fieldKey` is a `Member` field of a declared command of that page
  (else 404), and only when the user holds the page's `ListPermission` and the command's
  `RequiredPermission` (else 403). So the picker never works as a general member directory. It needs
  the anti-forgery token, answers `Cache-Control: no-store` and allows 60 requests per minute per
  user (429 after that). The host neither logs nor audits the query.
- **Never prefilled.** A `Member` field ignores preset arguments and `DefaultValue`, because a
  prefilled label would need an id-to-name lookup that could enumerate members. Member actions and
  admin panels still render a `Member` field as plain text (CORE-58).
- **`Members` returns contact data.** `IPluginMemberReader` (`context.Members`) returns e-mail,
  phone and member numbers, without a permission check. Do not use it for pickers; use
  `MemberSearch`. Gating it is CORE-57.
- The default implementation answers `[]` and `{}`, so plugin test doubles written against 1.20.0
  keep compiling. A plugin that calls `MemberSearch` or declares a `Member` field declares
  `requiredCoreVersion: ">=1.21.0"`; an older host does not know the field type.

## The code manifest may not exceed `plugin.json`

The admin reviews what install stored from `plugin.json`; the runtime uses the code manifest
(`IPluginModule.Manifest`). At load the host refuses a plugin whose code manifest declares a
permission or a notification kind (or a kind's default channel) that `plugin.json` did not declare
at install. Permissions compare case-insensitively, like the permission check. Keep both
declarations identical; an upgrade refreshes the stored ones from the new `plugin.json`.

## Packaging: dependencies

`scripts/package-plugin.sh` packs `plugin.json`, the plugin's own DLL and every other top-level
DLL in its Release build output (NuGet packages included, through `CopyLocalLockFileAssemblies`).
`ClubGear.Plugin.Contracts.dll` is never packed: the host provides it, and a private copy would
break type identity. The plugin's load context resolves every DLL in the package; anything else
falls back to the host.

Known limits:

- Native libraries under `runtimes/` are not packed yet.
- The isolation scan checks the plugin's entry point and contribution types, not the code inside
  a dependency DLL. A dependency is covered by the package signature, not by that scan, so add only
  libraries you trust.

## Version history

### 1.23.0 — nested groups and searchable choices

Every addition is additive, so `MinimumSupported` stays `1.13.0`.

**Added:**

- `PluginPageRowKeys.GroupDepth`: indents a group card by its depth (see "Page rows: reserved row
  keys").
- `PluginFieldSchema.Searchable` (init-only `bool`): a `Select` or `Combo` field on a generic plugin
  page (command modal and inline create row) becomes a dropdown that filters its `Options` while the
  user types, with keyboard support (arrow keys, Enter, Escape) and a "Keine Treffer" hint. A
  `Select` still accepts only an option value; a `Combo` also free text. Without JavaScript the
  plain control remains. Other field types and surfaces ignore it. A UI convenience only: the plugin
  still validates every argument.

### 1.22.0 — plugin price

The addition is additive, so `MinimumSupported` stays `1.13.0`.

**Added:**

- `PluginManifest.Price` (init-only `decimal?`), read from the optional `plugin.json` property
  `"price"`. Missing or `0` means the plugin is free. It must be a JSON number and must not be
  negative; anything else rejects the manifest. The host does not use the value yet, so a free
  plugin needs no `"price"` line.

### 1.21.0 — amounts, roles and member search

Every addition is additive, so `MinimumSupported` stays `1.13.0`.

**Added:**

- CORE-55: `PluginPageColumn.IsSignedAmountColumn`, the host-set `PluginPageQuery.SortAsNumber` and
  `PluginPageRows.TryParseAmount`. Amount cells render German with sign and colour and sort by value
  (see "Page cells: dates, status badges and text").
- CORE-54: `IPluginHostContext.Roles` (default implementation answers `false` and `[]`), the
  interface `IPluginRoleFacade` with `IsInRoleAsync(roleKey)` and `GetRolesAsync()`, and the record
  `PluginRoleOption(Key, DisplayName)`. Literal role membership of the acting user; master-admin is
  no override (see "Roles: `context.Roles`").
- CORE-56: `IPluginHostContext.MemberSearch` (default implementation answers `[]` and `{}`), the
  interface `IPluginMemberSearch` with `SearchAsync(query, limit)` and
  `GetDisplayNamesAsync(memberIds)`, the record `PluginMemberOption(MemberId, DisplayName)` and the
  enum value `PluginSchemaFieldType.Member = 9`. Least-data search, a host-rendered picker on plugin
  page commands and inline create rows, never prefilled. `IPluginMemberReader` is documented as
  returning contact data (see "Member search and the Member field").

### 1.20.0 — generic plugin pages

Every addition is additive, so `MinimumSupported` stays `1.13.0`.

**Added:**

- `PluginPageRowKeys`: constants for the reserved row keys `AvailableCommands`,
  `CommandArguments`, `GroupTitle`, `GroupKey` and `DisabledCommands` (see "Page rows: reserved row
  keys").
- An empty `AvailableCommands` value means "no row commands" for a plugin that declares
  `>=1.20.0`. Older plugins keep "all".
- `PluginPageColumn.DefaultVisible` (init-only `bool`, default `true`): `false` starts the column
  hidden; the member switches it on in the "Spalten" picker. The initializer runs in the contract
  assembly, so already-compiled plugins keep every column visible.
- `PluginPageColumn.Locked` (init-only `bool`, default `false`): the column is always shown, also
  when its cells are empty, and its picker checkbox is checked and disabled.
- Row keys `GroupKey` and `DisabledCommands` (display only; the plugin must still reject a
  disabled command), see "Page rows: reserved row keys".
- `PluginPageDefinition.GroupLayout` and the record `PluginPageGroupLayout` (init-only
  `HeaderFields`, `GroupCommandKeys`, `InlineCreateCommandKey`, `EmptyGroupText`), see "Grouped
  tables: `GroupLayout`". `GroupLayout` pages are not paged.
- `PluginPageRows.SortAndPageInMemory` sorts within `GroupKey` groups, header row first. Rows
  without a `GroupKey` sort globally as before. Overriding providers return groups contiguously,
  header row first.
- `PluginPageCommand.Confirmation` (init-only) and the record `PluginCommandConfirmation(Message)`
  with init-only `Title`, `ConfirmLabel` and `IsDestructive`; `{Key}` placeholders in `Message`.
  See "Page commands: confirmation and prefill".
- `PluginFieldSchema.DefaultValue` (init-only `string?`): prefills the command form when the row's
  `CommandArguments` carry no value for the field. `Date` values are ISO `yyyy-MM-dd`.
- `PluginFieldSchema.ColumnKey` (init-only `string?`): the column a field sits under in the inline
  create row of `GroupLayout.InlineCreateCommandKey`. Without it (or with a hidden column or a
  `File` field) the host falls back to a "+ {Label}" modal button. See "Grouped tables:
  `GroupLayout`".
- `PluginPageColumn.IsDateColumn` (init-only `bool`), `PluginPageColumn.StatusBadges` (init-only
  `IReadOnlyDictionary<string, PluginBadgeTone>?`), the enum `PluginBadgeTone` (`Neutral`, `Info`,
  `Success`, `Warning`, `Danger`) and `PluginPageQuery.SortAsDate` (init-only `bool`, set by the
  host). `SortAndPageInMemory` sorts by date when `SortAsDate` is set. See "Page cells: dates,
  status badges and text".

  ```csharp
  new PluginPageColumn("id", "Nr.") { Locked = true },
  new PluginPageColumn("notiz", "Notiz") { DefaultVisible = false }
  ```

**Host behaviour for every plugin, no opt-in:**

- Commands the member lacks the `RequiredPermission` for are no longer rendered: not in the page
  header, not as row buttons, not on the detail page. This is display only. The host still checks
  the page's `ListPermission` and the command's `RequiredPermission` against the provider's own
  definition when a command is executed, and answers 403.
- Every row with a non-empty entity key gets one visible "Detail" link in its actions cell, also
  on pages without row commands.
- A column with no data in a group stays hidden in that group, also after the member saved a
  column choice (before, a saved choice showed empty columns). Locked columns are the exception.
  The member's choice is a display preference stored by the host; the plugin is never asked.
- Command forms prefill fields from the row's `CommandArguments` with a matching key (never
  `Secret` or `File`), and `Secret` fields render as password inputs.
- The result message of a successful command is shown after the reload ("Aktion ausgeführt." when
  the plugin sends none). Before, it was dropped.
- Plain cell text keeps its line breaks and wraps long words, in the list and on the detail page.
  On phones (below 576 px) rows render as cards with label/value lines and sortable headers as
  sort chips.
- The detail page shows `DisabledCommands` like the list: disabled, with the reason, not clickable.

### 1.19.0 — plugin notifications (CORE-04)

A plugin can declare the kinds of notification it sends. Members will later choose their channels
per kind; the inbox always receives a notification, so a kind lists only extra default channels.

```json
"notificationKinds": [
  { "key": "rental.status-changed", "displayName": "Statusänderung einer Ausleihe", "defaultChannels": ["email"] }
]
```

The code manifest carries the same list as the init-only `PluginManifest.NotificationKinds`.

- `key` matches `^[a-z0-9][a-z0-9.-]{0,63}$` and is unique within the plugin, ignoring case.
- `displayName` has 1–100 characters.
- Each channel matches `^[A-Za-z0-9][A-Za-z0-9._:-]{0,99}$`. `inapp` is dropped from the defaults,
  because the inbox is not a choice.
- `plugin.json` at install and the code manifest at load pass the same rules. An invalid kind
  refuses the install or the load.
- The code manifest may not go beyond `plugin.json`: a kind it declares must have been stored
  at install, and its default channels must be among the stored ones. Otherwise the load fails.
- The admin plugin detail page lists the kinds before activation.

#### Sending: `context.Notifications` (CORE-04, part 2)

A plugin notifies one member through `IPluginHostContext.Notifications`, in an interactive request
or in a background job alike:

```csharp
var result = await context.Notifications.NotifyMemberAsync(
    new PluginNotificationRequest(memberId, "rental.status-changed", "Ausleihe bestätigt", "Abholung morgen ab 18 Uhr.")
    {
        Priority = PluginNotificationPriority.High,
        Link = new PluginNotificationLink("rentals", rentalId.ToString()),
    },
    cancellationToken);

if (!result.Success) { /* result.Status, see below */ }
```

- The host binds the call to the plugin's own module id. The plugin never passes an address; the
  host resolves the member.
- The notification always lands in the member's inbox. It cannot be muted.
- `Kind` must be one of the manifest's `notificationKinds`.
- `Title` and `Text` are plain text, never markup. The host removes control characters (the text
  keeps line breaks and tabs), trims, and cuts the title to 200 and the text to 4000 characters
  with "…".
- `Link` points only to a page the same plugin declares. The host builds
  `/plugin-pages/{moduleId}/{pageKey}/detail/{entityKey}` itself, with every segment escaped, and
  the inbox shows it as "Öffnen". `EntityKey` must be 1–200 characters.
- Limits per rolling hour, counted from persisted inbox deliveries: 500 per plugin across all
  members, and 20 per plugin and member. Admins change them under Admin → Funktionen →
  Konfiguration, "Plugin-Benachrichtigungen" (`Notifications/PluginMaxPerHourPerModule`,
  `Notifications/PluginMaxPerHourPerMember`).
- A successful send writes the audit entry `plugin.notification.sent` (source `plugin:{moduleId}`,
  target the member) with kind, priority, channels and message id, never title, text or address.
  Rejections write no audit entry.
- The call does not throw for a rejected or failed delivery, and each call runs in its own host
  scope, so a failure never breaks the caller's job.
- `Priority` travels to channels; it does not change the inbox. On e-mail, `High` sets the mail
  priority header.
- After the inbox, the host also sends the notification on each extra channel the member enabled
  for this kind (self-service "Benachrichtigungen"), else on the member's general choice, else on
  the kind's `defaultChannels`. E-mail goes to the member's address on file, HTML-encoded with a
  pointer to the inbox; a member without an address gets the inbox only. A failed or suppressed
  extra channel gives `partial` and is listed as `failedChannels` in the audit entry. If the
  member's channel choice cannot be read, the extra channels are skipped, the result is `partial`
  and `failedChannels` holds `*`.

Status values (`PluginNotificationStatus`): `sent`, `partial` (inbox delivered, an extra channel
failed), `not-supported` (the host offers no notifications, e.g. a test double), `plugin-inactive`,
`kind-not-declared`, `invalid-request` (empty title or text), `invalid-link`, `member-unavailable`
(unknown or inactive, deliberately indistinguishable), `rate-limited`, `delivery-failed`. Only
`sent` and `partial` have `Success = true`.

**Added:** `PluginManifest.NotificationKinds`, `PluginNotificationKind`,
`PluginNotificationChannels.Email`, `IPluginHostContext.Notifications` (a default interface member
answering `not-supported`, so test doubles written against 1.18.0 keep compiling),
`IPluginNotificationFacade`, `PluginNotificationRequest`, `PluginNotificationLink`,
`PluginNotificationPriority`, `PluginNotificationResult`, `PluginNotificationStatus`.
`MinimumSupported` stays `1.13.0`. A plugin that sends declares **`requiredCoreVersion: ">=1.19.0"`**.

### 1.18.0 — host-enforced member slot permission

A member slot contribution can declare the permission a user needs before the host asks the provider
for anything. Without it the slot stays empty, and the provider is not even constructed. This covers
detail cards, edit tabs, status badges and actions, on the member pages and in self-service alike.

```csharp
sink.AddMemberProvider(new PluginMemberProviderContribution(
    PluginMemberSlotKind.DetailCard, typeof(PaymentsCardProvider).FullName!)
{
    RequiredPermission = "finance.member.read"
});
```

- The key must be one of the manifest's `permissions`, or the plugin is refused at load time.
- `null` (the default) keeps the old behaviour: the host checks nothing for cards, tabs and badges,
  so the provider has to check the permission itself. Opening a member needs only the core
  `members.read`, so an unchecked slot is visible to everyone who can do that.
- The key must match the declared permission exactly, including case.
- Keys ending in `.member.write` are also granted to holders of `members.manage` and
  `selfservice.profile.edit`. Gate a read surface with a dedicated read key.
- Action slots keep their per-action `PermissionKey` check in addition.
- The check applies to the member's own record in self-service too. Declare a permission that
  members hold if the slot is meant for them.

The change is additive and `MinimumSupported` stays `1.13.0`. A plugin that sets
`RequiredPermission` declares `requiredCoreVersion: ">=1.18.0"`, because an older core refuses to
load it.

### 1.17.0 — files on generic plugin pages (CORE-02)

The host can store files for a plugin. It validates and names every file itself: the type is
derived from the extension and confirmed by the content, the size is capped, and the client's file
name is display data only. A plugin receives an opaque reference with display data, never bytes or
a storage path.

```csharp
foreach (var file in PluginFileReference.ParseArgument(arguments.GetValueOrDefault("beleg")))
{
    // Persist file.Reference next to the row it belongs to.
}

var deleted = await context.Files.DeleteAsync(reference, ct);  // false for a foreign reference
```

`context.Files` is bound to the plugin's own module id: a reference owned by another module returns
`false` and changes nothing. It needs no member, so it works the same in background jobs, whose
context is the real host context since K-13. Deleting removes the bytes from the backend that holds
them, then the host's record, and is audited.

A plugin that serves `storage.blob` (`PluginCapabilityKeys.StorageBlob`) implements
`IPluginBlobStorageProvider`. It stores opaque bytes under host-generated keys; metadata,
validation and authorization stay with the host. Without an administrator selection the host's
local storage serves the capability. Every file records the backend that holds it, and reads and
deletes always go there: if that plugin is gone they fail, with no fallback to another backend.

A command field of type `PluginSchemaFieldType.File` is an upload. The host renders a file input,
sends the form as multipart to `POST /api/plugin/page-commands/upload`, and before dispatch
enforces, itself: files only under keys declared as File fields of that command, `Required`, at most
`min(File.MaxFiles, 10)` files, at most `min(File.MaxBytesPerFile, 10 MB)` per file, no empty file,
and a type derived from the extension and confirmed by the content, narrowed (never widened) by
`File.AllowedContentTypes`. Nothing is stored or dispatched when a check fails; the browser gets
field errors. The host then stores the files and sets the field's argument to
`PluginFileReference.ToArgument(...)`. Any value the client sent for a File key is discarded, on the
JSON path as well. When the command returns `Success == false` or throws, the host deletes the files
it stored for that request again.

```csharp
new PluginFieldSchema("beleg", "Beleg", PluginSchemaFieldType.File, Required: true)
{
    File = new PluginFileFieldOptions { MaxFiles = 3, AllowedContentTypes = ["application/pdf", "image/jpeg"] }
}
```

Rules for plugins: parse references only from keys declared as File fields, never from another
argument; persist each reference next to the row it belongs to; delete it through `context.Files`
when the row goes away.

Files survive deactivation and a plain uninstall; while the owning plugin is inactive nothing is
served. Only an uninstall with explicit data deletion removes the plugin's files, together with its
tables, and the host writes one audit entry `plugin.data.deleted` for it.

Downloads go through `GET /plugin-files/{reference}` (signed-in users only). On every request the
host finds the file, rents the page provider that owns it (owner module and page key) and asks
`IPluginPageProvider.CanReadFileAsync(context, reference, ct)`, with the acting member in
`context.Actor` and `context.Permissions`. The page's `ListPermission` is not applied: the plugin is
the authority, because a file may be readable by members who cannot open the management page.
Obligation: answer from the reference-to-row mapping the plugin persisted, and return `true` only
when this member may see that row. The default implementation returns `false`, so a provider that
does not override it never exposes a file.

A host-to-plugin authorization callback that fails, times out or is unavailable denies. For
`CanReadFileAsync` that means: `false`, an exception, no answer within 5 seconds, an isolation
violation, an inactive plugin or a missing provider all answer 404, exactly like an unknown
reference, so the endpoint reveals nothing about which files exist. The host alone chooses the
response: the content type recorded at upload, `Content-Disposition: inline` only for JPEG, PNG,
GIF and WebP and `attachment` otherwise (with the recorded display name),
`X-Content-Type-Options: nosniff`, `Content-Security-Policy: default-src 'none'; sandbox` and
`Cache-Control: private, no-cache`.

To show stored files in a list or detail view, flag the column with `IsFileColumn = true` and put
the row's references into its cell, separated by comma or whitespace. The host looks them up in its
own records for the page's module, in one query, and renders each one: JPEG, PNG, GIF and WebP as
a size-bounded thumbnail, anything else as a download link with the display name and size. Both
point at `/plugin-files/{reference}`, so every view still goes through `CanReadFileAsync`. A
reference the host does not know, or one owned by another module, renders nothing. A rendered link
is not authorization.

```csharp
new PluginPageColumn("belege", "Belege") { IsFileColumn = true }
```

**Added:** `PluginSchemaFieldType.File` (value 8, appended; values 0 to 7 unchanged), the init-only
property `PluginFieldSchema.File` (`PluginFileFieldOptions?`, default `null`), and the record
`PluginFileFieldOptions` with init-only `MaxFiles` (default 1), `MaxBytesPerFile` (`long?`) and
`AllowedContentTypes` (`IReadOnlyList<string>?`). `IPluginHostContext.Files` with a default
implementation that deletes nothing and returns `false`; the interfaces `IPluginFileFacade` and `IPluginBlobStorageProvider`; the record
`PluginFileReference(Reference, FileName, ContentType, SizeBytes)` with the static
`ParseArgument(string?)` and `ToArgument(IReadOnlyList<PluginFileReference>)`, so host and plugins
share one argument encoding (a JSON array). `IPluginPageProvider.CanReadFileAsync` with a default
implementation that returns `false`. The init-only `PluginPageColumn.IsFileColumn` (default
`false`). Plugin test doubles that implement `IPluginHostContext`
keep compiling and compiled plugins keep loading, so `MinimumSupported` remains `1.13.0`. A plugin
that uses any of these declares `requiredCoreVersion: ">=1.17.0"`.

### 1.16.0 — the acting member (CORE-29)

A plugin can now learn which member is acting in a call. `IPluginHostContext.Actor` returns an
`IPluginActorFacade` whose `GetMemberIdAsync()` yields the id of the member linked to the signed-in
user. Pass it to `Members.GetByIdAsync` for details.

```csharp
var memberId = await context.Actor.GetMemberIdAsync(ct);
if (memberId is null)
{
    return new PluginCommandResult(false, "forbidden", "Nur fuer angemeldete Mitglieder.");
}
```

The host binds the identity from the authenticated principal when it builds the context, and
resolves it only through the explicit `Member.ApplicationUserId` link. It never links a member by
e-mail on this path. The result is `null` when nobody is signed in, when the user has no linked
member, and in host-initiated calls such as background jobs or contribution construction. A plugin
must never take an acting identity from command arguments, which the browser controls.

**Added:** `IPluginHostContext.Actor` with a default implementation that returns `null`, and the
interface `IPluginActorFacade`. Plugin test doubles that implement `IPluginHostContext` keep
compiling, and compiled plugins keep loading, so `MinimumSupported` remains `1.13.0`. A plugin that
calls `Actor` declares `requiredCoreVersion: ">=1.16.0"`.

### 1.15.0 — icon columns on generic plugin pages

A `PluginPageColumn` can now be flagged as an icon column. When `IsIconColumn` is `true`, the host
renders that column's cell value as a Bootstrap Icon (`<i class="bi {value}"></i>`) instead of
plain text, in both the list view and the detail view — the same rendering `PluginPageCommand.Icon`
and `PluginNavEntry.Icon` already use, extended to a per-row value. The cell value is still
whatever string the provider's `GetRowsAsync` returns for that key — typically a Bootstrap Icons
class name such as `bi-box-seam`.

**Added:** init-only property `PluginPageColumn.IsIconColumn`, defaulting to `false`. The existing
positional constructor is unchanged, so this increment is binary-compatible and `MinimumSupported`
remains `1.13.0`.

### 1.14.0 — grouped navigation and multi-page modules

Plugin navigation entries can now declare optional grouping metadata. The host renders navigation
entries sharing a `GroupKey` in one dropdown in the main navigation instead of as separate flat
links.

A module can now also register more than one `page.generic` provider. Before 1.14.0 the host
always resolved the first-registered provider for a module regardless of the requested
`pageKey`, so a second `AddPageProvider` call was unreachable. The host now matches a contribution
by `PageKey` first; a module that registers exactly one provider without a `PageKey` keeps
resolving exactly as before.

**Added:** init-only properties `PluginNavEntry.GroupKey`, `PluginNavEntry.GroupLabel`,
`PluginNavEntry.GroupIcon`, and `PluginPageProviderContribution.PageKey`. All existing positional
constructors are unchanged, so this increment is binary-compatible and `MinimumSupported` remains
`1.13.0`.

**Recommended pattern for a plugin that needs distinct sections of one feature area** (e.g.
bookings vs. reports): register one `page.generic` provider per section, each with its own
`PageKey`, and give their `PluginNavEntry`s the same `GroupKey` so they appear together as one
dropdown in the main navigation — rather than building a single page that switches behaviour on a
query parameter.

### 1.13.0 — contributions are host-constructed (CORE-18)

Motivation: until 1.12.0 the host created every contribution with
`Activator.CreateInstance(type)` — a parameterless constructor and nothing else. That had three
consequences. A contribution could not be handed anything at construction, which is why
`IPluginHostContext` has no `Providers` member and why CORE-13 stopped where it did. Construction
happened in several places, some of which the host could not account for, so deactivation could
unload a plugin's `AssemblyLoadContext` while an instance was still in use. And a construction
failure surfaced inconsistently: a silently skipped slot in one place, a thrown exception during
login in another.

1.13.0 replaces that with a single rule: **a contribution has exactly one public constructor,
`T(IPluginHostContext)`**, and the host constructs it inside a scope it owns.

**Added:** nothing in the contract assembly. `IPluginHostContext` already existed and is unchanged;
it is now also the construction parameter, so it adds nothing to a plugin's compile surface.

Host-side, not part of the contract assembly: `IPluginContributionActivator.Rent<T>(moduleId,
contributionType, user)` returning a `PluginContributionLease<T>`, in
`ClubGear.Services.Abstractions`.

**Removed: the parameterless construction contract.** A shape was genuinely removed, so
`MinimumSupported` moves with `Current` to `1.13.0`. `IPluginRegistryReader.CreateMemberProvider<T>`
is gone, replaced by the pure lookup `ResolveContributionType`.

**Changed.** The loader now checks the manifest's `requiredCoreVersion` against the host's contract
range at **activation**, not only at install. Without that check an already-installed plugin would
never be re-gated and would fail later with "no `(IPluginHostContext)` constructor" — true, but the
wrong diagnosis for the administrator. Every declared contribution type is also verified to be
public, non-abstract and to declare the canonical constructor; anything else rejects the whole
plugin with a message naming the module and the type.

**What a plugin built against 1.12.0 or earlier sees.** It no longer activates. Plugin
administration shows it as incompatible with, for example:

```
Plugin 'clubgear.plugin.carinfo' ist nicht mit dieser Host-Version kompatibel:
Es verlangt Contract >= 1.0.0, der Host unterstuetzt 1.13.0 bis 1.13.0.
```

This is the intended, legible form of the break. Every plugin shipped from this repository is
affected; the adoption work is tracked per submodule in `docs/backlog/plugins.md`.

**What a plugin must do.**

```csharp
public sealed class S3StorageProvider : IAuditSinkProvider
{
    // The canonical constructor. Exactly one public constructor, exactly this parameter.
    public S3StorageProvider(IPluginHostContext hostContext)
    {
        HostContext = hostContext;
    }

    public IPluginHostContext HostContext { get; }
}
```

> **Correction, 2026-09-14.** The example above originally declared
> `private readonly IPluginHostContext _host;` with the expression-bodied constructor
> `public S3StorageProvider(IPluginHostContext host) => _host = host;`. That field was assigned and
> never read, and the shape diverges from the one the core's own fixtures use
> (`tests/ClubGear.ArchitectureTests/Fixtures/AllowedPluginRuntimeFixtures.cs:143-148`), where the
> canonical constructor assigns a public auto-property instead of a private field. The shape shown
> now is that fixture's. (CORE-22 item 5.)

and raise the manifest floor:

```json
"requiredCoreVersion": ">=1.13.0"
```

**The one exception, and it is a rule, not an oversight.** The **module entry point** — the type
implementing `IPluginModule` named by `entryPoint` — keeps its **parameterless** constructor.
`IPluginHostContext` is built from the module's manifest, and the manifest is only reachable from an
already-constructed module, so requiring the canonical constructor there would be circular. The
compensating control is that the entry-point *type* is isolation-scanned before it is instantiated,
which is strictly more than the host did before 1.13.0, where `RegisterContributions` ran wholly
unchecked. Route handlers are likewise unchanged: they are delegates, scanned at registration and
invoked through the runtime adapter.

### 1.12.0 — the provider contribution seam (CORE-13, increment 1)

Motivation: `IPluginContributionSink.AddService` has been a required contract member since the
beginning, `PluginLoader` has always collected the contributions, and `RegisteredPluginRuntime`
has always carried them on `.Services` — but **nothing ever read them**. Declaring a service was a
no-op that looked like a feature. CORE-13 gives that seam its first consumer, so a plugin can
supply a service the core or another plugin consumes: Matrix as a notification channel, S3 or
Nextcloud instead of local file storage.

**Added**

| Member | Kind |
|---|---|
| `PluginCapabilityKeys` | new static class: the host-validated allowlist of capability keys |
| `PluginCapabilityKeys.NotificationChannel` / `.StorageBlob` / `.DocumentStore` / `.AuthScheme` | `const string` |
| `PluginCapabilityKeys.All` / `.IsKnown(key)` / `.GetArity(key)` | lookup helpers, mirroring `PluginExtensionPoints` |
| `PluginCapabilityArity` | new enum: `SingleActive`, `FanOut` |

Host-side, not part of the contract assembly: `IPluginProviderRegistry` with `Resolve<T>`,
`ResolveAll<T>` and `GetRegistrations`, in `ClubGear.Services.Abstractions`.

**Removed:** nothing. `MinimumSupported` stays at `1.8.0`.

**Changed — this one can break an existing plugin.** The `Key` of a `PluginServiceContribution` is
now validated against `PluginCapabilityKeys` when the plugin loads. An unrecognised key **rejects
the whole plugin** with a message naming the allowed keys, where previously any string was
accepted and ignored. This is deliberate: a plugin whose provider is unreachable would otherwise
report as installed and healthy while doing nothing.

**What a plugin built against 1.11.0 or earlier sees.** Nothing breaks and nothing needs
recompiling — *unless* it calls `sink.AddService(...)`. If it does, the key must now be one of the
four above. No plugin shipped from this repository calls `AddService` at all, so nothing in-tree is
affected; a third-party plugin that declared a service against the old no-op behaviour must change
the key or drop the call. There is no silent-downgrade path here on purpose: the alternative is a
provider that never runs and gives no reason why.

**What a plugin must do to use the new capability.**

```csharp
public void RegisterContributions(IPluginContributionSink sink)
{
    sink.AddService(new PluginServiceContribution(
        PluginCapabilityKeys.StorageBlob,          // allowlisted key
        typeof(S3StorageProvider).FullName!));      // type in the plugin's own assembly
}
```

The provider type must be public, live in the plugin's own assembly and — since 1.13.0 — declare
the canonical constructor `T(IPluginHostContext)`. The host constructs it through
`IPluginContributionActivator.Rent<T>`, the same path the audit-sink and identity-provider seams
use. (Until 1.12.0 this read "a parameterless constructor"; that shape was removed in 1.13.0.)

**Not yet available, and why.** A provider still cannot consume *another* provider, because
`IPluginHostContext` has no `Providers` member — but the blocker is gone: CORE-18 landed in 1.13.0,
so the host now hands the context to a contribution at construction, and adding `Providers` is a
pure addition to `IPluginHostContext`. That remaining member is CORE-13's next increment, tracked
in `docs/backlog/core-platform.md`; it will arrive together with the first contract capability
interface (CORE-02).

**Since core 2026.11.x (CORE-14), a `SingleActive` provider runs only when an administrator selects
it** under Plugins → Provider-Auswahl. Until then the core default serves the capability, even when
exactly one plugin claims it. A selected plugin that is deactivated falls back to the core default
and is flagged there. This is host behaviour, not contract shape, so it carries no contract version.
`FanOut` capabilities are unaffected: `ResolveAll` still returns every claimant.

### 1.11.0 — sorting and paging for plugin pages (CORE-03, increment 1)

Motivation: `IPluginPageProvider` gave a plugin a table and a single filter string. Inventory 2.0
and Finance 2.0 both list thousands of rows, and without paging in the contract each of them would
have needed its own handling in the host — the exact special-casing CORE-03 exists to prevent.

**Added**

| Member | Kind |
|---|---|
| `IPluginPageProvider.GetRowsPageAsync(context, query, ct)` | interface method with a default implementation |
| `PluginPageQuery` | new record: filter, entity key, sort key, direction, page, page size |
| `PluginPageRows` | new record: one page of rows plus the total match count |
| `PluginSortDirection` | new enum |
| `PluginPageDefinition.DefaultPageSize` | init-only `int?`, default `null` |
| `PluginPageColumn.Sortable` | init-only `bool`, default `false` |

**Removed or changed:** nothing. `MinimumSupported` stays at `1.8.0`.

**What a plugin built against 1.10.0 sees.** Nothing breaks and nothing needs recompiling. The
default implementation of `GetRowsPageAsync` calls the plugin's existing `GetRowsAsync` and then
sorts and pages the result in memory, so such a plugin gains a working pager for free. Because
`Sortable` defaults to `false`, no column offers sorting until the plugin opts in, and because
`DefaultPageSize` defaults to `null`, the page keeps showing every row exactly as before.

**What a plugin should do to use it properly.** Mark the columns worth sorting:

```csharp
new PluginPageColumn("name", "Bezeichnung") { Sortable = true }
```

Advertise a page size on the definition:

```csharp
new PluginPageDefinition("items", "Inventar", "id", columns, commands, "inventory.read", "Suchen…")
{
    DefaultPageSize = 50
}
```

And, if the plugin has more rows than it wants to materialise per request, override the method so
sorting and paging happen in the store rather than in memory:

```csharp
public async Task<PluginPageRows> GetRowsPageAsync(
    IPluginHostContext context, PluginPageQuery query, CancellationToken ct = default)
{
    var q = _db.Items.Where(i => query.FilterValue == null || i.Name.Contains(query.FilterValue));
    var total = await q.CountAsync(ct);

    if (query.SortKey == "name")
        q = query.SortDirection == PluginSortDirection.Descending
            ? q.OrderByDescending(i => i.Name)
            : q.OrderBy(i => i.Name);

    if (query.PageSize is int size)
        q = q.Skip((query.Page - 1) * size).Take(size);

    return new PluginPageRows(await MapAsync(q, ct), total);
}
```

`TotalCount` is the number of rows matching the filter, **not** the length of `Rows`. The host
renders the pager from it; returning `Rows.Count` would collapse the pager to a single page.

**Guarantees the host provides.** A plugin never has to defend against a hand-edited query string.
Before the query reaches the plugin, `PluginPageService.Clamp` caps the page size at
`PluginPageService.MaxPageSize` (200), raises any page below 1 to 1, and discards a sort key that
does not name a column the definition marked `Sortable`.

**Ordering in the in-memory fallback** is ordinal and case-insensitive over the raw cell text, with
empty and missing values last in both directions. Cell values are strings, so a plugin needing
numeric or culture-aware ordering must override `GetRowsPageAsync` and sort in its own store.

### 1.10.0 and earlier

Not documented retroactively here. See `CHANGELOG.md` for the entries that introduced them.

## Rules for changing this contract

1. Extend only for a capability a **named, concrete** plugin needs now. Speculative surface is how
   a contract becomes impossible to remove things from.
2. Every increment ships with a compatibility test proving a provider that implements only the
   previous shape still works. See `PluginPagePagingContractTests`.
3. Bump the minor version per increment. Raise `MinimumSupported` only when an old shape is removed,
   which is a major bump.
4. Record the change in `CHANGELOG.md` under `Changed`, naming every added member, and add a section
   here.
