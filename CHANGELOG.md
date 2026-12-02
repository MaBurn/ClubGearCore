# Changelog

All notable changes to the ClubGear **core** are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

> **Scope.** This file is the single source of truth for what changed in the core and when.
>
> - Plugins are versioned and released independently as git submodules. They keep their own
>   changelogs, for example `plugins/ServiceBook/CHANGELOG.md`.
> - Release *artifacts* and the operational install/verify procedure live in `docs/releases.md`.
>   That page describes how to build, checksum, load and run an image archive; it does not
>   duplicate the change history below.
> - `.crispy/08_changelog.md` is a scratch artifact of the CRISPY workflow. It is overwritten on
>   every run and is **not** project history.

## Unreleased

### Added

- Plugin development docs now include a beginner-friendly lifecycle diagram and quickstart, an
  executable scaffold script, and an updated authoring guide alongside the sample table plugin.

## 2026.12.0 — 2026-12-02

### Added

- New screenshots for the README (`docs/readme-assets/`): login, dashboard, member management, self-service, the configuration, navigation, mail texts and role permissions pages, and plugin administration, captured from a demo-seeded local host with release 2026.12.0 (`94d4fea`).
- The ClubGear logo appears in the navigation bar (the app icon), above the sign-in and registration forms (the navy lettering variant), and as the browser tab, `favicon.ico` and home-screen icon. The artwork is kept in `img/Logo/` (PNG and SVG, light, dark and transparent variants); the app uses SVG copies and a 192 px PNG in `wwwroot/img/` (`0b10d3f`).
- Browser tests for the authorization boundary (`tests/ClubGear.UiTests`, CORE-36): an anonymous visitor
  is sent to the login from every management page, an administrator opens them all, and an account with
  self-service rights only is denied on each of them, sees no management entry in the navigation and
  gets 403 from the management APIs. The member scenarios create accounts and run only on a host the
  tests start themselves; the others also run against the test instance in `ui-login` (`861dd56`).
- Browser tests for the login (`tests/ClubGear.UiTests`, CORE-36 first slice): xUnit and Selenium in
  headless Chrome sign in through the real login page and check the right password, a wrong password,
  an unknown address, sign-out, the "Passwort vergessen?" page and the password change. They start the
  host on a throwaway database or drive a running instance (`CLUBGEAR_UI_URL`). The new CI job `ui-login`
  runs them against the test instance after every `deploy-test`, even when that failed, so a login that
  stopped working is found by the pipeline. The first run against the test instance failed exactly the
  two scenarios that sign in with the right password (`56521d2`).
- Members can set and change their own password. "Passwort ändern" (user menu, also sets a first
  password for an account that only used an external login) needs the current password and keeps the
  current session signed in. "Passwort vergessen?" on the login page mails a personal reset link,
  valid 24 hours and usable once; the page answers the same whether or not the address has an
  account, and the forms are rate limited. Links point to the public address under Administrative
  Funktionen → Konfiguration → Verein (or the `PublicBaseUrl` setting of the deployment), never to
  the address a request claims, so a forged `Host` header cannot redirect them. Until one is set, no
  reset mail is sent (`d339b1b`).
- Administration → Mailtexte: subject and text of the mails ClubGear sends itself (welcome, profile
  updated, password reset) are editable, with a list of placeholders, a check that required ones such
  as the reset link stay in, and "Auf Standard zurücksetzen" (`d339b1b`).
- Plugin contract 1.23.0 adds `PluginPageRowKeys.GroupDepth`: generic plugin pages indent a group
  card by its depth in the plugin's hierarchy (up to three levels, with a rule on the left, smaller
  steps on phones), so nested groups such as storage locations are recognisable at a glance.
- Plugin contract 1.23.0 adds `PluginFieldSchema.Searchable`: a Select or Combo field in a plugin
  page's command dialog or inline create row becomes a dropdown that filters while the user types,
  usable by keyboard and on phones; without JavaScript the plain field remains.
- Administrators configure the main navigation under Administration → Navigation (introduced in
  `13c1659`): its position (top, left or right; left and right show a side bar that collapses behind
  the menu button on small screens), the order of every entry, and grouping entries of their own that
  only collect other entries and have no target. Groups may contain groups, up to three levels, and
  open by click (touch and keyboard friendly) instead of by hover. Each user still sees only the
  entries they may use, a group without a visible entry is hidden, and a newly installed plugin
  appears at the end of the top level (`58b6ff9`).
- Imprint page ("Impressum") linked from the footer next to "Datenschutz". Administrators maintain
  both texts in Admin → Funktionen → Rechtliches; the pages show them as plain text and are public
  (`13c1659`).
- Plugin contract 1.22.0 adds `PluginManifest.Price`: a plugin may declare an optional `"price"` in
  `plugin.json` (missing or `0` means free). A non-numeric or negative price rejects the manifest.
  The host does not show or use the price yet (`9fdbf54`).
- Plugin page commands and inline create rows offer a member picker for `Member` fields: the user
  types at least 3 characters of a name or member number and picks from up to 10 active members,
  shown by display name only. The picker is never prefilled and answers only users who may run the
  command (CORE-56, `9ce5033`).
- Plugins can check whether the acting user holds a role and list the host's roles for a role
  picker, through `IPluginHostContext.Roles`. Membership is literal: master-admin implies no role,
  and background jobs, API keys and anonymous callers hold none (CORE-54, `bd35b9e`).
- Generic plugin pages show signed amount columns: a column marked `IsSignedAmountColumn` renders
  its invariant decimal value German-formatted with a sign, green when positive, red with `−` when
  negative and plain for zero, in the list, group header fields and the detail page; sorting the
  column orders by value with empty cells last. A value that does not parse shows verbatim
  (CORE-55, `af75f82`).
- `scripts/package-plugin.sh` now packs a plugin's dependency DLLs, including NuGet packages,
  next to its own DLL, so a plugin that uses a library (Inventar's QR codes need QRCoder) finds it
  at runtime. The contracts assembly stays out, because the host provides it. Native libraries
  under `runtimes/` are not packed yet, and dependency code is covered by the package signature but
  not by the isolation scan (`docs/plugin-contract.md`, "Packaging: dependencies").
- Plugin contract 1.20.0 names the reserved page row keys as `PluginPageRowKeys` constants
  (`AvailableCommands`, `CommandArguments`, `GroupTitle`, plus the reserved `GroupKey` and
  `DisabledCommands`) and documents them as stable (CORE-48; design in
  `adr/generic-plugin-pages.adr.md`). A plugin that declares `>=1.20.0` can send an empty
  `AvailableCommands` to offer no row command; older plugins keep "all". The compatibility floor
  stays at 1.13.0 (`0156f32`).
- Plugin contract 1.20.0: a plugin page column can start hidden (`DefaultVisible = false`) or be
  locked (`Locked = true`, always shown) (CORE-40). In the "Spalten" picker a locked column is
  checked and cannot be switched off, and a member can switch a hidden-by-default column on; the
  choice survives a reload. Existing plugins keep every column visible. The stored column choice
  gains the column order; the upgrade adds the column automatically and keeps saved choices
  (`fb3facb`).
- Plugin contract 1.20.0: grouped tables on generic plugin pages (CORE-42). Rows sharing a
  `GroupKey` form a group whose first row is its header; sorting keeps each header on top and
  sorts only within the group. With a `GroupLayout`, each group is a card showing its title and
  header fields, with a right-aligned, keyboard-operable "Aktionen" dropdown for the group's
  commands and an empty text for groups without entries; such pages are not split into pages.
  A row can mark commands as unavailable with a reason (`DisabledCommands`): the button or
  dropdown entry is shown disabled with the reason as text. This is display only; the plugin
  still refuses the command, and group commands the member lacks the permission for are not
  shown. Pages that only use `GroupTitle` look and sort as before (`ef1f2a5`).
- Members choose the column order of a generic plugin page (CORE-40): in the "Spalten" picker
  each column, locked ones included, has "nach oben"/"nach unten" buttons that work by keyboard
  and keep the focus on the moved column. "Übernehmen" saves the order and the checkboxes for the
  signed-in member only (toggling a checkbox no longer saves on its own), and "Standard
  wiederherstellen" deletes the member's choice so the plugin's defaults apply again. A column a
  plugin adds later appears after its declared predecessor (`473c696`).
- Plugin contract 1.20.0: command forms on generic plugin pages open prefilled (CORE-33). Each
  field takes the row's `CommandArguments` value with the same key, else the new
  `PluginFieldSchema.DefaultValue`; Secret and File fields are never prefilled, and Secret fields
  are now masked. `Date` presets use ISO `yyyy-MM-dd`. Prefill is a convenience only; the plugin
  still validates every value (`82f9f42`).
- Plugin contract 1.20.0: a page command can ask for confirmation first
  (`PluginPageCommand.Confirmation`, CORE-33). The dialog shows the plugin's text with `{Key}`
  placeholders filled from the row as plain text, puts the focus on "Abbrechen", and labels the
  confirm button with the plugin's text; a destructive command gets red buttons. Commands without
  a confirmation run as before (`82f9f42`).
- Plugin contract 1.20.0: inline create row on grouped plugin pages (CORE-42). A `GroupLayout`
  page can name an `InlineCreateCommandKey`; every group's table, also an empty one, then ends in
  a row whose inputs sit under the columns named by the new `PluginFieldSchema.ColumnKey`, are
  labelled with the column name for screen readers and start with the group's preset values.
  Enter submits through the normal command path with the same permission checks; a field error
  shows in its cell and keeps the typed input; after success the row is empty again, the message
  is announced and the focus is back in that group's row. When a field cannot sit in a column
  (no `ColumnKey`, a hidden column, a file field), the group offers a "+ {Label}" button that opens
  the prefilled form instead, or shows the reason when the command is disabled for the group. The
  row and the button only appear for members who may run the command (`b705120`).
- Plugin contract 1.20.0: status badges and date columns on generic plugin pages (CORE-40). A
  column with `StatusBadges` shows each value as a coloured badge that always carries the value as
  text; plugins choose one of the host tones `Neutral`, `Info`, `Success`, `Warning` or `Danger`,
  never a CSS class, and unknown values are grey. A column marked `IsDateColumn` shows ISO dates as
  `dd.MM.yyyy` and ISO date-times in Europe/Berlin as `dd.MM.yyyy HH:mm`, and sorting it orders by
  date instead of by text (also `dd.MM.yyyy` values; unreadable values come after the dates, empty
  ones last). Cells of other columns still show exactly the plugin's text (`06dd650`).
- Generic plugin pages become cards on phones (CORE-40): below 576 px each row shows its values as
  label/value lines in column order, and the sortable column headers remain as sort chips
  (`06dd650`).
- Plugins can declare the kinds of notification they send (plugin contract 1.19.0, CORE-04, `2a06c8e`). The
  admin plugin detail page shows them under "Benachrichtigungen" before activation. Invalid kinds
  refuse the install or the load.
- Every notification delivery record carries a unique delivery id, the inbox message it belongs to,
  the member and, for plugin sends, the source plugin (CORE-04, `a12db21`). This prepares read-back from
  later channel providers. Records of plugin-originated deliveries store neither the body nor the
  address, only `member:{id}`. Existing records keep empty values; the upgrade is automatic.
- Plugins can notify members in the inbox (plugin contract 1.19.0, CORE-04, `2093764`), for declared kinds
  only, as plain text, with an "Öffnen" link to the plugin's own page. Admins set hourly limits per
  plugin (default 500) and per plugin and member (default 20) under Admin → Funktionen →
  "Plugin-Benachrichtigungen". Each send is audited as `plugin.notification.sent` without its
  content or the address.
- Members choose, per plugin notification kind, whether it also reaches them by e-mail (CORE-04, `7be506f`),
  on the new self-service page "Benachrichtigungen" (`/SelfService/Notifications`, linked from the
  self-service dashboard). The inbox is always on. Without a choice the member's earlier e-mail
  opt-out applies, otherwise the plugin's default for that kind. Members can only see and change
  their own choices. The new SQLite table `MemberNotificationPreferences` is created on startup,
  also on existing databases.
- Plugin notifications also reach members by e-mail when their choice on the self-service
  "Benachrichtigungen" page, or else the plugin's default for that kind, enables it (CORE-04, `6872ee8`). The
  e-mail carries the text and a pointer to the inbox; high-priority notifications set the mail
  priority header. A member without an address gets the inbox only. A failed or suppressed e-mail
  never undoes the inbox delivery: the plugin gets `partial`, and the audit row lists the failed
  channel, still without content or address. The same holds when the member's channel choice
  cannot be read; the audit row then lists `*` as failed.
- `scripts/start-plugin-agents.sh` (`d176997`) starts a background Claude Code session named
  `plugin-<name>` in every plugin submodule that has none yet, so the core session can message plugin
  agents directly. After a restart it resumes each plugin's previous session with its history instead
  of starting a fresh one. A resume passes no further flags, because with flags `claude` would
  continue a copy instead of the session itself.
- The core can store files for plugins (CORE-02): a file storage service that checks every file
  against host limits (10 MB per file, JPEG, PNG, GIF, WebP, PDF, plain text and Markdown only, with
  the content checked against the extension), stores it under a random reference instead of its
  name, and audits storing and deleting without recording file names. A plugin can delete only its
  own files.
- New setting `FileStorage:RootPath` for where those files are kept. The default is `App_Data/files`
  under the application folder; the Docker deployments (`compose.yaml`,
  `docker-compose.portainer-test.yml`) set `FileStorage__RootPath=/data/files`, so the files live in
  the persistent volume and the existing `/data` backup covers them. The application refuses to
  start when the path lies inside `wwwroot`, where files would be downloadable without any check.
  A new SQLite table `StoredFiles` is created on startup, also on existing databases.
- Command forms on generic plugin pages can take files (CORE-02). A command field of the new type
  `File` renders a file picker; the form is then sent to the new endpoint
  `POST /api/plugin/page-commands/upload` (signed-in users, antiforgery token, 25 MB per request).
  The host checks every file before the plugin sees it: only fields declared as file fields, required
  files present, the field's file count (at most 10), size, and the type derived from the content.
  The plugin receives references, never the bytes. If the command fails or crashes, the files stored
  for it are deleted again. Forms without a file field send the same JSON request as before. Behind a
  reverse proxy, allow 25 MB request bodies on that path (see `docs/releases.md`).
- Stored plugin files can be downloaded at `/plugin-files/{reference}` (CORE-02, `d516eb1`), by signed-in users
  only. On every request the plugin that owns the file decides whether this member may read it; a
  plugin that does not answer, fails, takes longer than 5 seconds or is deactivated denies. Every
  refusal, like an unknown reference, answers 404, so the address does not reveal whether a file
  exists. Only JPEG, PNG, GIF and WebP images open in the browser; every other file downloads under
  its stored name, and all responses forbid content sniffing, scripts and shared caching.
- Lists and detail views of generic plugin pages can show stored files (CORE-02, `bf4602f`). In a column the
  plugin marks as a file column, each file the host knows for that plugin appears as a small image
  (JPEG, PNG, GIF, WebP) or as a download link with its name and size, both served through
  `/plugin-files/{reference}`, so the plugin still decides on every view. References the host does
  not know, or that belong to another plugin, show nothing. Pages without a file column look as
  before.
- Uninstalling a plugin with "delete data" now also deletes the files it stored (CORE-02, `f00387e`), and the
  deletion is recorded in the audit log as `plugin.data.deleted` with the administrator, the number
  of plugin tables dropped, files deleted and files whose bytes could not be removed (for example
  because the storage plugin holding them is gone; their records are removed anyway). Deactivating
  or uninstalling without "delete data" keeps the files.

### Changed

- `scripts/publish-release-github.sh` lets a public key under `tests/*/Fixtures/` through its forbidden-file check (the architecture tests verify package signatures with it; any other key file stays blocked) and replaces the test instance host name with an example one (`79c069f`).
- `scripts/publish-release-github.sh` now publishes `CHANGELOG.md` to the GitHub mirror as well (after the same replacements and checks as every other file); it was excluded before (`94d4fea`).
- Administration → Konfiguration: the expert table lists only settings that no card manages. It repeated every club, mail, member-number, finance and legal setting and the maintenance flag, so the same value could be edited in two places with different results (`76968d0`).
- Administration → Konfiguration, Wartung, Protokolle and Plugin-Funktionen are no longer shown twice: the page had a tab strip with the same four names as the Administration menu, and its Plugin-Funktionen tab carried a "Plugins verwalten" card that only linked to the menu entry "Plugins". Each menu entry now opens the page for that one function, titled with the menu name; the tab strip and the card are gone (`860163a`).
- A refused sign-in now writes its reason to the server log (no account for the address, wrong
  password, locked, second factor active, no local password), with the account id but never the
  address or the password. The page still shows the same "Ungueltige Anmeldedaten." for every case,
  so until now nothing told an operator why a login failed (`016c234`).
- ClubGear runs on .NET 10 (LTS) instead of .NET 8, whose support ended on 2026-11-10: the core, the
  test project, the Docker images (`dotnet/sdk:10.0`, `dotnet/aspnet:10.0`), the CI image and
  `global.json` move together, and ASP.NET Core, Identity, EF Core and the OpenID Connect handler are
  updated from 8.0.30 to 10.0.15. The database schema is unchanged: an existing database is used as it
  is (checked by signing in, registering and changing the password against a copy of one). Plugins in
  their own repositories keep targeting `net8.0` and load unchanged: the contracts assembly is built
  for `net8.0` and `net10.0` (the `net10.0` asset only where the SDK knows it, so a plugin pipeline on
  the .NET 8 SDK still builds), and the signed Inventar 1.5.0 package installs, activates and renders
  on the new host. The contract version is unchanged (`2822821`).
- "Passwort vergessen?" answers every request after the same minimum time and sends the mail in the
  background, so the response time no longer tells whether an address has an account (`abca000`).
- The background mail queue holds at most one waiting mail per correlation id, so repeated "Passwort
  vergessen?" requests for one account neither fill the 200 places (which would drop other people's
  reset mails) nor flood that inbox faster than the mails are sent (`0a3e0c4`).
