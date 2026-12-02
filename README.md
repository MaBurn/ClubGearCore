# ClubGear

ClubGear is a modular club-management platform built with ASP.NET Core MVC. It provides a core application for members, roles, permissions, self-service workflows, notifications, auditing, and administration, and it can be extended through contract-based plugins.

The project is designed as a single deployable web application rather than a microservice system. The core stays responsible for identity, data ownership, runtime hosting, and operational controls, while plugins contribute focused features through explicit contracts and extension points.

![ClubGear home screen](docs/readme-assets/home.png)

See [CHANGELOG.md](CHANGELOG.md) for what changed in each release.

## What ClubGear Does

ClubGear helps clubs manage their operational data in one place:

- Member administration with list, edit, import, verification, and deletion flows.
- Membership types with configurable metadata fields and hierarchy-aware sub-member grouping.
- Member self-service so authenticated members can maintain their own profile data.
- Role and permission management backed by database-stored permissions.
- Audit and event logging for business changes and operational diagnostics.
- Email and in-app notification infrastructure, with optional external notification channels.
- External login support through configurable OpenID Connect providers.
- A plugin runtime for member-profile, general-extension, and technical plugins.
- Plugin package installation, activation, lifecycle status, compatibility checks, and signature/hash artifacts.

## Screenshots

Captured from a local host with the demo data (`ClubGear__SeedDemoData=true`), release 2026.12.0.

![ClubGear login screen](docs/readme-assets/login.png)

### Authenticated Member Area

![Authenticated ClubGear dashboard](docs/readme-assets/dashboard-authenticated.png)

### Member Management

![ClubGear member management](docs/readme-assets/members.png)

### Self-Service Profile

![ClubGear self-service profile](docs/readme-assets/selfservice-profile.png)

### Administration

![ClubGear configuration](docs/readme-assets/admin-configuration.png)

![ClubGear navigation settings](docs/readme-assets/admin-navigation.png)

![ClubGear mail texts](docs/readme-assets/admin-mail-templates.png)

![ClubGear role permissions](docs/readme-assets/admin-permissions.png)

### Plugin Administration

![ClubGear plugin administration](docs/readme-assets/plugin-admin.png)

## Architecture

ClubGear is an ASP.NET Core 10 MVC monolith with Razor views, EF Core, SQLite, ASP.NET Core Identity, Bootstrap, and xUnit architecture tests.

![ClubGear system overview](docs/architecture/diagrams/img/ctx-system-overview.png)

At runtime, browser requests enter MVC and API controllers, flow through feature services, and persist state through EF Core. The application seeds its own schema and compatibility patches during startup instead of relying on a traditional EF migrations folder.

```text
Browser
  -> ASP.NET Core MVC and API controllers
  -> Feature services and core services
  -> EF Core
  -> SQLite database
```

## Plugin Model

Plugins are hosted through a contract-first boundary. A plugin should depend on `ClubGear.Plugin.Contracts` and contribute features through explicit extension points instead of referencing core implementation namespaces directly.

![ClubGear plugin boundary](docs/architecture/diagrams/img/ctr-plugin-boundary.png)

The repository currently contains these plugin examples:

| Plugin | Category | Purpose |
|---|---|---|
| `CarInfo` | `member-profile` | Vehicle tracking on the member profile: zero-to-many vehicles per member with make, color, license plate, plus admin-definable custom fields. |
| `Finance` | `member-profile` | Member banking and club accounting: SEPA mandates, dues generation and dunning, SEPA direct-debit file export, bank-statement import with matching, chart of accounts and budget reporting. |
| `Inventar` | `general-extension` | General-purpose club inventory register: items with category, status and storage location, with an optional responsible member. |
| `Serviceheft` | `member-profile` | Member-linked vehicle maintenance and repair history built on CarInfo: service entries, mileage, workshop and cost tracking, parts/consumables, per-vehicle cost overview. |
| `IamOidc` | `technical` | External login via OpenID Connect, with guided presets for Keycloak, Microsoft Entra ID, and generic OIDC, plus a built-in connection test before go-live. |

Plugin packages are distributed as ZIP files containing a manifest and the built plugin assembly. Packaging scripts can emit checksums and signature files so the host can verify installed packages.

## Core Membership Model

The core member model is type-driven. Administrators can define membership types, attach metadata fields to those types, and mark selected types as containers for sub-members. The `/Members` overview then renders a hierarchy where a container member, such as a company, family or club, is followed by its configured sub-members.

The hierarchy is derived from `MemberReference` metadata values and `MembershipType.AllowsSubMembers`; no plugin-specific core logic or extra relationship table is required. Server-side validation prevents self-references, grandchildren and short cycles, while the member overview keeps search and type filters group-aware.

See [Core Membership Hierarchy](docs/architecture/core-membership-hierarchy.md) for the full design and operational notes.

## Repository Layout

| Path | Description |
|---|---|
| `Program.cs` | Application startup, middleware pipeline, seeding, and plugin activation. |
| `Controllers/` | MVC and API controllers for account, members, admin, plugins, and self-service. |
| `Services/` | Core services, authorization, notification, plugin runtime, and persistence logic. |
| `Models/` | Core domain and view models. |
| `Views/` | Razor views and partials. |
| `Contracts/Plugin/` | Public plugin contracts used by plugin assemblies. |
| `plugins/` | Plugin implementations and their manifests. |
| `tests/ClubGear.ArchitectureTests/` | Architecture, plugin-boundary, and focused behavior tests. |
| `docs/architecture/` | Architecture documentation and rendered diagrams. |
| `scripts/` | Plugin packaging and activation-value utilities. |

## Local Development

For a fresh setup, start with the [Quickstart](docs/quickstart.md).

Requirements:

- .NET SDK 8.
- SQLite, provided through EF Core SQLite packages.
- A shell capable of running the repository scripts.

Run the application:

```bash
dotnet run --launch-profile http
```

The development profile serves the app at:

```text
http://localhost:5007
```

Development settings live in `appsettings.Development.json`. By default the development database is `clubmanagerv0_2.dev.db`, and local email delivery uses the pickup directory configured under `App_Data/MailDrop`.

## Testing

Run the architecture test project:

```bash
dotnet test tests/ClubGear.ArchitectureTests/ClubGear.ArchitectureTests.csproj
```

For targeted plugin or boundary work, prefer running the focused test classes in `tests/ClubGear.ArchitectureTests/` and keep plugin-specific behavior inside plugin projects unless a core contract change is explicitly required.

## Deployment

ClubGear can run directly with `dotnet run` or as a container image. The repository includes:

- `Dockerfile` for a multi-stage .NET build.
- `docker-compose.yml` for local/container deployment.
- `scripts/start-docker.sh` and `scripts/start-podman.sh` to start the compose stack with either engine.
- `scripts/deploy.sh` and `scripts/build-and-export.sh` for project-specific deployment workflows.

See `docs/architecture/runtime-deployment.md` for the detailed runtime and deployment notes.

## Further Reading

- [System Overview](docs/architecture/system-overview.md)
- [Core Deep Dive](docs/architecture/core-deep-dive.md)
- [Core Membership Hierarchy](docs/architecture/core-membership-hierarchy.md)
- [Releases](docs/releases.md)
- [Runtime and Deployment](docs/architecture/runtime-deployment.md)
- [Plugin Development Quickstart](docs/plugin-development-quickstart.md)
- [Plugin Authoring Guide](docs/architecture/plugin-authoring-guide.md)
- [Plugin Boundary and Compliance](docs/architecture/plugin-boundary-and-compliance.md)
