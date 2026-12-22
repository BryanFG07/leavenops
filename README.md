# LeavenOps

[![CI](https://github.com/BryanFG07/leavenops/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/BryanFG07/leavenops/actions/workflows/ci.yml)

Bakery management system, built for a real bakery in operation.
Purchases, inventory, recipes and production, sales, cash register, expenses and reports.

Code, database and developer docs are in English; the user interface is in Spanish (es-MX).
Start with [`docs/architecture.md`](docs/architecture.md); the full design is in [`docs/design-proposal.md`](docs/design-proposal.md).

## Stack

| Layer | Tech |
|---|---|
| Frontend | React 19 + TypeScript, Vite, Tailwind CSS 4, React Router, TanStack Query |
| Backend | ASP.NET Core (.NET 10) Web API with controllers, EF Core + Npgsql (snake_case) |
| Database | PostgreSQL 16 |
| Tests | xUnit + WebApplicationFactory against real PostgreSQL; Vitest + Testing Library |
| Runtime | Docker Compose (`db`, `api`, `web` with nginx) |

## Repository layout

```
backend/
  src/LeavenOps.Api/
    Modules/        one folder per business module (Auth, Catalog, Purchasing, Inventory, Sales, ...)
    Shared/         persistence, HTTP helpers and cross-cutting code
  tests/LeavenOps.Api.Tests/
frontend/
  src/              pages, layouts, auth, components, lib
docs/
docker-compose.yml
```

## Install on another Windows computer

Clone the repository and run `ops/local/Instalar.cmd`; the computer needs Git and Docker Desktop. The installer offers two options: a PostgreSQL installed on Windows (recommended; a Docker reset loses no data) or everything inside Docker (quicker to try).
`ops/local/empaquetar.ps1` builds an offline package with prebuilt images instead.
Step-by-step guide: [docs/local-installation.md](docs/local-installation.md) ([Spanish](docs/es/instalacion-local.md)).

## Run everything with Docker

```bash
cp .env.example .env        # then edit the values
docker compose up --build
```

Open http://localhost:8080 and log in with `ADMIN_EMAIL` / `ADMIN_PASSWORD`.
The first admin is created only when the `users` table is empty.

## Local development

Requirements: .NET 10 SDK, Node 22+, Docker (for PostgreSQL).

```bash
# 1. Database
docker compose up -d db

# 2. API on http://localhost:5080 (applies migrations and seeds the admin from appsettings.Development.json)
cd backend
dotnet tool restore
dotnet run --project src/LeavenOps.Api

# 3. Web on http://localhost:5173 (proxies /api to the API)
cd frontend
npm install
npm run dev
```

Development admin: `admin@leavenops.local` / `CambiaEsta123!` (change it in `appsettings.Development.json`).

## Business name

LeavenOps is generic; the business it runs for is configuration. `Business:Name` (env `Business__Name`,
or `BUSINESS_NAME` in `.env` for Docker) is shown in the logo and page title, and served by the public
`GET /api/business`. For local development put installation-specific settings in
`backend/src/LeavenOps.Api/appsettings.Local.json` (git-ignored), e.g. `{ "Business": { "Name": "My Bakery" } }`.

## Initial catalog (optional)

On startup the API can load ingredients and suppliers from a JSON file set in `Seed:CatalogFile`
(only while both tables are empty; no purchases are created). See
[`docs/seed-catalog.example.json`](docs/seed-catalog.example.json) for the format. Real business
data stays out of version control: in development the file is read from `docs/private/seed/catalog.json`.

## Tests

```bash
# Backend: needs PostgreSQL. Defaults to Host=localhost;Database=leavenops_test;Username=postgres;Password=postgres
# Override with LEAVENOPS_TEST_CONNECTION, e.g. using the compose database:
LEAVENOPS_TEST_CONNECTION="Host=localhost;Database=leavenops_test;Username=leavenops;Password=leavenops" dotnet test backend

# Frontend
cd frontend && npm test
```

The test database is dropped and recreated on every run.

## Migrations

```bash
cd backend
dotnet ef migrations add <Name> -p src/LeavenOps.Api -o Shared/Persistence/Migrations
```

Migrations are applied on startup when `Database:MigrateOnStartup` is true.

## Conventions

- Tables and columns in `snake_case`, plural table names, English names.
- Primary keys are UUID v7 (`Guid.CreateVersion7()`), never auto-increment integers exposed in URLs. Human-readable numbers (sale or purchase folios) are separate columns and never used for lookups through the API.
- Money and quantities are `decimal` in C# and `NUMERIC` in PostgreSQL. Never `float`/`double`.
- Confirmed operations are never edited or deleted; they are reversed with compensating records.
- The API returns error codes (`invalid_credentials`, `required`, ...); the frontend maps them to Spanish text.
- State-changing API calls must send the `X-LeavenOps-Client` header (CSRF defense in depth on top of SameSite cookies).

## License

Proprietary, all rights reserved. The code is public for viewing only; see [LICENSE](LICENSE).