- CORE-36 names the login as the first required Selenium scenario (sign-in, wrong password, sign-out,
  password change and reset) and proposes running it against the test instance after each deployment.
- The colours follow the MBC palette (petrol `#007A8A` as primary colour, signal teal `#00B8C7` as
  accent, ink `#0B151B` for text, graphite and light neutrals), defined once in
  `wwwroot/css/mbc-theme.css`. Status colours stay as they were (`d339b1b`).
- Mails the core sends use the editable texts. Values such as a name are now HTML-encoded in the body,
  so a name containing markup can no longer change the mail. Before, the welcome and profile mails
  inserted names unescaped.
- Identity messages (password rules, taken address) are shown in German, and the password rules, which
  include a special character, are stated on registration and the new password forms.
- The Administration menu is now the table of contents of the whole administration, in three
  blocks: Einstellungen (Konfiguration, Mitgliedsarten, Navigation), Zugriff (Berechtigungen, Externe
  Anmeldung) and Betrieb (Wartung, Protokolle, Plugins, Plugin-Funktionen). Every function has exactly
  one entry, named like the page or tab it opens; before, some functions were only in the menu and
  others only on "Administrative Funktionen". "Mitglieder" is no longer repeated in the menu.
- "Administrative Funktionen" has four tabs: Konfiguration, Wartung, Protokolle and Plugin-Funktionen.
  The empty "Datenbank", "Templates" and "Berichte" tabs, the duplicate "Mitgliedsarten" tab and the
  five-row log preview on the configuration tab are removed (each has one place now). The settings
  cards share one neutral style instead of five colours, the raw settings table has German column
  names, and old `?tab=` links to removed tabs open "Konfiguration".
- All administration pages start with the same head, and the menu label, window title and heading of
  a page are identical; the plugin page is called "Plugins" everywhere (it was "Plugin-Administration"
  and "Plugins verwalten"). German umlauts replace ae/oe/ue spellings on these pages (`b3b1d6e`).
- "Datenschutz" moved from the top navigation to the footer. The privacy page now shows the text
  maintained in Admin → Funktionen → Rechtliches instead of the template placeholder.
- `scripts/start-plugin-agents.sh` tells every plugin agent it starts or resumes to send its
  questions and approval requests to the orchestrator session instead of waiting for the user in
  its own session, so they all reach the user in one chat.
- Core backlog: findings from the first plugin Selenium runs against a real host (ServiceBook,
  RentalTool) were recorded. CORE-61: the plugin HTML sanitiser removes `section`, `article`,
  `header` and `footer` together with their content, although the contract docs say layout
  survives. CORE-62: there is no admin UI to create roles or assign them to users. CORE-63: two
  admin controllers depend directly on `ApplicationDbContext`. CORE-64: permissions declared by a
  plugin cannot be granted to roles in the UI, because they never reach the permission table.
  CORE-65: there is no admin UI to link a user account to a member. CORE-66: plugin permission
  keys have no owner, so one plugin can declare and, on uninstall, remove another plugin's keys.
- Plugin contract 1.21.0 adds `IPluginHostContext.MemberSearch` (default answers `[]` and `{}`),
  the interface `IPluginMemberSearch` with `SearchAsync` and `GetDisplayNamesAsync`, the record
  `PluginMemberOption(MemberId, DisplayName)` and the enum value `PluginSchemaFieldType.Member = 9`
  (CORE-56). `IPluginMemberReader` is now documented as returning contact data and not meant for
  pickers. All additions are default-implemented, new or appended, so `MinimumSupported` stays at
  1.13.0 (`9ce5033`).
- Plugin contract 1.21.0 adds `IPluginHostContext.Roles` (default answers `false` and an empty
  list), the interface `IPluginRoleFacade` and the record `PluginRoleOption` (CORE-54). The
  additions are default-implemented or new, so `MinimumSupported` stays at 1.13.0 (`bd35b9e`).
- Plugin contract 1.21.0 adds `PluginPageColumn.IsSignedAmountColumn`, the host-set
  `PluginPageQuery.SortAsNumber` and the parser `PluginPageRows.TryParseAmount` (CORE-55). All
  additions are init-only or static, so `MinimumSupported` stays at 1.13.0
  (`docs/plugin-contract.md`, section 1.21.0; `af75f82`).
- `plugins/Redaktion` is now a submodule, pinned at Redaktion 0.1.0 (`25414a7`): editorial pages
  for formats, submissions with files, review and assignment, and issue planning. It needs Core
  with plugin contract 1.17.0 and is signed with its own new key.
- `plugins/Redaktion` now points at Redaktion 0.2.0 (`d6e308f`, tag `v0.2.0`): the author is
  notified of every status change of a submission, "Zurückziehen" and "Feld entfernen" ask in the
  host's confirmation dialog, and "Ausgabe ändern" opens prefilled; clearing its publication date
  now removes the date. It needs Core with plugin contract 1.20.0.
- `plugins/ServiceBook` now points at ServiceBook 1.1.1 (`7630e0d`, tag `v1.1.1`): the member edit
  tab shows the service book again once a vehicle has entries. In 1.1.0 the tab was empty, including
  the edit and delete buttons, because the host's HTML sanitiser removed the `<section>` around each
  vehicle. Signed with the same key as 1.1.0.
- `plugins/CarInfo` now points at CarInfo 1.0.12 (`33f7c65`, tag `v1.0.12`): an admin-defined field
  pattern can no longer pin a request thread (100 ms match timeout; up to 1.0.11 a pattern such as
  `^(a+)+$` could block for minutes), an invalid pattern is rejected when saved, and the member edit
  tab stays correct under the strict plugin HTML sanitiser. Signed with the same key as 1.0.11.
- `plugins/Finance` now points at Finance 2.5.0 (`de485c8`): booking amounts, account balances and
  statement amounts show their sign, income green with "+" and expenses red with "−", and the
  booking amount column sorts by value. It needs Core with plugin contract 1.21.0.
- `plugins/Finance` now points at Finance 2.4.0 (`85c5ef2`): an admin can switch four-eyes deletion
  of bookings on or off, guarded by the new permission `clubgear.plugin.finance.admin`. An admin
  without a linked member cannot confirm a deletion yet. It needs Core with plugin contract 1.20.0.
- `plugins/Finance` now points at Finance 2.3.0 (`0d35180`): the treasurer page shows each club account
  as a card with name, type, IBAN and balance in its header and an "Aktionen" menu (edit prefilled,
  delete with a red confirmation, disabled with a reason while bookings exist); bookings sit below
  with an inline "Buchung hinzufügen" row, and the assignment status shows as a badge. It needs Core
  with plugin contract 1.20.0.
- `plugins/Inventar` now points at Inventar 1.4.0 (`70fd403`, tag `v1.4.0`): store pages show
  locations as an indented tree, item fields carry example placeholders, the category field suggests
  categories while typing, and a new "Kategorien" page creates, renames and deletes club categories
  (deleting one still in use is refused). Migration 006 seeds the list from existing club items. Its
  Selenium tests have not run yet (no host until CORE-36). It needs Core with plugin contract 1.21.0.
- `plugins/Inventar` now points at Inventar 1.3.0 (`80e1271`, tag `v1.3.0`): an owner can share a
  private store with another member through the member picker, and a club store can be managed by
  a role. The responsible member of an item is now picked instead of read from the full member
  list. The inline "Artikel hinzufügen" row, missing since 1.2.0, is back. It needs Core with
  plugin contract 1.21.0.
- `plugins/Inventar` now points at Inventar 1.2.0 (`2156cd4`, tag `v1.2.0`): every member gets
  "Meine Lager" with private stores and location trees only they see and change; stores are cards with
  a group menu ("Lagerort anlegen" with the parent prefilled), an inline "Artikel hinzufügen" row,
  confirmed deletes, location hierarchy (the never-released 1.1.0) and QR codes. It needs Core with
  plugin contract 1.20.0 and ships QRCoder in its package.
- Generic plugin pages hide the commands a member lacks the permission for, in the page header, in
  the rows and on the detail page (CORE-39). This is display only: running such a command is still
  refused server-side with 403 (`0156f32`).
- The "Spalten" picker on generic plugin pages shows what the member chose instead of the union of
  the columns that happen to be visible, and an empty column now stays hidden in its group also
  after a saved choice (CORE-40, `fb3facb`).
- Generic plugin pages show one visible "Detail" link per row with an entity key, also on pages
  without row commands; before, the link was rendered but hidden (CORE-40). The "Plugin-Ansicht"
  label above the page title is gone, and the command dialog and its messages use real umlauts
  ("Ausführen", "Bitte wählen", "Schließen", "Bitte prüfe …") (CORE-41, `0156f32`).
- All times in the host's views (members, messages, self-service, admin functions, plugin admin)
  are shown in Europe/Berlin, also around the summer-time changes, whatever time zone the server
  runs in (CORE-41). Before, they followed the server's own zone, which is UTC in the Docker image
  (`06dd650`).
- Long text on generic plugin pages keeps its line breaks and wraps long words, in the list and on
  the detail page, instead of running on in one line (CORE-40). The detail page now renders its
  values like the list (icons, files, badges, dates) and shows commands a row marks as
  unavailable (`DisabledCommands`) disabled with their reason, as the list does (`06dd650`).
- The external login speaks German and addresses users with "du" (CORE-41): the callback page for
  an account that is not linked yet ("Dein externes Konto …", "Bitte melde dich …"), the error for
  an unknown or incompletely configured provider, the callback errors and the results of "Verbindung
  testen" on Admin → Externe Anmeldung, which also says "Installiere ein Plugin …" and "Nicht
  verfügbar". The member-action dialog shows "Ausführen", "Bitte wählen" and "Schließen" with real
  umlauts. Log messages are unchanged (`31d02c3`).
- The member flags "Benachrichtigung per E-Mail" and "Benachrichtigung via Matrix" are retired
  (CORE-04, `7be506f`). Members/Edit, Members/Details and the self-service dashboard no longer show them; the
  preferences page replaces them. On upgrade every member who had e-mail notification switched off
  keeps it off as their e-mail baseline. The database columns stay, so older databases and
  rollbacks keep working; the Matrix flag has no successor in core.
- Deleting a plugin's data on uninstall ("Daten löschen") also removes the members' notification
  preferences for that plugin (CORE-04, `8d362a5`) and records their number in the `plugin.data.deleted`
  audit entry. Disabling a plugin or uninstalling it without data deletion keeps them; the members'
  general e-mail choice, inbox messages and delivery records always stay.
- Notification log lines no longer contain recipient addresses or subjects (CORE-04, `a12db21`). They name
  the channel and the delivery id instead, which leads to the delivery record. Affected: the
  suppression warning, the in-app "no inbox" warning, and the SMTP send and sent-folder errors.
