# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

ASP.NET Core 10 (net10.0) Web API backend for "Hassa" — an e-commerce/top-up style app (orders, payments, cards/products, client addresses) with a separate admin dashboard surface. Single project, no test suite currently exists in the repo.

## Common commands

```powershell
# Build
dotnet build Hassa_Backend/Hassa_Backend.csproj

# Run (Development environment, seeds roles/superadmin/domain data on startup)
dotnet run --project Hassa_Backend/Hassa_Backend.csproj
# http://localhost:5191, https://localhost:7046 (see Properties/launchSettings.json)

# EF Core migrations (run from Hassa_Backend/ project directory)
dotnet ef migrations add <Name>
dotnet ef database update
```

There are no automated tests in this repo — verify changes by building and, where relevant, running the API and exercising endpoints through Scalar (`/scalar` UI, mapped via `UseCustomScalar`).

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

Two separate OpenAPI documents are generated (`AddScalarOpenApiConfig` in `Extensions/AppServiceExtentions.cs`): `"app"` (mobile app endpoints) and `"dashboard"` (admin endpoints). Membership is controlled by `[SwaggerGroup("app", "dashboard")]` on a controller or action (`ActionFilters/SwaggerGroupAttribute.cs`); no attribute means "include in both". When adding endpoints, set this attribute deliberately.

### Payments & external integrations

Two distinct provider-abstraction layers exist — don't conflate them:
- **`Services/Payments/`**: `IPaymentGateway` implementations (`ZainCashGateway`, `QiCardGateway`) behind `IPaymentGatewayFactory`, resolved by `PaymentProvider` enum. Used for order checkout payment initiation/verification/callbacks (`PaymentGatewayController`).
- **`Integrations/`**: `IProviderClient` implementations (`Integrations/Cards/CardsProviderClient.cs`) behind `IProviderClientFactory`, resolved by string `ServiceCode`. Used for card/top-up product fulfillment (quotes + fulfillment) against third-party providers.

Other outbound integrations (`SmsService`, `WhatsAppService`, `CardsService`) are registered as typed `HttpClient`s and configured via `Options` bound from config sections (`Sms`, `WhatsApp`, `Cards`).

### Response & error conventions

- All controller actions return `BaseResponse<T>` (`Models/DTOs/Common/BaseResponse.cs`) via `StatusCode(response.StateCode, response)` — keep new endpoints consistent with this rather than returning bare `Ok()/BadRequest()` (some older endpoints like `RolePermissionController` predate this convention and use raw results — don't copy that pattern for new code).
- Model validation failures are centralized into the same `BaseResponse` shape via `CentralizeAPiRespose()` (`InvalidModelStateResponseFactory`). FluentValidation errors go through `ValidationExceptionHandler` (registered via `AddExceptionHandler`).
- Validators live in `Validators/<Area>/` and are auto-registered assembly-wide (`AddValidatorsFromAssembly`); `ServiceBase` picks up a validator automatically if one is registered for the create/update DTO type.

### Entities/DTOs organization

Mirrors by domain area: `Core` (Order, OrderItem, Payment, PaymentTransaction), `UserManagment` (User, roles, permissions, Province, Region, ClientAddress), `Store` (Brand, Product, Pricing, Promotion, Platform, CardsRegion). `Models/Entities` and `Models/DTOs` follow the same subfolder names — when adding an entity, add its DTOs under the matching `DTOs/<Area>/` folder and its EF config under `Data/Configurations/`.

### Config & secrets

- `appsettings.json` is the single config file — there is no `appsettings.Development.json` or `appsettings.Local.json`, and `Program.cs` adds no extra JSON sources, so every environment reads the same values. It holds live-looking secrets (DB password, JWT signing key, WhatsApp/SMS/Cards/QiCard API tokens) committed directly and tracked in git. Don't add new secrets here — flag it if asked to touch this file, and prefer not to print/log its contents.
- `ConfigProvider.config` (`Helpers/ConfigProvider.cs`) is a static accessor to `IConfiguration`, used in places (extension methods) that run before DI is fully built.
