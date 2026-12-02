# Plugin-owned backlog

Audience: Maintainers and plugin authors asking "who owns this, and where is the detail?"
Scope: Every plugin-owned item — service/provider plugins and functional plugins — each with a named owner repository
Last-Validated: 2026-10-20
Source-Commit: 9b527ff

Owner for every item on this page is a **named plugin repository**: the change lands there, and
that repository's maintainer merges it. Nothing here is owned by `core`. The classification rules
R1–R8, the status and priority vocabularies, the ID scheme and the crosswalk from the retired June
2026 ID space are in [`README.md`](README.md).

**Each ID is *defined* exactly once, in the tables below.** Any other occurrence of an ID on this
page is a cross-reference. Core items are **not** defined here; where one is needed — a seam a
plugin plugs into, or a capability it must not duplicate — it is named by its capability and linked
to [`core-platform.md`](core-platform.md) or [`core-capabilities.md`](core-capabilities.md), which
is where those IDs are defined.

## These entries are deliberately thin

Each entry is a one-line summary, a status, a priority, an owner repository and a pointer. It
carries **no acceptance criteria and no line-referenced paths into plugin source**, because that
detail goes stale the moment the plugin ships — this consolidation absorbed a source list that
recorded a Finance version three releases behind reality, which is exactly the failure mode being
avoided. The single exception is the carried `kassenwart` residue at the end of this page, which is
evidence-bearing on purpose because it spans the core and a plugin and neither side can see the
whole of it.

**The `Pointer` column names where the detail lives.** For a plugin that exists, that is a file in
its own repository. For a plugin that does not exist yet there is no repository to point into, so
the pointer names the core seam that must land first and where that seam is defined; the detail
moves into the new repository the moment R7 creates it.

**Owner repositories follow the naming already in `.gitmodules`** — `clubgear/plugin-<name>` — so
the five that exist are `plugin-carinfo`, `plugin-inventar`, `plugin-servicebook`, `plugin-iamoidc`
and `plugin-finance` (`.gitmodules:3,6,9,12,15`). A repository marked *(new)* has not been created;
R7 governs its creation.

**Prefixes introduced here.** `README.md` enumerates the prefixes inherited from the retired source
lists. Five groups of items those lists named but never numbered get prefixes on this page, under
the same one-prefix-per-domain rule: `CHAN-xx` (channel providers), `STOR-xx` (storage providers),
`LIST-01` (the Listmonk adapter), `APIKEY-01` (the extracted API-key plugin) and `CAR-01` / `SB-01`
/ `IAM-01` (residue in shipped repositories).

## Service / provider plugins

Every item here is an R1 vendor binding, and every one of them is a consumer of the single provider
contribution seam defined in [`core-platform.md`](core-platform.md). None of them can be built
before that seam exists; that is the whole reason the seam outranks them on priority.

| ID | Summary | Status | Priority | Owner repository | Pointer |
|---|---|---|---|---|---|
| CHAN-01 | Matrix as an outbound and inbound notification channel. | `open` | P1 | `plugin-matrix` *(new)* | Provider seam and lifecycle in [`core-platform.md`](core-platform.md); the inbox and preference model it delivers into is CORE-04 in [`core-capabilities.md`](core-capabilities.md). |
| CHAN-02 | Telegram as an outbound notification channel. | `open` | P3 | `plugin-telegram` *(new)* | Provider seam in [`core-platform.md`](core-platform.md). |
| CHAN-03 | WhatsApp as an outbound notification channel. | `open` | P3 | `plugin-whatsapp` *(new)* | Provider seam in [`core-platform.md`](core-platform.md). |
| CHAN-04 | SMS as an outbound notification channel for time-critical messages. | `open` | P2 | `plugin-sms` *(new)* | Provider seam in [`core-platform.md`](core-platform.md). |
| STOR-01 | S3-compatible object storage that supersedes and disables the core's local backend. | `open` | P1 | `plugin-s3` *(new)* | The R3 supersede case: provider selection and precedence in [`core-platform.md`](core-platform.md); the capability it replaces is CORE-02 in [`core-capabilities.md`](core-capabilities.md). |
| STOR-02 | Nextcloud/WebDAV as a storage backend, same supersede rule as STOR-01. | `open` | P2 | `plugin-nextcloud-storage` *(new)* | As STOR-01; credentials belong in the plugin settings and secret store defined in [`core-platform.md`](core-platform.md). |
| NC-DOC-01 | Nextcloud document connector: WebDAV connection, path policy, metadata sync, streamed download, and a subject-neutral document reference other plugins consume. | `open` | P2 | `plugin-nc-documents` *(new)* | Distinct from STOR-02: that one is a storage backend, this one is a document source. Provider seam and secret store in [`core-platform.md`](core-platform.md). |
| CALDAV-01 | Nextcloud/CalDAV calendar connector: discovery, mapping to organisational units, incremental sync, conflict and time-zone rules, manual resync. | `open` | P1 | `plugin-caldav` *(new)* | Implements the ports of CORE-07 in [`core-capabilities.md`](core-capabilities.md); blocked on CORE-01 there. |
| POST-01 | Postal provider: single and batch letters, PDF from core templates, postage selection, provider status, history, test mode. | `open` | P2 | `plugin-postal` *(new)* | Renders through the one central template system, CORE-05 in [`core-capabilities.md`](core-capabilities.md) — R2, no second renderer. |
| LIST-01 | Listmonk adapter for list synchronisation and delivery, as an optional provider behind NEWS-01. | `open` | P3 | `plugin-listmonk` *(new)* | Optional: NEWS-01 below must work over core SMTP/IMAP without it. |
| GPS-01 | Traccar connector: tracker types, device assignment, initialisation commands, provisioning. | `open` | P3 | `plugin-traccar` *(new)* | R8's worked example — one consumer, therefore a plugin. May link devices to vehicles by stable reference, never by table coupling to `plugin-carinfo`. |
| APIKEY-01 | The API-key and service-account scheme, extracted from the core into a plugin. | `open` | P2 | `plugin-apikeys` *(new)* | The extraction, its permanent bootstrap ordering and its data decision point are CORE-09 in [`core-capabilities.md`](core-capabilities.md). This entry exists so the receiving repository has an ID; it must not start before CORE-09 releases it. |

