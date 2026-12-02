# Core platform backlog

Audience: Maintainers and architects working on the plugin host, the contract and the loader
Scope: Core-owned items in the plugin-platform / host layer — the seams plugins are loaded through
Last-Validated: 2026-09-14
Source-Commit: fbf4249

Owner for every item on this page is `core`: the change lands in this repository. The
classification rules R1–R8, the status and priority vocabularies and the crosswalk from the retired
June 2026 ID space are in [`README.md`](README.md).

**Each ID is *defined* exactly once, in the item table below and its matching detail section.**
Any other occurrence of an ID on this page is a cross-reference to that single definition.

The organising decision of this page is **CORE-13, the one provider seam**. The user asks for
service plugins consumable by other plugins; the proposal-2026-08 design asks for a
`channel-provider` plugin type; a 2026-06-16 ADR block asks for a notification-channel contract.
Those are one thing, not three, and the shipped contract already carries most of it:
`IPluginContributionSink.AddService(PluginServiceContribution)` is a required, non-default member
(`Contracts/Plugin/PluginContributions.cs:7,31`) that the loader already collects
(`Services/Plugins/Runtime/PluginLoader.cs:130,140,160`) onto `RegisteredPluginRuntime.Services`
(`Services/Abstractions/IPluginRegistryReader.cs:17,23`). **It has no consumer anywhere in the
host.** The seam is carved and inert; only the host side is missing. That is what makes this work
additive rather than a contract break.

## Items

