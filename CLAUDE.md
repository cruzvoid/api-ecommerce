# 🤖 CLAUDE.md — api-ecommerce

> Context for Claude Code. Read it before working on this project.

## 📋 Description

Backend API RESTful using .NET9

## 🗂️ Category

learning

## 🛠️ Stack

<!-- Describe the technologies used by the project here -->
- .NET 9 (ASP.NET Core Web API, controllers), built with the .NET 10 SDK (full migration to `net10.0` planned once the project is finished)
- Entity Framework Core 9 (SQL Server provider, code-first migrations)
- AutoMapper 14 (entity ↔ DTO mapping)
- ASP.NET Core Identity (`Microsoft.AspNetCore.Identity.EntityFrameworkCore` 9.0.21: users, password hashing, roles) + `System.IdentityModel.Tokens.Jwt` (token creation)
- BCrypt.Net-Next: legacy, only used by the old `User` entity (no longer used by register/login)
- OpenAPI (`Microsoft.AspNetCore.OpenApi`) + Swagger UI (`Swashbuckle.AspNetCore.SwaggerUI`, UI only)
- API versioning (`Asp.Versioning.Mvc` + `Asp.Versioning.Mvc.ApiExplorer` 8.1.1)
- SQL Server 2022 (Developer edition)
- Dev Containers (Docker Compose)

## 📁 Structure

```
api-ecommerce/
├── .devcontainer/
│   ├── devcontainer.json
│   ├── docker-compose.yml
│   └── .env.example
├── scripts/
│   └── seed-computer-shop.sql   # sample categories/products (run via sqlcmd, see header)
├── src/
│   └── ApiEcommerce.Api/
│       ├── Constants/           # CacheProfiles, PolicyNames
│       ├── Controllers/         # Products, Users (version-neutral)
│       │   ├── V1/              # CategoriesController (v1)
│       │   └── V2/              # CategoriesController (v2)
│       ├── Data/                # ApplicationDbContext
│       ├── Mapping/             # AutoMapper profiles
│       ├── Migrations/          # EF Core migrations
│       ├── Models/              # Entities (Category, Product, ApplicationUser; User is legacy)
│       │   └── Dtos/            # Request/response DTOs
│       ├── OpenApiTransformers/ # OpenAPI transformers (BearerSecurityTransformer, ObsoleteOperationTransformer)
│       ├── Repository/          # Repository implementations
│       │   └── IRepository/     # Repository interfaces
│       ├── Program.cs           # DI registration and pipeline
│       └── ApiEcommerce.Api.http
├── ApiEcommerce.sln
├── CLAUDE.md
├── README.md
├── .editorconfig
└── .gitignore
```

## 🏗️ Architecture