Twelve entries. `CHAT-01` is **not** one of them: the chat capability shipped in the core and its
record is corrected in [`core-capabilities.md`](core-capabilities.md). A Matrix binding for it is
CHAN-01 above.

## Functional plugins

| ID | Summary | Status | Priority | Owner repository | Pointer |
|---|---|---|---|---|---|
| INV-01 | Inventar 2.0: warehouses and hierarchical locations, stock and corrections, categories, images, history, barcodes and a reference catalogue, location-scoped rights, mobile API, search and paging, and simple lending. | `partial` | P1 | `plugin-inventar` | `plugins/Inventar/CHANGELOG.md`. The base plugin ships; everything listed is the increment. The old *ToolRental* feature is absorbed here as simple lending, not duplicated as a second plugin. **2026-11-19:** the storage-location hierarchy needs CORE-30 (cascading selection per level) and CORE-33 (create a child with the parent prefilled). Stores managed by a role, globally and per store, are a user requirement; Inventar reports whether that creates a core need. **2026-11-20, user requirement:** every user can build private storage structures — own stores and location trees, visible to and changeable by only that user unless shared. The plugin stores the owner from the acting member (CORE-29, delivered) and filters rows by it; stores as groups, "create child" with the parent prefilled and inline "add item" come from contract 1.20.0 (see "Adopting generic page rendering"). Inventar reports whether sharing a private store with other members, or combining private and role-managed stores, needs a core capability (ADR 0001). |
| FIN-01 | Finance 2.0: the residue after the 1.9.0 release — see the detail section below. | `delivered` | P1 | `plugin-finance` | `plugins/Finance/CHANGELOG.md` (`2.0.0`). Candidate follow-on work in [`inbox/plugin-finance/next-steps.md`](inbox/plugin-finance/next-steps.md). |
| NEWS-01 | Mass mail and newsletter: recipient selection, preview, scheduled and batched delivery, attachments, delivery status, bounce handling, invalid addresses, opt-in/opt-out and list reconciliation. | `open` | P1 | `plugin-news` *(new)* | Templates come from CORE-05 and delivery from the core channels, both in [`core-capabilities.md`](core-capabilities.md). The "letter to invalid email addresses" case uses POST-01 rather than its own provider code. |
| RENT-01 | Marketplace and rental: listings and availability, requests and orders, owner/renter roles, deposits and payments, liability notice, handovers, photos, damages, deductions and refunds, condition history, order-scoped conversation. | `partial` | P2 | `plugin-rental` (submodule `plugins/RentalTool`) | Built on inventory references from INV-01. **Its workflow is registered as a definition against the generic engine, CORE-06 in [`core-capabilities.md`](core-capabilities.md) — never a rental state machine in the core** (R4). Payments only through a Finance contract or event, never through Finance tables. Version 0.1.0 (`ca4aeee`) ships listings, availability, orders, roles, payment status and liability notices, with the state machine as a plugin-internal transition table and payments tracked as plugin records. Still missing for parity, each waiting on the core: condition and damage photos (CORE-02), notifications and the order conversation (a plugin facade for CORE-04), picking inventory items (CORE-32), per-row commands and prefilled forms (CORE-30, CORE-33), a calendar (CORE-07), and registration against CORE-06. **Update 2026-11-19:** RentalTool is at 0.4.0; CORE-02 (contract 1.17.0) is delivered, so photos are no longer blocked, and F-05 (photos on the order) is in progress. Its core needs K-02…K-13 are mapped onto CORE-04, -06, -07, -30, -32, -33 and CORE-48…52 in [`core-platform.md`](core-platform.md). Its Selenium tests (12+) wait on the CORE-36 harness. |
| TREE-01 | Decision trees, technical help and meetings: tree and node editor, activation validation, guided sessions, answers, results, todos, attachments. | `open` | P2 | `plugin-decisiontrees` *(new)* | *TechHelp* and *Treffen* are configurations of this one generic plugin, not separate implementations. Roles such as member and coordinator become plugin permissions. |
| EDIT-01 | Editorial and publication planning: media, categories, submissions, images, issues, ordering, assignment, editorial roles and approvals, notifications. | `open` | P2 | `plugin-redaktion` *(local repository, no remote yet)* | Requirements and permission model: `plugins/Redaktion/README.md`. **Blocked on core, by product-owner decision (2026-11-09):** CORE-02 file and media storage (after CORE-14) and CORE-15 settings/secret store in [`core-capabilities.md`](core-capabilities.md) / [`core-platform.md`](core-platform.md), CORE-04 notifications in [`core-capabilities.md`](core-capabilities.md), and CORE-29 acting member on page commands in [`core-platform.md`](core-platform.md). NC-DOC-01 and NEWS-01 are optional integrations, not prerequisites. **2026-11-19:** Redaktion no longer needs CORE-15 — Nextcloud becomes a blob provider (STOR-02), transparent to the plugin. Remaining core needs: CORE-04 (notify facade, K-02), CORE-38 (success message) and CORE-40 (visible detail link, long text). |
| DOC-01 | Document compendium: upload, categories and manufacturers, metadata, search and filter, protected PDF viewing, watermarking. | `open` | P2 | `plugin-documents` *(new)* | Document bytes live in the core file service, CORE-02 in [`core-capabilities.md`](core-capabilities.md); only metadata lives in the plugin schema. |
| CMS-01 | Public content: editable content pages and images with an explicit publish/preview rule. | `open` | P3 | `plugin-cms` *(new)* | Sign-in, imprint and privacy routing stay in the core. Freely editable content is the optional part. |
| ORGVIEW-01 | Organigram view: visualisation and ordering of the organisational structure, optional manual presentation nodes, preview. | `open` | P2 | `plugin-orgview` *(new)* | A view only. CRUD of the structure itself is CORE-01 in [`core-capabilities.md`](core-capabilities.md). External group mapping is not taken on here; that is the IAM plugin's job — see IAM-01. |
| BDAY-01 | Birthday and anniversary greeting automation with eligibility rules, preview, idempotent scheduling and dispatch history. | `open` | P2 | `plugin-birthday` *(new)* | Retained by the architecture decision. Uses CORE-05 events/templates and CORE-04 delivery; it does not add a second scheduler or channel stack. |

