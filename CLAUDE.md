# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project overview

Hassa is an ASP.NET Core (.NET 10) backend for a digital-goods store (recharge cards, offers,
platform credits, etc.) in Iraq. It serves two API audiences from the same app — a mobile "app"
API and an admin "dashboard" API — backed by PostgreSQL/EF Core, and integrates with several
external providers (payment gateways, delivery, catalog suppliers, SMS/WhatsApp).

## Commands

### Build / run
```bash
dotnet restore
dotnet build Hassa_Backend/Hassa_Backend.csproj
dotnet run --project Hassa_Backend/Hassa_Backend.csproj
```
Configuration is layered from `appsettings.json` / `appsettings.{Environment}.json`, then a root
`.env` file (see `.env.example` — copy it and fill in real secrets; loaded by `EnvFileLoader` in
`Program.cs`), then real environment variables. `.env` is skipped when
`DOTNET_ENVIRONMENT`/`ASPNETCORE_ENVIRONMENT` is `Testing`. Env var names use `__` for nested keys
(e.g. `ConnectionStrings__DefaultConnection`, `QiCard__Username`).

Required-at-startup secrets (the app throws on boot if missing): `ConnectionStrings:DefaultConnection`,
`Jwt:SecretKey` (min 32 bytes), `DataProtection:KeyRingPath`.

### Unit/integration tests (xUnit, `Hassa_Backend.Tests`)
```bash
dotnet test
dotnet test --filter "FullyQualifiedName~ControllerSecurityTests"   # single class
dotnet test --filter "FullyQualifiedName~OtpConcurrencyTests.SomeTestName"  # single test
```

### E2E tests (Playwright, `e2e/`)
```bash
npm install
npx playwright install        # or: npm run test:e2e:install
npm run test:e2e              # spins up docker-compose.test.yml (postgres), runs EF migrations, runs dotnet + playwright, tears down
npm run test:e2e:ui
```
`e2e/scripts/run-e2e.mjs` is the actual entrypoint (not `playwright test` directly) — it starts
Postgres via `docker-compose.test.yml`, applies EF Core migrations against it, then runs Playwright,
then always tears the compose stack down. Playwright's `webServer` (in `playwright.config.ts`)
launches the app itself with `ASPNETCORE_ENVIRONMENT=Testing`, which triggers `UseE2eDataSeeder()`
and seeds only the `Admin` role (see `Program.cs`).

### EF Core migrations
EF tools use `AppDataFactory` to load database configuration without starting the application.
Only `ConnectionStrings:DefaultConnection` is required; JWT and other application startup secrets
are not needed for migrations. The factory loads the project's appsettings files, local `.env`
(except in the `Testing` environment), and environment variables. Pass `-- --environment Development`
to a CLI command to select environment-specific configuration.

```bash
dotnet ef migrations add <Name> --project Hassa_Backend/Hassa_Backend.csproj --startup-project Hassa_Backend/Hassa_Backend.csproj
dotnet ef database update --project Hassa_Backend/Hassa_Backend.csproj --startup-project Hassa_Backend/Hassa_Backend.csproj
```

### OpenAPI export
```bash
dotnet run --project tools/OpenApiExport
```
Boots just the MVC/OpenAPI metadata (no DB, application services, or background jobs) and writes
the `dashboard` OpenAPI document to `src/dev/api.json`. Useful for inspecting API shape changes
without full app config/secrets.

### Deployment
`.github/workflows/deploy.yml` publishes on every push to `main`: builds, publishes, tars, and
deploys over SSH to an EC2 instance running the app as a systemd service (`hassa-backend`). There
is no CI gate (build/test) before this — pushing to `main` deploys directly.

## Architecture

### Generic CRUD stack
Most simple entities (Brands, Banners, Platforms, PlatformTypes, Promotions,
Provinces, Regions, Products, Offers, ...) follow one generic stack instead of hand-written
per-entity boilerplate:

- `RepositoryBase<T>` (`Repositories/RepositoryBase.cs`) — generic EF Core CRUD over `AppData`.
- `UnitOfWork` (`Repositories/UnitOfWork.cs`) — exposes one strongly-typed repository property per
  entity, all backed by `Lazy<T>` DI registrations (see `Repository<T>()`'s type switch — a new
  entity must be added there, in `AppServiceExtentions.AddServices`, and as a `UnitOfWork` property/
  ctor param). Also owns transaction helpers: `ExecuteInTransactionAsync` wraps an action in a DB
  transaction, and `ExecuteWithTransactionLockAsync` additionally takes Postgres advisory locks
  (`pg_advisory_xact_lock`, sorted key order to avoid deadlocks) for cross-request/process
  serialization on things like order or promotion mutation.
- `ServiceBase<TEntity, TDto, TCreateDto, TUpdateDto, TFilterDto>` (`Services/ServiceBase.cs`) —
  generic Create/Read/Update/Delete + paging/search/sort/field-shaping, using Mapster
  (`.Adapt<T>()` / `ProjectToType<T>()`) for entity↔DTO mapping and FluentValidation (injected,
  optional) for create/update validation. Delete is soft (`IsDeleted`/`DeletedAt`), never a real
  row delete. Override `Query`, `ApplyFilter`, `ApplySearch`, `ApplySort` in a derived service to
  customize per-entity behavior.
- `CrudControllerBase<TDto, TCreateDto, TUpdateDto, TFilterDto>` (`Controllers/CrudControllerBase.cs`)
  — generic GET/GET-by-id/POST/PUT/DELETE, `[Authorize]` + `DynamicAuthActionFilter` on every action.
  `PublicReadCrudControllerBase` inherits it and re-opens `GetAll`/`GetById` as `[AllowAnonymous]`
  for public catalog/location data (e.g. Provinces, Platforms) while writes stay protected.
- Everything returns `BaseResponse<T>` (`Models/DTOs/Common`) via `StatusCode(response.StateCode, response)`.

Custom, non-generic controllers/services (Orders, Cart, Checkout, Payments, BeinConnect, Auth,
Search, etc.) exist where the domain logic doesn't fit CRUD (cart reservations, checkout
orchestration, payment gateway callbacks, OTP auth flows).

### Authorization model
- JWT bearer auth (`AddAuthConfig` in `Extensions/AppServiceExtentions.cs`). On every token
  validation, `OnTokenValidated` re-checks the user still exists and that every role claim in the
  token is still one of the user's *current* DB roles — role revocation takes effect immediately
  without waiting for token expiry.
- Global fallback policy requires an authenticated user; per-action access is refined by
  `DynamicAuthActionFilter` (`ActionFilters/DynamicAuthActionFilter.cs`): `SuperAdmin` always
  passes; everyone else needs a DB-stored `RolePermission` row matching
  `"{ControllerName}.{ActionName}"` (lowercased) for one of their roles. This is a runtime/DB-driven
  permission matrix, not attribute-based — `[Authorize(Roles=...)]` is not how access is controlled
  here. `ControllerSecurityTests` in the test project asserts controllers keep this filter wired up;
  when adding a controller/action, mirror that pattern and consider adding a coverage test.
- Rate limiting policies: `authentication` (by IP) and `promotion` (by user id, falling back to IP)
  — see `AddAuthConfig`.

### API versioning & OpenAPI/Scalar docs
- URL-segment versioning (`/api/v1/...`); `VersionedRouteConvention` rewrites every `[Route("api/...")]`
  controller to splice in `v{version:apiVersion}` automatically — controllers should route as
  `api/[controller]`, not `api/v1/[controller]`. `LegacyApiVersionRewriteMiddleware` transparently
  rewrites unversioned `/api/...` requests (old clients, webhook URLs already registered with
  providers) to `/api/v1/...`.
- Two separate OpenAPI documents are generated — `app` (mobile) and `dashboard` (admin) — filtered
  by `[SwaggerGroup]` / `[SwaggerWriteGroup]` attributes (`AppServiceExtentions.IsInGroup`); a
  controller/action with no attribute is included in both. Served through Scalar
  (`AddCustomScalar`/`UseCustomScalar`).

### Payments
`Services/Payments/` implements a gateway-abstraction pattern: `IPaymentGateway` (Initiate/Verify/
HandleCallback) has one implementation per provider (`QiCardGateway`, `ZainCashGateway`,
`TabadulGateway`), each registered as `IPaymentGateway` and resolved through
`IPaymentGatewayFactory` by `PaymentProvider` enum. Gateways needing stored payment methods
implement `ITokenizingPaymentGateway`. `PaymentReconciliationService` (background job) polls
providers to reconcile transaction state independent of callback delivery.