- Request flow: Controller → repository interface (`Repository/IRepository`) → `ApplicationDbContext`. Controllers never touch the DbContext directly; they map entities to DTOs with `IMapper` and return DTOs.
- Each new repository needs an `AddScoped<IXRepository, XRepository>()` line in `Program.cs`. AutoMapper profiles in `Mapping/` are picked up automatically via `AddAutoMapper(typeof(Program).Assembly)`.
- `Product` has a required FK `CategoryId` → `Category`.
- Users live in ASP.NET Core Identity: `ApplicationUser : IdentityUser` (extra `Name`), `ApplicationDbContext : IdentityDbContext<ApplicationUser>`, and `AddIdentity<ApplicationUser, IdentityRole>()` in `Program.cs`. Tables: `AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, etc. Ids are GUID strings, so user routes use `{id}` (not `{id:int}`) and user endpoints return `UserDataDto` (`Id`, `UserName`, `Name`).
- `UserRepository` owns the auth logic through `UserManager`/`RoleManager`: register calls `CreateAsync` and always assigns the `User` role (created if missing); Identity validation errors (e.g. weak password) become a `400`. Login checks the password with `CheckPasswordAsync`, reads roles with `GetRolesAsync`, and issues a JWT signed with `ApiSettings:SecretKey` (env var `ApiSettings__SecretKey`). `Program.cs` validates tokens with JwtBearer, and controllers use `[Authorize(Roles = "Admin")]` + `[AllowAnonymous]`.
- Default Identity password policy: at least 6 chars, one uppercase, one lowercase, one digit and one symbol (e.g. `Passw0rd!`).
- The old `User` entity and `Users` table are legacy: `ApplicationDbContext.Users` (`DbSet<User>`) hides Identity's `Users` (warning `CS0114`). Removing it (with a migration) is pending.
- Schema changes go through EF migrations; after editing an entity, run `dotnet ef migrations add <Name>` and review the generated file before `database update`.
- There is no test project. Verify changes manually via Swagger UI, `curl`, or `ApiEcommerce.Api.http`.

## ▶️ Running

Run these inside the dev container, from `src/ApiEcommerce.Api`:

```bash
dotnet ef migrations add <Name>   # only generates migration files
dotnet ef database update         # applies migrations to the DB
dotnet run --launch-profile http  # http://localhost:5117 (forwarded to the host by VS Code)
dotnet build --no-incremental     # full rebuild (`dotnet rebuild` doesn't exist)
```

- `appsettings.json` has an empty `DefaultConnection`; the real value comes from the container env var, so `dotnet ef` / `dotnet run` must run inside the container.
- There is no route at `/`. In Development, Swagger UI is at `/swagger` (version selector top right) and the OpenAPI JSON at `/openapi/v1.json` and `/openapi/v2.json`.
- The spec comes from the built-in `AddOpenApi()`/`MapOpenApi()`; Swashbuckle is only used for the UI (`UseSwaggerUI` has one `SwaggerEndpoint` per version), so don't add `AddSwaggerGen` (decided 2026-12-13, even though the course uses Swashbuckle).
- One OpenAPI document per version: `AddOpenApi("v1", ...)` and `AddOpenApi("v2", ...)` in `Program.cs`, each with its own `document.Info` transformer. A document only includes endpoints whose ApiExplorer group name (`GroupNameFormat = "'v'VVV"`) matches its name. Adding a version means a new `AddOpenApi("vN", ...)` plus a `SwaggerEndpoint("/openapi/vN.json", "vN")`.
- JWT in Swagger UI: `OpenApiTransformers/BearerSecurityTransformer.cs` (`IOpenApiDocumentTransformer`, registered with `options.AddDocumentTransformer<BearerSecurityTransformer>()` on every document) adds a `Bearer` security scheme (`SecuritySchemeType.Http`, `bearer`, `JWT`) plus a document-level security requirement, so Swagger UI shows the **Authorize** button. Paste only the token (no `Bearer ` prefix). `EnablePersistAuthorization()` keeps it across refreshes. The requirement is global, so `[AllowAnonymous]` endpoints also show a lock (cosmetic only).
- Deprecated endpoints: the built-in generator ignores `[Obsolete]`. `OpenApiTransformers/ObsoleteOperationTransformer.cs` (`IOpenApiOperationTransformer`, registered with `options.AddOperationTransformer<ObsoleteOperationTransformer>()` on every document) sets `deprecated: true` and uses the attribute message as the description, so Swagger UI shows the endpoint struck through (e.g. v1 `GetCategories`).

### API versioning

- Routes are `api/v{version:apiVersion}/[controller]` (e.g. `/api/v1/products`, `/api/v2/categories`). The default `ApiVersionReader` reads the URL segment and `?api-version=`.
- `DefaultApiVersion` is 1.0 and `AssumeDefaultVersionWhenUnspecified = true`: a controller without `[ApiVersion]` would be v1 only.
- `ProductsController` and `UsersController` (in `Controllers/`) are `[ApiVersionNeutral]`: they answer any version in the URL (`/api/v1/...`, `/api/v2/...`) with the same code and appear in both OpenAPI documents.
- Categories is split into one controller per version: `Controllers/V1/CategoriesController.cs` (namespace `Controllers.V1`, `[ApiVersion("1.0")]`, `GetCategories`) and `Controllers/V2/CategoriesController.cs` (namespace `Controllers.V2`, `[ApiVersion("2.0")]`, `GetCategoriesOrderedById`). Both share the same route; the version picks the class.
- To change an endpoint in a new version: either split the controller into `Controllers/VN/` (as with Categories) or keep one class with several `[ApiVersion]` and `[MapToApiVersion("N.0")]` on the actions that differ.

### Course (Swashbuckle) → this project (built-in OpenAPI)

The course code uses `AddSwaggerGen`; translate it instead of copying:

| Course (Swashbuckle) | This project |
| --- | --- |
| `AddEndpointsApiExplorer()` + `AddSwaggerGen(...)` | `AddOpenApi("v1", ...)`, `AddOpenApi("v2", ...)` |
| `options.SwaggerDoc("v1", new OpenApiInfo {...})` | `document.Info = new OpenApiInfo {...}` in a document transformer |
| `AddSecurityDefinition("Bearer", ...)` | `document.Components.SecuritySchemes["Bearer"] = ...` (in `BearerSecurityTransformer`) |
| `AddSecurityRequirement(...)` | `document.SecurityRequirements.Add(...)` (in `BearerSecurityTransformer`) |
| `[Obsolete]` on an action (Swashbuckle marks it deprecated automatically) | Same `[Obsolete]`, turned into `deprecated: true` by `ObsoleteOperationTransformer` |
| `app.UseSwagger()` | `app.MapOpenApi()` |
| `/swagger/v1/swagger.json` | `/openapi/v1.json` |

### Fresh database setup

After creating or resetting the DB (`docker volume rm api-ecommerce-db-data`), inside the container from `src/ApiEcommerce.Api`:

1. `dotnet tool install --global dotnet-ef --version 9.0.21` (if `dotnet ef` is missing)
2. `dotnet ef migrations list`: shows applied migrations and `(Pending)` ones
3. `dotnet ef database update`: applies all pending migrations in order
4. Optional sample data: run `scripts/seed-computer-shop.sql` (see its header)
5. Register a user (`POST /api/v1/users`), then make it Admin in `AspNetUserRoles` (replace the Id; `-I` is required because Identity's filtered indexes need `QUOTED_IDENTIFIER ON`). Log in again afterwards: the role is read into the token at login.

   ```bash
   docker exec -it api-ecommerce-db bash -c '/opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C -I -d EcommerceDb -Q "
   IF NOT EXISTS (SELECT 1 FROM AspNetRoles WHERE NormalizedName = '\''ADMIN'\'')
     INSERT INTO AspNetRoles (Id, Name, NormalizedName, ConcurrencyStamp) VALUES (NEWID(), '\''Admin'\'', '\''ADMIN'\'', NEWID());
   DELETE FROM AspNetUserRoles WHERE UserId = '\''<user-id>'\'';
   INSERT INTO AspNetUserRoles (UserId, RoleId) SELECT '\''<user-id>'\'', Id FROM AspNetRoles WHERE NormalizedName = '\''ADMIN'\'';"'
   ```

- If `database update` fails with `PendingModelChangesWarning`, the entities changed without a migration: run `dotnet ef migrations add <Name>`, review it, then update again. Don't suppress the warning.

## 🐳 Docker

The environment runs as a Dev Container defined in `.devcontainer/`:

| Service / container  | Image                                         | Role                          |
| -------------------- | --------------------------------------------- | ----------------------------- |
| `api-ecommerce-app`  | `mcr.microsoft.com/devcontainers/dotnet:2-10.0` | .NET 10 SDK + ASP.NET Core 9 runtime |
| `api-ecommerce-db`   | `mcr.microsoft.com/mssql/server:2022-latest`   | SQL Server, `127.0.0.1:1433`  |

Setup:

```bash
cp .devcontainer/.env.example .devcontainer/.env   # then set MSSQL_SA_PASSWORD and JWT_SECRET_KEY
```

Then in VS Code: **Dev Containers: Reopen in Container**. To manage it manually:

```bash
# Start
docker compose -f .devcontainer/docker-compose.yml up -d