| ID | Title | Status | Priority | Owner | Source | Classification rationale | Evidence |
|---|---|---|---|---|---|---|---|
| CORE-03 | Plugin surfaces and host contracts — remaining increments | `partial` | P1 | `core` | TodoFeatures, proposal-2026-08 | R5: one host-side page/surface mechanism, so both plugin kinds render through it. | `Contracts/Plugin/IPluginPageProvider.cs`, `Contracts/Plugin/PluginExtensionPoints.cs:5-15`, `2405439` |
| CORE-13 | One provider contribution seam | `partial` | **P0** | `core` | June 2026 list, proposal-2026-08 `channel-provider`, user's service plugins | R5: two plugin kinds, **one** mechanism — the provider seam is the mechanism. | `Contracts/Plugin/PluginContributions.cs:7,31`, `Services/Plugins/Runtime/PluginLoader.cs:130,140,160`, `Services/Abstractions/IPluginRegistryReader.cs:23` |
| CORE-14 | Provider selection and precedence | `delivered` | **P0** | `core` | R3, R5 | R3: a storage plugin must be able to supersede *and disable* the core default, which needs explicit selection, not DI last-wins. | `Services/Core/NotificationService.cs:23,32` |
| CORE-15 | Plugin settings and secret store | `open` | P0 | `core` | June 2026 list, `DECISIONS.md` open item 6 | R8: the host itself needs it and every credentialed connector needs it — two independent consumers. | `docs/architecture/proposal-2026-08/DECISIONS.md:170`, `ADRs/0001-plugin-development-guardrails.md:211,223` **2026-11-19:** design approved 2026-11-16 (`.crispy-core-15/`, `adr/settings-secret-store.adr.md`), slice 1 on `crispy/core-15-paused` (`7e951cb`), slices 2–6 open. Redaktion no longer needs it. Runs after K-02 and CORE-32; its contract slice takes the next free version (planned 1.20.0, not 1.17.0 as the design says). |
| CORE-16 | Make the plugin boundary real | `delivered` | **P0** | `core` | June 2026 list, proposal-2026-08 D5 | R6-adjacent: an isolation boundary that must hold before and while any plugin runs is permanent core. | `Services/Plugins/Runtime/PluginIsolationScanner.cs`, `tests/ClubGear.ArchitectureTests/PluginLoadTimeIsolationTests.cs`, `bba6cf2`, `ffe5622` |
| CORE-17 | Provider lifecycle: drain in-flight calls before ALC unload | `delivered` | P0 | `core` | June 2026 list residue, proposal-2026-08 Q3 | R6: only the host can sequence unload; a plugin cannot drain itself. | `Services/Plugins/Runtime/PluginActivityTracker.cs`, `tests/ClubGear.ArchitectureTests/PluginDeactivationDrainTests.cs`, `087db19` |
| CORE-18 | Instantiate contributions through DI, not `Activator.CreateInstance` | `delivered` | P0 | `core` | proposal-2026-08 Q3 | R5: provider-to-provider consumption is impossible while a provider receives no host context. | `Services/Plugins/Runtime/PluginContributionActivator.cs`, `Contracts/Plugin/ContractVersion.cs`, `9bd0197` |
| CORE-19 | Manifest: category allowlist plus service/functional kind | `partial` | P1 | `core` | June 2026 list residue, R5 | R5: the two plugin kinds must be declarable in the manifest before the host can treat them differently. | `Contracts/Plugin/PluginManifest.cs:26`, `tests/ClubGear.ArchitectureTests/PluginInstallerServiceTests.cs:206,218` |
| CORE-20 | Dashboard widget extension point | `open` | P2 | `core` | June 2026 list | R8: the host owns the dashboard; a widget seam serves every functional plugin, so more than two consumers. | `Contracts/Plugin/PluginExtensionPoints.cs:5-15` |
| CORE-21 | Plugin health, diagnostics and data lifecycle | `open` | P2 | `core` | June 2026 list | R6: activation risk checks, uninstall and data deletion are host duties; a plugin cannot be trusted to police itself. | `Services/Plugins/Uninstall/PluginUninstallService.cs`, `Services/Plugins/Status/DbPluginStatusStore.cs` |
| CORE-22 | Documentation integrity sweep | `delivered` | **P0** | `core` | this consolidation | P0 by definition: it corrects a false record. Core-owned because every affected file is core documentation. | `ADRs/consolidated/plugin-platform.adr.md:923-1014`, `docs/architecture/proposal-2026-08/DECISIONS.md:138-140`, `ADRs/README.md:9`, `plugins/aktivierung.md:48,50`, `docs/plugin-contract.md:89-99` |
| CORE-23 | Repository hygiene: submodule wiring | `delivered` | P1 | `core` | this consolidation, verified against the working tree | R7: submodule packaging is the standing rule, so defects in it are core repository work. | `tests/ClubGear.ArchitectureTests/PluginBoundaryTests.cs`, `.gitlab-ci.yml`, `Readme.md:73-80` |
| CORE-24 | Manifest consistency: one version, checked | `open` | P1 | `core` | CAR-02, 2026-09-09 | R6: only the host reads both declarations, so only the host can compare them. | `Services/Plugins/Manifest/PluginManifestParser.cs`, `Services/Plugins/Runtime/PluginLoader.cs`, `plugins/CarInfo/plugin.json`, `plugins/CarInfo/CarInfoPluginModule.cgcs` |
| CORE-25 | Secure first-run installation assistant | `open` | P1 | `core` | July 2026 install plan | R8: bootstrap identity, system configuration and global pre-install routing are host responsibilities. | [`inbox/install/2026-07-install-assistant.md`](inbox/install/2026-07-install-assistant.md), `Models/SystemConfigEntry.cs`, `Program.cs` |
| CORE-27 | Plugin authoring guide and project template | `open` | P2 | `core` | CG-BL-050, CG-BL-051 | R7: the host repository owns the contract, packaging script and compliant repository scaffold. | `docs/plugin-contract.md`, `scripts/package-plugin.sh`, [`README.md`](README.md) crosswalk |
| CORE-28 | Architecture tests fail to compile against a plugin's checked-out working tree, not its declared contract floor | `delivered` | P1 | `core` | found 2026-10-03 while verifying the PageKey routing fix (contract 1.14.0) | R6: only the host can decide what a plugin build is allowed to assume about core test compilation; today it assumes the exact source on disk. | `tests/ClubGear.ArchitectureTests/ClubGear.ArchitectureTests.csproj` (`ProjectReference` to `plugins/CarInfo`, `plugins/Finance`, `plugins/Inventar`, `plugins/ServiceBook`), `CarInfoSlice1-5Tests.cs`, `FinanceSlice6-8*Tests.cs`, `PluginSlice3GroupKeyTests.cs`, `PluginNavEntryServiceTests.cs` |
| CORE-29 | Acting member on plugin page commands and rows | `delivered` | **P1** | `core` | Redaktion plugin (EDIT-01), 2026-11-09 | R8: a submission, a loan, a rental request or a "my items" view all need to know who is acting — several unrelated plugins, so a contract capability, not plugin code. | `Contracts/Plugin/IPluginHostContext.cs`, `Contracts/Plugin/IPluginPageProvider.cs` |
| CORE-30 | Command form schema that depends on the selected entity | `open` | P2 | `core` | Redaktion plugin (EDIT-01), 2026-11-09 | R8: runtime-configured fields per type or category are a general pattern, not one plugin's workflow. | `Contracts/Plugin/IPluginPageProvider.cs` (`PluginPageCommand.Schema`, `GetPageDefinitionAsync`) **2026-11-19:** consumers RentalTool K-07, Inventar (cascading selection per storage level). |
| CORE-31 | Plugin-supplied raw HTML rendered unsanitised | `partial` | **P1** | `core` | Redaktion plugin report, verified by core 2026-11-09 | Security: GR-008 says raw plugin HTML must not be trusted by default; only the host can enforce that. | `Views/SelfService/Profile.cshtml:271`, `Views/Members/_PluginSlots.cshtml:185,238,308`, `Contracts/Plugin/ISelfServiceProfileSectionProvider.cs:20`, `Contracts/Plugin/IMemberEditTabProvider.cs:14` |
| CORE-32 | Read access to a declared dependency's data | `open` | P2 | `core` | ServiceBook (SB-04), CarInfo audit, 2026-11-09 | R5/R8: plugins that build on each other (ServiceBook→CarInfo vehicles) need a supported read path; today the only one was another plugin's DOM, which CORE-31 removed. | `Contracts/Plugin/IPluginHostContext.cs`, `PluginDependency`, CORE-13 provider seam **2026-11-19, raised to urgent by the user:** the inventory number in a RentalTool rental offer becomes a search in Inventar that takes over the item data (RentalTool K-04). RentalTool and Inventar deliver requirements for an ADR 0001 design. Planned after K-02, before CORE-15. |
| CORE-33 | Generic plugin pages: prefilled command forms and confirmation | `done` | P2 | `core` | ServiceBook (SB-04), 2026-11-09 | R8: every page with edit/delete commands needs it; member actions already have both. | `Views/PluginPage/_PluginPageActionModal.cshtml`, `PluginPageCommand`, `PluginFieldSchema` **2026-11-19:** consumers RentalTool K-06, Inventar (create a child with the parent prefilled), Finance (edit prefilled; delete in a danger style with confirmation). **Done (contract 1.20.0):** `PluginFieldSchema.DefaultValue`; form fields prefilled from `CommandArguments`, then `DefaultValue` (never Secret/File); `PluginPageCommand.Confirmation` with `{Key}` placeholders as a Bootstrap dialog, focus on "Abbrechen", destructive styling. |
| CORE-37 | Host-enforced member slot permission | `partial` | **P1** | `core` | Finance UX audit, 2026-11-19 | Security: plugin contributions must enforce their declared permissions; only the host sees every slot. | Contract 1.18.0 `PluginMemberProviderContribution.RequiredPermission`; `81eb4be` on `fix/member-slot-permission`, not merged. Plugins adopt per `plugins.md`. |
| CORE-38 | Command success message lost on generic plugin pages | `done` | **P1** | `core` | RentalTool and Redaktion UX checks, 2026-11-19 | R8: every plugin's results (an offer price, a new order number, a fee) vanish the same way. | `Views/PluginPage/_PluginPageActionModal.cshtml:381` closes the modal and reloads, dropping `PluginCommandResult.Message`; self-service shows it. **Done (contract 1.20.0):** the message survives the reload in `sessionStorage` (`cg.pluginPage.flash`) and shows in a `role="status"` region, "Aktion ausgeführt." when empty; a file result shows it without reload. |
| CORE-39 | Command visibility follows permissions | `done` | P1 | `core` | RentalTool, Finance, 2026-11-19 | R8: host-rendered commands for all plugins. | Hide page commands whose `RequiredPermission` the user lacks (server rejection stays). `AvailableCommands = ""` means "no commands" (today `null` means all, so Finance needs a sentinel). **Done (contract 1.20.0):** `PluginPageService.GetPageDefinitionAsync` filters commands by permission; `""` means none for plugins declaring `>=1.20.0`. |
| CORE-40 | Generic list rendering | `done` | P2 | `core` | RentalTool, Redaktion, Finance, Inventar, 2026-11-19 | R8: shared host list surface. | Coloured status-badge column; columns a plugin hides by default (**done**, contract 1.20.0 `DefaultVisible`, plus `Locked`); date columns sorted as dates, not `dd.MM.yyyy` text; a visible detail link (hidden by host CSS, `Index.cshtml:287`; **done**, one visible link per row with an entity key); `white-space: pre-wrap` for long text (`site.css:1792`); user-chosen column order (**done**, up/down in "Spalten", "Übernehmen", "Standard wiederherstellen"; plugin data deletion removes the preferences). Per-user hiding exists already (`PluginPageColumnPreference`, hidden keys only) — extend it, do not duplicate it. **Badges, dates, long text and phone cards done** (contract 1.20.0: `StatusBadges` with `PluginBadgeTone` mapped to Bootstrap 5.1 `bg-*` classes, text always shown; `IsDateColumn` shows ISO dates/date-times in Europe/Berlin inside `<time>` and sorts by date via `PluginPageQuery.SortAsDate`; plain cells pre-wrap in list and detail; card view below 576 px with sort chips; the detail page renders through the shared cell partial and shows `DisabledCommands`). |
| CORE-41 | Host texts: "du", real umlauts, Europe/Berlin | `done` | P1 | `core` | RentalTool, IamOidc, Finance UX checks, 2026-11-19 | Host-owned copy. | User decisions: host texts address users with "du"; real umlauts, never ae/oe/ue (e.g. "Ausfuehren", "Bitte waehlen", "Schliessen", `_PluginPageActionModal.cshtml:19/257/283`); times shown in Europe/Berlin, not UTC; no "Plugin-Ansicht". English host texts in the external-login callback, challenge BadRequest and admin test result; `Index.cshtml:18` "Installieren Sie…". The umlaut fix may run early. **Plugin-page strings done** (action modal, page API, page service messages; "Plugin-Ansicht" removed). **Times done:** every host view shows times in Europe/Berlin through `ClubTime` (no `ToLocalTime()` left in `Views/`, guarded by a test), and plugin date columns convert UTC to Europe/Berlin. **External login and member actions done (2026-11-20):** the external-login callback page uses "du" and real umlauts, the challenge `BadRequest`, the callback errors and the admin connection-test results are German, `Admin/ExternalLogin/Index.cshtml` says "Installiere …" and "Nicht verfügbar", and the member-action dialog (`site.js`, `Members/_PluginActionModal.cshtml`) uses real umlauts. Log messages unchanged. The linking promise on the callback page stays CORE-44. **Remaining sweep (follow-up, not in this scope):** `Account_Controller.cs:55` "Ungueltige Anmeldedaten.", `ExternalLoginAdmin_Controller.cs:124` English `BadRequest`, `Views/Admin/ExternalLogin/Configure.cshtml` ("Provider-Schluessel", "Zurueck", "unveraendert"), `Views/Admin/Functions.cshtml:377` "Ausfuehren", member/admin TempData texts and `PluginLoader` admin messages. |
| CORE-42 | Grouped tables on generic plugin pages | `done` | P2 | `core` | Finance treasurer page, 2026-11-19 | R8: Inventar (stores) and RentalTool group the same way. | One table per group with a header row showing the group's data and a right-aligned group command dropdown (edit, delete); an always-ready inline row per group ("add booking") that runs a page command with the group key prefilled (relates to CORE-33). Today only `GroupTitle` text exists. **Header and group dropdown done** (contract 1.20.0: `GroupKey`, `GroupLayout` with `HeaderFields`, `GroupCommandKeys`, `EmptyGroupText`; `DisabledCommands` with reason; sorting within groups; `GroupLayout` pages unpaged). **Inline create row done** (contract 1.20.0: `PluginFieldSchema.ColumnKey`; `<tfoot>` row per group from `InlineCreateCommandKey`, preset with the header row's `CommandArguments`, per-cell errors with input kept, focus back to the group's row after the reload; "+ {Label}" modal or disabled-reason fallback). |
| CORE-43 | Read the content of a plugin's own stored files | `open` | P2 | `core` | Finance, 2026-11-19 | Candidate for ADR 0001 classification: generic file-facade read, but one named consumer so far. | `IPluginFileFacade` cannot read content, so Finance imports bank statements (XML/MT940) by copy-paste. Must keep CORE-02's ownership and size rules. |
| CORE-44 | External login admin and callback UX | `open` | P2 | `core` | IamOidc UX check, 2026-11-19 | Core host surfaces. | `/Admin/ExternalLogin/Configure`: read-only redirect URI with copy button. Index: "Unvollständig" badge instead of "Aktiviert" when configuration is incomplete, success feedback, "Speichern und testen". Callback: one status and text per case (2FA, locked, no account) instead of "nicht verknüpft"; copy button for the `oidc:v1` key; 360 px overflow, `h1`, `cg-page`. **Bug:** `ExternalLoginCallback.cshtml` promises linking by password login, which does not exist. Linking takes ~6 clicks via member → contact → "OAuth ID" without help text: at least label and help text, better a dedicated link action. |
| CORE-45 | IAM-01 core part: external groups mapped to local roles | `open` | P1 | `core` | IamOidc, user decisions 2026-11-19 | R8/ADR 0001 variant a, approved by the user. | See "Intake 2026-11-19" below. Contract: next free contract version (1.21.0 went to CORE-54/55/56). Security review mandatory. |
| CORE-46 | No local password login while an external provider is active (break-glass admins) | `open` | P1 | `core` | User decision 2026-11-19 | Security; own CRISPY design with the design gate via the orchestrator. | See "Intake 2026-11-19" below. Security review mandatory. |
| CORE-47 | Admin-defined login button text per provider | `open` | P3 | `core` | User decision 2026-11-19 | Login area. | Small; belongs with CORE-44/46. |
| CORE-48 | Document `AvailableCommands` with row key as stable | `done` | P3 | `core` | RentalTool K-05 | Docs only. | `docs/plugin-contract.md` "Page rows: reserved row keys"; constants `PluginPageRowKeys` (contract 1.20.0). |
| CORE-49 | Detail view with related lists of the same plugin | `open` | P2 | `core` | RentalTool K-08, Redaktion | R8, to be confirmed under ADR 0001. | |
| CORE-50 | Named filters/tabs with counters and KPIs above a list | `open` | P2 | `core` | RentalTool K-10 | R8, to be confirmed under ADR 0001. | |
| CORE-51 | Description text above a generic page | `open` | P3 | `core` | RentalTool K-11 | R8, to be confirmed under ADR 0001. | |
| CORE-52 | Interval for plugin background jobs | `open` | P2 | `core` | RentalTool K-13 | R8, to be confirmed under ADR 0001. | Check what `PluginBackgroundJobRunner` schedules today first. |
| CORE-53 | Plugin status `inactive` unknown to the host | `open` | P3 | `core` | RentalTool UX check, 2026-11-19 | Verify whether intended. | The host knows only `deleted`. |
| CORE-54 | Role checks and role list for plugins | `delivered` | P1 | `core` | Inventar (stores managed per role), RentalTool, Redaktion; approved by the user under ADR 0001 on 2026-11-21 | R8: three plugins need role-scoped administration. | Additive facade: does the acting user hold role X, and list role keys and display names for a picker. Defaults `false` and empty, so old hosts and plugins are unaffected. `bd35b9e` |
| CORE-55 | Signed amount columns | `delivered` | P2 | `core` | Finance (user decision F19.2), approved by the user under ADR 0001 on 2026-11-21 | R8: any plugin that shows money or deltas. | A column flag the host renders itself: negative red, positive green, sign always shown; not colour-only. `StatusBadges` cannot do it because they map exact values. `af75f82` |
| CORE-56 | Restricted member search for pickers | `delivered` | P1 | `core` | Inventar (share a private store), approved by the user under ADR 0001 on 2026-11-21 | Privacy: members must not see the full member list to pick one. | Contract 1.21.0: `IPluginHostContext.MemberSearch` (id and display name only, at least 3 characters, at most 20 results) and `PluginSchemaFieldType.Member`, a picker on plugin page commands and inline create rows, `POST /api/plugin/page-member-search` bound to a declared Member field of a command the user may run, 60 requests per minute per user. Follow-ups CORE-57 and CORE-58. `9ce5033` |
| CORE-57 | Gate `IPluginMemberReader` | `open` | P1 | `core` | CORE-56 design (D2), 2026-11-21 | Privacy: `context.Members` hands every plugin the full member list with e-mail and phone, without a permission check. | See "CORE-57" below. Needs its own design. |
| CORE-58 | Member picker on member actions and admin panels | `open` | P2 | `core` | CORE-56 design (D7), 2026-11-21 | R8: the same `Member` field type, on two more host-rendered schema surfaces. | `site.js` (member actions) and `admin-functions.js` (admin panels) render a `Member` field as plain text today. See "CORE-58" below. |
| CORE-59 | Role display names | `open` | P3 | `core` | CORE-54 design (D8), 2026-11-21 | R8: generic host roles, every role-aware plugin picker shows them. | `PluginRoleOption.DisplayName` equals the Identity role name today (contract 1.21.0). See "CORE-59" below. |
| CORE-60 | Safe first link of an external login to a member | `open` | P1 | `core` | IamOidc proposal (F16 point 4), approved by the user on 2026-11-23 | Security: account takeover through an e-mail match; blocks CORE-46. | Invitation link by default, admin-confirmed e-mail match as the fallback. See "CORE-60" below. |
| CORE-61 | Plugin HTML sanitiser silently drops sectioning elements with their content | `open` | P2 | `core` | ServiceBook Selenium run, 2026-11-29 (edit tab empty in ServiceBook 1.1.0) | R8: every plugin that renders an edit tab or self-service section. | `docs/plugin-contract.md` ("Plugin HTML is sanitised") says layout survives, but the `Services/Core/PluginHtml.cs` allowlist lacks `section`, `article`, `header`, `footer` and removes them together with their content, without a log line. Decide: allow these tags, unwrap disallowed elements keeping their content, or state the removal in the contract docs. |
| CORE-62 | No admin UI to create roles or assign roles to users | `open` | P2 | `core` | ServiceBook and RentalTool Selenium runs, 2026-11-29/30 | Identity and roles are core. Also blocks realistic test users for CORE-36. | Only `AccountFeatureService` assigns roles: the first account gets Admin and MemberManager, every later one only MemberSelfService. `Views/Admin/RolePermissions` maps permissions to roles, not users to roles. |
| CORE-63 | Admin controllers depend on `ApplicationDbContext` | `open` | P3 | `core` | ServiceBook report, 2026-11-29 | Architecture rule: controllers must not depend on `ApplicationDbContext`. | `Controllers/Admin/RolePermissions_Controller.cs` and `Controllers/Admin/Admin_Controller.cs` inject it directly. Move the queries behind a service in `Services/Abstractions` and find out why `ControllerThinnessTests` does not catch it. |
| CORE-64 | Plugin permissions cannot be granted to roles | `delivered` | P1 | `core` | RentalTool Selenium run, 2026-11-30 | Authorization is core; every plugin that declares permissions is affected. | `/Admin/RolePermissions/Grant` accepts only keys present in the `Permissions` table. `PermissionSeedTask` fills it only from registered `IPermissionDefinitionProvider`s, and only `CorePermissionDefinitionProvider` is registered (`Services/ServiceCollectionExtensions.cs`). Keys a plugin manifest declares (`rental.*` and others) therefore never appear, and a club cannot grant them in the UI. The check itself reads `RolePermissions` and would work. Delivered: the page and `Grant` also accept the keys `CorePermissionDefinitionProvider` reads from installed plugin records, so the gap between install and the next startup seed is closed (`3809a70`). |
| CORE-65 | No admin UI to link a user account to a member | `open` | P2 | `core` | RentalTool Selenium run, 2026-11-30 | Identity and members are core. Also blocks realistic test users for CORE-36. | Only the first account is linked, automatically, to the demo member. Relates to CORE-60 (safe first link of an external login). |
| CORE-66 | Plugin permission keys have no owner | `open` | P2 | `core` | CORE-64 security review, 2026-11-30 | Isolation between plugins: one shared key namespace for all plugins. | `PluginManifestParser` accepts any non-core key, so signed plugin B can declare `rental.write`, use the grants meant for Rental, and on uninstall remove them for every role (`PluginUninstallService` deletes grants by key alone). Fix: refuse a key another installed plugin declares, or require the plugin's prefix; on uninstall remove only keys no remaining plugin declares. Same review, low: a failed first install leaves a record whose keys are grantable (`PluginInstallerService` failure path), and a corrupt `PermissionsJson` makes the RolePermissions page fail with a 500 (`CorePermissionDefinitionProvider` deserialisation). |