Ten entries. No ID defined on this page is defined in
[`core-platform.md`](core-platform.md) or [`core-capabilities.md`](core-capabilities.md).

## Residue in the shipped plugin repositories

Five plugins are declared as submodules today: CarInfo, Inventar, ServiceBook, IamOidc and Finance
(`.gitmodules`). Inventar's and Finance's residue is INV-01 and FIN-01 above; the other three carry
this much, and no more.

| ID | Summary | Status | Priority | Owner repository | Pointer |
|---|---|---|---|---|---|
| CAR-01 | Check the remaining vehicle and title fields against actual demand before porting any of them. | `open` | P3 | `plugin-carinfo` | `plugins/CarInfo/CHANGELOG.md`. This is the reference profile plugin and is otherwise considered complete. |
| SB-01 | Bring the service book to API and self-service parity with the rest of the plugin surfaces. | `open` | P2 | `plugin-servicebook` | `plugins/ServiceBook/CHANGELOG.md`. Parity is reached through the host-side surface work, CORE-03 in [`core-platform.md`](core-platform.md); it depends on CarInfo. **2026-11-19:** deferred, blocked by CORE-03; demand unclear. |
| IAM-01 | External group and role mapping from the identity provider, and the road from `0.1.0` to a first stable release. | `open` | P2 | `plugin-iamoidc` | `plugins/IamOidc/CHANGELOG.md`. Local roles stay the authority; the IdP's groups are mapped onto them, never the reverse. **Update 2026-11-19:** the core part (group→role mapping, login policy, button labels) is split into CORE-45…47 in [`core-platform.md`](core-platform.md); plugin prework on `400b361`. |

## Contract 1.13.0 adoption — one item per shipped plugin

