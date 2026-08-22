# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

ASP.NET Core 10 (net10.0) Web API backend for "Hassa" — an e-commerce/top-up style app (orders, payments, cards/products, client addresses) with a separate admin dashboard surface. Single ASP.NET project (`Hassa_Backend/Hassa_Backend.csproj`); a Playwright E2E suite lives at the repo root (see below) but there are no .NET unit/integration tests.

## Common commands

```powershell
# Build
dotnet build Hassa_Backend/Hassa_Backend.csproj

# Run (Development environment)
dotnet run --project Hassa_Backend/Hassa_Backend.csproj
# http://localhost:5191, https://localhost:7046 (see Properties/launchSettings.json)

# EF Core migrations (run from Hassa_Backend/ project directory)
dotnet ef migrations add <Name>
dotnet ef database update

# E2E tests (Playwright, from repo root — see "End-to-end tests" below)
npm run test:e2e
```

Most identity/role/permission/domain seeding calls in `Program.cs` (`UseIdentitySeedRoles`, `UseSeeder`, `UseDomainSeeder`, `UseSeedRolePermissions`) are currently commented out and not run on startup — re-enable them manually if you need that bootstrap data locally. What *does* run automatically: `UseDemoDataSeeder` in the `Development` environment (fake catalog/customers/orders/payments, see `Helpers/DemoDataSeeder.cs`) and `UseE2eDataSeeder` in the `Testing` environment (minimal fixtures for the Playwright suite, see `Helpers/E2eDataSeeder.cs`).

There are no .NET unit/integration tests in this repo — verify backend changes by building and, where relevant, running the API and exercising endpoints through Scalar (`/scalar` UI, mapped via `UseCustomScalar`) or the Playwright E2E suite below.

### End-to-end tests

A Playwright suite (`e2e/tests/*.spec.ts`) drives the real API over HTTP against a disposable Postgres container — it's the closest thing this repo has to integration tests.

```powershell
npm install               # installs @playwright/test etc. (root package.json)
npm run test:e2e:install  # one-time: installs Playwright browsers
npm run test:e2e          # full run: docker compose up -> ef database update -> playwright test -> docker compose down
npm run test:e2e:ui       # same, with Playwright's UI runner
```