Fifty-one items. No ID on this page appears in `core-capabilities.md` or `plugins.md`.

## CORE-13 — One provider contribution seam

**Status `partial` · Priority P0 · Owner `core` · Keystone.**

### Increment 1 — shipped 2026-09-02

Contract `1.12.0`. Where to pick this up:

| Landed | File |
|---|---|
| `PluginCapabilityKeys` allowlist + `PluginCapabilityArity` | `Contracts/Plugin/PluginCapabilityKeys.cs` |
| `Resolve<T>` / `ResolveAll<T>` / `GetRegistrations` | `Services/Abstractions/IPluginProviderRegistry.cs` |
| Implementation over the runtime registry | `Services/Plugins/Runtime/PluginProviderRegistry.cs` |
| Load-time rejection of an unknown key | `Services/Plugins/Runtime/PluginLoader.cs` |
| 11 tests | `tests/ClubGear.ArchitectureTests/PluginProviderSeamTests.cs` |

`PluginServiceContribution` finally has a consumer. Decisions and their reasoning are in
`ADRs/consolidated/plugin-platform.adr.md` under the three 2026-09-02 entries; the plugin-author
view, including the one behavioural break, is `docs/plugin-contract.md` under 1.12.0.

### Increment 2 and later — not started

Deliberately left out, each with the reason:

1. **A provider cannot consume another provider.** `IPluginHostContext` has no `Providers` member
   yet. The blocker is gone: **CORE-18** (delivered, contract 1.13.0) constructs every contribution
   through `IPluginContributionActivator` with an `IPluginHostContext`, so the context can now be
   handed in — what remains is adding the member itself. This is the part that makes service
   plugins consumable *by other plugins* (R5), so the seam is not finished without it.
2. ~~**No administrator selection.**~~ Delivered with **CORE-14** (2026-11-10).
3. **`NotificationService` still uses `ToDictionary`.** Untouched on purpose: no plugin can
   contribute an `INotificationChannel` today, so the collision is unreachable there. Swap it in
   the increment that routes channels through this seam, not before.
4. ~~**No drain on unload** (**CORE-17**) and **no widened boundary check** (**CORE-16**).~~ Both
   are delivered since (see the status table above). The increment stays `partial` because of
   items 1–3, not because of these.
5. **Read-back for channel providers (from CORE-04, K-02).** Every `NotificationRecords` row has a
   unique opaque `DeliveryId`, the inbox `MessageId` (shared by the inbox row and every
   extra-channel row) and `MemberId`. A plugin channel provider reports a `DeliveryId` back; the
   host resolves `DeliveryId` → `MessageId` → `Messages.ThreadId` and calls the existing
   `IMessageService.MarkReadAsync(threadId, memberId, messageId)`. K-02 stores the data only; the
   lookup belongs to this seam. A plugin-contributed channel is identified as
   `<moduleId>:<channelKey>`, so it can never collide with a core channel name such as `email`.

The boring, obvious solution: extend the existing audit-sink / identity-provider contribution
pattern and finally give `PluginServiceContribution` a consumer. Do not invent a framework.

A plugin declares a provider in `RegisterContributions`:

```
sink.AddService(new PluginServiceContribution(
    Key: "storage.blob",              // capability key, host-validated allowlist
    ServiceType: "Acme.S3StorageProvider"));
```

The loader already collects this. What is missing is a host service, `IPluginProviderRegistry`:

- **`Resolve<T>(capabilityKey)`** — the *selected* provider for a single-active capability
  (storage, document store), or the core default when none is selected. Selection is CORE-14.
- **`ResolveAll<T>(capabilityKey)`** — every registered provider, for fan-out capabilities
  (audit sinks, notification channels).
- **Reachable from a plugin** through a new `IPluginHostContext`
  (`Contracts/Plugin/IPluginHostContext.cs`) member, so one plugin can consume another plugin's
  provider without either knowing the other. This is the "service plugins consumable by other
  plugins" requirement, and it is the reason the seam is one mechanism (R5) rather than a separate
  channel-provider type.
- **Capability keys are a host-validated allowlist**, not free text. An unknown key is a load-time
  rejection, not a silent no-op.

The intended consumers, all of which become plugins on the far side of this seam: notification
channels (Matrix, Telegram, WhatsApp, SMS), storage providers (S3, Nextcloud), document providers
(Nextcloud), and the authentication-scheme provider produced by the API-key extraction recorded in
[`core-capabilities.md`](core-capabilities.md).

### The collision finding — confronted, not assumed away

`INotificationChannel` lives in the core namespace
(`Services/Abstractions/INotificationService.cs:8-10`) and `NotificationService` builds a
name-keyed `IReadOnlyDictionary` **in its constructor**
(`Services/Core/NotificationService.cs:23,32`):

```
_channels = channels.ToDictionary(c => c.ChannelName, StringComparer.OrdinalIgnoreCase);
```

`ToDictionary` **throws on a duplicate key**. Two plugins both claiming `"email"` — or one plugin
claiming a name the core already uses — is therefore a *scope-construction failure*, not an
override: the DI container fails to build the service, and the failure surfaces far from its cause.
There is no precedence mechanism today, in this path or any other. CORE-13 must replace that
constructor-time dictionary with a lookup that tolerates collisions and defers to CORE-14's
selection.

### Blockers — all three cleared 2026-09-05

CORE-13 could not ship before **CORE-16**, **CORE-17** and **CORE-18**. All three are now
`delivered` (`bba6cf2`, `ffe5622`, `087db19`, `9bd0197`), so **CORE-13 increment 2 is unblocked**
and nothing in this list stands in front of it any more. The reasons are kept because they explain
why the seam was cut this way:

- **CORE-16** — widening the provider surface without widening the boundary check widens the hole.
- **CORE-17** — a provider call in flight when the load context unloads is an undefined-behaviour
  crash, and providers are called far more often than background jobs are.
- **CORE-18** — a provider instantiated with no DI and no host context cannot consume another
  provider, which is the whole point of the seam.

This item supersedes the phantom 2026-06-16 notification-channel ADR block; see CORE-22.

## CORE-14 — Provider selection and precedence

**Status `delivered` · Priority P0 · Owner `core`.**

**Delivered 2026-11-10** for single-active keys: `Services/Plugins/Runtime/PluginProviderSelectionService.cs`,
`Resolve` in `PluginProviderRegistry.cs`, the block "Provider-Auswahl" on the plugin administration
page (`Controllers/PluginAdmin/PluginProviderSelection_Controller.cs`), tests in
`PluginProviderSelectionTests.cs` and `PluginProviderSeamTests.cs`. Decision record:
`ADRs/consolidated/plugin-platform.adr.md`, 2026-11-10. Points 1, 2 and 4 below hold. **Not built:**
per-provider enable/disable for fan-out keys, and the fan-out half of point 3 for
`NotificationService`. Both wait for the first fan-out consumer (CORE-13 item 3).

R3 says local file storage stays in the core as the **default** but a storage plugin must be able
to **supersede and disable** it. That is impossible with implicit DI last-wins registration, which
is neither observable nor administrable. This item defines the selection.

**Precedence is admin-selected, per capability key, and the core implementation is the default.**

- Each single-active capability key has exactly one *active* provider at a time. Until an
  administrator changes it, that is the core implementation — an unconfigured system behaves
  exactly as it does today, and installing a plugin never silently changes where files are stored.
- Selecting a plugin provider for a key **supersedes and disables** the core default for that key.
  That is the R3 requirement stated as a mechanism.
- Fan-out keys have no selection: `ResolveAll` returns every registered provider, and each is
  enabled or disabled individually.
- Selection is persisted host-side and shown in plugin administration, so "which storage is live"
  is answerable without reading DI registration order.