Core contract `1.13.0` (CORE-18) removed the parameterless construction contract. A contribution
now has exactly one public constructor, `T(IPluginHostContext)`, and the host constructs it inside a
scope it owns. `ContractVersion.MinimumSupported` moved to `1.13.0` with `Current`, so **every
plugin below that floor stops activating** and plugin administration shows it as incompatible with
a version message. The rule and the migration are in
[`../plugin-contract.md`](../plugin-contract.md).

Each item below is the same shape of work in a different repository: adopt the canonical
constructor on every contribution type, raise `requiredCoreVersion` in the manifest to `>=1.13.0`,
re-tag and re-package. **The core does not edit any submodule for this**; that is why these are
plugin-owned items rather than a core task.

The module entry point — the `IPluginModule` type named by `entryPoint` — is the one documented
exception and keeps its parameterless constructor.

**This adoption is also why `tests/ClubGear.ArchitectureTests` can stop compiling without any core
commit.** The test project `ProjectReference`s plugin source directly, so the moment a plugin's
*local working tree* — not its tagged release, not core's recorded gitlink — adopts the canonical
constructor or renames a permission, every core test file still written against the old shape
fails to build. Hit in practice 2026-10-03 against `plugins/CarInfo` and `plugins/Finance`; tracked
as [`CORE-28`](core-platform.md#core-28--architecture-tests-coupled-to-a-plugins-current-checkout-not-its-contract-floor)
in `core-platform.md`, not here, because the fix (if any) is core's test project, not either
plugin's adoption work.

| ID | Summary | Status | Priority | Owner repository | Pointer |
|---|---|---|---|---|---|
| CAR-02 | Adopt contract 1.13.0: canonical `T(IPluginHostContext)` constructor on all five provider types, manifest floor to `>=1.13.0`, re-tag and re-package. | `delivered` | P1 | `plugin-carinfo` | Delivered: tags `v1.0.10` and `v1.0.11`, signed packages in `dist/` (confirmed by `plugin-carinfo`, 2026-11-19). |
| FIN-02 | Adopt contract 1.13.0: canonical constructor on all five provider types, manifest floor to `>=1.13.0`, re-tag and re-package. | `delivered` | P1 | `plugin-finance` | Delivered 2026-10-03 (`plugins/Finance` commit `eae6999`): canonical `T(IPluginHostContext)` constructor on all five provider types, `plugin.json`/`FinancePluginModule.cgcs` both at `requiredCoreVersion >=1.13.0`, version `2.0.0` built to `dist/Finance-2.0.0.zip` (signed). Independent of the FIN-01 feature residue. |
| SB-02 | Adopt contract 1.13.0: canonical constructor on all three provider types, manifest floor to `>=1.13.0`, re-tag and re-package. | `delivered` | P1 | `plugin-servicebook` | Delivered in ServiceBook v1.1.0 (`4377f75`, main `dc62e65`, which is also the core gitlink); package signed. |
| INV-02 | Adopt contract 1.13.0: canonical constructor on both provider types, manifest floor to `>=1.13.0`, re-tag and re-package. | `delivered` | P1 | `plugin-inventar` | Delivered 2026-10-08 (`plugins/Inventar` commit `0d5f476`, tag `v1.0.0`): canonical `T(IPluginHostContext)` constructor on `InventarPageProvider` and `InventarAdminPanelProvider`, `plugin.json`/`InventarPluginModule.cgcs` both at `requiredCoreVersion >=1.13.0`, built, signed and packaged to `dist/Inventar-1.0.0.zip`. Core's gitlink for `plugins/Inventar` already points at this commit, so the plugin activates against the running core. |
| IAM-02 | Adopt contract 1.13.0: canonical constructor on all three identity providers **and on the shared `OidcIdentityProviderBase` they derive from**, manifest floor to `>=1.13.0`, re-tag and re-package. Its own test project instantiates providers directly and has to move with them. | `delivered` | P1 | `plugin-iamoidc` | Delivered 2026-10-08 (`plugins/IamOidc` `c4f5bf4`, tag `v0.1.1`): canonical `T(IPluginHostContext)` constructor on `OidcIdentityProviderBase` and all three providers, `requiredCoreVersion >=1.13.0` in `plugin.json` and `PluginMetadata.cs`, `dist/IamOidc-0.1.1.zip` signed; core gitlink already at `c4f5bf4`. |

Five entries, one per shipped submodule. They are deliberately *not* folded into CAR-01, SB-01 and
IAM-01: those are feature residue on an open-ended schedule, while these five block activation
outright and are finished the moment the plugin loads again.

### CAR-02 — adopted in source, release outstanding

`partial`, not `delivered`, and the distinction is the point: the item says "re-tag and re-package",
and neither has happened. All five contribution types carry the canonical constructor, both manifest
sites declare `1.0.10` against `>=1.13.0`, and the repository's own `CHANGELOG.md` and `README.md`
record the release and its compatibility break. But **no tag exists and no package was built**, so
from the core's point of view nothing changed — CarInfo still does not activate.

What the first adoption established, for the four that follow:

- **The constructor shape is a public auto-property**, `public IPluginHostContext HostContext { get; }`,
  assigned from `T(IPluginHostContext)`. Method bodies are untouched; the interface members keep
  receiving their own per-call context, which is what makes the adoption behaviour-neutral. The
  shape matters: `docs/plugin-contract.md`'s canonical-constructor example previously showed a
  private field that was assigned and never read, diverging from this shape — see CORE-22 item 5,
  now corrected.
- **Both declarations must move**, `plugin.json` *and* the compiled in-code manifest. Editing only
  the JSON yields a plugin that installs and never activates. See CORE-24.
- **Providers that are not load-gated convert too.** Admin-panel and page providers fail *open* — an
  empty lease at call time rather than a load rejection — so skipping them silently drops the
  surface instead of reporting anything.
- **The release is a deliberate, separate act.** Decide the signing key *before* tagging: tagging
  triggers CI signing, so unless `PLUGIN_SIGNING_PRIVATE_KEY` matches the key that signed the
  previous release, `signer-public.pem` rotates and every consumer pinning it must re-trust.

IAM-02 inherits one question this precedent does not answer: its three identity providers derive
from a shared `OidcIdentityProviderBase`, and a property on a base class plus constructors on the
derived types is a different shape question — the activator permits exactly one public constructor
per type.

The submodule *wiring* defects found while validating this page — one remote pinned to a local
path, and one plugin checked out as a standalone clone instead of a submodule — are **not** listed
here. They are core repository work under R7 and are defined in
[`core-platform.md`](core-platform.md). `plugins/ServiceBook` was checked and is correctly wired.

## Plugin tests moved out of core — one item per plugin

Decided 2026-11-09 under CORE-28 in [`core-platform.md`](core-platform.md): core's architecture
tests no longer reference plugin projects, and plugin behaviour is tested in each plugin's own
repository. The files below were removed from `tests/ClubGear.ArchitectureTests/`; each is still
readable with `git show ef9ead1:tests/ClubGear.ArchitectureTests/<file>` in the core repository.
They predate contract 1.13.0 and construct providers without `IPluginHostContext`, so a port is a
rewrite against the plugin's own test project and the public contracts, not a copy. A plugin test
project must not reference `ClubGear.csproj`. Port what still describes current behaviour, and
drop what doesn't.

| ID | Summary | Status | Priority | Owner repository | Pointer |
|---|---|---|---|---|---|
| CAR-03 | Port CarInfo's behaviour tests into its own test project. | `open` | P2 | `plugin-carinfo` | `CarInfoSlice1Tests.cs`–`CarInfoSlice5Tests.cs`, `CarInfoPluginSlice3Tests.cs`, and the CarInfo half of `PluginSlice3GroupKeyTests.cs` (edit tab in group `fahrzeuge`). |
| FIN-03 | Port Finance's slice tests into `Finance.Tests`. | `partial` | P2 | `plugin-finance` | Done locally (2026-11-19): `2b02885` on `test/fin-03-slice-tests`, 41 new tests, 321/321 green; not pushed, not merged. |
| INV-03 | Port Inventar's plugin tests into its own test project. | `delivered` | P2 | `plugin-inventar` | Inventar `3aaece9`: `Inventar.Tests` (5 tests: manifest = `plugin.json`, contributions, page definition, empty rows, CRUD round trip), run in CI via `PLUGIN_TEST_PROJECT`. Not pushed yet. Inventar emits no HTML, so no CORE-31 item. |
| SB-03 | Port ServiceBook's plugin tests into its own test project. | `delivered` | P2 | `plugin-servicebook` | Delivered in ServiceBook v1.1.0 (`4377f75`, main `dc62e65`); 8/8 tests green. |
| CAR-05 | Selenium tests for CarInfo pages (happy path and permission boundary), in the plugin's own repository against a running host. | `open` | P2 | `plugin-carinfo` | Needs the CORE-36 harness. Filed 2026-11-19. |
| SB-05 | Selenium tests for ServiceBook pages (happy path and permission boundary), in the plugin's own repository against a running host. | `partial` | P2 | `plugin-servicebook` | In progress; needs the CORE-36 harness. Filed 2026-11-19. |

## Adopting file storage (contract 1.17.0, CORE-02)

Core contract `1.17.0` lets generic plugin pages take and show files: `File` command fields, file
columns, `CanReadFileAsync` on the page provider and `context.Files` for deletion. The rules are in
[`../plugin-contract.md`](../plugin-contract.md), section 1.17.0. The change is additive, so no
existing plugin stops activating. A plugin that uses any of it declares
**`requiredCoreVersion: ">=1.17.0"`** in its manifest, because an older core neither renders file
fields nor serves the files. Each consumer does this in its own repository when it adopts the
feature: Redaktion (EDIT-01), Inventar item photos (INV-01), RentalTool condition and damage photos
(RENT-01), CarInfo and ServiceBook documents, DOC-01 and NEWS-01. No core item tracks the adoption.

## Adopting host-enforced member slot permissions (contract 1.18.0)

Core contract `1.18.0` adds `RequiredPermission` to `PluginMemberProviderContribution`; see
[`../plugin-contract.md`](../plugin-contract.md), section 1.18.0. Every plugin with member detail
cards, edit tabs or badges that show plugin data should set it to its read permission and declare
**`requiredCoreVersion: ">=1.18.0"`**. Without it, everyone with the core `members.read` sees those
slots unless the provider checks for itself. Known consumers: Finance (IBAN, mandate, payments),
CarInfo and ServiceBook (edit tabs). Each adopts it in its own repository; no core item tracks it.

## Adopting notifications (contract 1.19.0, CORE-04)

Core contract `1.19.0` lets a plugin declare `notificationKinds` and notify members through
`context.Notifications`: inbox always, a deep link to the plugin's own page, hourly limits; see
[`../plugin-contract.md`](../plugin-contract.md), section 1.19.0. The change is additive. A plugin
that sends declares its kinds and **`requiredCoreVersion: ">=1.19.0"`**. Known consumers, each
adopted in its own repository: RentalTool M-01 (rental status changes), Finance due dates,
ServiceBook reminders and Inventar lending. No core item tracks the adoption.

## Adopting generic page rendering (contract 1.20.0)

Core contract `1.20.0` lets the host render more of a generic plugin page; the rules are in
[`../plugin-contract.md`](../plugin-contract.md) ("Page rows: reserved row keys", "Grouped tables:
`GroupLayout`" and section 1.20.0). Every addition is additive. A plugin that uses any of it
declares **`requiredCoreVersion: ">=1.20.0"`**; from that version an empty `AvailableCommands`
means "no row commands". Each plugin adopts it in its own repository; no core item tracks it.
Later increments of 1.20.0 append their points here.

- **Finance:** accounts as groups (`GroupKey` per account, the account row as header row,
  `GroupLayout.HeaderFields` for IBAN and balance, edit/delete in `GroupCommandKeys`);
  `DisabledCommands` with a reason (for example delete while bookings exist), still rejected in
  `ExecuteCommandAsync`; replace the `AvailableCommands` sentinel with `""`. Account delete with a
  destructive `Confirmation` ("Konto {Name} wirklich löschen?"); the edit form prefilled through
  the row's `CommandArguments`.
- **Finance (inline create):** "add booking" as `GroupLayout.InlineCreateCommandKey`, each schema
  field with a `ColumnKey` (date, amount, text under their columns; no `File` field, or the host
  falls back to the modal), the account id in the header row's `CommandArguments`; field errors
  keyed by the schema field key.
- **Inventar:** stores as groups (`GroupKey` per store, store commands in the group dropdown);
  "create child" prefilled with the parent through `CommandArguments`; "add item" as the inline
  create command with `ColumnKey`s.
- **RentalTool:** rely on the host's permission filter instead of per-row `AvailableCommands`
  workarounds; `DisabledCommands` with a reason where an action is blocked by order state;
  `Confirmation` on cancel/reject commands (K-06); return a meaningful `PluginCommandResult.Message`
  (offer price, order number), which the host now shows after the reload.
- **ServiceBook:** generic page commands become possible (SB-04 used member actions for lack of
  prefill and confirmation).
- **Redaktion:** `DefaultVisible = false` for secondary columns, `Locked` for the title column;
  long texts (teaser, notes) need no truncation any more: the host wraps them and keeps line
  breaks, so send `\n` instead of markup.
- **RentalTool (badges and dates):** order status as a `StatusBadges` column (for example
  requested `Info`, confirmed `Success`, rejected/cancelled `Danger`); pickup/return dates as
  `IsDateColumn` columns sent as ISO values, so they sort by date.
- **Finance / Inventar (dates):** booking date, valuta and inventory dates as `IsDateColumn`
  columns with ISO values instead of preformatted `dd.MM.yyyy` text; a provider that overrides
  `GetRowsPageAsync` honours `PluginPageQuery.SortAsDate`.
- **All:** use the `PluginPageRowKeys` constants instead of string literals. `Date` presets and
  `DefaultValue`s are ISO `yyyy-MM-dd`; prefill is display only, keep validating in
  `ExecuteCommandAsync`. Send instants as UTC ISO strings in date columns and let the host convert
  them to Europe/Berlin; status colours come only from `PluginBadgeTone`, never from a CSS class.

## Adopting signed amounts (contract 1.21.0, CORE-55)

Rules in [`../plugin-contract.md`](../plugin-contract.md) ("Page cells" and section 1.21.0). Additive;
a plugin that uses it declares **`requiredCoreVersion: ">=1.21.0"`** and adopts it in its own
repository.

- **Finance:** booking amounts and balances as `IsSignedAmountColumn` columns with invariant cell
  values (`-1234.50`, not `-1.234,50 €`); move the `€` into the column label (`Betrag (€)`); a
  provider that overrides `GetRowsPageAsync` honours `PluginPageQuery.SortAsNumber`.

## Adopting nested groups and searchable choices (contract 1.23.0)

Rules in [`../plugin-contract.md`](../plugin-contract.md) ("Page rows: reserved row keys" and
section 1.23.0). Additive; a plugin that uses it declares **`requiredCoreVersion: ">=1.23.0"`** and
adopts it in its own repository.

- **Inventar:** `GroupDepth` on each location's header row (tree order, parent first) so the
  location hierarchy is visible at a glance; the category field as a `Combo` with `Searchable`.
- **Finance / RentalTool:** `GroupDepth` wherever groups nest; `Searchable` on long option lists.

## Adopting role checks (contract 1.21.0, CORE-54)

Rules in [`../plugin-contract.md`](../plugin-contract.md) ("Roles: `context.Roles`" and section
1.21.0). Additive; a plugin that uses it declares **`requiredCoreVersion: ">=1.21.0"`** and adopts
it in its own repository. Check roles server-side, store role keys (not display names), and
combine with a permission check where an administrator must pass too: master-admin implies no role.

- **Inventar:** stores managed per role: `context.Roles.IsInRoleAsync(storeRoleKey)` in the
  store's command handlers and row provider; `GetRolesAsync()` for the role picker on the store form.
- **RentalTool:** owner and renter roles via `IsInRoleAsync`.
- **Redaktion:** editorial roles via `IsInRoleAsync`; `GetRolesAsync()` to assign a role to an
  editorial area.

## Adopting member search and the Member field (contract 1.21.0, CORE-56)

Rules in [`../plugin-contract.md`](../plugin-contract.md) ("Member search and the Member field" and
section 1.21.0). Additive; a plugin that uses it declares **`requiredCoreVersion: ">=1.21.0"`** and
adopts it in its own repository.

- **Inventar:** share a private store with a member through a `PluginSchemaFieldType.Member` field
  on the share command (page command modal or inline create row), and validate the posted id with
  `context.MemberSearch.GetDisplayNamesAsync`; show the names of the members a store is shared
  with through the same call. Combine with `context.Roles` (CORE-54) for role-managed stores. Move
  every member picker off `context.Members.GetListAsync`, which hands out the whole member list
  with contact data (CORE-57 will gate it).

## Adopting strict HTML sanitising (CORE-31)

From core 2026.11.x the host sanitises plugin HTML. The rules are under "Host rendering rules" in
[`docs/plugin-contract.md`](../plugin-contract.md). Each item is done in the plugin's own
repository, on its own branch, and is not merged or released by core.

| ID | Summary | Status | Priority | Owner repository | Pointer |
|---|---|---|---|---|---|
| SB-04 | Rebuild the edit tab without its own `<style>`/`<script>` (today a client-side app that also reads CarInfo's DOM), on host-rendered surfaces. Builds on the unmerged SB-02 branch `crispy/implementation`. | `delivered` | **P1** | `plugin-servicebook` | Delivered in ServiceBook v1.1.0 (`4377f75`, main `dc62e65`). Residual behaviour-neutral hygiene fix `fb15e20` on local branch `fix/sb-04-reserved-attrs`, not merged. |
| FIN-04 | Audit HTML encoding in self-service and edit-tab markup. The IBAN form already follows the host convention `form[data-action-key]`. | `partial` | P1 | `plugin-finance` | Branch `fix/core-31-html-audit` (`014506e`); no XSS gap found, and the JSON pre-fill data bug is fixed. Not merged, not released. **2026-11-19:** follow-up `0a25827` (regression tests), still not merged. Finance main is at 2.2.0 (`7b25832`). |
| CAR-04 | Audit HTML encoding in edit-tab markup. | `partial` | P1 | `plugin-carinfo` | Branch `fix/core-31-html-audit` (`8949e8a`); no XSS gap found. Not merged, not released. **2026-11-19:** committed locally as `38daa8e` on `fix/core-31-html-audit`; not merged. |

## FIN-01 — Finance 2.0, with its staleness recorded

**Status `delivered` · Priority P1 · Owner `plugin-finance`.**

The August 2026 list filed "Beitragslauf mit Familien-/Mitgliedstypregeln" and the pain.008 export
as open (`TodoFeatures.md:291-308`). **Both shipped**, in Finance `1.9.0`
(`plugins/Finance/CHANGELOG.md:24`), together with fee-demand lifecycle and dunning and the SEPA
creditor and mandate configuration. They are not carried forward.

The four items that were still open after `1.9.0` shipped in Finance `2.0.0` (2026-10-03,
`plugins/Finance/CHANGELOG.md`):

1. Statement import and matching — CAMT.053 and MT940, hand-rolled parsers, scoring-based automatic
   matching against existing bookings with manual match/unmatch.
2. The treasurer UI and its reports, including a cash-audit (Kassenprüfung) CSV export, reusing the
   file-download transport the pain.008 export established.
3. A chart of accounts with income/expense categories and a simple per-category budget with a
   Soll/Ist comparison.
4. The role split: `treasurer.read`/`treasurer.write` replace the single `kassenwart.access`
   permission in every check the plugin makes. The **core**-side half of this item is tracked
   separately below, under the `kassenwart` → `treasurer` rename.

Candidate follow-on work (not part of this item, not yet prioritized) is collected in
[`inbox/plugin-finance/next-steps.md`](inbox/plugin-finance/next-steps.md).

**Three version records used to disagree; one was corrected.** `plugins/Finance/plugin.json`
says `1.9.0` — that is the plugin, and it wins. `plugins/aktivierung.md:48,50` now agrees (it no
longer publishes a copy of the version at all; it points at `plugin.json` and `dist/` instead), and
the retired `backlog/finance-plugin.md` said `1.6.3`. `aktivierung.md` is *core* documentation, so
correcting it was core work and belongs to the documentation integrity sweep in
[`core-platform.md`](core-platform.md), not to this page. Recorded here only so a reader of FIN-01
knows which number to trust.

## Carried residue from the retired `backlog/finance-plugin.md`

`backlog/finance-plugin.md` (2026-07-10, German, sections A–E) is retired. Only **section A** was
still true at HEAD, and it is carried here in full because it is the one item that spans the core
and a plugin: neither repository's own backlog can see all of it.

### The `kassenwart` → `treasurer` rename is half done

**Status `partial` · Priority P2 · Owner `plugin-finance`, with the remainder in `core`.**

Route, navigation and page keys were renamed to `treasurer` some time ago. As of Finance `2.0.0`
(2026-10-03) the plugin-side permission key is renamed too:

- **Renamed, plugin side.** `FinancePermissions.TreasurerWrite`/`TreasurerRead` replace
  `clubgear.plugin.finance.kassenwart.access` in every real permission check the plugin makes
  (`plugins/Finance/FinanceProviders.cgcs`), and `plugin.json`'s permission list now declares
  `treasurer.write`/`treasurer.read` instead of `kassenwart.access`.
- **Kept as a compile-time-only shim.** `FinancePermissions.KassenwartAccess` still exists, marked
  `[Obsolete]` and referenced by nothing functional, solely because two **core** files reference it
  at compile time (see below). Removing it is part of the core-side follow-up, not optional cleanup.
- **Not renamed, core side.** The permission key is still `clubgear.plugin.finance.kassenwart.access`
  in the core role seed (`Services/Core/SeedTasks/RolePermissionSeedTask.cs:34`) and in core
  architecture tests (`PluginNavEntryServiceTests.cs`, `FinanceSlice7ManualVerifyKassenwartPageTests.cs`).
  This was deliberately kept out of the `plugin-finance` 2.0.0 iteration: it is a **core** change and
  ADR 0001 requires explicit user approval before touching core, which was not sought this round.

The three open questions from the retired note are now decided, pending that core-side work:

1. The split is **not** deliberate design — it is sequencing. The permission id does not need to stay
   stable in the database; a one-time data migration is the intended fix (point 3).
2. No permanent legacy alias: the `KassenwartAccess` shim above is removed the same time the core
   seed task and its tests are updated, as a single core-side change.
3. A migration is needed: any stored role-permission row referencing
   `clubgear.plugin.finance.kassenwart.access` must be rewritten to the new `treasurer.write`/
   `treasurer.read` keys when that core change lands.

Design rationale for the plugin-side half is recorded in `plugins/Finance/adr/finance-v2.adr.md`.

### Sections B, C and D are not carried, because they are provably stale

| Section | Claim | Why it is stale |
|---|---|---|
| B | Version and documentation diverge; `plugin.json` is at `1.6.3`. | `plugins/Finance/plugin.json` is at `1.9.0`. The remaining documentation drift is recorded under FIN-01 above and owned by the core documentation sweep. |
| C | The work is uncommitted and unverified. | It is in history: `1.8.0` and `1.9.0` are released sections of `plugins/Finance/CHANGELOG.md`. |
| D | Seven known failing tests, per `AGENTS.md`. | That note was itself stale and has been removed; the suite is green. |

Section **E** was a pointer rather than content, and survives as exactly that: the FIN-01 pointer to
[`inbox/plugin-finance/next-steps.md`](inbox/plugin-finance/next-steps.md).