- The backlog was brought up to date on 2026-11-19. Plugin statuses that had gone stale were
  corrected (CAR-02, SB-02/03/04 and IAM-02 delivered; RENT-01, FIN-03/04, CAR-04). Items from the
  plugin UX checks were added as CORE-37 to CORE-53. The requirements for the plugin Selenium
  harness are now under CORE-36. The run order and the user's decisions are recorded: "du" form,
  real umlauts, Europe/Berlin times, login policy and group mapping. On 2026-11-20 the generic
  plugin page rendering (CORE-33/38/39/40/41/42) moved ahead of CORE-32 in the run order, and
  INV-01 records the user requirement that every user can build private storage structures. On
  2026-11-21 the user approved CORE-54 (role checks for plugins), CORE-55 (signed amount columns)
  and CORE-56 (restricted member search) as the next core run. On 2026-11-23 the user approved
  CORE-60 (safe first link of an external login to a member: invitation by default, admin-confirmed
  e-mail match as fallback) and a reason-code claim for ignored IdP groups as part of CORE-45.
- Agent rules: every user-facing feature of core and of every plugin now needs a Selenium test
  (`CLAUDE.md`, "Tests"). The test infrastructure does not exist yet; CORE-36 tracks it, together
  with the features shipped without such a test in the meantime.
- Plugin contract 1.17.0 (`MinimumSupported` stays 1.13.0): adds `IPluginHostContext.Files` (default
  implementation deletes nothing), the interfaces `IPluginFileFacade` and
  `IPluginBlobStorageProvider` (the provider interface for the `storage.blob` capability), and the
  record `PluginFileReference` with `ParseArgument` and `ToArgument`. Existing plugins keep loading
  unchanged; see `docs/plugin-contract.md`.
- Plugin contract 1.17.0, upload fields: `PluginSchemaFieldType.File` (appended, value 8),
  `PluginFieldSchema.File` and the record `PluginFileFieldOptions` (`MaxFiles`, `MaxBytesPerFile`,
  `AllowedContentTypes`, each only narrowing the host limits). A value the browser sends for a file
  field is now discarded on every command request; the plugin only ever gets references the host
  stored in that request.
- Plugin contract 1.17.0, downloads (`d516eb1`): `IPluginPageProvider.CanReadFileAsync` decides per member
  whether a stored file may be downloaded. Its default implementation denies, so existing plugins
  expose no file until they override it.
- Plugin contract 1.17.0, file columns (`bf4602f`): the init-only `PluginPageColumn.IsFileColumn` (default
  `false`) marks a column whose cells hold stored-file references.
- The Portainer deploy jobs can install the plugins as well. With `CLUBGEAR_URL`,
  `CLUBGEAR_ADMIN_EMAIL` and `CLUBGEAR_ADMIN_PASSWORD` set for an environment, `deploy-test` and
  `deploy-production` install and activate the signed package of every plugin submodule after the
  redeploy, at the version the Core commit pins. Without those variables nothing changes.
- `plugins/RentalTool` now points at RentalTool 0.4.0 (`d3d20e5`, tag `v0.4.0`): condition and damage photos on
  rentals, stored through the host file storage. It needs Core with plugin contract 1.17.0 or later and adds
  its own table `plugin_clubgear_plugin_rental_photos`; no Core schema change.
- `plugins/RentalTool` now points at RentalTool 0.3.0 (`f1a13ba`, tag `v0.3.0`). Each rental page row offers only
  the commands that are allowed for it. No schema change.
- `plugins/RentalTool` now points at RentalTool 0.2.0 (`5dd8afd`, tag `v0.2.0`): an "Übersicht" page with
  landlord figures, and filter words such as `#gemietet` or `#zahlung` in the request search. No schema change.
- `plugins/RentalTool` now points at `6d567b1`, which tracks the signed `RentalTool-0.1.0.zip` itself.
  The previous pointer `2aab5c2` had only its checksum and signature, so CI could not install it.
- `scripts/install-plugin-release.sh` now exits with an error when the install or the activation
  fails. Before, it printed the error response and still reported success (`1706771`). It also
  works under Alpine/BusyBox now: before, it ended silently while reading the login page, so
  the first CI plugin install in pipeline 150 failed with no message. After an upgrade it now activates the plugin
  again, because an upgrade alone leaves the old version, or no version, loaded until the next restart
  (CORE-34 in `docs/backlog/core-platform.md`).

- `plugins/ServiceBook` now points at ServiceBook 1.1.0 (`dc62e65`, release commit `4377f75`), which is signed with a **new key
  pair** because the private key behind 1.0.0 to 1.0.4 was lost. An installation that pinned the old
  ServiceBook public key rejects 1.1.0 until the new `dist/signer-public.pem` is registered.
  `PLUGIN-SHA256SUMS` and `plugins/aktivierung.md` carry the 1.1.0 values.
- The Core pipeline takes plugin packages from the plugin repositories instead of building them.
  ServiceBook now tracks its release zip and binary signature in `dist/`, as Finance already did, so
  `PluginPackageSignatureVerificationTests` finds them in CI. Since `b978597` removed `package-plugins`
  that test failed in CI for ServiceBook and CarInfo with "Package not found". CarInfo does the same
  from `69a0a8d` (still 1.0.11, package unchanged), which `plugins/CarInfo` now points at.

### Fixed