**Duplicate keys — the explicit answer.** When two providers claim the same capability key:

1. **Registration never throws.** All claimants are recorded, including the core default. This is
   the direct fix for the `NotificationService` constructor-time collision recorded under CORE-13:
   a duplicate must be a resolvable state, not a scope-construction failure.
2. **For a single-active key**, only the administrator-selected provider is resolved. If none is
   selected, the core default wins; if there is no core default and no selection, `Resolve` returns
   nothing and the caller degrades — it does not pick arbitrarily.
3. **For a fan-out key**, all enabled claimants run. Duplicate names are disambiguated by module
   id, so two plugins may both offer a channel called `"email"`.
4. **The collision is surfaced**, not hidden: an unresolved duplicate on a single-active key is a
   visible warning in plugin administration, at install time, naming both claimants.

## CORE-16 — Make the plugin boundary real

**Status `delivered` · Priority P0 · Owner `core`.**

**Delivered 2026-09-05** — `bba6cf2` (load-time isolation gate) and `ffe5622` (the `plugins/**`
source guardrail). Both holes below are closed; the text is kept so the original defect stays
readable.

- The scan moved out of the adapter into `Services/Plugins/Runtime/PluginIsolationScanner.cs` and
  now runs at load time, before `RegisterContributions` and again over every declared contribution
  type. A violation refuses the plugin at activation and surfaces against the owning module id in
  plugin administration, rather than throwing the first time an administrator opens the page.
- The guardrail exists as a **source** scan over `plugins/**/*.cs` and `*.cgcs`
  (`tests/ClubGear.ArchitectureTests/PluginBoundaryTests.cs`). Source, not reflection, because
  `IamOidc` is not `ProjectReference`d by the test project and a reflection test would have skipped
  it silently. It reads its forbidden set from `PluginIsolationScanner.ForbiddenNamespaces`, so the
  runtime gate and the build gate cannot drift apart.

One path stayed open **by design**: the module entry point keeps its parameterless constructor,
because `IPluginHostContext` is built from `module.Manifest` and is only reachable from an already
constructed module. It is scanned before instantiation instead, and the exception is documented in
`docs/plugin-contract.md`.

The original defect, verified at the time:

- **`EnsureIsolated` is bypassed on the provider path.** The check runs only from `RunAsync`
  (`Services/Plugins/Runtime/PluginRuntimeAdapter.cs:112`) and `InvokeAsync`
  (`:130`), and it inspects only the *instance fields of the delegate's target type*. Providers
  created through `PluginRegistry.CreateMemberProvider`
  (`Services/Plugins/Runtime/PluginRegistry.cs:47-68`) never pass through either, so they are not
  checked at all.
- **The `plugins/**` → core-`DbContext` architecture test does not exist.** The guardrail that
  plugin code must not reach the core `ApplicationDbContext` is written down but not enforced by
  anything in `tests/ClubGear.ArchitectureTests/`.

Acceptance: the isolation check covers every path by which plugin code is instantiated or invoked,
including providers, and an architecture test fails the build when plugin code references the core
`DbContext`. This must land **before** CORE-13 widens the provider surface.

## CORE-17 — Provider lifecycle: drain in-flight calls before ALC unload

**Status `delivered` · Priority P0 · Owner `core`.**

**Delivered 2026-09-05** — `087db19`. Deactivation now seals the module inside the registry lock,
drains the calls still inside it outside that lock, then unloads **unconditionally**: a bounded
wait, never an unload that can be refused, so a stuck plugin cannot pin the host. On overrun the
module is unloaded anyway, a warning names the module id and the in-flight count, and the same note
lands on `PluginStatusRecord.LastError` so an operator sees it in plugin administration without
reading logs. The budget is `Plugins:Drain:TimeoutSeconds` (default 5), which also replaced the
hard-coded background-job stop budget. The original defect:

`PluginRegistry.Unregister` (`Services/Plugins/Runtime/PluginRegistry.cs:109-133`) removes the
plugin state and calls `AssemblyLoadContext.Unload()` at `:132` with **no drain of in-flight
calls**. Background jobs are the only contribution kind that has a stop path today.

The precedent to generalise already exists: the 2026-06-17 decision *"Cancellation and Drain
Sequence Before AssemblyLoadContext.Unload"* at
`ADRs/consolidated/plugin-platform.adr.md:1136`. Generalise it from background jobs to **all**
contributions, providers included. Providers are called on the request hot path, far more often
than jobs run, so the window this leaves open is much wider than the one the 2026-06-17 decision
closed.

## CORE-18 — Instantiate contributions through DI, not `Activator.CreateInstance`

**Status `delivered` · Priority P0 · Owner `core`.**

**Delivered 2026-09-05** — `9bd0197`. Contributions are constructed through a host-controlled scope
against a single canonical constructor, `T(IPluginHostContext)`; `Activator.CreateInstance` is gone
from that path. This was a deliberate **break**, not a compatible addition: `ContractVersion` moved
to `Current = MinimumSupported = 1.13.0`, and a new activation-time gate in `PluginLoader.LoadAsync`
makes the break surface as a legible version rejection. Without that gate the floor alone would not
have stopped an already-installed plugin from loading, and the failure would have been inconsistent
— a silent skip in some paths, a thrown exception at login in another. Plugin-side adoption is
filed per repository as CAR-02, FIN-02, SB-02, INV-02 and IAM-02 in [`plugins.md`](plugins.md). The
original defect:

`PluginRegistry.CreateMemberProvider` (`Services/Plugins/Runtime/PluginRegistry.cs:47-68`) resolves
the provider CLR type out of the plugin assembly and creates it with
`Activator.CreateInstance(providerClrType)` at `:66` — a public parameterless constructor and
nothing else. A provider therefore receives **no DI, no runtime bridge and no host context**.

Provider-to-provider consumption is impossible until instantiation passes at least the
`IPluginHostContext`, which makes this a hard prerequisite of CORE-13 rather than a tidy-up.
Acceptance: contributions are constructed through a scope the host controls, the host context is
injected, and construction failures are reported against the owning module id.

## CORE-19 — Manifest: category allowlist plus service/functional kind

**Status `partial` · Priority P1 · Owner `core`.**

`PluginManifest.Category` already exists and is already **init-only**
(`Contracts/Plugin/PluginManifest.cs:26`, defaulting to `"General"`). Adding an allowlist and a
service/functional kind therefore constrains values that already round-trip through install and
persistence. **No contract bump is needed** — `Contracts/Plugin/ContractVersion.cs:5` stays at
`1.11.0` and `:10` keeps `MinimumSupported` at `1.8.0`.

Open: the set of permitted categories is not validated, and the manifest cannot yet say whether a
plugin is a service/provider plugin or a functional plugin (R5). CORE-13 needs that distinction to
decide which modules may claim capability keys.

**Flag before implementing:** `ZipInstall_PersistsCategory_FromManifest_OnFailure`
(`tests/ClubGear.ArchitectureTests/PluginInstallerServiceTests.cs:206`) deliberately installs a
package with `category: "vehicle-data"` at `:218` and asserts the value is persisted even when the
install fails. `"vehicle-data"` is not a plausible allowlist member, so **introducing an allowlist
breaks this test**. Decide deliberately whether the allowlist admits it or the test moves to an
allowlisted category; do not discover it during the build.

## CORE-22 — Documentation integrity sweep

**Status `delivered` · Priority P0 · Owner `core`.**

Items 1, 2 and 3 were corrected on 2026-09-02; items 4 and 5 are corrected now. Item 6 is not an
open action in its own right — it only records *why* the drift happened, and that record stays; the
mechanism that prevents a recurrence is filed separately as **CORE-24**.

P0 because it corrects a false record. Six items, each verified at HEAD:

1. **The phantom notification-channel ADR block —
   `ADRs/consolidated/plugin-platform.adr.md:923-1014`.** Under the heading
   `## Source: Notification Channel Provider` at `:923`, eight decisions dated 2026-06-16 describe
   `INotificationChannelProvider`, a `PluginNotificationChannelContribution` as the tenth
   positional parameter of `RegisteredPluginRuntime`, a `notification.channel` extension point, a
   core-first / plugin-fallback precedence rule and a `ContractVersion` bump to `1.5.0`.
   **None of it exists.** A repository-wide search for those three type and key names matches only
   that block. `Contracts/Plugin/` holds no notification-channel contract;
   `Contracts/Plugin/PluginExtensionPoints.cs:5-15` declares exactly eleven constants and
   `notification.channel` is not among them; `RegisteredPluginRuntime`
   (`Services/Abstractions/IPluginRegistryReader.cs:17`) has twelve positional parameters and none
   of them is a channel contribution. Corroboration that the block is spurious rather than merely
   unimplemented: the 2026-06-11 member-extension-data section of the same file *also* claims the
   bump to `1.5.0`, so the two cannot both be true.
   **Correct it by appending a dated entry, never by rewriting history** — the ADR convention is
   append-only, and a rewritten record is a second false record. CORE-13 is the real decision that
   supersedes it.
   **Done 2026-09-01** — corrected by appending. The false block at `:923-1014` is left
   byte-identical, so how it arose stays readable.
2. **`docs/architecture/proposal-2026-08/DECISIONS.md:138-140`** states that a plugin "never
   touches the message tables, it calls `IMessageService`". A plugin cannot call `IMessageService`:
   the interface is not exposed on `Contracts/Plugin/IPluginHostContext.cs` and appears nowhere in
   `Contracts/Plugin/`. Either expose it or correct the sentence; today it reads as a shipped
   capability.
   **Done 2026-09-02** — the sentence now reads "a host-provided facade", with a dated
   correction note naming CORE-13 as the facade that does not exist yet.
3. **`ADRs/README.md:9`** says the former lowercase ADR directory's entries now live in
   `consolidated/`, but `adr/` still holds three files — `club-accounts-bookings.adr.md`,
   `finance-plugin-packaging.adr.md` and `payment-capture.adr.md`. Either finish the migration or
   correct the claim.
   **Done 2026-09-02** — migration finished: all three appended to
   `ADRs/consolidated/finance-plugin.adr.md` under `## Source:` headings, all 17 dated entries
   counted across, `adr/` deleted, README Finance row updated.
4. **`plugins/aktivierung.md`** recorded activation payloads whose versions disagreed with the
   shipped manifests: `:57` and `:61` used to document Finance `1.8.0` while
   `plugins/Finance/plugin.json` declares `1.9.0`. The file is now rewritten as a values-free
   procedure (`plugins/aktivierung.md:48,50` for the Finance entry) that derives values from
   `plugin.json` and `dist/` instead of publishing them.
   **Done 2026-10-02** (`294013e`). The June 2026 list also asked to restructure the authoring and
   activation guides by plugin category; that restructure is not required to fix this defect and is
   dropped from this item's scope. It is not lost — it is now canonical as CORE-27 and follows
   CORE-19/CORE-24 in [`next-runs.md`](next-runs.md).
