# Architecture

A short map of how LeavenOps is built and why. Details live in the design document of each module (listed at the end).

## Overview

```
Browser (phone or computer)
   │  same origin, session cookie
   ▼
web    nginx: serves the React app and forwards /api
   ▼
api    ASP.NET Core: validation, business rules, permissions
   ▼
db     PostgreSQL: data and last-resort constraints
```

It is a **modular monolith**: one API, one database, one folder per business module. The system serves one small business with very few users, so separate services would add cost and no benefit.

| Layer | Tech |
|---|---|
| Frontend | React + TypeScript, Vite, Tailwind CSS, React Router, TanStack Query |
| Backend | ASP.NET Core (.NET 10), EF Core + Npgsql |
| Database | PostgreSQL 16 |
| Runtime | Docker Compose |

## Modules

Under `backend/src/LeavenOps.Api/Modules/`:

| Module | Responsibility |
|---|---|
| `Auth` | Users, login, roles (`admin`, `cashier`) |
| `Business` | Public business name, from configuration |
| `Catalog` | Units, ingredients, suppliers, packages |
| `Purchasing` | Purchases, cancellations, price history |
| `Inventory` | Ingredient movements, counts, average cost |
| `Sales` | Products, prices, cash register, sales, sales reports |
| `Expenses` | People, categories, expenses, payments, recurring templates |
| `Production` | Bread produced, waste, finished product stock |
| `Recipes` | Versioned recipes, cost and margin |
| `Attachments` | Receipts for expenses and purchases |
| `Health` | Health check |

Cross-cutting code (persistence, HTTP, text, time) is in `Shared/`. The frontend mirrors the modules under `frontend/src/`.

## Stock is a sum of movements

Stock is never typed in or overwritten. Every change is a row in an insert-only table, and stock is their sum:

| | Ingredients | Finished products |
|---|---|---|
| Table | `inventory_movements` | `product_movements` |
| Goes up | Initial count, purchase, count surplus | Production, cancelled sale |
| Goes down | Waste, count consumption, production with a recipe | Sale, waste |
| Correction | Reversal pointing to the original | Reversal pointing to the original |

- `current_stock` and `average_cost` are cached copies, updated in the same transaction as the movement. Verification endpoints recompute them from the movements and report any difference.
- Ingredient stock starts with the initial physical count. Earlier purchases only feed the price history.
- Ingredients are valued at weighted average cost, and each exit stores the cost it left with.
- Selling bread lowers bread stock, never ingredients. Ingredients go down when bread **with a recipe** is produced.
- Negative stock is allowed with a warning: blocking a sale or a production would only push the record out of the system.

## Key decisions

| Decision | Why |
|---|---|
| Confirmed operations are never edited or deleted; they are cancelled or reversed | Reliable history and traceable corrections |
| Each operation copies the name, price and cost of the moment | Later changes do not alter the past |
| The backend recalculates every total | The browser is not trusted with money |
| Idempotency keys on sales, purchases, expenses, production and waste | A double tap or a retry over mobile data does not duplicate records |
| `decimal` in C#, `NUMERIC` in PostgreSQL | Exact money and quantities |
| UUID v7 keys; readable numbers (`V-000001`) are separate columns | URLs cannot be enumerated |
| Local business date stored apart from the UTC time | A late-night sale counts on the right day |
| HttpOnly session cookie, SameSite, custom header on writes | No tokens in the browser; CSRF protection |
| The API returns error codes; the frontend translates them | One place for interface texts |
| Code in English, interface in Spanish | The users speak Spanish |
| The business name is configuration | The code stays generic |

## Where it runs

- **Development**: PostgreSQL in Docker, API and web on the host. See the [stack guide](stack-guide.md).
- **One local computer**: the app runs in Docker, reachable only at `localhost`. The data lives either in a native Windows PostgreSQL listening on localhost only, with receipts in a normal folder (a Docker reset loses no data), or inside Docker. See the [installation guide](local-installation.md).
- **Internet server**: `docker-compose.prod.yml` and `ops/backup.sh` are prepared for later. They have not been tested end to end.

## Design documents

| Document | Content |
|---|---|
| [design-proposal.md](design-proposal.md) | Original overall design and roadmap |
| [e1-catalogs-purchases.md](e1-catalogs-purchases.md) | Catalogs and purchases |
| [e2-inventory.md](e2-inventory.md) | Ingredient inventory |
| [e3-sales-cash-register.md](e3-sales-cash-register.md) | Products, sales and cash register |
| [e4-expenses.md](e4-expenses.md) | Expenses |
| [e5-production-waste.md](e5-production-waste.md) | Bread produced and waste |
| [e6-recipes.md](e6-recipes.md) | Recipes |
| [decisions-e1-e2.md](decisions-e1-e2.md), [decisions-e3.md](decisions-e3.md) | Decisions log |