- Administration → Mailtexte could not be opened: the page ended in "Es ist ein Fehler aufgetreten" because its controller looked for the view in the wrong folder. The editable mail texts (welcome, profile updated, password reset) could therefore not be changed, and the mails kept their defaults. Affected every build since the page was introduced (`ec9adf4`).
- Administration → Plugin-Funktionen: a dialog whose fields have a capitalised key (for example "Name" and "Description" of a plugin's "Grund anlegen" dialog) submitted nothing, so the plugin answered "Name ist erforderlich." although the field was filled. The dialog rendered the key as written but looked it up in lower case. Dialogs whose field keys are all lower case were not affected; since the dialog was introduced (`1a3dccd`).
- The CI job `ui-login` could not start: it installed Ubuntu's `chromium` package, which is only a stub that needs snapd, so the job ended with "chromium: command not found" and the login check never ran. It now installs Google Chrome from its `.deb`; Selenium fetches the matching driver. Affected the job since it was introduced (`19712f3`).
- On the test instance the app answered with `http://` addresses in redirects (to the login, to "Zugriff verweigert")
  and saw every visitor as the proxy address, because it ignored the proxy's forwarded headers. The test stack
  now sets `ASPNETCORE_FORWARDEDHEADERS_ENABLED`; the rate limits count per visitor again. Applies to the Portainer
  stack only after its compose file is pasted into Portainer once more. Affected the test instance since it exists (`b65ff81`).
- The "Mitglieder" entry in the navigation was shown to every signed-in account, although the members
  list needs the `MembersRead` permission: a member with self-service rights only saw a link that led to
  "Zugriff verweigert". The entry now appears only for accounts that may open it. The page itself was
  always protected on the server; only the link was misleading. Affected every signed-in account since
  the navigation was introduced (`861dd56`).
- Signing in no longer fails when the e-mail field holds a leading or trailing space, which phone
  keyboards and autofill add. Affected every sign-in since the login page was introduced (`d339b1b`).
- The page content no longer sits directly under the navigation bar: the intended top spacing of
  the main area was defined in a stylesheet the layout never loaded, so it never applied. Affected
  every page since the shell was introduced.

- Signed-out visitors no longer see "Mitglieder" or plugin entries (for example Inventar) in the top
  navigation. The links only led to the login page, because every member and plugin page needs a
  signed-in user; no data was exposed. "Mitglieder" was shown since `2cb1d59` (2026-05-30), plugin
  entries without a required permission since `4a3af04` (2026-06-15). Fixed in `5e1a069`.

- Admin → Rollenrechte now lists and grants the permissions an installed plugin declares as soon
  as the plugin is installed, active or not (CORE-64, `3809a70`). Since role grants were
  introduced (`b1f0626`, 2026-06-11) the page and its `Grant` endpoint knew only keys the startup
  seed had stored, so a plugin installed while the host was running had ungrantable permissions
  until the next restart. Only keys declared by an installed plugin are
  accepted; disabling a plugin keeps its keys and grants, uninstalling still removes both.
- The SMTP guardrail test also scanned agent worktrees under `.claude/worktrees/` and failed as
  soon as one existed, because it took their copy of the sanctioned SMTP channel for a second
  sender. It now skips `.claude/`, as it already skipped `.crispy-worktree`.
- `scripts/start-plugin-agents.sh` skipped plugin sessions that had ended in state `failed`,
  reporting them as already running, so those plugins got no agent. It now counts a session as
  running only when it has a live process. Broken since the script first checked for running
  sessions (`f26ba6d` and earlier).
- A clean Release build failed with `/warnaserror` on .NET SDK 8.0.421 and later: analyzer CA2024
  flagged the member CSV import, which looped on `StreamReader.EndOfStream` inside an async method
  (code from `2cb1d59`, 2026-05-30; older SDKs did not report it, incremental builds hid it). The
  import now loops on `ReadLineAsync` until it returns null; behaviour is unchanged.
- Plugin form dialogs (member plugin actions, generic plugin page commands, Admin → Funktionen
  plugin commands) did not scroll: a form taller than the window cut off its footer, so the
  "Ausführen" button could not be reached. Affected since the dialogs shipped in June
  2026 (`da961d3`, `494e066`, `6e5d871`). The form is now the dialog content itself, so the body
  scrolls and the footer stays visible.
- `scripts/start-plugin-agents.sh` started a duplicate copy of a plugin session that was alive but
  waiting, because a live session reporting status "blocked" did not count as running (since
  `ef0de62`, 2026-11-22; before that since `22c3caf`, 2026-11-19). Any session that reports a
  status now counts as running and is skipped.
- Deleting a plugin's data (plugin admin "Löschen" with "delete data") left every member's
  column choices for that plugin's pages behind, ever since those choices shipped in 2026.10.0
  (table `PluginPageColumnPreferences`, 2026-10-08). They are now removed with the data, and the
  `plugin.data.deleted` audit entry reports their count as `columnPreferencesDeleted`. Disabling
  or uninstalling without "delete data" still keeps them (CORE-40, `473c696`).
- The result message of a command on a generic plugin page (for example an offer price or a new
  order number) was dropped by the page reload, ever since generic plugin page commands shipped in
  2026.7.0 (2026-06-16). It now survives the reload and is announced in a status region, with
  "Aktion ausgeführt." when the plugin sends none, and focus returns to the command's button. A
  command that returns a file shows its message without reloading (CORE-38, `82f9f42`).
- A field error for a command form field whose key contains capital letters (for example
  `Betrag`) was not highlighted at the field on a generic plugin page, only the general message
  showed, ever since generic plugin page commands shipped in 2026.7.0 (2026-06-16). Field keys now
  match regardless of case, in the command form and in the inline create row (CORE-42, `b705120`).
- Plugin background jobs received a host context that threw `NotSupportedException` on every member
  (`Metadata`, `Members`, `MemberActions`, `Persistence`, `Permissions`), so a job could not use the
  host at all. Broken since background jobs shipped in June 2026 (`2bd7935`, CORE-17). A job now
  receives the same context it gets at construction: built for the system principal, with `Actor`
  answering `null` and `Permissions` answering for the system principal. No new data becomes
  reachable.
- Every generic plugin list page (for example RentalTool's "Mietangebote") failed with an error page on
  databases created before 2026-10-08: "no such table: PluginPageColumnPreferences". The per-user
  column-preference table came with `9b527ff` only as a generated EF migration, which startup never
  runs, so only new databases had it. Released since 2026.11.4. Startup now creates the table
  idempotently. A new architecture test fails for any table that enters the model without such a
  step, and the second test covers an upgraded database.
- `scripts/deploy-portainer.sh` discarded Portainer's response when the stack redeploy failed, so a
  failed `deploy-test` or `deploy-production` job only logged "returned error: 500" without the reason.
  It now prints Portainer's error message (`1ffd4b4`). This has affected every failed deploy since the script was added.
- The plugin admin list showed the literal text "v@plugin.PluginVersion" instead of each plugin's version,
  and the member edit form never showed the "ungültig" badge next to an undeliverable address. Razor
  read both expressions as e-mail addresses because a letter preceded the `@`. Broken since the plugin
  admin redesign (`4058048`) and the badge's introduction (`3980751`), both first released in 2026.11.4. An
  architecture test now rejects that pattern in all views.
- `ServiceBookDependencyActivationSmokeTests` verified the historical ServiceBook 1.0.3 package against
  the plugin's current `dist/signer-public.pem`. Since the ServiceBook pointer moved to 1.1.0 (`22fa8ea`)
  that is the rotated key, so both smoke tests failed with "Package signature validation failed". They
  now use the pre-rotation public key, kept as a test fixture; signature checking is unchanged.
- `PLUGIN-SHA256SUMS` carried a line for the unversioned legacy `plugins/CarInfo/dist/CarInfo.zip` whose
  hash never matched any committed version of that file, so `shasum -c` on the manifest always reported a
  failure. The line is removed; versioned CarInfo packages are unaffected.
- `PLUGIN-SHA256SUMS` listed a stale hash for `ServiceBook-1.0.1.zip`. The package was rebuilt in the
  plugin repository (`0b88e14`) and the manifest was never updated, so verifying that file against the
  manifest failed. The entry now matches the published `.sha256` and signature.

### Removed

- The `package-plugins` CI job. It re-signed CarInfo, ServiceBook and Finance inside the Core pipeline
  and therefore required their private signing keys as Core CI variables, yet no later job used the
  packages: the tests reference no plugin package and the container image excludes `plugins/`. Plugins
  are packaged and signed only in their own repositories. The variables `CARINFO_SIGNING_KEY`,
  `SERVICEBOOK_SIGNING_KEY` and `FINANCE_SIGNING_KEY` are no longer read and should not be created.

### Security

- The administration sent the SMTP and IMAP passwords to the browser in plain text: the configuration dialogs filled the password fields with the stored value, and the "Alle Einstellungen (Experten)" table showed them in readable text fields. Both now never receive a credential; the dialog says whether one is set, and saving an empty password field keeps the stored one (a password is replaced by typing a new one). Affected every release with these dialogs and needs an administrator session to see (`76968d0`).
- The member picker search (`POST /api/plugin/page-member-search`) returns no contact data and no
  member number, needs a term of at least 3 characters, caps results at 20 (the picker asks for 10),
  allows 60 requests per minute per user and answers `no-store`. It only answers for a `Member`
  field of a declared command the user may run. The query text is neither logged nor audited
  (CORE-56, `9ce5033`).
- Member-action dialogs mask Secret fields as password inputs and never prefill Secret or File
  fields. Since member actions shipped (`96359c7`, first released in 2026.10.0) a Secret field was
  a plain text box, so a typed secret was readable on screen, and a value a plugin put on its own
  action button in its slot HTML (`data-plugin-action-arguments`, or a `defaultValue` in the
  button's schema) was filled into it in clear text. Action buttons the host renders itself carry
  neither, so only plugins that ship such buttons were affected. Generic plugin pages, which prefill
  from `DefaultValue` since contract 1.20.0 on this unreleased branch, already skipped Secret and
  File fields. Values are still set as DOM properties or escaped attributes, never as markup
  (`31d02c3`).
- The host now refuses to load a plugin whose code manifest declares a permission that its
  `plugin.json` did not declare at install. Until now the runtime permission check accepted any
  permission the plugin's code declared, while the admin only saw and assigned the `plugin.json`
  ones. A plugin could therefore gate its commands on permissions the admin never saw: core
  permissions, another plugin's permissions, or a `*.member.write` key, which the host also grants
  to every member with self-service profile editing. This has been possible since the plugin
  runtime boundary of 2026-05-31 (`d32e261`), so every release up to and including 2026.11.4 is
  affected. Plugins whose two declarations match are unaffected.
- The host now refuses to load a plugin whose code declares a notification kind, or a default
  channel for a kind, that its `plugin.json` did not declare at install. Until now the loader only
  checked the format of the code-declared kinds, so a plugin could send notification kinds the
  admin never saw on the plugin detail page. Affected `release/2026.11.0` from the CORE-04 merge
  `6d9681d` (pushed 2026-11-20) until this fix; no release shipped with it.
- Plugin member slots (detail cards, edit tabs, status badges, actions) can now declare a
  `RequiredPermission` (plugin contract 1.18.0), which the host checks before it constructs the
  provider. A key the manifest does not declare is refused at load time. Until now the host checked
  only action permissions, so every user with `members.read` saw every plugin's member cards, edit
  tabs and badges unless the plugin checked for itself; Finance showed masked IBAN, mandate reference
  and payments that way. Existing plugins keep loading unchanged and stay exposed until they declare
  the permission or check it themselves.
- Generic plugin page commands are no longer dispatched to the plugin when a hand-crafted request
  names a command key the page does not declare (now 404), or comes from a user without the page's
  list permission (now 403). Previously `POST /api/plugin/page-commands` checked only the command's
  own permission, and an undeclared key skipped even that. The host UI never sent such requests, so
  no UI flow changes.
- `System.Security.Cryptography.Pkcs` is pinned to 8.0.2. MimeKit 4.17.0 pulled in 8.0.1, which has two
  denial-of-service advisories (GHSA-846f-f764-76mx, high; GHSA-2fmv-rv2c-59x7, moderate). The CI
  dependency audit fails on them, so no pipeline has been green since the advisories were published,
  including the one for release 2026.11.4.

## 2026.11.4 — 2026-11-16

### Added

- Every green `main` pipeline now deploys the commit image to the Portainer test stack
  (`deploy-test`), and `deploy-production` deploys the same image to production on a manual click.
  Both use `scripts/deploy-portainer.sh` and fail when the new container does not come up. Setup and
  the required variables are in `docs/gitlab-ci.md`. (`dc562d7`)
- The rental plugin (`clubgear.plugin.rental`, repository `plugin-rental`) is tracked as the
  submodule `plugins/RentalTool` (`be1a46f`); its signed 0.1.0 package is listed in
  `PLUGIN-SHA256SUMS`. RENT-01 in `docs/backlog/plugins.md` is now `partial` and lists
  the core capabilities it still waits on.

### Changed

- `docker-compose.portainer-test.yml` pulls the image from the GitLab registry through
  `${CLUBGEAR_IMAGE}` instead of a `clubgear:test` image built by hand on the host. An existing
  Portainer stack must be updated to the new file once.

### Removed

- The manual `deploy-podman-production` job and its shell-runner setup. Production deploys through
  Portainer now.

## 2026.11.3 — 2026-11-10

### Added

- Plugin administration has a "Provider-Auswahl" block (CORE-14). Administrators choose which active
  plugin serves a single-active capability such as `storage.blob`, or keep the core default.
  Plugins competing for one capability, and a selected plugin that is no longer active, are shown
  as warnings. Every change is audited (`plugin.provider.selected`).

### Changed

- A plugin provider for a single-active capability runs only once an administrator selects it.
  Before, `IPluginProviderRegistry.Resolve` used the plugin with the first module id, so installing
  one storage plugin would have silently taken over. No core feature called `Resolve` yet, so no
  installation behaves differently today.
- `scripts/publish-release-github.sh` replaces personal identifiers (internal GitLab host, local
  home paths, the maintainer's name in examples) in the exported snapshot and aborts if any remain.
  Mirror commits are authored by the public GitHub account instead of the local Git identity.
  Releases up to 2026.11.2 contain these identifiers in the mirror.

## 2026.11.2 — 2026-11-10

### Security

- Plugin navigation entries whose route contains whitespace or control characters are now
  dropped. Since 2026.11.1 a route such as `/<tab>/evil.example` passed the app-relative check,
  and because browsers strip tabs and newlines it became the off-site link `//evil.example`.
- Plugin HTML keeps `name` only on `input`, `select`, `textarea` and `button`. Since 2026.11.1 a
  plugin section could put `name` on a `<form>` or `<img>` and so overwrite `document` properties
  such as `document.querySelector` for the whole host page.

## 2026.11.1 — 2026-11-09

### Security

- **Plugin-supplied HTML is sanitised before rendering (CORE-31).** Since self-service sections and
  member edit tabs were introduced, the host rendered their plugin HTML unfiltered with `Html.Raw`.
  A plugin that echoed member input unencoded thereby enabled stored XSS against whoever opened the
  profile or edit tab, often an administrator. Core had neither a sanitiser nor a CSP.
  `MemberEditTabSlot.Content` and `SelfServiceProfileSection.HtmlBody` now go through a strict
  allowlist (new dependency HtmlSanitizer 11.0.26). Scripts, styles, event handlers and
  `javascript:`/`data:` links are removed; forms and ordinary markup stay. Plugin nav routes must be
  app-relative, and schema field keys and constraint values (`minLength`, `maxLength`, `min`, `max`) are escaped in the plugin JS. Plugin HTML may keep host action buttons with their `data-*` schemas, so their values must not become markup. **Behaviour change for plugins:**
  inline scripts in plugin HTML no longer run. Edit tabs render inside the host's member edit form,
  so they no longer carry any form controls. Otherwise plugin markup could have posted fields such
  as `OauthID` along with that form. Ids in plugin HTML are prefixed with `plugin-content-`, and
  host-reserved attributes are removed. The self-service handler takes its endpoint from the server,
  and an action button inside plugin content takes module, member and endpoint only from the host
  container (`data-plugin-action-endpoint`, `data-plugin-module-id` and `data-plugin-member-id` are
  removed from plugin HTML). Without this, a plugin button could have redirected an action, together
  with the antiforgery token, to a foreign endpoint, or acted for another plugin. The ServiceBook edit tab is affected until SB-04 is
  released.

### Fixed

- **Plugin self-service forms can be submitted.** The host now submits `<form data-action-key>` in
  self-service sections as JSON to the action endpoint and shows the message and field errors.
  Before that, no handler existed, so Finance's IBAN form only reloaded the page.

### Added

- **Plugins can find out which member is acting (plugin contract 1.16.0, CORE-29).**
  `IPluginHostContext.Actor.GetMemberIdAsync()` returns the member linked to the signed-in user,
  or `null` for anonymous callers, users without a linked member and host-initiated calls. The
  host takes the identity only from the authenticated principal and the explicit member link, never
  from command arguments, and never links a member by e-mail on this path. The change is additive:
  existing plugins load unchanged, and `MinimumSupported` stays at 1.13.0. Requested by the
  Redaktion plugin for "submitted by" and "my submissions".

### Changed

- **Core backlog: the Redaktion plugin's core dependencies are recorded and prioritised.** The new
  item CORE-29 (plugin page commands cannot tell which member is acting) is filed in
  `docs/backlog/core-platform.md`. EDIT-01 now points at the `plugin-redaktion` repository and
  names its blockers: CORE-02, CORE-14, CORE-15, CORE-04 and CORE-29. `docs/backlog/next-runs.md`
  orders those runs first. Also filed: CORE-30 (a command form cannot depend on the selected row),
  the file field type as the contract-facing half of CORE-02, and CORE-31 (security). The host
  renders plugin-supplied HTML in self-service sections and member edit tabs unsanitised, contrary
  to GR-008. Later filed from the plugin adoption: CORE-32 (read access to a declared dependency's
  data) and CORE-33 (pre-filled forms and confirmation on generic plugin pages).

## 2026.11.0 — 2026-11-09

### Changed

- **Core's architecture tests no longer depend on plugin source.** The test project referenced
  `plugins/CarInfo`, `Finance`, `Inventar` and `ServiceBook` directly, so a change made only inside
  a plugin could stop core's tests from compiling (CORE-28). The 17 plugin-specific test files were
  removed. Porting them into the plugins' own repositories is tracked as CAR-03, FIN-03, INV-03 and
  SB-03 in `docs/backlog/plugins.md`. Core tests that used plugin types for convenience now use
  in-repo samples. Real plugins remain covered by the loader's load-time isolation scan and the
  source scan in `PluginBoundaryTests`. The public GitHub snapshot's test project can therefore
  compile without `plugins/`.

### Fixed

- **The architecture test project compiles again.** Since at least 2026-10-08 (`9b527ff`, new
  constructor parameters on `PluginPageController`/`PluginPageApiController`), and after the plugin
  pointer bump in release 2026.10.0, it failed with 98 compile errors. Nobody noticed because the
  verification step ran `dotnet test --no-build` after a root build that never compiles the test
  project. The documented verify command no longer passes `--no-build`.

- **Plugin author documentation describes the constructor rule of contract 1.13.0 again.** Since
  CORE-18 (`9bd0197`, 2026-09-05) the host rejects any plugin whose contribution classes lack the
  single public `(IPluginHostContext)` constructor, but `docs/architecture/plugin-authoring-guide.md`
  and `docs/architecture/identity-provider-plugins.md` still told authors to write parameterless
  providers, showed examples without that constructor and used `requiredCoreVersion: ">=1.10.0"`.
  A plugin copied from those examples would not load. Both guides now state the rule, every example
  carries the constructor and declares `>=1.13.0`, and the authoring guide documents the 1.15.0
  icon columns (`PluginPageColumn.IsIconColumn`). The CORE-13 section of
  `docs/backlog/core-platform.md` no longer lists CORE-16/17/18 as open blockers.

- **A contract-version architecture test no longer pins a specific `ContractVersion.Current`.**
  `Slice1IdentityProviderContractTests` asserted `Current == 1.13.0`, which went stale the moment
  `Current` advanced additively to 1.14.0 and then 1.15.0 in earlier work, without anyone noticing
  because nothing ran the test in between. It now only asserts the CORE-18 floor
  (`MinimumSupported == 1.13.0`), which is the fact that commit actually fixed, so it will not go
  stale on the next additive bump.

## 2026.10.0 — 2026-10-26

Second public core release. Artifact: `clubgear-2026.10.0.tar.gz` (plus `.sha256`).
See `docs/releases.md` for how to verify, load and run it.

### Changed

- **Plugin-Backlog nachgeführt: Inventar-Vertragsadoption (INV-02) als `delivered` markiert.**
  `docs/backlog/plugins.md` spiegelt jetzt wider, dass `plugins/Inventar` seit Commit `0d5f476`
  (Tag `v1.0.0`) den kanonischen `T(IPluginHostContext)`-Konstruktor auf beiden Provider-Typen
  nutzt und Contract `>=1.13.0` deklariert; keine Core-Verhaltensänderung, reine
  Backlog-Buchführung.

- **Mehrzeilige Plugin-Detailkarten-Texte werden als Factsheet statt als Fließtext dargestellt.**
  Der generische Kartenkörper (`MemberDetailCardSlot.Body`) auf Mitglieds- und Selfservice-Seiten
  respektiert jetzt Zeilenumbrüche (CSS `white-space: pre-line` auf
  `[data-plugin-slot="detail-cards"] .card-body p`), statt sie zu einem einzigen Satz
  zusammenzufassen. Rein darstellungsseitig, keine Vertragsänderung; genutzt vom CarInfo-Plugin für
  eine Fahrzeug-Kachel pro Fahrzeug mit Kennzeichen, Farbe und Zusatzfeldern als eigene Zeilen.

- **Eine Spalte einer generischen Plugin-Seite kann als Icon-Spalte markiert werden.** Contract
  1.15.0 ergänzt die binärkompatible init-only Eigenschaft `PluginPageColumn.IsIconColumn`
  (Default `false`). Ist sie gesetzt, rendert der Host den Zellwert in Listen- und Detailansicht
  als Bootstrap-Icon (`<i class="bi {Wert}">`) statt als Text — dieselbe Darstellung, die
  `PluginPageCommand.Icon`/`PluginNavEntry.Icon` bereits nutzen, jetzt pro Zeile. Angefragt von der
  Inventar-Plugin-Session für eine Lagerort-Funktion mit Icon je Eintrag; die Fähigkeit selbst ist
  generisch und an keine Plugin-Kategorie gebunden.

- **Plugin-Navigationseinträge können thematisch gruppiert werden, und ein Modul kann mehrere
  generische Seiten registrieren.** Contract 1.14.0 ergänzt die binärkompatiblen init-only
  Eigenschaften `PluginNavEntry.GroupKey`, `GroupLabel`, `GroupIcon` sowie
  `PluginPageProviderContribution.PageKey`. Navigationseinträge, die denselben `GroupKey` teilen,
  erscheinen in der Hauptnavigation als ein gemeinsames Dropdown statt als mehrere flache Links.
  Zuvor löste der Host für ein Modul immer den zuerst registrierten Seiten-Provider auf, unabhängig
  vom angeforderten `pageKey` — ein zweiter `AddPageProvider`-Aufruf war daher nie erreichbar. Der
  Host wählt jetzt zuerst eine Contribution mit passendem `PageKey`; ein Modul mit genau einem
  Provider ohne `PageKey` verhält sich unverändert wie vor 1.14.0. `docs/architecture/plugin-authoring-guide.md`
  bekommt dafür neue Beispielabschnitte unter "UI-Erweiterungen registrieren" — bisher war
  `AddNavEntries`/`PluginNavEntry` dort gar nicht erklärt.

- **A generic plugin list page can render one table per row-group instead of a single shared
  table, and each table hides columns it has no data for.** `Views/PluginPage/Index.cshtml`
  recognises a reserved row key, `GroupTitle` (same convention as the existing
  `AvailableCommands`/`CommandArguments` keys — no contract change, no `ContractVersion` bump): a
  row carrying a non-empty `GroupTitle` starts a new table containing itself and every following
  row up to the next `GroupTitle` row. A page that never sets it renders exactly as before, one
  table holding every row. Within each table, a column with no value on any of that table's rows
  is omitted — unless the signed-in user has saved an explicit column choice for that page (see
  below), which then applies uniformly across all of that page's tables instead.
- **Column visibility on a generic plugin list page is a per-user, per-page preference.** New
  `PluginPageColumnPreference` table/migration and `IPluginPageColumnPreferenceService`; a column
  picker (checkbox dropdown, listing every page column) in the page header posts the user's
  hidden-column choice to `POST /api/plugin/page-column-preferences` (`moduleId`, `pageKey`,
  `hiddenColumns`), scoped to that user via `UserManager.GetUserId`. No permission check beyond
  `[Authorize]`: visibility is a personal display preference, not an authorization boundary — the
  page's own `ListPermission` already gated whether this user may see the page at all. Absence of
  a saved preference falls back to the per-table empty-column hiding above.
- Both land together because Finance's FIBU page is their first consumer: it now tags each
  Vereinskonto/Sachkonto header row with `GroupTitle`, so the page renders one table per
  account/Sachkonto, each showing only its own populated columns by default.

- **The specialist-agent workflow now applies explicit least privilege, evidence-based handoffs,
  bounded evaluator loops, and risk-based verification.** Read-only agents run in plan mode; each
  role now has clearer stop and escalation conditions, prompt-injection boundaries, acceptance-
  criterion traceability, and review standards derived from current agent and software-engineering
  guidance.

- **Die Administration erhält einen Menüpunkt "Externe Anmeldung"**, der auf die bereits
  bestehende generische Identity-Provider-Verwaltung (`Admin/ExternalLogin`) verlinkt. Die Seite
  selbst existierte und rendert jedes Plugin-`GetConfigSchema()` bereits korrekt; sie war nur über
  keinen Link erreichbar (`Views/Shared/_Layout.cshtml`). Zusätzlich wurde die Aktionen-Spalte der
  Provider-Übersicht aufgeräumt: Konfigurieren/Aktivieren in einer Zeile, der Verbindungstest mit
  seiner Status-Meldung in einer eigenen Zeile darunter statt nebeneinander, plus Icons statt
  reinem Text — rein darstellungsseitig, keine Vertragsänderung.

### Fixed

- **Schema-basierte Plugin-Seitenaktionen reagieren wieder auf Klicks.** Die Modal-Instanz wird
  erst beim Öffnen/Schließen aufgelöst, weil Bootstrap im Layout nach dem Seiteninhalt geladen wird.

- **Ein Plugin-Upsert über SQLite's `INSERT ... ON CONFLICT DO UPDATE SET` wurde fälschlich als
  Tabellennamen-Verstoß abgelehnt.** `PluginSchemaNamePolicy.ValidateSql`s Regex behandelte jedes
  `UPDATE` als Tabellenreferenz und erfasste bei `DO UPDATE SET` das Wort `SET` selbst als
  (angeblichen) Tabellennamen — der folgende Präfix-Check schlug dann immer fehl. Betraf jedes
  Plugin, das ein Upsert so schreibt, u. a. `FinanceDataService.SetBudgetAsync` seit 2.0.0; nur
  nie aufgefallen, weil die xUnit-Tests gegen eine Fake-`IPluginDataStore`-Implementierung laufen,
  die `ValidateSql` gar nicht aufruft. Ein `(?<!DO\s+)`-Lookbehind vor der `UPDATE`-Alternative
  behebt es.

- **`CLAUDE.md` points at `AGENTS.md` again, so every agent reads one set of rules.** The file had
  been replaced with 59 lines of inlined, divergent instructions. Because Claude Code loads
  `CLAUDE.md` and not `AGENTS.md`, four mandatory rules silently stopped applying to Claude
  sessions — the changelog obligation above all, plus the single-source version rule, the
  `.crispy/08_changelog.md` warning and the verification note. Conversely the architecture and
  change-discipline rules that had been added to `CLAUDE.md` were invisible to every other agent.
  The two files' contents are merged into `AGENTS.md`, `CLAUDE.md` is a pointer again, and
  `AGENTS.md` now says so in its first paragraph so the split does not reappear.

- **The agent instructions no longer pin facts that go stale.** They claimed 772 passing tests as
  of `01bb36d` and contract version 1.10.0; the suite has since grown and `ContractVersion` is at
  1.13.0. The pinned test count is removed with a note explaining why, and the contract version is
  referenced by file instead of by number.

- **The .NET verification stop hook now resolves from the core project root.** It no longer fails
  with a missing-script error when Claude runs the hook while the working directory is a plugin
  submodule.

- **The backlog no longer claims CORE-22 and CORE-23 are open after both were finished.**
  `docs/backlog/core-platform.md` said item 4 of CORE-22 (the `plugins/aktivierung.md` version
  drift) was still open and counted "four items" when it already listed six; it also left CORE-23
  (the Finance submodule URL and the embedded `plugins/IamOidc` `.git` directory) marked `open`
  after both were repaired locally and guarded by `PluginBoundaryTests.cs` and a mirrored CI shell
  check. Both items are now recorded `delivered`, the stale item count is corrected, and the June
  2026 list's separate mandate to restructure the authoring and activation guides by plugin
  category is dropped from CORE-22 item 4 — it remains filed as `CG-BL-050` and is pointed at
  `docs/backlog/next-runs.md` run 6 instead of blocking a record correction.
  `docs/backlog/next-runs.md`'s run 2 is marked done to match.

### Added

- **Distributed backlog and TODO documents are now consolidated into one roadmap.** `docs/backlog/inbox/` preserves the collected source snapshots and their final dispositions; missing retained work is now canonical as CORE-25 (first-run installer), CORE-26 (radius search), CORE-27 (plugin authoring/template) and BDAY-01 (greeting automation). `docs/backlog/ROADMAP.md` provides the prioritised Mermaid programme view with phases, dependencies, parallel work and repository ownership. Duplicate source files outside `docs/backlog/` were removed.

- **Two agent rules that only existed as prose are now enforced by hooks.** A `Stop` hook
  (`.claude/hooks/verify_conventions.py`) refuses to end a turn when `CLAUDE.md` is anything other
  than the pointer `@AGENTS.md`, or when files outside `plugins/` changed without a new
  `CHANGELOG.md` entry; it gives up after three reminders for the same diff so it cannot loop. A
  `PreToolUse` hook (`.claude/hooks/guard_plugin_edits.py`) blocks `Edit`/`Write` under `plugins/`
  and points at the submodule repository instead, moving the check the CI `submodules` job does
  after a push to before the write. Both rules had been broken silently in this repository.

- **The agent instructions now carry the rules this iteration established.** `AGENTS.md` records
  that plugins are git submodules and must never be scaffolded from inside the core tree; that
  `PluginIsolationScanner` is the single source of truth for the forbidden core namespaces, so the
  source and runtime gates cannot drift apart; that contributions are rented through
  `IPluginContributionActivator` and the lease must be disposed; and how the contract floor moves
  when a shape is removed, with adoption filed in `docs/backlog/plugins.md`. It also points at
  `ADRs/0003-plugin-submodule-hygiene.md`, `docs/plugin-contract.md` and
  `.claude/claude-security-guidance.md`, which no instruction file had referenced before.

- **The backlog now says which iterations come next, not only which items are open.** `docs/backlog/next-runs.md` groups the open items into scoped runs — one repository per run, so a core run never edits a plugin submodule and vice versa — states why each cut falls where it does, and carries a ready-to-paste task statement per run. Like `domains.md` it is a view: the item files stay the source of truth.

- **The backlog records what shipped, and the sequencing view leads with the seam instead of its
  blockers.** CORE-16, CORE-17 and CORE-18 are `delivered`, each with its commits and a dated note
  on what landed and what stayed open by design; CORE-13's blocker list records that all three are
  cleared, so increment 2 is unblocked and CORE-14 now sits directly behind it — both hinge on the
  same constructor-time duplicate-key failure in `NotificationService`, so they are one unit of
  work. CAR-02 is `partial`, not `delivered`: its source is adopted but no release is cut, so the
  plugin still does not activate; it carries a note on what the first adoption established for the
  four that follow. Two items were filed from that adoption — `CORE-22` item 5, because the
  canonical-constructor example in `docs/plugin-contract.md` shows a field that is assigned and
  never read and therefore fails CI under `/warnaserror` while building clean locally, and a new
  `CORE-24`, because a plugin declares its version and contract floor twice and nothing compares
  them. That second one is asymmetric: a stale `plugin.json` fails closed and reports itself, while
  a stale in-code manifest fails open — CarInfo had shipped in exactly that state.

- **A plugin that reaches into core namespaces is now refused when it is activated, not when it is
  used (CORE-16).** Until now the isolation check ran only on route handlers and capability
  delegates, so a plugin whose provider or module touched `ClubGear.Services`, `ClubGear.Data`,
  `ClubGear.Controllers` or `ClubGear.Models` looked installed and healthy and only blew up the
  first time an administrator opened the page that used it. The check now runs at load time: the
  module entry point is scanned **before** it is constructed, so `RegisterContributions` never
  executes for a violating plugin, and every declared contribution type — member providers,
  services, background jobs, audit sinks, identity providers, self-service sections — must resolve
  from the plugin's own assembly and pass the same scan. A refusal names the plugin, the offending
  type and the forbidden reference, and appears in plugin administration as the module's last
  error; the other plugins activate as before. The scan also inspects the parameter types of public
  constructors now, which is where a host-constructed contribution would otherwise smuggle a core
  type past a field-only check. Nothing else was widened: base types, interfaces, properties,
  method signatures, static fields and nested types are still not inspected.
  Implementation note for contributors: the rule lives in one place,
  `Services/Plugins/Runtime/PluginIsolationScanner.cs`. It stays `internal`, and the architecture
  tests read its forbidden-namespace list through the `InternalsVisibleTo("ClubGear.ArchitectureTests")`
  entry `ClubGear.csproj` already declares — no public host API and no reflection hack, so the
  runtime gate and the upcoming source guardrail over `plugins/**` cannot drift apart.

- **A submodule that names a core namespace now fails the build, not a page view (CORE-16).** The
  load-time isolation gate catches a violating plugin at activation, but only once someone builds
  and installs it. The architecture suite now also scans the plugin submodule sources directly —
  every `*.cs` and `*.cgcs` under `plugins/**`, `bin` and `obj` excluded — and fails when one
  references `ApplicationDbContext` or a core namespace, naming the file, the line and the
  offending token. Contributors therefore learn about a boundary breach from a red test run rather
  than from an administrator whose plugin page stopped working. The check reads its forbidden set
  from `PluginIsolationScanner`, so the build-time gate and the runtime gate cannot drift apart,
  and it is a source scan rather than a reflection scan on purpose: `plugins/IamOidc` is not
  referenced by the test project, and a reflection-based check would have silently skipped exactly
  the submodule with the most host-adjacent code. A companion check asserts that all five
  submodules are actually checked out and fails with an explicit
  "Plugin submodules not checked out" message, so the guardrail cannot pass vacuously on a clone
  where `git submodule update --init --recursive` was never run.

- **Plugins can supply services the core and other plugins consume (CORE-13, increment 1).**
  `IPluginContributionSink.AddService` has existed since the first plugin contract and the loader
  always collected the contributions, but nothing ever read them — declaring a service was a no-op
  that looked like a feature. A new host service `IPluginProviderRegistry` resolves them:
  `Resolve<T>(capabilityKey)` for a capability with one active provider, `ResolveAll<T>` for one
  that fans out, `GetRegistrations` to list what is declared without instantiating it. Capability
  keys come from a new allowlist, `PluginCapabilityKeys` — `notification.channel`, `storage.blob`,
  `document.store` and `auth.scheme` — each declaring whether it is single-active or fan-out.
  Contract `1.11.0` → `1.12.0`, additive; `MinimumSupported` stays `1.8.0`. Full per-member detail
  and the migration note are in `docs/plugin-contract.md`.
  Two capabilities the backlog names are deliberately *not* in this increment: a provider cannot
  yet consume another provider (needs CORE-18, DI instantiation), and which provider wins a
  single-active capability is not yet an administrator's choice (CORE-14) — today `Resolve` picks
  the first by module id and logs the competing claims. `NotificationService` still builds its
  channel dictionary with `ToDictionary` and is untouched; that swap belongs with the increment
  that routes notification channels through this seam.

- **A single, tracked backlog under `docs/backlog/`, with every open item classified as core or
  plugin.** Four rival lists had drifted apart in date, language and numbering; anyone triaging an
  idea had to guess which one was current. There is now one set of 48 items, each owned by exactly
  one file: 12 platform items in `core-platform.md`, 12 capability items in `core-capabilities.md`
  and 24 plugin-owned items in `plugins.md`. `domains.md` adds a sequencing view per business
  domain and holds pointers only, so no item can live in two places. `README.md` states the
  classification rules, the ID scheme and the status and priority vocabularies, so the question
  "core or plugin?" can be answered from that page alone, and it records the reasoning behind each
  verdict together with a crosswalk from the retired sources. Every status is verified against
  HEAD — the code, the tests and this changelog — rather than copied from a source list: 38 items
  are open, 9 are partly shipped with the remaining work named on the item, and one is superseded
  by a decision that already shipped. `Readme.md` links the directory from the repository-layout
  table and from *Further Reading*, and `ADRs/consolidated/plugin-platform.adr.md` records the
  seven decisions this consolidation settled.

- **Deactivating a plugin now waits for the calls that are still running, then unloads anyway
  (CORE-17).** Deactivation used to unload a plugin's assembly load context the moment the
  administrator clicked the button. A request that was already inside the plugin kept running
  against code that had just been unloaded, which surfaces as an opaque failure at an arbitrary
  later point rather than as anything an operator can connect to the deactivation. The host now
  counts plugin work in flight per module: deactivation first seals the module so no new call can
  enter, then waits for the calls already inside it, and only then unloads. The wait is bounded by
  a new configuration key `Plugins:Drain:TimeoutSeconds`, default 5, which also replaces the
  previously hard-coded five-second budget for stopping a module's background jobs — an operator who
  changes nothing sees no timing change. The bound is deliberate: deactivation always completes, so
  a plugin that never returns can never pin the host. When the budget expires the plugin is unloaded
  regardless, a warning naming the module and the number of unfinished calls is logged, and the same
  count is written to the module's last error in plugin administration
  (*"Deaktiviert, aber N laufende Plugin-Aufruf(e) wurden nach 5s nicht beendet."*). Deactivation
  still reports success. A call that arrives after the seal is refused with
  *"Das Plugin wird gerade deaktiviert."* rather than being silently dropped.
  Scope for this step: plugin HTTP routes and every capability invocation that goes through the
  runtime adapter take part in the drain. Contributions the host still constructs directly — audit
  sinks, identity providers, background job instances, provider-registry lookups and the plugin
  Razor view — join the drain when their construction moves to host-managed leases (CORE-18).

### Removed

- **The lowercase `adr/` directory is gone; `ADRs/` is now the only ADR tree.** `ADRs/README.md`
  already claimed the migration was finished, but `adr/` still held three unmigrated Finance
  decisions — so the repository carried two ADR trees differing only in case and a plural `s`
  while its own documentation asserted there was one. `payment-capture.adr.md`,
  `club-accounts-bookings.adr.md` and `finance-plugin-packaging.adr.md` are appended verbatim to
  `ADRs/consolidated/finance-plugin.adr.md`, each under a `## Source:` heading naming its former
  file; all 17 dated entries were counted across before the originals were deleted. The README's
  Finance row now lists them. Anyone who cloned between the consolidation and now saw a repository
  whose ADR index disagreed with its own directory listing.

- **`backlog/finance-plugin.md` is gone; the part of it that was still true is now in
  `docs/backlog/plugins.md`.** The file was a 2026-07-10 German plan in sections A–E, and only
  section A still described unfinished work — the rest had been shipped or superseded, so reading
  it gave a misleading picture of what the Finance plugin still owes. Section A, the half-done
  `kassenwart` → `treasurer` rename that spans the core and the plugin, is carried over in full
  with its line references re-verified against HEAD, and the empty `backlog/` directory is removed
  with the file.

### Fixed

- **A plugin call that was still running could execute against an already unloaded assembly load
  context.** Since plugin deactivation was introduced, `PluginRegistry` removed the registration and
  called `AssemblyLoadContext.Unload()` inside its lock with no regard for work in progress, and the
  replace path taken when a plugin is re-activated or upgraded did the same to the registration it
  displaced. Anyone who deactivated or reloaded a plugin while it was serving a request could see
  that request fail in a way that pointed nowhere near the deactivation. Both paths now go through
  the same seal → drain → unload sequence described above.

### Changed

- **The canonical-constructor example in `docs/plugin-contract.md` is corrected to the shape the
  core's own fixtures use.** It had shown `private readonly IPluginHostContext _host;` assigned
  from an expression-bodied constructor — a field assigned and never read, diverging from
  `AllowedPluginRuntimeFixtures.cs:143-148`, which assigns a public auto-property instead. The
  example now matches that fixture; a dated correction note on the page records the original
  wording. (CORE-22 item 5.)

- **Plugin contract `1.12.0` → `1.13.0`: the host now constructs every plugin contribution, and
  every installed plugin below the new floor stops activating (CORE-18).** Until now the host
  created contributions with `Activator.CreateInstance` — a parameterless constructor and nothing
  else — so it could hand a contribution nothing at construction, construction happened in places
  the host could not account for, and a failure surfaced inconsistently: a silently empty slot in
  one place, a thrown exception during login in another. A contribution now has exactly one public
  constructor, `T(IPluginHostContext)`, and the host builds it inside a scope it owns and hands the
  caller a lease. Because a shape was **removed**, `ContractVersion.MinimumSupported` moves with
  `Current` to `1.13.0`.

  **Operator-visible effect:** every plugin built against `1.12.0` or earlier — which is all five
  shipped submodules — is refused at activation, and plugin administration shows it as
  *Inkompatibel* with the reason `Plugin 'x' ist nicht mit dieser Host-Version kompatibel: Es
  verlangt Contract >= 1.0.0, der Host unterstuetzt 1.13.0 bis 1.13.0.` That version message is
  deliberate: the contract check now also runs at **activation**, not only at install, so an
  already-installed plugin is re-gated and an administrator sees a version mismatch instead of a
  constructor error. Adoption is per-plugin work, tracked in `docs/backlog/plugins.md`; the plugin
  author raises `requiredCoreVersion` to `>=1.13.0`, adds the canonical constructor and re-packages.

  The **module entry point** keeps its parameterless constructor by design — the host context is
  built from the module's own manifest, so requiring it there would be circular — and is
  isolation-scanned before it is instantiated instead. The rule and the migration are in
  `docs/plugin-contract.md`.

- **Plugin contract `1.11.0` → `1.12.0`: a service contribution's key is now validated.** Adds
  `PluginCapabilityKeys` and `PluginCapabilityArity`; nothing is removed and `MinimumSupported`
  stays `1.8.0`. One behavioural break: the `Key` of a `PluginServiceContribution` is checked
  against the allowlist when the plugin loads, and an unrecognised key now **rejects the whole
  plugin** with a message naming the allowed keys, where any string was previously accepted and
  ignored. No plugin shipped from this repository calls `AddService`, so nothing in-tree is
  affected; a third-party plugin that declared a service against the old no-op behaviour must
  change the key or drop the call. Rejecting is the point — the alternative is a provider that
  never runs and gives no reason why.

- **A false claim in `docs/architecture/proposal-2026-08/DECISIONS.md` is corrected.** The D6
  section stated that a plugin attaching its own conversation "never touches the message tables,
  it calls `IMessageService`". No plugin can: `IMessageService` lives in
  `ClubGear.Services.Abstractions`, a namespace on `PluginRuntimeAdapter`'s forbidden list, and it
  is not exposed on `IPluginHostContext`. The sentence now says the plugin goes through a
  host-provided facade, with a dated correction note recording that the facade is CORE-13 and does
  not exist yet. As written it read as a shipped capability.

- **Plugin contract `1.10.0` → `1.11.0`: plugin pages can be sorted and paged (CORE-03,
  increment 1).** `MinimumSupported` stays at `1.8.0` — the increment only adds members.
  - Added `IPluginPageProvider.GetRowsPageAsync(context, query, ct)`, an interface method carrying
    a default implementation.
  - Added the records `PluginPageQuery` (filter, entity key, sort key, sort direction, page, page
    size) and `PluginPageRows` (one page of rows plus the total match count), and the enum
    `PluginSortDirection`.
  - Added the init-only property `PluginPageDefinition.DefaultPageSize` (`int?`, default `null`).
  - Added the init-only property `PluginPageColumn.Sortable` (`bool`, default `false`).
  - Nothing was removed or renamed, and both records kept their existing constructors. The two new
    properties are init-only rather than constructor parameters precisely so the seven-argument and
    two-argument constructors an already-compiled plugin calls still exist; adding a parameter would
    have changed the arity and broken every packaged plugin at load time.
  - **A plugin built against `1.10.0` keeps working without recompiling** and gains a working pager:
    the default implementation delegates to its existing `GetRowsAsync` and then sorts and pages in
    memory. Its pages look unchanged until it opts in, because `Sortable` defaults to `false` and
    `DefaultPageSize` to `null`. A plugin that can page in its own store overrides the new method.
  - The host clamps every request before it reaches a plugin: page size to at most 200, page number
    to at least 1, and a sort key that does not name a `Sortable` column is dropped.
  - See `docs/plugin-contract.md` for the full contract reference, the compatibility rules and a
    migration example.
- Plugin page lists render sortable column headers, a pager and an "x–y of z" count. Filter,
  ordering and page size survive navigation between pages.
- The six architecture decisions of the 2026-08 proposal are answered and recorded in
  `docs/architecture/proposal-2026-08/DECISIONS.md`, including where an answer reverses what the
  proposal recommended and which follow-up questions that opens.

- Core CI now runs fast NuGet vulnerability checks on change pipelines, reserves full OWASP
  dep-scan plus PDF reporting for scheduled/manual audits, publishes JUnit and Cobertura results,
  and scans published images with Trivy while retaining a CycloneDX SBOM.
- The Docker runner stack now processes two jobs and adaptive job requests concurrently and
  removes build directories after jobs, reducing queue delays and stale-worktree exposure.
- Renovate now proposes immutable digest pins for container images in addition to version updates.
- Core pipelines now retain OWASP dep-scan dependency-vulnerability reports and offer an
  authorized manual deployment of commit-pinned images on a dedicated production Podman runner.
- Gitleaks CI jobs now use a fresh clone so secrets removed from Git history are not rediscovered
  in stale runner worktrees.
- A local `tmp/` scratch directory is ignored by Git, so throwaway working files can no longer be
  committed by accident.
- A production deployment can no longer be aborted halfway by the auto-cancellation of a
  redundant pipeline, so a new push to the default branch cannot leave the container stopped
  between `podman run --replace` and a healthy start.
- The test job installs Node, so the group-aware member-filter behaviour scenarios are actually
  executed in CI. They had been silently reported as passed on every run, because the test
  returns early when no Node binary is present and the .NET SDK image ships none.
- Plugin distributables are built and signed in CI by a new `package-plugins` job instead of
  being expected to lie around in the working tree. The signature verification tests could only
  ever pass on a machine that had packaged the plugin locally.
- `scripts/package-plugin.sh` refuses to generate a signing key when `CI` is set. Minting one
  rewrites the plugin's published `dist/signer-public.pem`, which would make every installation
  that pinned the previous key reject the next package — acceptable when a human bootstraps a
  new plugin, never unattended.
- `AGENTS.md` no longer lists seven stale "known test failures". The suite is green (772 tests),
  and the note now explains the one environment-sensitive Node-dependent test instead.

### Added

- **Notifications and chat share one inbox (CORE-04, slice 1).** The core gained a single message
  and thread substrate. A notification is a thread the system posts to and a member reads; a chat
  is a thread its participants post to; a plugin attaches its own conversation — a rental
  negotiation, say — as a thread carrying its module id and business key. One inbox, one read
  state, one unread count, rather than a separate system per kind. Access is by participation, a
  notification recipient cannot reply, a member's own messages never count against their own
  unread badge, and closing a thread leaves it readable while removing it from the badge.
  A member reads and answers them under **Nachrichten** in the main navigation, which carries one
  unread badge for everything — notifications, chats and plugin threads alike. Opening a thread
  marks it read; notifications cannot be replied to; a closed conversation stays readable. A login
  with no member record behind it is told so rather than shown an error.
- **API keys and service accounts (CORE-09).** A non-browser caller — a mobile inventory app, an
  import job, a monitoring probe — can now authenticate with `Authorization: Bearer cgk_…` or
  `X-API-Key: cgk_…`. Until now nothing but a browser session could authenticate at all. A key
  carries an explicit list of permissions, which the existing permission checks honour unchanged;
  it can optionally expire, can be revoked permanently and immediately, and records its last use.
  Creation and revocation are audited. Issuing keys needs the new `apikeys.manage` permission,
  which is deliberately separate from `admin.access`.
  The secret is shown once at creation and only its hash is stored, so a lost key is replaced
  rather than recovered. A key can never be granted the wildcard `*`, never receives the
  master-admin claim and holds no roles. See `docs/api-keys.md`.
  Not yet built: the admin UI, any endpoint that accepts the scheme, and per-key rate limiting.

### Security

- Four known high-severity vulnerabilities in transitive dependencies are resolved by moving the
  ASP.NET Core, EF Core and test-host packages from `8.0.5` to `8.0.30`: `System.Text.Json` 8.0.0
  (GHSA-8g4q-xg66-9fp4, GHSA-hh2w-p6rv-4g7w), `Microsoft.Extensions.Caching.Memory` 8.0.0
  (GHSA-qj66-m88j-hmgj) and `SQLitePCLRaw.lib.e_sqlite3` 2.1.6 (GHSA-2m69-gcr7-jv3q). These were
  present in every build since the packages were pinned at 8.0.5 and went unreported because the
  auditing job itself never ran — see the two CI defects below.

- **ClubGear can be deployed to a Docker host with two commands.** A new `deploy` profile in
  `compose.yaml` runs the image CI published to the registry, keeps every piece of mutable state
  in a named volume, and restarts unless stopped: `docker compose --profile deploy up -d`, and
  `pull` plus `up -d` to update. The image, port and plugin switch come from a `.env` file, so
  pinning a commit-SHA image or rolling back is a one-line edit. See `docs/releases.md`.

### Fixed

- `compose.yaml` was missing entirely, so the documented Docker and Podman quickstart
  (`scripts/start-docker.sh`, `scripts/start-podman.sh`, and the `local` / `staging` / `prod`
  profiles in `docs/quickstart.md`) failed for anyone who followed it. The file is restored with
  those three profiles unchanged.
- A container running as the non-root app user could not write to a mounted `/data` volume: the
  directory did not exist in the image, so Docker created it owned by root. It is now created in
  the image and owned by the app user, which a named volume inherits.
- Every pipeline since `7a84970` (22 August) failed before running a single job: the superproject
  pointed `plugins/Finance` at a commit that existed only on a developer machine, so the runner's
  submodule checkout aborted with `upload-pack: not our ref`. No build, test, image or scan has
  run since then — a green history in that window does not exist, and anyone who assumed CI was
  covering those commits was unprotected. The missing plugin commit is now published.
- The `dependency-audit` job never got past its first command: MSBuild reads a bare `;` inside
  `-p:` as a separator between properties, so `-p:WarningsAsErrors=NU1903;NU1904` made it reject
  `NU1904` as a malformed property (`MSB1006`). Broken since `d003c17`; the semicolon is now
  escaped as `%3B`.
- Scheduled pipelines were rejected at creation time and therefore never ran: on the default
  branch the `container-scan` job was included while the `container` job it depends on was
  excluded, leaving an unsatisfiable `needs`. The nightly full OWASP dep-scan has consequently
  not run since the container scan was introduced in `d003c17`; anyone relying on that nightly
  audit since then had no results.

### Added

- Architecture proposal for the open Clubmanager-parity features under
  `docs/architecture/proposal-2026-08/`: a 25-page draw.io deck (11 diagrams, 14 embedded GUI
  mockups), 14 mockup SVGs, a 19-slide pitch deck for prioritisation, and two research notes
  covering what Clubmanager already implements and an external feature scan. It proposes six
  decisions — including local-or-Nextcloud storage for files and calendars — and a numbered
  "do not execute" list (DNX-01…DNX-08). Documentation only; nothing is implemented.
- **Mail sent by ClubGear can now show up in the mailbox's Sent folder.** Admin › Funktionen has
  a new "E-Mail / IMAP Postfach" card (IMAP host, port, SSL/TLS, username, password, Gesendet
  folder, and the "Kopie in Gesendet-Ordner" switch). With the switch enabled and an IMAP host
  configured, every successfully sent e-mail is copied into the configured Sent folder (marked
  read), so a treasurer opening the club mailbox sees what ClubGear sent. The feature ships
  **off** by default, IMAP credentials fall back to the SMTP ones when left empty, and a failed
  or unreachable mailbox is logged as a warning only — it never fails or delays the actual send.

- **Members with an undeliverable e-mail address are marked as invalid.** A member address that
  is proven undeliverable is flagged, and the flag is shown as a red "ungültig" badge next to the
  address in the members list and on the member edit page, where the timestamp and the reported
  reason are shown as well. The flag disappears by itself as soon as a different address is
  saved — through the admin edit form, the self-service profile, or a CSV import — so no manual
  "mark as valid" step is needed. Each flagged member is recorded in the audit log, and the
  bounce shows up in the notification log with status `Bounced`.

- **ClubGear can scan a mailbox folder for undeliverable-mail reports.** The "E-Mail / IMAP
  Postfach" card gained three settings: the folder that is scanned (default `INBOX`), a
  "Bounce-Prüfung aktiv" switch, and the check interval in minutes. When enabled, unread
  delivery-status notifications in that folder are recognised — whether they arrive as a
  `multipart/report`, carry a `message/delivery-status` part, or simply come from a
  mailer-daemon/postmaster address — and the permanently failed recipient address plus the
  server's reason are extracted from them. Each report is marked as read once it has been
  evaluated, so the same bounce is never reported twice, and ordinary mail in the folder is left
  unread and untouched. The check ships **off** by default.

- **Bounced member addresses are now flagged automatically, with no admin action.** With
  "Bounce-Prüfung aktiv" switched on, ClubGear checks the configured mailbox folder in the
  background at the configured interval and marks every member whose address a bounce reported as
  undeliverable — including the reported reason — so the "ungültig" badge appears by itself. The
  interval can be changed in Admin › Funktionen and takes effect without a restart; it is clamped
  to at least one minute so the mailbox is not hammered. An unreachable mailbox, a wrong password
  or a missing folder is logged and retried on the next interval — it never stops the check and
  never affects the running application. With the check off (the default) the background task
  stays idle and does not connect anywhere.

- **An optional demo dataset for a believable-looking instance.** A fresh database holds one
  placeholder member, which makes the member list, filters, family hierarchy and fee views hard
  to judge. `DemoDataSeedTask` seeds 30 fictional members across the membership types: ten on
  `Standard`, three households on `Familie` with six sub-members linked through the system
  `main_member` reference field, four Jugend, three Passiv, two Ehrenmitglied, and one each on
  `Firma` and `Verein` carrying the required company/club name. Two members have left and one is
  deceased, so the list filters have something to hide. Only Jugend, Passiv and Ehrenmitglied are
  created as new types — these carry the recurring-fee configuration — while the system types
  from the migrations are reused as-is rather than shadowed by near-duplicates.

  It is off by default and runs only when `ClubGear:SeedDemoData` is true, either from
  `appsettings*.json` or, for containers, as `ClubGear__SeedDemoData` (wired into all three
  `docker-compose.yml` profiles; on for the throwaway `local` one). Seeding stops as soon as
  member `M-1001` exists, so restarts do not duplicate rows and existing members are never
  touched. The data is invented: fictional names, `clubgear.local` addresses and phone numbers
  from the `030 23125` block reserved for film and television. See `docs/quickstart.md`.

- **A repeatable way to publish a release to the public GitHub mirror.**
  `scripts/publish-release-github.sh` builds the open-core snapshot that
  `github.com/MaBurn/ClubGearCore` (AGPL-3.0) publishes: the buildable core at `HEAD`, without
  the proprietary `plugins/` tree. Each run appends one commit and a CalVer tag (`v2026.8.0`), so
  the mirror gains a release history instead of being force-replaced. The GitHub-only `LICENSE`
  and `README.md` are carried forward and their survival is asserted before anything is pushed.
  `--dry-run` builds the snapshot and stops. Until now the snapshot was assembled by hand, once,
  in July.

  What the snapshot omits follows the publication policy that used to live in the mirror as
  `docs/publication-allowlist.md` (added in `efa9135`, removed in `ec8dfdf`): agent scratch
  directories, `App_Data`, runtime uploads, local databases, archives, key material and
  `.DS_Store`. A final assertion runs against the built snapshot and aborts the publish if any
  of those slipped through, so the exclusion list is checked rather than trusted.

- **A current, end-to-end OpenID Connect provider-plugin guide.** IAM integrators now have one
  validated reference covering the current plugin contract, manifest and module examples,
  provider-specific redirect URIs, Keycloak and Microsoft Entra ID configuration, claim mapping,
  local account linking, security constraints and an operational acceptance checklist. The guide
  now links to the separately versioned `plugins/IamOidc` implementation for an executable,
  tested reference instead of leaving integrators with only a shortened contract example.

- **`Readme.md` documents all five bundled plugins and what each one does.** The plugin table
  previously listed only CarInfo and Serviceheft as "plugin examples", leaving Finance, IamOidc and
  Inventar undocumented in the entry-point document. The new "Bundled Plugins" section carries a
  matrix of key, version, category, required contract version and installability, followed by a
  feature summary per plugin and its extension points. It also records that Inventar is currently
  not installable: its `requiredCoreVersion: ">=1.0.0"` is below `ContractVersion.MinimumSupported`,
  so the compatibility check has rejected it since `c7d271f` raised the minimum to 1.8.0. Only
  installation and upgrade are affected — the runtime does not re-validate the contract.
  `Readme.md` is on the publish script's exclusion list, so this stays out of the public mirror.

- **The IamOidc provider plugin is now a registered submodule.** `plugins/IamOidc` is pinned in
  `.gitmodules` to `clubgear/plugin-iamoidc.git`, alongside CarInfo, Inventar and ServiceBook.
  Until now the plugin existed only as an untracked working-copy directory, so a fresh clone did
  not get it and the docs referenced a path that was not part of the repository. Like the other
  plugins it keeps its own SemVer and its own `CHANGELOG.md`; the core only records which commit
  it is pinned to.

- **Plugin command results can now deliver a downloadable file to the browser.** A plugin
  command can return a file payload alongside its result; the treasurer/plugin-page command
  modal (`Views/PluginPage/_PluginPageActionModal.cshtml`) decodes it into a Blob and triggers a
  browser download (synthetic `<a download>`, object URL revoked afterwards) instead of reloading
  the page. File-less commands still reload as before. Backed by the new
  `PluginCommandFile(FileName, ContentType, ContentBase64)` carrier and an optional trailing
  `File` on `PluginCommandResult` (`Contracts/Plugin/IAdminFunctionPanelProvider.cs`); the field
  is additive, so existing command results keep compiling. This rides the existing `1.10.0`
  plugin contract surface (no further contract bump).

- **Membership types can now carry a recurring fee and billing interval.** Admins managing
  Mitgliedsarten (`Views/Admin/MembershipTypes/`) can set a fee amount (EUR) and a billing
  interval (Jährlich / Vierteljährlich) per membership type; both persist and reload with the
  type. The values are nullable, so pre-existing types keep no fee configured and stay valid.
  Backed by two new nullable `MembershipTypes` columns (`FeeAmount`, `BillingInterval`) added
  via the idempotent migration `Data/Migrations/202607150101_AddMembershipTypeFee.cs`.

- **Plugin schemas can now offer a `Combo` field: a free-text input backed by a suggestion
  list.** Members and treasurers see a text box that suggests the plugin-supplied options
  (rendered as an HTML `<datalist>`) while still accepting any typed value. Available in both the
  member-detail action modal (`wwwroot/js/site.js`) and the plugin-page/treasurer command modal
  (`Views/PluginPage/_PluginPageActionModal.cshtml`) via the new
  `PluginSchemaFieldType.Combo` contract member. The plugin contract version is bumped to
  `1.9.0` (minimum supported stays `1.8.0`).

### Changed

- **GitLab CI now scans, builds and tests complete checkouts and publishes deployable core
  images.** A full-history Gitleaks scan blocks later jobs when it finds a secret and retains a
  redacted report. The pipeline also authenticates private plugin submodules through the GitLab
  job token, preserves test results as artifacts, and pushes commit-addressed container images
  plus `latest` or release-tag aliases from the default branch and tags. A scheduled central
  Renovate job discovers every `clubgear/*` project and opens dependency updates with bounded
  concurrency; the operations guide documents its bot token, release signing variables and a
  dedicated Portainer Compose stack that registers and persists a Docker runner without storing
  its one-time authentication token in the repository. The stack connects to the existing external
  `npm_network` and talks to the GitLab container over its internal HTTP endpoint, so the runner
  needs neither published ports nor a public ingress route.

- **The Finance plugin is now maintained as an independent Git submodule.** Core checkouts resolve
  it from the private `clubgear/plugin-finance` project, matching the repository layout already
  used by CarInfo, Inventar, ServiceBook and IamOidc.

- **The notification log tells sent, bounced, suppressed and failed apart.** Admin › Funktionen
  previously coloured every log row either green ("Sent") or red (everything else), so a bounce
  looked exactly like a broken mail server. The status badge now has four distinct colours —
  green for `Sent`, amber for `Bounced`, grey for `Suppressed`, red for `Failed` and any unknown
  status — in both the summary on the "Wartung" card and the full log table. An admin can now see
  at a glance which mail the recipient's server rejected, which ClubGear deliberately held back,
  and which actually failed to leave the building.

- **No automated e-mail is sent to an address that is flagged as invalid.** Once a member address
  carries the "ungültig" badge, every automated mail to it — welcome and profile mails, admin-
  triggered notifications, and mail sent by plugins — is stopped before it reaches the mail server
  instead of bouncing again and damaging the club's sending reputation. The caller is told the send
  did not happen ("Empfängeradresse ungültig – Versand unterdrückt") and the attempt appears in the
  notification log with the new status `Suppressed`, so an admin can see what was held back and
  why. Correcting the address clears the flag and mail flows again on the next send; addresses that
  belong to no member and all non-e-mail channels are unaffected.

- **Plugin submodules now resolve from the `clubgear` GitLab group.** The three plugin submodules
  (`plugins/CarInfo`, `plugins/Inventar`, `plugins/ServiceBook`) point at
  `git@git.example.org:clubgear/plugin-*.git` instead of the former `clubmanager` group. Existing
  clones keep working because GitLab redirects the old paths, but after pulling this change run
  `git submodule sync` once so the recorded remotes in `.git/config` follow. Fresh clones are
  unaffected.

- **Security hardening for authenticated commands, plugin packages and containers.** Cookie-authenticated
  configuration and plugin-command POST requests now require antiforgery tokens, plugin package storage
  rejects unsafe identifiers and package paths outside its managed root, and the production container runs
  as the .NET base image's unprivileged application user. Public account and home actions are explicitly
  marked while the account controller defaults to authenticated access.

- **The plugin command API and command modal now carry an optional file payload.** The command
  endpoint (`Controllers/PluginPage/PluginPage_API.cs`) keeps returning the command result as JSON
  in-band (no mid-fetch `File(...)` response), now including the optional `file` object; the
  command modal (`Views/PluginPage/_PluginPageActionModal.cshtml`) branches on `result.file` to
  download it and skip the reload. This is additive — file-less commands behave exactly as before.

- **Plugins can now read a member's membership type, fee amount and billing interval.** The
  plugin read models (`Contracts/Plugin/MemberReadModels.cs`) were extended additively:
  `PluginMemberSummary` now carries `MembershipTypeId`, and `PluginMemberDetail` adds
  `MembershipTypeId`, `MembershipTypeName`, `MembershipFeeAmount` and `MembershipBillingInterval`.
  The host mapper (`Services/Plugins/Runtime/PluginHostContext.cs`) copies these from the core
  `Member.MembershipType`. All new fields are trailing optional parameters, so existing plugin
  code keeps compiling. The plugin contract version is bumped to `1.10.0` (minimum supported
  stays `1.8.0`).

- **The member edit view no longer advertises unimplemented modules.** The "Erweiterungen" tab
  on the member edit page dropped the info banner about original modules not yet being
  implemented and the accompanying "Nicht verfügbar" list (Zahlungen, Bankkonten, GPS-Tracker,
  Keycloak-Gruppen, Newsletter-Zuordnung, Kommunikationsprodukte). The tab now shows only the
  actually available plugin slots.

- **Published the signed Finance 1.7.0 plugin package (payment capture).** Finance now ships the
  create/edit/delete payment capability that uses the new host `Combo` field type, so the plugin
  is rebuilt, re-signed, and republished: the root `PLUGIN-SHA256SUMS` gained the
  `Finance-1.7.0.zip` checksum and the `plugins/aktivierung.md` Finance descriptor now advertises
  version `1.7.0` with `requiredCoreVersion >=1.9.0`, matching the bumped plugin contract. CarInfo
  and ServiceBook are intentionally not repackaged — their contracts-free ZIPs stay byte-identical
  and their `>=1.8.0` floor remains valid under the additive minor contract bump.

- **The plugin activation catalog is internally consistent across all three published packages.**
  Finance 1.6.3, CarInfo 1.0.9, and ServiceBook 1.0.4 now each verify end to end from
  `plugins/aktivierung.md` alone: the published `expectedSha256Hex` matches both the on-disk
  distributable and its `PLUGIN-SHA256SUMS` row (the checksum file lives outside `plugins/`), the
  `signatureBase64` verifies against the reused `signerPublicKeyPem`, and every package's manifest
  floor (`>=1.8.0`) satisfies the current plugin contract (`1.8.0`). Installing any of the three
  purely from its catalog descriptor now passes hash, signature, key, and compatibility checks.

- **Published the signed Finance 1.6.3 plugin package.** The plugin catalog now records the
  freshly built and signed Finance 1.6.3 distributable: the root `PLUGIN-SHA256SUMS` gained the
  `Finance-1.6.3.zip` checksum and the plugin package signature-verification test
  (`tests/ClubGear.ArchitectureTests/PluginPackageSignatureVerificationTests.cs`) now verifies the
  current 1.6.3 artifact instead of the superseded 1.6.0 one. The reused Finance signing key is
  unchanged, so the published `signerPublicKeyPem` stays stable.

- **Refreshed the published CarInfo 1.0.9 plugin package checksum.** The root `PLUGIN-SHA256SUMS`
  CarInfo row and the `plugins/aktivierung.md` CarInfo descriptor now carry the re-zipped and
  re-signed CarInfo 1.0.9 artifact's SHA-256 and signature, so the catalog again matches the
  distributable that installs against the current plugin contract. The reused CarInfo signing key
  is unchanged, so the published `signerPublicKeyPem` stays stable. The plugin version is
  unchanged (1.0.9); the plugin-internal manifest correction is recorded in the CarInfo submodule.

- **Refreshed the published ServiceBook 1.0.4 plugin package checksum.** The root
  `PLUGIN-SHA256SUMS` ServiceBook row and the `plugins/aktivierung.md` ServiceBook descriptor now
  carry the re-zipped and re-signed ServiceBook 1.0.4 artifact's SHA-256 and signature, so the
  catalog again matches the distributable that installs against the current plugin contract. The
  reused ServiceBook signing key is unchanged, so the published `signerPublicKeyPem` stays stable.
  The plugin version is unchanged (1.0.4); the plugin-internal manifest correction is recorded in
  the ServiceBook submodule.

- **Membership types are now managed inline in the Admin Functions tab.** The "Mitgliedsarten"
  tab on `/Admin/Functions` previously only showed a card that navigated away to
  `/Admin/MembershipTypes/Index`. The full create/edit/delete UI (types and their metadata fields)
  is now rendered directly inside the tab, so admins no longer leave the Functions page. The
  management UI was extracted into a shared partial (`Views/Admin/MembershipTypes/_Manager.cshtml`)
  reused by both the tab and the standalone page, and the `MembershipTypes` POST actions honour a
  validated local `returnTo` so saving returns to whichever page invoked them. The standalone
  `/Admin/MembershipTypes/Index` route still works for direct access.

- **Redesigned the generic plugin page views** (`Views/PluginPage/Index.cshtml` and
  `Detail.cshtml`), used by pages such as the Finance treasurer overview
  (`/plugin-pages/clubgear.plugin.finance/finance.treasurer`). The list now leads with a branded
  hero header showing the page title and a live result/hit count, a rounded search field with an
  inline icon and reset control, and a cleaner table with a sticky uppercase header, hover
  highlighting, right-aligned per-row action buttons, and an illustrated empty state. The detail
  view presents the record as a responsive key/value grid instead of a cramped definition list.
  Styling lives under the scoped `.cg-plugin-page` classes in `wwwroot/css/site.css`; the views
  stay generic across all plugin pages.

- **Self-service profile no longer surfaces Finance's treasurer-only actions.** When a plugin
  contributes a self-service profile section, its admin-facing member edit tabs and actions (for
  Finance this included "SEPA-Lastschrift-ID eintragen") are now filtered out of
  `/SelfService/Profile`, so members only see the member-friendly self-service card. Entering the
  SEPA mandate reference stays with the treasurer, on the Finance treasurer page.
  (`Views/SelfService/Profile.cshtml`)

### Security

- **The root plugin checksum manifest no longer references a CarInfo package signed by an exposed
  private key.** CarInfo 1.0.9 is rebuilt after rotating the plugin signing key, and its updated
  SHA-256 now protects the replacement artifact. The plugin repository records the key rotation
  and history cleanup itself.

### Removed

- **A real member's profile photo is no longer tracked in the repository.**
  `wwwroot/uploads/profile-images/member-1-*.png` is runtime data written by the running
  application, not source, and had been committed since `3ccbd64`. It is now untracked and
  `wwwroot/uploads/` is ignored, so future uploads stay out of version control. The file remains
  on disk for local development. Anyone who cloned between `3ccbd64` and this change has the
  photo in their working copy and in their local history; the repository history on the private
  GitLab remote still contains it, and rewriting that history was deliberately not done. The
  photo was never published to the public GitHub mirror.

- **`docs/.DS_Store` and `docs/architecture/.DS_Store` are no longer tracked.** The two macOS
  Finder metadata files had been committed before `.gitignore` started excluding dotfiles, so
  every Finder visit to those folders produced a spurious modification in `git status`. They are
  untracked now and stay ignored; nothing in the build or the docs referenced them.

### Added

- **UI style guide** as a standing ADR (`ADRs/0002-ui-style-guide.md`), listed in `ADRs/README.md`.
  It makes the existing design system in `wwwroot/css/site.css` normative: brand palette, spacing
  tokens, typography, the `cg-*` / feature-prefixed class conventions, and the hero/search/table/
  detail component patterns — so new core and host-rendered plugin screens stay visually consistent.

- **Version number for the core.** ClubGear now carries an explicit CalVer version,
  `<year>.<month>.<counter>`. The third component counts the releases within a month, so several
  releases per month are expected (`2026.7.0`, `2026.7.1`, …); it is not a SemVer patch level and
  may contain features. The scheme is applied retroactively to the `2026.7.0` release below,
  which was previously labelled `2026.07-core`.

  The version is declared exactly once, in `ClubGear.csproj`. It is exposed to the app via
  `Services/Core/AppVersion.cs` and shown in the page footer, and to shell scripts via
  `scripts/version.sh`, so `build-and-export.sh` and `deploy.sh` no longer default to a
  hard-coded `test` tag. Documentation no longer hard-codes the version either.

  Deliberately *not* set through a root `Directory.Build.props`: `Contracts/Plugin` and the
  plugins follow SemVer and must not inherit the core's CalVer. A test guards against that leak.

- Root `CHANGELOG.md` (this file) as the durable change history for the core. (`6b15363`)
- `AGENTS.md` with the repository's agent contribution rules, imported by `CLAUDE.md` so that
  Claude Code and Codex read one shared source. Core changes must be recorded here before a task
  is handed back or committed. (`6b15363`)

### Changed

- `scripts/deploy.sh` accepts `deploy.sh <user@host>` and derives the tag from the csproj
  version. Previously an omitted tag would have silently consumed the host as the tag.
- `docs/releases.md` no longer duplicates the release notes; it points at `CHANGELOG.md` and
  covers artifacts, installation, and the release checklist. Corrected its references to the
  repository host (GitLab, not GitHub).
- Consolidated 27 individual ADRs from `adr/` into four thematic documents under
  `ADRs/consolidated/`: core member management, finance plugin, plugin implementations, and
  plugin platform. (`e2141f8`)
- Anonymized the e-mail fixture used by the self-service tests. (`bd39f1a`)
- `.gitignore` excludes `/pluginStore/`. The plugin store is a standalone repository
  (`clubmanager/plugin-store`), checked out inside the core working copy for convenience only. It
  serves the marketplace catalog that `MarketplacePluginCatalogProvider` consumes; it is not part
  of the core and must never be committed into it.

### Security

- **External identity mapping can no longer mint local ClubGear privileges or bypass local account
  policy.** IAM-provided user-ID, user-name, role, permission, security-stamp and system-role claims
  are filtered before the application cookie is issued. Linked users must also pass ASP.NET
  Identity sign-in and lockout checks; local two-factor accounts are denied until a continuation
  flow exists. The temporary external cookie is cleared before mapping, earlier failures trigger
  best-effort cleanup, and a cleanup failure ends the login fail-closed. Disabled, ambiguous,
  invalid or unavailable provider declarations also fail closed.
- **Broken OIDC provider settings can no longer take the whole application offline.** Enabled
  providers are registered only after strict authority and required-field validation; stale,
  disabled, unreadable or invalid named schemes receive static quarantine metadata that requires
  no server-side discovery request, so the authentication middleware and the admin repair screen
  remain usable. Production authorities require HTTPS, with HTTP limited to loopback development
  issuers.
- **External account links can now be namespaced by their validated OIDC issuer.** The OIDC
  handler's default post-validation deletion of `iss` is disabled for usable providers, allowing
  IAM mappers to distinguish identical subject values issued by different authorities.

### Fixed

- Core plugin tests now follow current plugin manifest versions and the supported contract floor,
  instead of failing after CarInfo releases or Contract 1.8 adoption.

- **External OIDC login now creates a usable ClubGear session.** Since identity-provider support
  was introduced, the controller challenged unregistered provider-specific schemes and a reported
  callback success never created the local application cookie. Unique, available and enabled
  providers now receive named OIDC schemes at startup plus a challenge-time fallback, options
  reload after every system-config write/delete path, incomplete providers stay off the login
  page, mapped profile claims reach the application session, repeated claims are handled safely,
  and missing or broken mappers fail closed. A member must explicitly reference an existing
  `ApplicationUser` before sign-in.
- **Saved OIDC client secrets are no longer erased by an unchanged masked field.** Since the
  external-login configuration UI was introduced, submitting its documented "leave empty"
  secret field overwrote the stored secret with an empty value; blank secret posts now preserve
  an existing value even when the provider plugin or its schema is temporarily unavailable.
- **External-login buttons remain available after a failed password login.** Since provider
  buttons were added to the login page, the POST error path did not repopulate their view data,
  so one invalid local-password attempt made all configured OIDC choices disappear.
- **Plugins requiring a future contract version are rejected before installation.** The
  compatibility check previously accepted any same-major requirement above the host's current
  contract, allowing a plugin to install before the interfaces it needs exist.
- Restored a compilable `main`. Since `342de52`, `Services/Core/MemberFeatureService.cs` referenced
  the type `MemberReferenceOption` while the file declaring it was never committed, so the solution
  failed to build from a clean clone for four commits. The missing
  `Models/Member/MemberHierarchyViewModel.cs` is now checked in. (`7489858`)

### Known issues

- Four architecture tests fail for pre-existing fixture/version drift. Three
  `PluginInstallerServiceTests` still build nominally compatible packages with the obsolete
  `>=1.0.0` contract floor, below `ContractVersion.MinimumSupported = 1.8.0`.
  `ServiceBookPluginTests.CarInfo_ExposesMachineReadableVehicleData_Island` expects CarInfo
  `1.0.5`, while the current submodule manifest declares `1.0.9`.

- `PluginBackgroundJobRunnerTests.StartJobsForModuleAsync_TransitionsToFaulted_WhenJobThrows` is
  timing-sensitive and fails intermittently in a full parallel run, while passing reliably when
  the class is run on its own. It is a flaky assertion on the job's state transition, not a
  regression.

## 2026.7.0 — 2026-07-08

First deployable public core release. Artifact: `clubgear-2026.7.0.tar.gz` (plus `.sha256`).
See `docs/releases.md` for how to verify, load and run it.

> During development this release was labelled `2026.07-core`. It was never tagged in git, so
> the label has been retired in favour of the CalVer scheme; `2026.7.0` is the canonical name.

### Added

- **Sub-member hierarchy.** Admins can flag a Mitgliedsart as a container and name its sub-members
  (Familie→Familienmitglied, Firma→Mitarbeiter, Verein→Mitglied, freely editable). `/Members` nests
  sub-members indented under their parent. Search and type-filter operate group-aware: matching a
  sub-member reveals its whole group, and filtering by a container type keeps differently-typed
  sub-members visible. Member saves reject grandchild links, self-references, and 2-cycles.
  (`7489858`)
- `GET /api/members/reference-search` for looking up members as reference options. (`7489858`)
- **Membership types and metadata.** Schema plus startup migration for Mitgliedsarten; admin screens
  to manage types and metadata definitions; assignment of a Mitgliedsart and metadata values when
  editing a member; effective member discount resolution; member details, list and segments surface
  type and metadata. (`6f1ac68`, `a704d96`, `187b059`, `2f13a48`, `89cb9c0`)
- Backwards-compatible CSV import for Mitgliedsart and metadata. (`fd94327`)
- Dynamic type-filter dropdown and dynamic type badge on the members overview.
  (`d14d26f`, `737fb6e`)
- **Mitgliedsnummer auto-fill.** A blank Mitgliedsnummer on member creation is filled from the
  configured prefix, suffix, padding and next-number, with a bounded retry loop that prevents
  duplicate numbers on concurrent double-submits. Editing a member still requires a non-blank
  Mitgliedsnummer, enforced both client- and server-side. (`342de52`, `1165f84`, `b84fe1d`)
- **Deployment tooling.** `scripts/build-and-export.sh` produces an importable Docker/Podman image
  archive with a checksum; `scripts/deploy.sh`, `scripts/start-docker.sh` and
  `scripts/start-podman.sh` cover the startup flows; `docker-compose.portainer-test.yml` describes
  the Portainer test environment. (`86d2d71`)
- Quickstart documentation for both direct `.NET` startup and container-only startup without a
  local .NET installation. (`docs/quickstart.md`)
- Architecture documentation for the membership hierarchy at
  `docs/architecture/core-membership-hierarchy.md`. (`86d2d71`)

### Changed

- `ApplicationDbContext` is now registered via `AddDbContextFactory` with a scoped resolver, so
  hierarchy queries can obtain their own context instance. (`7489858`)
- Refreshed the architecture documentation for system overview, core deep dive, data model,
  migrations, and runtime deployment. (`86d2d71`)
- `.gitignore` now excludes `*.tar.gz`, keeping container image exports produced by
  `scripts/build-and-export.sh` out of the repository. (`86d2d71`)

### Removed

- Local AI configuration files, local databases, and private upload/runtime artifacts are no longer
  part of the published core source.

---

*No git tags exist yet. Once releases are tagged, each version heading can link to its
`compare/<prev>...<tag>` range on GitLab.*