5. **The canonical-constructor example in `docs/plugin-contract.md:89-92` did not match what
   actually worked.** It showed the injected `IPluginHostContext` stored in a `private readonly`
   field. A field that is assigned and never read builds clean under a plain `dotnet build` but is
   escalated to an error by the `/warnaserror` every plugin pipeline uses, so a plugin author
   following the documented example could produce a plugin that compiles locally and fails in CI.
   The shape actually adopted during the CarInfo adoption — and that matches the core's own 1.13.0
   fixtures at
   `tests/ClubGear.ArchitectureTests/Fixtures/AllowedPluginRuntimeFixtures.cs:143-148` — is a public
   auto-property, `public IPluginHostContext HostContext { get; }`.
   **Found 2026-09-09 during CAR-02; done 2026-10-02** (`30fd068`) — the example now shows the
   property shape.
6. **Item 4's version drift has no guard, and neither does anyone else's.** See **CORE-24** — the
   defect is recorded here because it is how the drift is *found*, but fixing it is a mechanism and
   therefore its own item.

## CORE-24 — Manifest consistency: one version, checked

**Status `open` · Priority P1 · Owner `core`.**

A plugin declares its version and its contract floor **twice**, and nothing compares the two:

- `plugin.json` — read at install time by `Services/Plugins/Manifest/PluginManifestParser.cs`.
- the compiled in-code `PluginManifest` on the module type — read at activation time by
  `Services/Plugins/Runtime/PluginLoader.cs`.

The two gates read different declarations, so the failure modes are asymmetric. A stale contract
floor in `plugin.json` fails **closed**: the install is rejected and the author finds out. A stale
floor or version in the in-code manifest fails **open**: the plugin activates and keeps its old
claim, and the plugin pipelines' tag check only ever reads `plugin.json`. A release can therefore
ship with the two disagreeing and nothing anywhere notices.

This was verified, not theorised: at the start of CAR-02 CarInfo declared `">=1.8.0"` in
`plugin.json` and `">=1.0.0"` in its in-code manifest, and had shipped that way. The adoption held
the two together by hand, and by procedure in the plan — which is exactly the kind of guarantee that
survives until the first person who has not read the plan.

Acceptance: a host-side check that a loaded module's compiled manifest agrees with the `plugin.json`
it shipped beside, on both version and contract floor, and reports the disagreement against the
owning module id rather than silently preferring one. Filed 2026-09-09 from CAR-02.

## CORE-25 — Secure first-run installation assistant

**Status `open` · Priority P1 · Owner `core`.**

A fresh deployment currently has no `/install` bootstrap path. Deliver one transactional,
idempotent flow that detects an unconfigured instance, collects neutral operator and first-admin
settings, creates the first Identity administrator through supported services, records completion,
and permanently closes the bootstrap route. Pre-install routing must preserve static assets,
health/error handling and required authentication endpoints without redirect loops.

The old twelve-slice source is retained only for acceptance detail. Before implementation, decide
post-install route behaviour, pre-install registration policy, concurrency handling, whether demo
data is development-only, and the auditable completion record. Security review is mandatory because
this creates the first privileged identity and writes secrets. Acceptance includes fresh-database,
parallel-submit, restart, post-completion denial and containerised end-to-end tests.

## CORE-27 — Plugin authoring guide and project template

**Status `open` · Priority P2 · Owner `core`.**

Merge CG-BL-050 and CG-BL-051 into one developer-experience item: organise the authoring and
activation guidance by the final service/functional manifest vocabulary, then provide a minimal
project template that obeys the public contract, canonical constructor, package/signing workflow,
submodule boundary and architecture gates. Start after CORE-19 settles the vocabulary; do not let
cosmetic guide work block CORE-19 or CORE-24.

## CORE-23 — Repository hygiene: submodule wiring

**Status `delivered` · Priority P1 · Owner `core`.**

**Delivered 2026-10-02.** Both defects below were local git state, not tracked content, so they are
repaired on this machine rather than by a commit; what *is* committed is the guard that makes the
same drift fail the build on any machine. `PluginSubmodules_ShouldNotBe_EmbeddedRepositories` and
`PluginSubmoduleUrls_ShouldMatch_GitmodulesDeclaration`
(`tests/ClubGear.ArchitectureTests/PluginBoundaryTests.cs`) run both checks in C#; a mirrored shell
block in the `.gitlab-ci.yml` `submodules` job runs the same two checks under `sh`/`dash`/`bash`
without shelling out to `git`, reading the same URL-normalisation rule so the two cannot drift
apart. Both facts are confirmed green against this repository, which independently proves the local
repair held: every `plugins/<X>/.git` is a gitlink file and every effective URL normalises equal to
its `.gitmodules` declaration.

1. **The Finance submodule URL was pinned to a local path.** `.gitmodules:15` declares
   `git@git.example.org:clubgear/plugin-finance.git`; the local `.git/config` had
   `submodule.plugins/Finance.url` set to `/home/dev/Code/ClubGear/plugins/Finance`. Repaired with
   `git submodule sync -- plugins/Finance`; the config now reads the declared URL.
2. **`plugins/IamOidc` was an old-style embedded `.git` directory.** Converted to the standard
   gitlink form (`git submodule deinit` + removing the embedded `.git` + `git submodule update
   --init`), with the git-ignored signing key and package artefacts backed up outside the
   repository first and restored byte-identical afterwards, because `deinit` clears the work tree.
   The repair was a full success with no halt: all six pre-flight gates were green before touching
   anything, both repairs completed, and the superproject index was never rewritten —
   `plugins/IamOidc` and `plugins/Finance` stayed at their existing gitlink SHAs throughout. The
   full log, including two deviations handled mid-repair, is recorded under "Slice 1" in
   `.crispy/07_implementation.log`.

**ServiceBook is not included — its gitlink is tracked and clean.** The `?` seen in an earlier
`git status` was the submodule-status flag for untracked content *inside* the submodule, not a
missing gitlink, and there is nothing to stage.

**`Readme.md` carried the same defect class — a false claim about the repository.** It said "All
except `Finance` are tracked as git submodules... `Finance` lives directly in this repository",
which `.gitmodules:13-15` and the `plugins/Finance/.git` gitlink already contradicted. Corrected by
appending a dated note rather than rewriting the original sentence away, matching CORE-22's
append-only convention (`Readme.md:73-80`, `30a2b90`).

## CORE-28 — Architecture tests coupled to a plugin's current checkout, not its contract floor

**Status `delivered` (2026-11-09) · Priority P1 · Owner `core`.**

**Resolution.** Question 2 below is decided in favour of the plugin repositories: the test project
no longer references any plugin project. The 17 plugin-specific test files (`CarInfo*`, `Finance*`,
`InventarPluginSliceTests`, `ServiceBookPluginTests`, `PluginSlice3GroupKeyTests`) were removed
from core; porting them is CAR-03, FIN-03, INV-03 and SB-03 in [`plugins.md`](plugins.md), and the
originals remain readable at core commit `ef9ead1`. `PluginNavEntryServiceTests` uses a sample
permission key instead of a Finance one, and `PluginLoadTimeIsolationTests` scans only in-repo
fixtures — real plugins stay covered by the loader's load-time scan and by the source scan in
`PluginBoundaryTests`. Question 1 is fixed too: the verify command in `CLAUDE.md` and the `Stop`
hook no longer pass `--no-build`, so a test compile error fails the gate. The historical analysis
follows unchanged.

`tests/ClubGear.ArchitectureTests/ClubGear.ArchitectureTests.csproj` carries a `ProjectReference`
straight to `plugins/CarInfo`, `plugins/Finance`, `plugins/Inventar` and `plugins/ServiceBook`.
This makes core's own test *compilation* depend on whatever commit each submodule happens to be
checked out to on the machine running the build — not on the contract version core actually
declares support for (`ContractVersion.MinimumSupported`), and not on the gitlink commit core's own
last commit records.

**Found 2026-10-03** while verifying the CORE-28 PageKey-routing fix: `dotnet build` of the test
project (not `--no-build`, which silently reuses whatever `.dll` was last compiled) produced 92
`CS7036`/`CS0618` errors, all in plugin-specific test files that construct `CarInfoActionProvider`,
`CarInfoEditTabProvider`, `CarInfoAdminPanelProvider`, `FinanceActionProvider`,
`FinanceKassenwartPageProvider`, `FinanceEditTabProvider` with the pre-1.13.0 parameterless
constructor, and one reference to `FinancePermissions.KassenwartAccess` after it was marked
`[Obsolete]`. None of this is a regression in core: at the gitlink commits core's own last commit
actually records (`plugins/Finance` `1b8f403`, confirmed via `git show 1b8f403:FinanceProviders.cgcs`),
these same provider types still have the old parameterless shape the tests expect. The break is
purely that the local working trees of `plugins/CarInfo` and `plugins/Finance` had already moved
past CORE-18's canonical-constructor adoption (CAR-02, FIN-02) and FIN-02's permission rename,
independently and without a corresponding core commit bumping the gitlink.

Two separable problems:

1. **No regression test can currently prove this**, because `dotnet test --no-build` (the pattern
   this repository's own verification instructions use) reuses a stale compiled test assembly and
   reports the *previous* successful compile's results, not whether the current source tree
   compiles. `899/901 passing` was reported against such a stale `.dll` on 2026-10-03.
2. **The architectural question CAR-02/SB-02/INV-02/IAM-02/FIN-02 keep re-raising**: should core's
   test project assert plugin-specific behaviour by constructing plugin-internal types directly
   against whatever the submodule happens to have checked out, or should that verification live in
   each plugin's own test project (as `plugins/Finance/Finance.Tests/` already does for its newer
   work) and core only assert the generic contract/isolation surface? The current mixed state means
   a plugin-side-only change, never touched from core, can make `tests/ClubGear.ArchitectureTests`
   stop compiling.

Not blocking any shipped behaviour today — the main `ClubGear.csproj` build stays green throughout
because it does not reference plugin source. Blocking: any `dotnet test` run against current
source, and therefore the `Stop` hook's and `CLAUDE.md`'s own verification gate, the moment someone
actually rebuilds instead of trusting a cached `.dll`.

## CORE-29 — Acting member on plugin page commands and rows

**Status `delivered` (2026-11-09, contract 1.16.0) · Priority P1 · Owner `core`.** Requested by the
Redaktion plugin (EDIT-01) on 2026-11-09.

**Delivered as** `IPluginHostContext.Actor` → `IPluginActorFacade.GetMemberIdAsync()`, documented in
`docs/plugin-contract.md` under 1.16.0 and tested by
`tests/ClubGear.ArchitectureTests/PluginActorFacadeTests.cs`. The description below is the original
request.

**Gap.** A plugin page provider cannot tell who is acting. `ExecuteCommandAsync` and `GetRowsAsync`
receive an `IPluginHostContext`, whose `Permissions` facade evaluates the current user's rights
internally, but nothing on the context exposes *which* member that user is. A plugin that records
"submitted by", shows "my submissions" or "my loans", or checks "is this my own entry" has no
supported way to do it.

