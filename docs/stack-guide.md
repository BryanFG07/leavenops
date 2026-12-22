# LeavenOps stack guide

For developers coming from Laravel + Vue. Written for Windows.

---

## 1. The map

```
  Phone / browser
          │
          ▼
┌───────────────────┐
│ frontend          │  React + TS (Vite) · port 5173
└───────────────────┘
          │  requests /api/... and gets JSON
          ▼
┌───────────────────┐
│ backend           │  ASP.NET Core + EF Core · port 5080
└───────────────────┘
          │  SQL queries
          ▼
┌───────────────────┐
│ PostgreSQL        │  database (in Docker) · port 5432
└───────────────────┘
```

React **never** talks to the database directly: everything goes through the backend, which validates and applies the business rules.

- **frontend**: what the user sees. The equivalent of Vue/Blade views.
- **backend**: the API. The equivalent of Laravel without views: routes, controllers, validation, models.
- **PostgreSQL**: the database. It runs in Docker, so it is not installed on Windows.

In development, Vite (5173) forwards everything under `/api` to the backend (5080). The browser sees a single origin, so the session cookie works without CORS.

---

## 2. What to install (once)

**Why install .NET and Node if Docker already has them?** The `Dockerfile`s download the .NET SDK and Node *inside* their images to build the app. To **only run** the system (option A), Docker Desktop and Git are enough. The SDK and Node on Windows are needed to **develop** (option B): reload on save, editor completion and errors, `dotnet ef` migrations and fast tests. With Docker alone, every change means rebuilding an image.

| Tool | Option A (only run) | Option B (develop) |
|---|---|---|
| Docker Desktop | Yes | Yes (for PostgreSQL) |
| Git | Yes | Yes |
| .NET 10 SDK | No | Yes |
| Node.js 22 | No | Yes |

| Tool | What for | How to check |
|---|---|---|
| **.NET 10 SDK** (dotnet.microsoft.com/download) | Build and run the backend | `dotnet --version` → 10.x |
| **Node.js 22 LTS** (nodejs.org) | Run the frontend | `node -v` → v22.x |
| **Docker Desktop** (docker.com) | Run PostgreSQL, or the whole system | `docker --version` |
| **Git** (git-scm.com) | Version control | `git --version` |
| **VS Code** with *C# Dev Kit*, *ESLint/oxc* and *Tailwind CSS IntelliSense*, or **JetBrains Rider** | Editor | |

Optional: **DBeaver** or **pgAdmin** to browse the database.

On Windows everything can be installed from PowerShell with `winget` (reopen the terminal afterwards so it picks up the PATH):

```powershell
winget install Git.Git
winget install OpenJS.NodeJS.LTS
winget install Docker.DockerDesktop
winget install Microsoft.DotNet.SDK.10
```

Then open **Docker Desktop** once and wait for *Engine running*.

---

## 3. Two ways to run it

To install it for daily use instead of development, see [local-installation.md](local-installation.md).

### Option A: everything in Docker

```powershell
cd C:\Projects\leavenops
copy .env.example .env      # on your own computer POSTGRES_PASSWORD=leavenops is fine; change ADMIN_PASSWORD
docker compose up --build
```

`BUSINESS_NAME=` in `.env` sets the name shown in the logo and page title. When empty, "LeavenOps" is shown.

Open http://localhost:8080 and sign in with the email and password set in `.env`.
To stop: `Ctrl + C`, or `docker compose down`.

### Option B: development mode

Three terminals:

```powershell
# Terminal 1: only the database in Docker
cd C:\Projects\leavenops
docker compose up -d db

# Terminal 2: backend (rebuilds on save)
cd C:\Projects\leavenops\backend
dotnet tool restore
dotnet watch --project src/LeavenOps.Api

# Terminal 3: frontend (reloads on save)
cd C:\Projects\leavenops\frontend
npm install
npm run dev
```

Open http://localhost:5173 and sign in with the development admin listed in the [README](../README.md#local-development).

- In development the backend reads `appsettings.Development.json`. On startup it applies migrations, creates the admin when the `users` table is empty and loads the initial catalog if `docs/private/seed/catalog.json` exists.
- `docker compose` needs `.env` even to start only the database: create it first (option A).
- **Business name in development:** create `backend/src/LeavenOps.Api/appsettings.Local.json` (git-ignored) with `{ "Business": { "Name": "My Bakery" } }`. Installation-specific settings go there.

---

## 4. Laravel → .NET: where everything is