### Catalog providers
`Services/Catalog/` mirrors the same factory pattern for third-party product catalogs:
`ICatalogProviderClient` implementations (`NojoomCatalogProvider`, `LikeCardCatalogProvider`)
resolved via `ICatalogProviderFactory`. `ProductStatusSyncService` (background job) syncs product
availability from these providers.

### Delivery
`Services/Delivery/BoxyClient` + `BoxyDeliveryDispatchService` (behind `IDeliveryDispatchService`)
integrate with the Boxy delivery provider; `BoxyDeliverySyncService` (background job) polls
delivery status.

### Background jobs
Registered conditionally in `AppServicesExtensions.AddServices` based on config flags
(`BackgroundJobs:Enabled`, `BoxyDeliverySync:Enabled`, `Testing:DisableBackgroundJobs`):
`ProductStatusSyncService`, `PaymentReconciliationService`, `BoxyDeliverySyncService`,
`UserActivityLogPublisher`. `Testing:DisableBackgroundJobs` (set by both the Playwright harness and
`Testing` appsettings) is the master kill switch to keep tests from hitting live providers.

### Activity logging
`UserActivityLogMiddleware` buffers one record per authenticated request into an in-memory queue
(`IUserActivityLogQueue`); `UserActivityLogPublisher` (hosted service) batches and ships them to an
external HTTP endpoint. Entirely opt-in via `UserActivityLog:Enabled`; runs after `UseAuth()` in the
pipeline since it needs `context.User` populated.

### Exception handling
Central handlers registered in order in `AddServices`, each claiming a specific exception type
(`ResourceNotFoundExceptionHandler`, `ValidationExceptionHandler`, `CartExceptionHandler`,
`CardsApiExceptionHandler`, `LikeCardApiExceptionHandler`), with `UnhandledExceptionHandler`
registered last as the catch-all that still returns real error details instead of an empty 500.

### Reverse proxy / TLS
The app runs behind a TLS-terminating reverse proxy (Kestrel itself is HTTP-only). `Program.cs`
configures `ForwardedHeaders` (trusting all proxies, since the container port isn't otherwise
reachable) and pins `HttpsRedirection` to port 443 since Kestrel can't infer it. Keep this in mind
when touching startup/middleware order — forwarded headers must be applied before HSTS/HTTPS
redirection and auth.

### Entities layout
`Models/Entities/` splits by domain: `Core`, `Store`, `UserManagment` (ASP.NET Identity `User`/
`ApplicationRole` + `RolePermission`). All entities derive from `BaseEntity` (`Id`, `CreatedAt`,
`UpdatedAt`, `IsDeleted`, `DeletedAt`) — soft delete is baked in at this level, not per-entity.
`Data/AppData.cs` is the `DbContext`; `Data/Configurations/` holds `IEntityTypeConfiguration<T>`
classes.

### Feature-specific docs
`DASHBOARD_API.md` documents the home dashboard summary/orders-filter endpoints (query params,
response shape, permission requirements) in detail — check it before touching
`DashboardController` or the dashboard OpenAPI document.

## Testing conventions
- `Hassa_Backend.Tests` uses xUnit + EF Core InMemory (no real DB needed for unit tests), organized
  by topic rather than mirroring the main project 1:1: `Controllers/`, `Payments/` (per-gateway and
  cart/checkout flows), `LikeCard/` (catalog provider), `Extensions/` (versioning, sorting, exception
  handlers), `Security/` (auth filter coverage, OTP concurrency, env loading).
- `Security/ControllerSecurityTests.cs` is a reflection-based guardrail asserting controllers keep
  `[Authorize]` + the dynamic auth filter wired up, and that public DTOs don't leak
  payment/gateway-sensitive fields — extend it when adding controllers or DTOs in sensitive areas
  rather than only relying on manual review.
- E2E (`e2e/`) is a separate, heavier suite against a real Postgres + a real running app instance;
  reach for it for cross-cutting flows (auth → dashboard CRUD, checkout), not for logic already
  covered by unit tests.