# View logs
docker compose -f .devcontainer/docker-compose.yml logs -f

# Stop
docker compose -f .devcontainer/docker-compose.yml down
```

- From inside the app container the DB host is `api-ecommerce-db` (not `localhost`); from the host machine use `localhost,1433`.
- The connection string is injected as `ConnectionStrings__DefaultConnection` → read it with `GetConnectionString("DefaultConnection")`.
- DB data persists in the named volume `api-ecommerce-db-data` (`docker volume rm api-ecommerce-db-data` to reset the DB).
- The app container waits for the DB healthcheck (`sqlcmd SELECT 1`) before starting.

### Troubleshooting

- **"An error occurred setting up the container"**: run `docker start api-ecommerce-app` to see the real error. If it's `error mounting "/run/user/1000/wayland-N" ... not a directory` (stale Wayland socket after re-login), run `docker rm api-ecommerce-app && rmdir /run/user/1000/wayland-N`, then **Dev Containers: Rebuild Container**. The DB and its volume are unaffected.
- **`dotnet ef` not found** (after recreating the container): `dotnet tool install --global dotnet-ef --version 9.0.21`. NuGet packages aren't lost; check them with `dotnet list package`.
- **`error MSB4062` ... `Microsoft.NET.ProjectData.Tasks.dll` ... `System.Runtime, Version=10.0.0.0`**, or C# Doctor asking for SDK 10.0.400+: C# Dev Kit needs the .NET 10 SDK (.NET 9 is out of support since 2026-11-10). The container image is `dotnet:2-10.0`, and the `dotnet` feature in `devcontainer.json` adds the ASP.NET Core 9 runtime to run the `net9.0` app. Rebuild the container after changing either.
- **Swagger UI still shows `Not Found /swagger/v1/swagger.json`** after fixing `SwaggerEndpoint`: the browser cached the old UI config; hard-refresh with Ctrl+Shift+R.

## 🔧 Conventions

- File names: kebab-case, except C# files, which use PascalCase matching the type name
- Interfaces exposed through public constructors (e.g. repositories) must be declared `public`
- Indentation: tabs of 4 (see `.editorconfig`; YAML and Markdown use 2 spaces)
- Commits: in English, descriptive
- Branches: `feature/name`, `fix/name`, `hotfix/name`, `docs/name`, `refactor/name`, `chore/name`, `style/name`

## ⚠️ Important notes

<!-- Add things Claude should know here: test credentials, limitations, etc. -->
- Built-in first: this project uses the native ASP.NET Core APIs (`AddOpenApi`/`MapOpenApi`, document transformers) instead of the course's Swashbuckle code (`AddSwaggerGen`, `SwaggerDoc`, `AddSecurityDefinition`, `UseSwagger`). Swashbuckle stays only as `Swashbuckle.AspNetCore.SwaggerUI` for the UI. When the course shows Swashbuckle code, translate it with the table in "Course (Swashbuckle) → this project" instead of copying it (decided 2026-12-13).
- Never commit `.devcontainer/.env` (ignored by the `.env` rule); add new variables to `.devcontainer/.env.example`
- AutoMapper 14.0.0 triggers NU1903 (GHSA-rvv3-g6hj-g44x, DoS on deeply nested graphs; fixed in 15.1.1+, which requires a license key). Pending decision: keep, upgrade, or replace with manual mapping.

## 📌 Current status

<!-- Update this when you pause work -->
- Done and merged to `main`: Categories CRUD at `/api/categories` (PR #1), Swagger UI at `/swagger`, Products CRUD + search + `buyProduct` at `/api/products` (PR #2)
- Also merged: Users at `/api/users` (GET all, GET `{id:int}`, POST register, POST `Login`) (PR #3), global CORS policy (PR #4)
- Also merged: JWT validation + role-based authorization + Swagger UI Bearer support (PR #5), response caching (PR #6), API versioning with v1/v2 OpenAPI documents (PR #7)
- Also merged (PR #8): ASP.NET Core Identity for users (`AddIdentitySupport` migration), login and register through `UserManager`, GUID user ids. Admin user `cruz` set up in `AspNetUserRoles`.
- In progress on `feature/upload-image` (2026-12-24): product image upload (`multipart/form-data`, files in `wwwroot/ProductsImages`, `AddColumnUrlLocalToProduct` migration)
- Next steps:
  - Product image upload (`ProductsController.UploadProductImage`): validate the file extension (allow only e.g. `.jpg`, `.jpeg`, `.png`, `.webp`) and the maximum size, returning `400` otherwise. Today any file type is accepted, even `.html` (noted 2026-12-24)
  - Remove `ImgUrlLocal` from `ProductDto`: it exposes the server's internal file path on public endpoints (noted 2026-12-24)
  - Delete the previous image file when a product update uploads a new one; today the old file stays orphaned on disk (noted 2026-12-24)
  - Decide on AutoMapper (see note above)
  - Remove the legacy `User` entity/`Users` table and BCrypt (migration needed; fixes warning `CS0114`), and the outdated BCrypt comment in `UserRepository.Login`
  - Minor cleanups in `CategoriesController`: duplicate `Name` assignment in Update, redundant `CategoryExists` check in Delete, typos in error messages, missing `204NoContent` response types
  - Consider `PUT` instead of `PATCH` for the full-replace update
  - JWT with several roles: `UserRepository.Login` only adds `roles.FirstOrDefault()` as the role claim, so a user with `User` + `Admin` may get a `User`-only token (403). Add one `ClaimTypes.Role` claim per role (`claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)))`). Workaround until then: give admins only the `Admin` role in `AspNetUserRoles` (noted 2026-12-19)

### JWT validation (#5, merged) — remaining lessons

Teach step by step (the user writes the code). The notes below are from before Identity: the `User`/BCrypt details are now replaced by `ApplicationUser`/`UserManager`.

- Already done and committed: password hash hidden from responses, failed login returns 401, Register forces `Role = "User"` (`095b43c`), JWT key moved to the env var `ApiSettings__SecretKey`, fed by `JWT_SECRET_KEY` in `.devcontainer/.env` (`3d16a43`)
- Problem: the API creates tokens but never validates them; every endpoint is public
- **Part A: authentication**
  1. `dotnet add package Microsoft.AspNetCore.Authentication.JwtBearer --version 9.0.18` (stay on 9.0.x)
  2. `Program.cs`: read `ApiSettings:SecretKey` (throw at startup if empty), then `AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(...)` with `ValidateIssuerSigningKey = true`, `IssuerSigningKey = new SymmetricSecurityKey(UTF8 bytes of the key)`, `ValidateIssuer = false`, `ValidateAudience = false`
  3. `app.UseAuthentication()` right before `app.UseAuthorization()`
- Status (2026-11-16, committed in `d05de62`): Part A done (`ValidateAudience = false`, `UseAuthentication()` added). Part B done: every controller has `[Authorize(Roles = "Admin")]` at class level, with `[AllowAnonymous]` on Categories GETs, Products GETs/searches, and Users Register/Login. DB admin row updated to `Role = "Admin"`.
- **Part B: authorization**
  - `[Authorize]` on controllers, `[AllowAnonymous]` on Register/Login, `[Authorize(Roles = "Admin")]` on `GetUsers`
  - Role checks are case-sensitive: casing is now `Admin`/`User` in code and DB
  - Test with `curl`, the `.http` file (`Authorization: Bearer <token>` header), or Swagger UI's **Authorize** button (added 2026-11-25, see Running)
- **Optional exercise: per-operation lock in Swagger**: replace the global security requirement with `options.AddOperationTransformer(...)` that adds it only to endpoints whose metadata has `[Authorize]` and not `[AllowAnonymous]`
- **Next lesson: `BuyProduct`**: the reading and searching endpoints are open and the editing endpoints are Admin-only. One question for later is `BuyProduct`. Right now only admins can buy. In a store you'd probably want any logged-in user to buy. Teach it next, because it shows a new idea about how attributes combine (class-level and action-level `[Authorize]` stack as AND, so an action-level `[Authorize]` alone can't loosen the class's Admin requirement).
- Smaller leftovers from the review: mixed Spanish/English error messages, `_db` is `public` in `UserRepository`, `UserRegisterDto.ID` is a `string` (the DTO is now only referenced in `UserProfile`), unused usings (e.g. `Microsoft.EntityFrameworkCore.Storage` and `Microsoft.Extensions.Options` in `Program.cs`), add `401` to `ProducesResponseType` on Login, add `System.IdentityModel.Tokens.Jwt` explicitly to the `.csproj`, no unique index on `Username`