**Consumers.** Redaktion: submitting member of an article, "see own submissions". Also needed by
INV-01 lending, RENT-01 requests and orders, and TREE-01 guided sessions — independent plugins,
which is what makes this core (R8).

**Constraints for the design.**

- The identity comes from the host's authenticated principal, bound when the activator builds the
  context. A plugin must never be able to take it from command arguments or the query string.
- Expose the member id (and at most what `PluginMemberSummary` already carries), not the
  `ApplicationUser`, claims or tokens. A user without a linked member yields `null`.
- Additive contract change (minor bump, `MinimumSupported` unchanged), per
  `docs/plugin-contract.md`. A design and approval follow ADR 0001 before code.

## CORE-30 — Command form schema that depends on the selected entity

**Status `open` · Priority P2 · Owner `core`.** Requested by the Redaktion plugin on 2026-11-09.

`PluginPageCommand.Schema` is fixed per page: `GetPageDefinitionAsync` receives no entity key, and
the set of pages is fixed at registration. A command's form therefore cannot follow the selected
row. Redaktion needs the "submit article" form to show the fields of the selected issue's format,
and the editorial team configures those fields at runtime.

Not blocking. Workaround: a union schema with every field optional, validated per format through
`PluginFieldError`. The cost is UX: members see fields that don't belong to their format.

Likely shape: an additive provider method with a default implementation, e.g.
`GetCommandSchemaAsync(context, commandKey, entityKey, ct)`, falling back to the static `Schema`.
Minor contract bump, no break. Other consumers are likely (custom fields per category or type) but
haven't been checked.

## CORE-31 — Plugin-supplied raw HTML rendered unsanitised

**Status `partial` · Priority P1 · Owner `core`.** Reported by the Redaktion session, verified by core
on 2026-11-09.

**Delivered 2026-11-09 (strict mode, product-owner decision).**

- The host sanitiser `Services/Core/PluginHtml.cs` (HtmlSanitizer) is applied in
  `MemberPluginSlotService` and `SelfServiceSectionService`.
- Host-handled self-service forms (`form[data-action-key]`) in `Views/SelfService/Profile.cshtml`.
  This also repairs Finance's IBAN form, which never had a submit handler.
- App-relative nav routes are enforced in `PluginNavEntryService`.
- Schema field keys are escaped in the plugin JS.
- `PluginHtmlSanitisationTests` guards all of this, including an allowlist of every `Html.Raw` in
  the views.

**Still open:** a nonce-based Content-Security-Policy, structured sections and tabs instead of HTML
(GR-008), and the antiforgery question on `SelfService_API`. Plugin adoption is tracked as SB-04,
FIN-04 and CAR-04 in [`plugins.md`](plugins.md).