`e2e/scripts/run-e2e.mjs` orchestrates this: starts Postgres via `docker-compose.test.yml` (port 55432, ephemeral tmpfs), applies EF Core migrations against it, runs Playwright (`playwright.config.ts`, which itself launches `dotnet run` in the `Testing` environment on `http://127.0.0.1:5192` as Playwright's `webServer`), then tears the container down. `ASPNETCORE_ENVIRONMENT=Testing` triggers `UseE2eDataSeeder` and disables background jobs (`Testing:DisableBackgroundJobs`, checked in `AppServiceExtentions.cs`). Requires Docker running locally; there's no need to start the app or DB manually first.

## Architecture

### Layering

Controller → Service → Repository/UnitOfWork → EF Core (`AppData` : `IdentityDbContext<User, ApplicationRole, Guid>`, Npgsql/PostgreSQL).

- **Repositories** (`Repositories/`, `Interfaces/I*Repository.cs`) wrap `DbSet<T>` access (`FindAll`, `FindByCondition`, `Create`/`Update`/`Delete` — no direct `SaveChanges`).
- **`UnitOfWork`** (`Repositories/UnitOfWork.cs`) exposes each repository as a lazily-resolved property and owns transactions (`ExecuteInTransactionAsync`, explicit Begin/Commit/Rollback). `UnitOfWork.Repository<T>()` is a manual type-switch — every new entity that needs generic repository access must be added there *and* wired into `AddServices()` in `Extensions/AppServiceExtentions.cs` (repo registration + `Lazy<>` registration + constructor param on `UnitOfWork`).
- **`ServiceBase<TEntity, TDto, TCreateDto, TUpdateDto, TFilterDto>`** (`Services/ServiceBase.cs`) is the generic CRUD service: handles Mapster mapping, FluentValidation (optional create/update validators via DI), paging (`PagedList<T>`), search/sort/filter (`IQueryableExtensions`), field-shaping (`DataShaper.ShapeData`, via `?fields=` query param), and soft delete (sets `IsDeleted`/`DeletedAt` rather than removing rows). Override `Query`, `ApplyFilter`, `ApplySearch`, `ApplySort` in subclasses for entity-specific behavior.
- **`CrudControllerBase<TDto, TCreateDto, TUpdateDto, TFilterDto>`** (`Controllers/CrudControllerBase.cs`) is the generic CRUD controller (`GET`, `GET/{id:guid}`, `POST`, `PUT/{id:guid}`, `DELETE/{id:guid}`), wrapping every response in `BaseResponse<T>` with a `StateCode`. Simple resources (e.g. `ProvincesController`) are one-line subclasses of this; more involved ones (payments, orders, checkout) have bespoke controllers/services instead.
- **`ServiceManger`/`IServiceManger`** aggregates all services (again via `Lazy<>`) so controllers can take a single `IServiceManger` dependency and pick `.XService` rather than injecting each service individually.
- **`BaseEntity`** gives every entity `Id`, `CreatedAt`, `UpdatedAt`, `DeletedAt`, `IsDeleted`. `AppData.OnModelCreating` applies a global `HasQueryFilter` excluding soft-deleted rows for every `BaseEntity`-derived type, and `SaveChanges(Async)` is overridden to turn actual EF deletes into soft deletes automatically — controllers/services never need to special-case this.
- Entity configurations live per-entity in `Data/Configurations/` (Fluent API), discovered via `ApplyConfigurationsFromAssembly`.

### Auth & permissions

- JWT bearer auth (`AddAuthConfig`) plus ASP.NET Identity (`User`, `ApplicationRole`) for role storage.
- Fine-grained authorization is dynamic, not attribute-based: `DynamicAuthActionFilter` (`ActionFilters/`) computes a permission key as `"{ControllerName}.{ActionName}"` (lowercased) and checks it against `Permission`/`RolePermission` rows for the caller's roles. Apply it per-action with `[ServiceFilter(typeof(DynamicAuthActionFilter))]` (see `RolePermissionController`) rather than `[Authorize(Roles=...)]`.
- `RolePermissionController` manages roles/permissions and has a `POST AllPermsToAdmin` bootstrap endpoint that grants every discovered controller/action permission to `Roles.SuperAdmin`.
- `CurrentUser` (`Helpers/CurrentUser.cs`) is a static helper (backed by `IHttpContextAccessor`) for getting the current authenticated user/id outside of a controller.

### API grouping (app vs dashboard)

Two separate OpenAPI documents are generated (`AddScalarOpenApiConfig` in `Extensions/AppServiceExtentions.cs`): `"app"` (mobile app endpoints) and `"dashboard"` (admin endpoints). Membership is controlled by `[SwaggerGroup("app", "dashboard")]` on a controller or action (`ActionFilters/SwaggerGroupAttribute.cs`); no attribute means "include in both". Because CRUD actions live on `CrudControllerBase` and a subclass can't annotate them individually, `[SwaggerWriteGroup(...)]` (`ActionFilters/SwaggerWriteGroupAttribute.cs`) narrows just the write actions (POST/PUT/PATCH/DELETE) to a subset of documents while the class-level `SwaggerGroup` keeps governing reads — used on several simple CRUD controllers (e.g. `ProductsController`, `BrandsController`, `ProvincesController`) to keep writes dashboard-only. When adding endpoints, set these attributes deliberately.

### Payments & card fulfillment

Two distinct provider-abstraction layers exist — don't conflate them:
- **`Services/Payments/`**: `IPaymentGateway` implementations (`ZainCashGateway`, `QiCardGateway`, `TabadulGateway`) behind `IPaymentGatewayFactory`, resolved by the `PaymentProvider` enum. Used for order checkout payment initiation/verification/callbacks (`PaymentGatewayController`).
- **`Services/Catalog/`**: `ICatalogProviderClient` implementations (`LikeCardCatalogProvider`, `NojoomCatalogProvider`) behind `ICatalogProviderFactory`, resolved by the `ProductSource` enum. Used to browse/import external card/top-up catalog products (dashboard picks a product from the provider to create locally).

Fulfilling a paid card/top-up order is a separate concern from both of the above:
- **`Services/Fulfillment/`** (`IFulfillmentService`) confirms payment and fulfills an order (issues cards), and lets the order's owner reveal/decrypt a purchased card's redeemable code on demand — the code itself is never persisted in plaintext, only the provider's encrypted serial (`CardIssuance` entity).
- **`Services/LikeCard/`** and the top-level `Services/CardsService.cs` (Nojoom) are the raw third-party HTTP clients that `Services/Catalog/` and card issuance sit on top of.
- **`Services/Delivery/`** (`IDeliveryDispatchService`, `BoxyDeliveryDispatchService`) dispatches physical delivery via Boxy for orders that need shipment.

Other outbound integrations (`SmsService`, `WhatsAppService`) are registered as typed `HttpClient`s and configured via `Options` bound from config sections (`Sms`, `WhatsApp`, `Cards`, `LikeCard`).

`PURCHASE_FLOW.md` (repo root) is the authoritative walkthrough of the customer purchase flow — cart reservation, checkout/payment, `POST /api/Checkout/confirm`, and the Nojoom/LikeCard/Boxy fulfillment branches — including the `Product.Source`/`Product.ProductType` support matrix, retry/reconciliation semantics, and the status tables for `Payment`/`Order`/`CardIssuance`/`Delivery`. Consult it before changing anything in `CartService`, `CartReservationService`, `CheckoutService`, `PaymentGatewayService`, `FulfillmentService`, or `BoxyDeliveryDispatchService`.

### Response & error conventions

- All controller actions return `BaseResponse<T>` (`Models/DTOs/Common/BaseResponse.cs`) via `StatusCode(response.StateCode, response)` — keep new endpoints consistent with this rather than returning bare `Ok()/BadRequest()` (some older endpoints like `RolePermissionController` predate this convention and use raw results — don't copy that pattern for new code).
- Model validation failures are centralized into the same `BaseResponse` shape via `CentralizeAPiRespose()` (`InvalidModelStateResponseFactory`). FluentValidation errors go through `ValidationExceptionHandler` (registered via `AddExceptionHandler`).
- Validators live in `Validators/<Area>/` and are auto-registered assembly-wide (`AddValidatorsFromAssembly`); `ServiceBase` picks up a validator automatically if one is registered for the create/update DTO type.

### Entities/DTOs organization

Mirrors by domain area: `Core` (Order, OrderItem, Payment, PaymentTransaction), `UserManagment` (User, roles, permissions, Province, Region, ClientAddress), `Store` (Brand, Product, Pricing, Promotion, Platform, CardsRegion). `Models/Entities` and `Models/DTOs` follow the same subfolder names — when adding an entity, add its DTOs under the matching `DTOs/<Area>/` folder and its EF config under `Data/Configurations/`.

### Config & secrets

- `appsettings.json` is the main config file. `appsettings.Development.json` contains non-secret local overrides that disable live provider background jobs and reduce EF command-log noise; production keeps background jobs enabled by default. The main settings file holds live-looking secrets (DB password, JWT signing key, WhatsApp/SMS/Cards/QiCard API tokens) committed directly and tracked in git. Don't add new secrets here — flag it if asked to touch this file, and prefer not to print/log its contents.
- `appsettings.Testing.json` is the one environment-specific override that does exist, used only by the Playwright suite's `Testing` environment (see "End-to-end tests" above) — keep it limited to non-secret test toggles like `Testing:DisableBackgroundJobs`.
- `ConfigProvider.config` (`Helpers/ConfigProvider.cs`) is a static accessor to `IConfiguration`, used in places (extension methods) that run before DI is fully built.