| In Laravel | In this project | File |
|---|---|---|
| `public/index.php` + `bootstrap/app.php` | Startup, services and middleware | `backend/src/LeavenOps.Api/Program.cs` |
| `.env` / `config/*.php` | Configuration | `appsettings.json`, `appsettings.Development.json`, environment variables (`Seed__Admin__Email` = `Seed:Admin:Email`) |
| `routes/api.php` + Controller | Controller with routes as attributes (`[Route]`, `[HttpPost]`) | `Modules/Auth/AuthController.cs`, `UsersController.cs` |
| Form Request | Input DTO + validation (`ModelState`) | `CreateUserRequest` in `AuthContracts.cs` + `Store` in `UsersController.cs` |
| API Resource | Output DTO | `UserResponse` in `AuthContracts.cs` |
| Eloquent model | Entity (a plain C# class) | `Modules/Auth/User.cs` |
| `$casts`, `$table`, migration indexes | Entity configuration | `Modules/Auth/UserConfiguration.cs` |
| `DB` / connection | `DbContext` | `Shared/Persistence/AppDbContext.cs` |
| `database/migrations` | Generated migrations | `Shared/Persistence/Migrations/` |
| `database/seeders` | Admin seeder | `Modules/Auth/AdminSeeder.cs` |
| Middleware | Middleware | `Shared/Http/ClientHeaderMiddleware.cs` |
| `auth` guard + Gates | Cookie authentication + policies | `Modules/Auth/AuthSetup.cs`, `AuthPolicies.cs` |
| Service Container (`app()->bind`) | Dependency injection | `builder.Services.Add...` in `Program.cs` |
| `php artisan` | `dotnet` and `dotnet ef` | see section 6 |
| `tests/Feature` | Integration tests | `backend/tests/LeavenOps.Api.Tests/AuthTests.cs` |

**Key difference:** there is no routes file. Each route is an attribute on the controller, and dependencies arrive through the constructor:

```csharp
[ApiController]
[Route("api/users")]                                   // prefix
[Authorize(Policy = AuthPolicies.AdminOnly)]           // like a role middleware
public class UsersController(AppDbContext db, IPasswordHasher<User> hasher) : ControllerBase
{
    [HttpGet]  public async Task<IEnumerable<UserResponse>> Index() { ... }        // GET  /api/users
    [HttpPost] public async Task<ActionResult<UserResponse>> Store(CreateUserRequest request) { ... }  // POST /api/users
}
```

**IDs:** tables use **UUID v7** instead of auto-increment numbers, so URLs cannot be walked (`/api/users/1`, `/2`…).

**Queries: Eloquent → LINQ**

```php
User::where('email', $email)->first();
```
```csharp
await db.Users.SingleOrDefaultAsync(u => u.Email == email);
```

Almost everything in .NET is `async` / `await`: a method that touches the database is awaited.

---

## 5. React vs Vue: where everything is

| Concept | Vue | React (this project) |
|---|---|---|
| Component | `.vue` with `<template>` | `.tsx`: a function that returns JSX |
| Local state | `ref()` | `useState()` |
| Server data | axios + `ref` | **TanStack Query** (`useQuery`, `useMutation`): caches, retries and exposes loading states |
| Routes | vue-router | react-router, in `src/router.tsx` |
| Styles | your choice | Tailwind: classes in `className` |

Files to read first, in this order:
1. `src/main.tsx`: startup.
2. `src/router.tsx`: which page each URL shows, and which need a login or the admin role.
3. `src/lib/api.ts`: the only function that talks to the backend.
4. `src/auth/useAuth.ts`: login, logout and "who am I".
5. `src/pages/LoginPage.tsx`: a complete screen.
6. `src/index.css`: the color palette (`cream`, `coffee`, `ink`).

---

## 6. Everyday commands

**Backend** (from `backend/`)

| Action | Command | Equivalent |
|---|---|---|
| Run with reload | `dotnet watch --project src/LeavenOps.Api` | `php artisan serve` |
| Build | `dotnet build` | — |
| Tests | `dotnet test` | `php artisan test` |
| New migration | `dotnet ef migrations add ChangeName -p src/LeavenOps.Api -o Shared/Persistence/Migrations` | `make:migration` (here it is **generated** by comparing your classes with the last snapshot) |
| Apply migrations | Automatic on startup in development, or `dotnet ef database update -p src/LeavenOps.Api` | `php artisan migrate` |
| Add a package | `dotnet add src/LeavenOps.Api package PackageName` | `composer require` |

**Frontend** (from `frontend/`)

| Action | Command |
|---|---|
| Development server | `npm run dev` |
| Tests | `npm test` |
| Lint | `npm run lint` |
| Production build | `npm run build` |

**Docker** (from the root)

| Action | Command |
|---|---|
| Only the database | `docker compose up -d db` |
| The whole system | `docker compose up --build` |
| Backend logs | `docker compose logs -f api` |
| Stop | `docker compose down` |
| Stop and **delete the database** | `docker compose down -v` (careful) |

---

## 7. Backend tests

Tests use a real PostgreSQL and create their own `leavenops_test` database, deleted on every run. With the Docker database up:

```powershell
cd C:\Projects\leavenops\backend
$env:LEAVENOPS_TEST_CONNECTION="Host=localhost;Database=leavenops_test;Username=leavenops;Password=leavenops"
dotnet test
```

Every test should pass (`Failed: 0`). For the frontend: `npm test` in `frontend`.

---

## 8. Common problems

| Symptom | Likely cause | Solution |
|---|---|---|
| The backend does not start: "connection refused" | The database is not running | `docker compose up -d db` |
| "password authentication failed" | `POSTGRES_PASSWORD` in `.env` does not match `appsettings.Development.json` (`leavenops`) | Make them equal. If the password changed after the database was created, recreate it with `docker compose down -v` (local data is lost) |
| Port 5432 is in use | Another PostgreSQL is installed on Windows | Stop that service or change the port in `docker-compose.yml` (`"5433:5432"`) |
| A request returns 400 `missing_client_header` | The `X-LeavenOps-Client` header is missing | Expected from Postman: add the header. The app already sends it |
| Login returns 429 | More than 5 attempts per minute | Wait a minute |
| `dotnet ef` is not recognized | The tool is not restored | `dotnet tool restore` inside `backend/` |

---

## 9. Practice exercise (optional, about 30 minutes)

Add a `phone` field to users:

1. Add `public string? Phone { get; set; }` in `User.cs`.
2. Give it `HasMaxLength(20)` in `UserConfiguration.cs`.
3. Generate the migration: `dotnet ef migrations add AddUserPhone -p src/LeavenOps.Api -o Shared/Persistence/Migrations`. Open the generated file and read it.
4. Add it to `CreateUserRequest` and `UserResponse` in `AuthContracts.cs`, and assign it in `CreateUser`.
5. On the frontend, add it to `types.ts` and to a `TextField` in `UsersPage.tsx`.
6. Run `dotnet test` and `npm test`.

This covers the full path: entity → migration → endpoint → screen.