Two contract members carry HTML that the host renders with `@Html.Raw` and no sanitising:
`SelfServiceProfileSection.HtmlBody` (`Views/SelfService/Profile.cshtml:271`) and
`MemberEditTabSlot.Content` (`Views/Members/_PluginSlots.cshtml:185,238,308`). Core contains no
HTML sanitiser. That contradicts GR-008 in ADR 0001 ("Raw plugin HTML MUST NOT be trusted by
default") and the security guidance.

**Risk.** A signed plugin already runs code inside the host, so the plugin itself is not the
attacker. The risk is data a plugin echoes: a value a member entered, returned unescaped in
`Content`/`HtmlBody`, becomes stored XSS for whoever opens that profile or edit tab, often an
administrator. Today the only barrier is each plugin author's escaping discipline.

**Options.** (a) Sanitise on the host before rendering, against an allowlist of tags and attributes.
Fast, no contract change, but needs a vetted sanitiser dependency. (b) Replace the HTML members
with structured content the host renders, as GR-008 intends. That is a breaking contract change
with a deprecation path. Recommendation: (a) now as the guard, (b) as the long-term direction.
Needs a security review before implementation.

**Security review, 2026-11-09 (read-only, plugin sources not inspected).** Severity **Medium**. It
rises to High once a shipped plugin is confirmed to echo member-entered data unencoded; only plugin
owners can confirm that.

- **Sinks.** The four above, plus the admin edit modal, which loads the same partial through
  `container.innerHTML` (`Views/Members/Index.cshtml:399`). There `<script>` does not run, but
  `on*` handlers do, and injected script can read the page's antiforgery token.
- **No defence in depth.** No Content-Security-Policy, `X-Content-Type-Options` or
  `X-Frame-Options`. The cookie keeps the framework defaults (HttpOnly, SameSite=Lax).
- **HTML is in real use.** Finance's self-service `<form>` lives inside `HtmlBody`
  (`tests/ClubGear.ArchitectureTests/Layout/LayoutNavigationTests.cs:83`) and probably posts via
  its own inline script. A sanitiser that strips `<script>` breaks it unless the host first
  delegates `form[data-selfservice-action]` submissions itself.
- **Lower findings.**
  - Nav routes are not checked for a `javascript:` scheme
    (`Services/Core/PluginNavEntryService.cs`, `Views/Shared/_Layout.cshtml:96,109`).
  - Schema field keys go unescaped into `id`/`for` before `innerHTML` (`wwwroot/js/site.js:280,333`,
    `wwwroot/js/admin-functions.js:273`, `Views/PluginPage/_PluginPageActionModal.cshtml:158,215`).
  - Both are static plugin data.
- **Not assessed.** `Controllers/SelfService/SelfService_API.cs:52,126` has no
  `[ValidateAntiForgeryToken]` and relies on the JSON content type plus SameSite=Lax.

Recommended plan:

1. A host-side allowlist sanitiser (`HtmlSanitizer`/Ganss.Xss, MIT) applied in the slot and section
   services that keeps forms and inputs and strips scripts, styles, `on*` handlers and
   `javascript:`/`data:` URLs.
2. Host-delegated self-service form submission first, so Finance keeps working.
3. Route and field-key validation.
4. Later, a nonce-based CSP, and structured sections and tabs (GR-008).

## CORE-32 — Read access to a declared dependency's data

**Status `open` · Priority P2 · Owner `core`.** Reported by the ServiceBook session on 2026-11-09
while adopting CORE-31 (SB-04).

ServiceBook declares a dependency on CarInfo and needs its vehicles. Until now it read them in the
browser from CarInfo's markup (`data-carinfo-vehicles`). That path ended with CORE-31, and it was
never a contract.

None of the current routes reach another plugin's data:

- `IPluginDataStore` is limited to the plugin's own table prefix.
- `PluginDependency` only gates activation.
- `IPluginHostContext` has no way to call another plugin's provider.

ServiceBook now records the CarInfo id by hand. The likely shape is the CORE-13 provider seam with
provider-to-provider consumption (CORE-13 increment 2, item 1): a dependency exposes a read
capability, and the dependent plugin resolves it through the host. This needs ADR 0001 approval.

## CORE-33 — Generic plugin pages: prefilled command forms and confirmation

**Status `done` · Priority P2 · Owner `core`.** Reported by the ServiceBook session on 2026-11-09.
Done in contract 1.20.0: see "Page commands: confirmation and prefill" in `docs/plugin-contract.md`.

Two gaps on generic plugin pages:

- A page command cannot pre-fill its form from row values, as member actions can through
  `CommandArguments`, and `PluginFieldSchema` has no default value.
- A destructive command cannot ask for confirmation: `data-command-confirm` is never rendered.

ServiceBook therefore uses member actions instead of a page. Both gaps are additive contract and
host work.


## CORE-34 — Upgrading an active plugin does not reload it

**Status `open` · Priority P2 · Owner `core`.** Found on 2026-11-18 when CI first upgraded plugins on test.

`PluginInstallerService.InstallOrUpgradeFromZipAsync` only records the new version and package. The
runtime keeps serving the old assemblies until the plugin is activated again or the host restarts.
Migrations of the new version also wait until then. If the old version could not be loaded, for
example because it was incompatible, the admin page shows "Aktiviert, Nicht geladen" after the
upgrade. This affects uploads through the admin UI and `api/plugins/install/zip` alike.
`scripts/install-plugin-release.sh` works around it by calling `activate` after every upgrade,
which reloads the plugin through `PluginLifecycleService.LoadIntoRuntimeAsync`.

Fix: after a successful upgrade of an active plugin, reload it through the lifecycle service in
one shared place, either the installer or a coordinating service, rather than in each caller. A
failed reload has to be reported the same way as a failed activation. Add a test that upgrades an
active plugin and expects the new version to be loaded.

## CORE-36 — Selenium test infrastructure

**Status `open` · Priority P1 · Owner `core`.** Required by the user on 2026-11-18: every
user-facing feature of core and of every plugin needs a Selenium test (see `CLAUDE.md`, "Tests").

Missing today:

- a test project, for example `tests/ClubGear.UiTests/`, with Selenium WebDriver and xUnit, that
  starts the host against a throwaway SQLite database, seeds an admin and a restricted member, and
  drives Chrome headless;
- a CI job with a browser, for example a `selenium/standalone-chrome` service, after `test`;
- a documented way for plugin repositories to run their Selenium tests against a host that has
  their package installed. RentalTool (2026-11-18) needs:
  - a harness that installs a given signed plugin package;
  - seeded users with chosen permission sets, including full rights and one user each without a
    single permission, so that every authorization boundary can be tested.

**Harness for plugin Selenium tests (user decision F9, 2026-11-19: core builds it).** Plugin tests
run against a host from outside. The harness:

- starts a host from `release/2026.11.0` on a throwaway SQLite database;
- creates users with given permission sets;
- installs a plugin package signed with a throwaway key, never the release key;
- seeds plugin fixture data through a generic seam, for example a seed hook per plugin test
  project; no plugin internals in core;
- exports the environment below and never logs secrets or test passwords.

Variables, first consumer RentalTool; the full table is in `plugins/RentalTool/FEATURES.md`:

- `CLUBGEAR_UI_URL`.
- `CLUBGEAR_UI_<ROLE>_EMAIL` / `_PASSWORD` for these roles:
  - `FULL`: all rental permissions, including `rental.admin`.
  - `NONE`: no rental permission.
  - `READER`: only `rental.listings.read` and `rental.orders.read`.
  - `APPROVER`: only `rental.clubtools.approve` and `rental.orders.read`.
  - `PARTY`: a party of the order.
  - `OTHER`: has `rental.orders.read`, but is neither party, treasurer nor admin.
- `CLUBGEAR_UI_RENTAL_ORDER`: an order in status "Zahlung ausstehend" with at least one photo,
  whose lessor has bank details on file.
- `CLUBGEAR_UI_NOTICE_LISTING`: a listing with an item notice that FULL does not own.
- `CLUBGEAR_UI_CLUB_REQUEST`: an open club-tool request with approval switched on.

Waiting on the harness: RentalTool F-05 and UI-01…UI-10 (12+ tests, paused), ServiceBook SB-05,
CarInfo CAR-05. Plugins extending functionality through an external dependency (IamOidc, Matrix)
need no Selenium test; the user tests them manually (user decision 2026-11-19, `CLAUDE.md`).

**First slice delivered (2026-12-02): `tests/ClubGear.UiTests`.** xUnit and Selenium WebDriver in headless
Chrome. `UiHost` either starts the host on a throwaway SQLite database and registers the first account
(the administrator), or, with `CLUBGEAR_UI_URL`, `CLUBGEAR_UI_FULL_EMAIL` and `CLUBGEAR_UI_FULL_PASSWORD`,
drives a running instance. Covers the login scenarios below except "Passwort vergessen" through the mail
(needs the mail pickup directory), and the password change on a hosted host only. The CI job `ui-login`
runs it after `deploy-test`; that job is not yet proven in a pipeline (Google Chrome is installed from its .deb in
the SDK image). Second slice (2026-12-02): `AuthorizationTests` cover the core authorization boundary
(anonymous, administrator, self-service-only member; management pages, navigation, management APIs).
Still missing from this item: seeded users with chosen permission sets, the plugin
harness and the Selenium tests of the features listed below.

**Required scenario: the login (user requirement, 2026-12-02).** The first scenarios of the suite
sign in through `/Account/Login` with a real account: success lands on the self-service page, a wrong
password stays on the login page with "Ungueltige Anmeldedaten.", and sign-out ends the session. Password
change and "Passwort vergessen" follow (see the list below). Proposed: run the login scenario as a
job after `deploy-test` against the deployed instance, with the account of `CLUBGEAR_ADMIN_EMAIL`,
so a login that no longer works is found by the pipeline instead of by a user. Without it the
plugin installation step of that job is the only check, and it only failed because of the login
(2026-12-01: "Login failed (HTTP 200)" for every plugin, nothing installed).

Features shipped before this infrastructure exists, without their Selenium test (list them here
until they are covered):

- K-01 / CORE-02 on generic plugin pages: file upload, authorized delivery and file columns in
  list and detail views (in progress on `crispy/implementation`).
- Contract 1.18.0 member slot `RequiredPermission`: a user without the slot permission sees no
  card, tab, badge or action of that plugin on Members/Details, Members/Edit and in self-service;
  a user with it sees them.
- K-02 / CORE-04 admin plugin detail "Benachrichtigungen": a plugin's declared notification kinds
  with key and default channels, and the empty state.
- K-02 / CORE-04 inbox link to a plugin row: a plugin notification shows "Öffnen" in Messages/Detail
  and leads to the plugin page detail row; a member without the page's permission is refused
  there; a message without a link shows no button. Also the Admin → Funktionen card
  "Plugin-Benachrichtigungen" saving both hourly limits.
- K-02 / CORE-04 self-service "Benachrichtigungen" (`/SelfService/Notifications`): the grid lists
  every declared kind of each active plugin grouped by plugin; the "Posteingang" column is checked
  and disabled; the "E-Mail" column shows the effective value (exact choice, else the member's
  baseline, else the kind's default) and saving persists it with the success message; the
  dashboard card links to the page; a user without `SelfServiceAccess` is refused, and a member
  only ever sees and changes their own preferences.
- K-01 / CORE-02 plugin admin "Löschen": uninstall with and without "delete data" for a plugin
  with stored files (files kept versus removed, audit entry `plugin.data.deleted` visible); with
  "delete data" the members' notification preferences for that plugin disappear from the
  self-service "Benachrichtigungen" page, without it (and on disable) they stay.
- CORE-39 / CORE-40 generic plugin pages (contract 1.20.0): a user without a command's
  `RequiredPermission` sees neither its header button nor its row button nor its detail-page
  button, and a hand-crafted request for it still answers 403; a user with it sees and runs them.
  Every row with an entity key shows one visible "Detail" link that opens the detail page.
- CORE-40 column defaults (contract 1.20.0): a column declared `DefaultVisible = false` is not
  shown at first; the user switches it on in "Spalten", reloads and still sees it; a `Locked`
  column's checkbox is checked and disabled and the column cannot be hidden. Authorization
  boundary: a user without the page's `ListPermission` reaches neither the page nor its picker, and
  saving a choice changes only the signed-in user's own view, never another user's.
- CORE-42 grouped tables (contract 1.20.0): on a `GroupLayout` page each group is a card with its
  title and header fields; the right-aligned "Aktionen" dropdown opens by mouse and keyboard
  (Enter, arrow keys, Escape) and runs a group command for that group; a command disabled by
  `DisabledCommands` shows its reason and cannot be clicked; a header-only group shows its empty
  text; sorting a column keeps every header on top of its group, and the page has no pager.
  Authorization boundary: a user without a group command's `RequiredPermission` does not see it in
  the dropdown (no dropdown at all when no entry remains), and a hand-crafted request still
  answers 403.
- CORE-40 column order (contract 1.20.0): in "Spalten" the user moves a column (also a locked
  one) up and down with the buttons, by mouse and by keyboard (focus stays on the moved column),
  clicks "Übernehmen", reloads and sees the new order; "Standard wiederherstellen" brings back the
  plugin's order and default visibility. Authorization boundary: an anonymous request or one
  without the antiforgery token is rejected, and saving or resetting changes only the signed-in
  user's own view. Plugin admin "Löschen" with "delete data" removes the column choices for that
  plugin, without it (and on disable) they stay.
- CORE-33 / CORE-38 command forms, confirmation and result message (contract 1.20.0): a row
  command's form opens with the row's `CommandArguments` and the fields' `DefaultValue` filled in
  (a Secret field stays empty and masked, a Date preset shows as that date); a command with a
  `Confirmation` first shows the dialog with the row's values in the text and focus on
  "Abbrechen", Escape or "Abbrechen" sends nothing, the confirm button (red when destructive) runs
  it; after the reload the plugin's message, or "Aktion ausgeführt.", is announced in the status
  region and focus returns to the command's button; a file result downloads and shows the message
  without reload. Authorization boundary: a user without the command's `RequiredPermission` sees
  neither the button nor the dialog, and a hand-crafted request still answers 403.
- CORE-42 inline create row (contract 1.20.0): on a `GroupLayout` page with
  `InlineCreateCommandKey`, every group's table, also an empty one, ends in an inline row whose
  controls sit under their columns, are announced by the column name and start with the header
  row's presets; Enter in a control submits; a plugin field error shows in its cell and the typed
  input stays; after success the page reloads, the row is empty, the message is announced in the
  status region and focus is on the first control of that group's row. A field without a column
  (or a hidden column, or a File field) shows a "+ {Label}" button that opens the prefilled modal;
  a command disabled for the group shows its reason. Authorization boundary: a user without the
  command's `RequiredPermission` sees neither the inline row nor the fallback button, and a
  hand-crafted request still answers 403.
- CORE-40 / CORE-41 badges, dates and phone cards (contract 1.20.0): a `StatusBadges` column shows
  each value as a coloured badge with its text (unmapped value grey, empty value no badge); a
  `IsDateColumn` column shows `dd.MM.yyyy` or Europe/Berlin `dd.MM.yyyy HH:mm` (a UTC instant on
  either side of a DST change shows the right local hour), sorting it orders by date in both
  directions with unparseable values after the dates and empty ones last; long text with line
  breaks wraps in the list and on the detail page; at phone width (≤ 576 px) each row is a card of
  label/value lines in column order and the sort chips still sort; host pages (members, messages,
  self-service, plugin admin) show Europe/Berlin times; on the detail page a command disabled by
  `DisabledCommands` shows its reason and cannot be clicked. Authorization boundary: a user without
  the page's `ListPermission` reaches neither the list nor the detail page.
- CORE-41 external login and member actions: the external-login callback page for an unlinked
  account addresses the user with "du" and shows real umlauts; an unknown provider answers with the
  German `BadRequest`; on Admin → Externe Anmeldung the empty state says "Installiere …", an
  unavailable provider shows "Nicht verfügbar" and "Verbindung testen" shows German results; a member
  action dialog shows "Ausführen", "Bitte wählen" and "Schließen", a Secret field is a masked password
  input that stays empty even when the plugin sends a preset argument, and a File field is not
  prefilled. Authorization boundary: a user without `admin.access` cannot reach
  `/Admin/ExternalLogin` or its test endpoint, and a user without the action's permission sees no
  member action button.
- CORE-55 amount cells (contract 1.21.0): an `IsSignedAmountColumn` value shows German with its
  sign, green when positive, red with `−` when negative, plain for zero, and an unparseable value
  verbatim; sorting the column orders by value with empty cells last, in the list, the group header
  fields and the detail page. Authorization boundary: a user without the page's `ListPermission`
  reaches neither the list nor the detail page.
- CORE-56 member picker, happy path (contract 1.21.0): in a command modal and in an inline create
  row, a `Member` field shows a search box and an empty select ("Bitte suchen"); fewer than 3
  characters send no request; typing a name or member number lists active members by display name
  only (no number, no contact data), "{n} Treffer" or "Keine Treffer" is announced in the status
  region; picking one and submitting sends the member id through `POST /api/plugin/page-commands`;
  a row preset or `DefaultValue` never prefills the field; after 60 searches in a minute the status
  says "Zu viele Anfragen – bitte kurz warten".
- CORE-56 member picker, authorization boundary: a user without the command's `RequiredPermission`
  (or the page's `ListPermission`) sees no picker, and a hand-crafted
  `POST /api/plugin/page-member-search` for that command answers 403; a field key that is not a
  `Member` field of a declared command answers 404; an anonymous request gets no member data.
- Scrollable plugin form dialogs: in a small browser window, a member plugin action, a generic
  plugin page command and an Admin → Funktionen plugin command with many fields scroll their body
  while header and footer stay visible, and the submit button can be reached and runs the
  command. Authorization boundary: unchanged, a user without the action's or command's permission
  sees no button that opens the dialog.
- CORE-64 plugin permissions on Admin → Rollenrechte: right after installing a plugin (before a
  restart), its declared permission keys are listed under the plugin's category and can be granted
  to and revoked from a role; a disabled plugin's keys stay listed and its existing grants stay;
  after uninstalling, its keys are gone and a hand-crafted `Grant` for one is refused. Authorization
  boundary: a user without `admin.access` cannot reach `/Admin/RolePermissions` or its `Grant` and
  `Revoke` endpoints.
- Navigation for anonymous visitors: signed out, the top navigation shows Home and Datenschutz but
  neither "Mitglieder" nor any plugin entry (for example Inventar); after signing in, "Mitglieder"
  and the plugin entries the user holds the permission for appear.
- Navigation layout (Administration → Navigation): an administrator switches the position between
  top, left and right (side bar below 992 px behind the menu button); creates a group with a name
  and symbol, moves entries into it and into other groups (a fourth level is refused with a
  message, a group cannot go into itself), renames and deletes it (its entries move up); moves an
  entry up and down (focus stays on the moved entry's button); after a reload the navigation shows
  the new layout, a group opens and closes by click and by keyboard (Enter, Space), and a group
  whose entries the user may not see is absent. "Zurücksetzen" brings back the default but keeps
  the position. Authorization boundary: a user without `admin.access` cannot reach the page, and a
  hand-crafted POST to any of its actions is refused.
- Legal texts: an administrator enters Impressum and Datenschutz in Admin → Funktionen →
  Rechtliches; signed out, the footer links open both pages with the text, line breaks kept and
  HTML shown as text. Authorization boundary: a user without `admin.access` cannot save them.
- Password change and reset: signed in, "Passwort ändern" with the wrong current password shows an
  error and with the right one a success message, and the user stays signed in; signed out, "Passwort
  vergessen?" shows the same notice for a known and an unknown address, the mail (pickup directory on
  test) holds a link that opens "Neues Passwort vergeben", the new password signs in, and the same link
  fails the second time. Authorization boundary: "Passwort ändern" redirects a signed-out visitor to
  the login, and a reset link with a changed address or token is refused.
- Mailtexte: an administrator changes the subject of "Willkommen nach der Registrierung", registers a
  new account and finds the new subject in the mail; a text without `{{ResetUrl}}` is refused for the
  password reset; "Auf Standard zurücksetzen" brings the default back. Authorization boundary: a user
  without `admin.access` cannot open the page or post to it.
- MBC colours: the navigation bar, primary buttons, tabs, links and the accent bars show the MBC
  petrol and teal on every page, also on the plugin pages.
- Administration menu and "Administrative Funktionen": signed in as an administrator, each menu
  entry opens the page or tab of the same name (a Functions tab opens selected and the address keeps
  `?tab=`); an old `?tab=reports` opens "Konfiguration"; the menu shows three headed blocks and fits a
  375 px screen. Authorization boundary: a user without `admin.access` sees no Administration menu
  and gets no access to any of these pages.
- Contract 1.23.0 `GroupDepth`: on a `GroupLayout` page, group cards with depth 1–3 are indented
  step by step with a left rule, a depth above 3 looks like 3, and at 375 px width the page does
  not scroll sideways. Authorization boundary: unchanged, a user without the page's
  `ListPermission` reaches no rows.
- Contract 1.23.0 `Searchable`: in a command modal and an inline create row, typing into a
  searchable Select or Combo filters the list; arrow keys and Enter pick an entry, Escape closes
  only the list, "Keine Treffer" shows when nothing matches; a Select rejects free text (it
  reverts on leaving the field), a Combo keeps it; the submitted value is the option value; on a
  phone the list opens below the field. Authorization boundary: a user without the command's
  `RequiredPermission` sees no control.

## CORE-57 — Gate `IPluginMemberReader`

`IPluginMemberReader` (`context.Members`) returns every member with member number, e-mail and
phone, and checks no permission. CORE-56 left it unchanged (D2) and documented it as "contact data,
not for pickers". Gating it is a behaviour change for existing plugins, so it needs its own design:

- Opt in by contract floor, modelled on the 1.20.0 `AvailableCommands` rule: only a plugin that
  declares the new contract version gets the gated behaviour; older plugins keep today's answer
  until the floor moves.
- Keep the legitimate flows working: the acting member's own lookup (`Actor` then
  `Members.GetByIdAsync`), background jobs, and the Finance mail flows that need an address.
- Decide the gate: a host permission, a declared plugin capability, or a narrower facade per need.

## CORE-58 — Member picker on member actions and admin panels

Contract 1.21.0 renders the `PluginSchemaFieldType.Member` picker only on generic plugin page
command modals and inline create rows (D7). Member actions (`wwwroot/js/site.js`) and admin panels
(`wwwroot/js/admin-functions.js`) fall back to a plain text box for it. Bringing the picker there
needs a search endpoint bound to the declared field of that surface (member slot action or admin
panel command), with the same permission checks, least-data answer, minimum length, cap and rate
limit as `POST /api/plugin/page-member-search`. Each surface also needs its Selenium tests.

## CORE-59 — Role display names

Contract 1.21.0 (CORE-54) gives plugins `PluginRoleOption(Key, DisplayName)`, but the host has no
display name for a role: `DisplayName` is the Identity role name, which is also the key and what
the admin role page shows. A real display name needs a place to store it (an additive column or a
side table, never a change to the key), an admin field to edit it, and the role list to fill
`DisplayName` from it. The key stays the Identity role name, so plugins that stored keys keep
working. No contract change is needed; the record already carries the field.

## CORE-60 — Safe first link of an external login to a member

**Status `open` · Priority P1 · Owner `core` · approved by the user on 2026-11-23.**

Proposed by `plugin-iamoidc` (F16 point 4). Never link automatically by e-mail alone: the IdP lets
users change their e-mail, and `email_verified` is unreliable with self-registration.

- **Invitation, the default.** An admin or role manager invites one member or all of them. The
  core creates a one-time code per member: random, stored hashed, valid for 14 days, mailed to the
  member's stored address. The link keeps the code in the server-side session and starts the
  provider login; the code never reaches the IdP. After login the core sets `OauthID` to the
  plugin's `oidc:v1` key only if the member has none yet and the code is valid and unused. The
  code is then spent, and the link is audited.
- **Fallback without invitation.** The provider reports `email_verified=true` and the e-mail
  matches exactly one member without `OauthID`, ignoring case. That only opens a link request,
  which an admin confirms with one click. Until then the member sees "Deine Anmeldung wartet auf
  Freigabe durch die Mitgliederverwaltung."
- **Always.** Only an admin overwrites an existing `OauthID`. Every link and unlink is audited,
  with times in Europe/Berlin. Backup admins keep their password login. Entra gets the invitation
  only, because its e-mail is not reliably verified.
- **Plugin side.** The core documents `email` and `email_verified` as binding claim names; the
  plugin then passes `email_verified` through, without a contract change (IamOidc `1ab7593`).
  The core reads `email_verified` only from the provider of the current login, and adds it to the
  reserved claim types in `IdentityExternalLoginSessionService`; otherwise it is not protected
  against being overwritten in the cookie.

Needs its own design under ADR 0001 (tables, mail, request queue, UI).

## Intake 2026-11-19 — user decisions for the login area

**CORE-45 (IAM-01 core part, variant a).**
- An identity-provider plugin supplies normalised groups as a claim bound to provider and issuer.
  The claim-type constant is added to the contract.
- A new core table maps external groups to local roles, through an additive migration.
- The admin UI lives under `/Admin/ExternalLogin`.

User decisions:
- Mapped roles apply to the session only and are added on top; stored roles stay untouched.
- The default is no mapping, and every change is audited.
- Admins **and** anyone with role-management permission may maintain the mappings (c). This is
  enforced server-side.
- A malformed group claim never blocks login (b). The login then proceeds without extra roles.
- Why groups were ignored (user decision 2026-11-23): the plugin has no logger, so it sends a
  reason code as a second claim, for example `clubgear.external-group.ignored=<code>`. The code
  is an enum value without claim values, personal data or token data. The core logs it and never
  turns it into a permission. A general plugin log facade was not chosen.
- Keycloak first, Entra after.

Design inputs from `plugin-iamoidc`:
- The core never reads groups from raw claims, only from the plugin's normalised claim.
  `MapInboundClaims` is on by default.
- The claim type must not fall under the reserved types in `IdentityExternalLoginSessionService`.
- The core still prevents the group claim itself from landing in the cookie as a permission.
- A mapping is bound to provider key **and** issuer, so after an authority change to another realm
  or tenant, same-named groups no longer match.

UI:
- Columns: Anbieter | Gruppe (label plus raw id as `code`) | Rolle | Entfernen (with confirmation).
- Empty state: "Noch keine Zuordnung – externe Gruppen geben niemandem zusätzliche Rechte."
- Hint: "Gilt nur für die laufende Anmeldung".
- Profile: "Zusätzliche Rollen aus deiner Anmeldung über {Provider}".
- Audit times in Europe/Berlin.

Open user questions: self-linking, and freely named login buttons (now CORE-47).

**CORE-46 (d), own design.**
- A setting switches local login off. It takes effect only once at least one external provider is
  active **and** completely configured.
- Break-glass admins are designated explicitly, by role or flag, and at least one must exist. The
  core prevents removing the last one and prevents locking yourself out.
- Enforced server-side on every local login path: password, password reset, 2FA recovery and API
  logins, if any. Hiding the button is not enough.
- If the provider fails, break-glass admins still get in, and every local break-glass login is
  audited.
- How a first Keycloak login safely reaches the right member once password-based self-linking is
  gone is CORE-60, which must land before CORE-46.

**CORE-47 (e).** Admins set the login button text per provider.

## Intake 2026-11-19 — Finance treasurer page: concrete host requirements

Input for one ADR 0001 design covering CORE-42, CORE-40, CORE-33, CORE-39 and CORE-41. Consumers:
Finance (accounts as groups), Inventar (stores as groups), RentalTool. Everything below is additive.

1. **Groups (CORE-42).**
   - A reserved row key `GroupKey`, stable, for example `clubaccount:12`.
   - The first row of a group is its header row.
   - The page definition gains `GroupLayout(HeaderFields, GroupCommandKeys, InlineCreateCommandKey?, EmptyGroupText)`.
   - `GroupCommandKeys` render as a dropdown on the right of the header. They use the header row's
     `CommandArguments` and are filtered by `AvailableCommands`.
   - New `DisabledCommands`, a JSON object `{commandKey: reason}`, renders as a disabled entry
     that shows the reason.
   - Sorting happens within a group only.
2. **Inline create row (CORE-42).**
   - `InlineCreateCommandKey` names a declared command with a schema.
   - `PluginFieldSchema.ColumnKey` places each field under its column.
   - The group context comes from the header row's `CommandArguments`.
   - Submitted through the existing page-commands endpoint, with the server-side permission check.
   - Field errors show per cell and the input is kept. After success the row resets and focus is
     restored. The message is announced through `role=status`.
3. **Columns (CORE-40).**
   - `PluginPageColumn` gains `DefaultVisible` and `Locked`. Declaration order is the default.
   - `PluginPageColumnPreference` gains `ColumnOrderJson` (nullable, additive migration), and
     `POST column-preferences` accepts `columnOrder`.
   - Unknown keys are dropped, locked columns are enforced, and new columns are inserted at their
     default position.
   - Controls: checkboxes and ↑/↓, not drag only, with "Übernehmen" and "Standard wiederherstellen".
   - Known limit today: once a preference is saved, empty columns are no longer hidden
     automatically per group (`Views/PluginPage/Index.cshtml:67-70`).
4. **Prefill and confirmation (CORE-33).**
   - Fields are prefilled from `CommandArguments` when the field key matches, and from
     `PluginFieldSchema.DefaultValue`.
   - New `PluginPageCommand.Confirmation(Title, Message with {Key} placeholders, ConfirmLabel, IsDestructive)`,
     shown as a Bootstrap dialog with focus on "Abbrechen".
5. **General.**
   - Hide commands the user lacks the permission for (CORE-39, display only).
   - Card view on phones through CSS, using the existing `data-label`.
   - Document `GroupTitle` in `docs/plugin-contract.md`; it is missing there.
   - Real umlauts in the modal (CORE-41).

