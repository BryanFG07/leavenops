# LeavenOps · Design proposal v0.3

Date: 2026-10-23 · Status: **original proposal, kept for reference**. Later designs (E1–E6) refine it and win where they differ.

**Changes in v0.3:** stack confirmed: React + TypeScript + Tailwind on the frontend, ASP.NET Core + EF Core on the backend, PostgreSQL and Docker (section 7).

**Changes in v0.2:** includes the owner's answers (start from scratch, two users, cash and bank transfer, low-cost hosting), drops the Excel importer (used as seed data instead), moves the cash close-out into the MVP and switches every technical name to English. Convention: **tables, columns and code in English; user interface in Spanish**.

Anything marked *assumed* or *pending* needed the owner's confirmation before its module was built.

**Roadmap since this proposal.** The stages were renumbered as the project advanced:

| Stage | Content | Status (2026-12-19) |
|---|---|---|
| E0–E4 | Foundation, catalogs and purchases, inventory, sales and cash register, expenses | Done |
| E5 | Bread produced and waste | Done |
| E6 | Recipes | Done |
| E8 | Dashboard, reports and export | Paused; comes before E7 |
| E7 | Sales for past days (admin only) | Pending |

Where this document says "E5 dashboard", read E8.

---

## 0. One-page summary

1. **The main risk is data, not technology**: without recipes or recorded production, ingredient stock never goes down. The MVP controls inventory with **periodic physical counts** (consumption by difference); automatic deduction through recipes comes in phase 2.
2. **Start from scratch.** The existing Excel file (initial purchases and expenses) is loaded once as reviewed **seed data**: ingredient catalog, suppliers, packages and latest prices. No importer is built. Those purchases create no stock: inventory starts with the initial physical count.
3. **Honest profit**: Sales, Purchases, Expenses and Cash flow are exact figures. Cost of goods sold and Profit only appear when there is a count at the start and at the end of the period; they are never calculated as Sales − Purchases.
4. **Stack (confirmed)**: React + TypeScript + Tailwind (SPA) and an ASP.NET Core API with EF Core, organized as a modular monolith, on PostgreSQL and Docker. Free local development; production on a VPS of about US$5–7 a month with off-site backups.
5. **MVP in 5 deliveries** (catalogs and purchases → inventory → sales with cash close-out → expenses → dashboard). Recipes, production and finished bread come later.
6. The sales screen is **designed for phones first**, because there is no device at the counter.

## 1. Confirmed, assumed and pending

| Topic | Confirmed | Assumed (to validate) | Pending |
|---|---|---|---|
| Business | Small neighborhood bakery in Mexico, already selling. Pays monthly rent and utilities (amounts are private). | A single point of sale. | Utility amounts. |
| Products | List of sweet bread, white bread, small cakes, yoyos and coffee, with reference prices. | Price per piece; same price per category today, editable per product. | Coffee sizes or variants. |
| Purchases | Excel file with one month of purchases from several suppliers (details are private). | — | Complete one unfinished row. |
| Expenses | "Other expenses" sheet: gas and the baker's daily pay (amounts are private). | One row recorded as baker's pay is really gas. | Confirm. |
| Inventory | No digital stock. The owner will do a physical count. | — | Exact count date. |
| Recipes | Not written down. | The baker knows them. | Real quantities and yields (phase 2). |
| Sales | Sales are not recorded today and there is no device at the counter. Recording **per product** is accepted. | A phone will be used. | — |
| Users | Two: the owner (administrator) and the cashier. | The cashier sees no costs or expenses. | — |
| Payments | Cash and bank transfer. No cards. | Mixed payments are rare. | — |
| Tax | — | The system does not issue electronic invoices (CFDI). | Tax regime, if a VAT breakdown is needed. |
| Infrastructure | No AWS account; low starting budget. The counter will use mobile data. | — | — |

## 2. Ambiguities, contradictions and missing requirements

### 2.1 Contradictions or gaps that affect the design

1. **Packaging appears both as a purchase and as an expense.** Recording it in both places would duplicate it in the results. Proposal: packaging used per piece (bags, coffee cups, napkins) is a **stockable supply** and is recorded as a purchase; the rest (garbage bags, cleaning supplies) is an **expense**. The rule lives in the catalog: each supply has `is_stockable` and each expense category has a type.
2. **Quantity received vs. quantity bought.** There is no separate receiving process. Proposal: a confirmed purchase is assumed to be received in full; if something arrived wrong, it is fixed with an inventory adjustment and a reason. An order → partial receipt flow stays out until there are suppliers that deliver.
3. **Ingredient inventory without recipes.** The brief asks production to deduct ingredients, but recipes do not exist yet and production is outside the MVP. Without an outgoing mechanism, stock would grow forever. Solution: periodic counts with a "consumption by difference" adjustment (section 5.3).
4. **Purchase history vs. stock.** *(Solved.)* Purchases from the Excel file are seed data with `is_historical = true` and create no inventory movements.
5. **Grouping purchases.** *(Solved.)* In the seed, rows are grouped by date and supplier into one purchase with several lines.
6. **Price per category vs. per product.** The brief gives prices per category (for example, one price for all sweet bread) but asks for a price per product. Proposal: price per product, with a "change the price of the whole category" action.
7. **Sales detail vs. speed at the counter.** Knowing what sells best needs the exact product; selling fast calls for tapping "Sweet bread ×6". *(Solved: per product.)*
8. **Finished bread.** The system must not simulate stock that nobody controls, but the owner also wants to know what happened to unsold pieces. Both fit if each product has a `tracks_stock` flag, off in the MVP.

### 2.2 Requirements missing from the brief

- **Cash close-out**: opening amount, withdrawals and the difference against the expected cash. *(Included in E3, because the cashier handles cash.)*
- **Owner withdrawals and contributions**: kept apart from expenses so profit is not distorted.
- **Mixed payments**: a customer may pay part in cash and part by transfer.
- **Recurring expenses**: rent and utilities repeat; a template avoids typing them every month.
- **No internet**: if the counter loses its connection, sales cannot be recorded. Decide whether that is tolerable (write on paper and enter later) or an offline mode is needed (more expensive).
- **Time zone**: America/Monterrey. Stored in UTC and shown in local time; the "business date" of sales and expenses is stored as a local date so daily reports do not shift.
- **Special orders**: not mentioned; out of scope unless they exist.

---

## 3. Decisions per module

| Module | Decision | Status |
|---|---|---|
| Catalog | Base units kg, L, piece; equivalences between dimensions only per supply and explicit | Recommended |
| Purchases | The line **amount** is captured; price per package and cost per kg are derived | Recommended |
| Purchases | Bulk products: capture the kg and the ticket amount | Recommended |
| Purchases | Excel file as seed data, no importer | **Decided** |
| Inventory | Initial count of the main ingredients | **Decided** |
| Inventory | Periodic counts: weekly for the main ingredients, monthly for the rest | Recommended |
| Inventory | Weighted average cost | Recommended |
| Sales | Recorded per product, phone-first screen | **Decided** |
| Sales | Methods: cash and transfer | **Decided** |
| Sales | Discount as an amount with a reason; full cancellation with a reason | Recommended |
| Sales | Daily cash close-out in E3 | Recommended |
| Expenses | Categories from the brief, plus gas, baker's pay, and the non-operating "owner withdrawal" and "contribution" | Recommended |
| Users | Roles `admin` and `cashier` | **Decided** |
| Infrastructure | Local with Docker during development; low-cost VPS in production | **Decided** (provider to be chosen) |
| Recipes (phase 2) | Per batch, with a yield in pieces | Recommended |
| Production (phase 2) | First produced vs. sold per day, with no stock carried over | Recommended (changed in E5) |

## 4. Scope

### 4.1 MVP

| # | Delivery | Includes | Immediate value |
|---|---|---|---|
| E1 | Catalogs + purchases | Units, ingredients, suppliers, frequent packages, purchase records, seed data | No more Excel; price history per ingredient |
| E2 | Inventory | Initial count, purchase entries, adjustments with a reason, waste, periodic counts, minimums and alerts, inventory value | Know what is in stock and what it is worth |
| E3 | Products + sales + cash register | Categories, products, price history, phone sales screen, cancellations, register opening and close-out, queries by day, product and method | Real income and cash control |
| E4 | Expenses | Typed categories, expenses, attachments, payment status, recurring templates | Know what it costs to operate |
| E5 | Dashboard + reports + export | Indicators with data quality, filterable reports, CSV/XLSX export | A view of the month |

### 4.2 Out of the MVP (in suggested order)

1. Versioned recipes, estimated cost per piece and margin per product.
2. Daily production with automatic ingredient deduction.
3. Finished product: leftovers, waste, giveaways, internal use.
4. Accounts payable and supplier installments.
5. Indirect costs (gas, electricity, labor) allocated per product.
6. Card payments, if a terminal is added.
7. Offline mode at the counter (if the connection becomes a real problem).

## 5. How costs, stock and results are calculated

### 5.1 Purchases

Each purchase line captures: supply, brand, package, **content per package** (`package_size`) with its unit, **number of packages** (`package_count`) and **amount** (`amount`).

```
base_quantity   = package_count × package_size × factor(unit → base unit of the supply)
package_price   = amount / package_count
unit_cost       = amount / base_quantity
```

Example: 2 sacks of flour of 25 kg → `base_quantity = 2 × 25 × 1 = 50 kg`. If the amount is $X, the cost is X/50 per kg. The purchase total is the sum of its line amounts; "price per package" and "price per kg" are **never** added separately, which would count the same money twice.

Validations:
- The content unit must be compatible with the base unit of the supply (flour in liters is rejected when the base is kg, unless that supply has an explicit equivalence).
- Quantities and amounts greater than zero.
- Warning (not an error) when the unit cost differs from the last price of that supply by more than a set percentage; it catches typos such as 250 instead of 25.

### 5.2 Stock

- Stock **is the sum of movements**: `stock(ingredient) = Σ inventory_movements.quantity` (entries positive, exits negative).
- For performance, a copy is kept in `ingredients.current_stock` and `ingredients.average_cost`, updated in the same transaction as the movement, with a command that recalculates it from scratch to verify it.
- Movements are **never edited or deleted**. A mistake is corrected with a reversal movement that points to the original.

### 5.3 Ingredient consumption in the MVP (without recipes)

Each physical count compares the counted quantity with what the system expects and creates an adjustment for the difference:

```
period_consumption = opening_stock + entries − recorded_waste − counted_stock
```

That difference is recorded as a `count_consumption` movement. Once recipes exist, production creates its own exits and the count difference shrinks to unexplained loss: a useful indicator of waste or badly captured recipes.

### 5.4 Valuation: weighted average cost

When a purchase comes in:

```
new_average_cost = (stock × average_cost + incoming_quantity × incoming_unit_cost)
                   / (stock + incoming_quantity)
```

Exits are valued at the average cost at that moment, and that cost **is stored in the movement**. A later change in the price of flour does not change past results.

Why average and not FIFO? FIFO needs cost layers per purchase, complicates reversals and adds no useful precision in a bakery that uses its flour within days. If stock goes negative (more was used than recorded), the average is not recalculated with that balance and the supply is flagged for review.

### 5.5 Recipe cost (phase 2)

```
batch_cost   = Σ (quantity_of_ingredient_i in base unit × current_average_cost_i)
piece_cost   = batch_cost / yield_pieces
gross_margin = (sale_price − piece_cost) / sale_price
```

- If any ingredient has no known cost, the result is marked **incomplete** and is not shown as final.
- Production stores the cost calculated at that moment (snapshot) and the recipe version used.
- Labor, gas, electricity and packaging are added later as **indirect costs**, apart from the direct ingredient cost.

### 5.6 Financial results

Each indicator is calculated independently and carries a quality label: **exact**, **estimated** or **not available**.

| Indicator | Calculation | Quality in the MVP |
|---|---|---|
| Net sales | Σ confirmed sales − cancelled, by business date | Exact |
| Collections | Σ sale payments by method | Exact |
| Purchases in the period | Σ confirmed purchase amounts by purchase date | Exact |
| Operating expenses | Σ expenses in operating categories by expense date (accrual) | Exact for what was captured |
| Cost of goods sold (COGS) | Opening inventory value + purchases − closing inventory value | Only with a count at the start and at the end; otherwise **not available** |
| Gross profit | Net sales − COGS | Same as COGS |
| Estimated operating profit | Gross profit − operating expenses | Estimated |
| Cash flow | Collections − purchase payments − expense payments (by payment date); contributions and withdrawals are shown apart | Exact for what was captured |

Sales − Purchases is **never** presented as profit.

### 5.7 Money and decimals

- Amounts: `NUMERIC(12,2)`. Unit costs: `NUMERIC(18,6)`. Quantities: `NUMERIC(16,6)`.
- C# calculations use `decimal` (exact in base 10), never `double`/`float`. On the frontend, amounts travel as strings and are shown formatted; the calculations that count run on the backend.
- Rounding to cents happens only when amounts are stored, half up.

---

## 6. Data model

Conventions: English names, `snake_case`, plural tables; **UUID v7** keys (`Guid.CreateVersion7()`, type `uuid`), never auto-increment integers exposed in URLs; readable numbers (sale 000123) are separate columns that are not used for API lookups; `created_at/updated_at`; `user_id` on every operation; `status` on documents (`draft`, `confirmed`, `cancelled`). Confirmed documents are not edited: they are cancelled with a reason and a reversal. Enum values are stored in English and translated in the interface.

### 6.1 General diagram

```
suppliers ─┐
           ├─< purchases ─< purchase_items >── ingredients ─< inventory_movements
units ─────┼──────────────────────────────────────┘  │              ▲
           └─< packages >─────────────────────────────┤              │
                                                       └─< stock_count_items >─ stock_counts

product_categories ─< products ─< product_prices
                         │
sales ─< sale_items ─────┘            cash_sessions ─< sales
  └─< sale_payments                   cash_sessions ─< cash_movements

expense_categories ─< expenses ─< attachments
recurring_expenses ─┘
users, audit_logs

(phase 2) recipes ─< recipe_items ; production_batches ──> inventory_movements ; product_movements
```

### 6.2 MVP tables

**Catalogs and units**

| Table | Key fields | Notes |
|---|---|---|
| `units` | code (kg, g, l, ml, pc), dimension (mass, volume, count), factor_to_base | Conversions only within the same dimension. Seed data. |
| `ingredients` | name, category (ingredient, packaging, coffee, other), base_unit_id, is_stockable, min_stock, is_active, current_stock*, average_cost* | *Derived and recalculable. Unique name ignoring case and accents. |
| `ingredient_conversions` | ingredient_id, from_unit_id, from_quantity, base_quantity | E.g. 1 egg = 0.060 kg, **only if the owner defines it**. |
| `suppliers` | name, type (store, wholesaler, market), phone, notes, is_active | |
| `packages` | ingredient_id, supplier_id?, brand, name ("Sack 25 kg", "Piping bag 1 kg"), size, unit_id, is_bulk, last_price | Capture shortcut. `is_bulk` for loose product. |

**Purchases**

| Table | Key fields | Notes |
|---|---|---|
| `purchases` | purchased_on, supplier_id, payment_method (cash, transfer), payment_status (paid, pending, partial), amount_paid, total, status, is_historical, notes, user_id | `is_historical = true` → creates no inventory movements (initial seed). |
| `purchase_items` | purchase_id, ingredient_id, package_id?, brand, package_name, package_size, unit_id, package_count, amount, package_price, base_quantity, unit_cost | The last three are calculated on the backend. |

**Inventory**

| Table | Key fields | Notes |
|---|---|---|
| `inventory_movements` | ingredient_id, occurred_at, type, quantity (signed, base unit), unit_cost, total_cost, source_type, source_id, reason, reverses_id, user_id | Types: `opening`, `purchase`, `adjustment`, `count_consumption`, `waste`, `expiry`, `production_consumption` (phase 2), `reversal`. Insert-only. Unique index (source_type, source_id, ingredient_id, type) so one operation never deducts twice. |
| `stock_counts` | counted_on, type (opening, periodic), status, user_id | Creates the adjustments when confirmed. |
| `stock_count_items` | stock_count_id, ingredient_id, expected_quantity, counted_quantity, difference, unit_cost | `expected_quantity` is frozen when the count starts. |

**Products, sales and cash register**

| Table | Key fields | Notes |
|---|---|---|
| `product_categories` | name, sort_order, is_active | Sweet bread, white bread, small cakes, coffee… |
| `products` | name, category_id, current_price, sale_unit (piece, package, cup), tracks_stock (false in the MVP), is_active, sort_order | Deactivated, never deleted. |
| `product_prices` | product_id, price, effective_from, user_id | Price change history. |
| `cash_sessions` | opened_at, opened_by, opening_amount, closed_at, closed_by, expected_cash, counted_cash, difference, notes, status | Register opening and close-out. |
| `cash_movements` | cash_session_id, type (withdrawal, deposit), amount, reason, user_id | Cash in or out other than sales. |
| `sales` | number, sold_at, business_date, cash_session_id, subtotal, discount, discount_reason, total, status, cancelled_at, cancel_reason, idempotency_key, user_id | Unique `idempotency_key` (UUID generated in the browser): a double tap does not duplicate the sale. |
| `sale_items` | sale_id, product_id, product_name, quantity, unit_price, amount, estimated_unit_cost (nullable) | Stores the name and price charged. |
| `sale_payments` | sale_id, method (cash, transfer), amount, received, change | Allows mixed payments without a redesign. |

**Expenses and cross-cutting**

| Table | Key fields | Notes |
|---|---|---|
| `expense_categories` | name, type (operating, non_operating), is_active | Non-operating: owner withdrawal, contribution, transfer between accounts. |
| `expenses` | incurred_on, category_id, description, amount, payment_method, payment_status, paid_on, payee, supplier_id?, notes, status, recurring_expense_id? | |
| `recurring_expenses` | category_id, description, suggested_amount, day_of_month, is_active | "Rent" (with its suggested amount) is proposed every month; the owner confirms it. |
| `attachments` | attachable_type, attachable_id, path, original_name, size, mime_type | Expense receipts and tickets. |
| `users` | name, email, password, role (admin, cashier), is_active | Simple role; can move to finer permissions. |
| `audit_logs` | user_id, action, auditable_type, auditable_id, old_values, new_values, ip_address, created_at | Price changes, cancellations, adjustments, close-outs. |

### 6.3 Phase 2 tables (designed not to break the MVP)

- `recipes` (product_id, version, yield_pieces, effective_from, status, notes) and `recipe_items` (recipe_id, ingredient_id, quantity, unit_id). A recipe used in production is not edited: the next version is created.
- `production_batches` (produced_on, product_id, recipe_id, batches, expected_pieces, good_pieces, defective_pieces, ingredients_cost, cost_per_piece, status). Confirming one creates the `production_consumption` movements in the same transaction.
- `product_movements` (product_id, occurred_at, type: production, sale, waste, giveaway, internal_use, leftover, adjustment; quantity; source) to balance "made 100, sold 85, wasted 5, where are the other 10?".

## 7. Architecture

### 7.1 Confirmed stack

| Piece | Choice | Why |
|---|---|---|
| Frontend | React + TypeScript with Vite, React Router and TanStack Query | In-demand stack; light SPA for mobile data. |
| Styles | Tailwind CSS with its own palette (cream, coffee, black), mobile-first | Sales happen on a phone. |
| Backend | ASP.NET Core Web API (.NET 10 LTS) with **controllers** | Native `decimal`, strict typing, in demand. |
| Data access | Entity Framework Core + Npgsql, `snake_case` names (EFCore.NamingConventions) | Migrations, transactions and explicit constraints. |
| Validation | DTOs + FluentValidation (or DataAnnotations for simple cases) | The backend is the authority. |
| Authentication | ASP.NET Core HttpOnly cookie with roles `admin` and `cashier`; passwords with the ASP.NET Identity `PasswordHasher`; login attempt limit | Same domain for API and SPA: no tokens in the browser. |
| Database | PostgreSQL 16+ | Exact NUMERIC, CHECK, partial indexes, transactional migrations. |
| Tests | xUnit + `WebApplicationFactory` against real PostgreSQL | Money calculations are tested against the real database. |
| Excel | ClosedXML or similar | XLSX/CSV export. |
| Language | Code and database in English; interface text in Spanish | Project convention. |
| Infrastructure | Docker Compose: `db` (postgres), `api` (.NET), `web` (nginx with the SPA and the `/api` proxy) | Same environment in development and production. |
| Hosting | Development: local computer, $0. Production: a small VPS, about US$5–7 a month | Low budget. |
| Backups | Daily encrypted `pg_dump` to off-site storage with a free tier; 30 days of retention + monthly for 12 months; **monthly restore test** | An untested backup is not a backup. |

### 7.2 Code organization (modular monolith)

```
leavenops/
  backend/
    src/LeavenOps.Api/
      Modules/
        Auth/          (users, login, roles)
        Catalog/       (ingredients, units, suppliers, packages)
        Purchasing/    (purchases)
        Inventory/     (movements, stock counts, valuation)
        Sales/         (products, prices, sales, payments, cash sessions)
        Expenses/
        Reporting/     (read-only queries, dashboard, exports)
        Production/    (phase 2)
      Shared/          (Money, Quantity, UnitConverter, Audit, persistence)
    tests/LeavenOps.Api.Tests/
  frontend/            (React + TS + Tailwind)
  docs/
  docker-compose.yml
```

Rules:
- Every operation that changes money or inventory is an explicit use case (`ConfirmPurchase`, `RecordSale`, `CancelSale`, `ConfirmStockCount`, `CloseCashSession`) that runs inside a database transaction and locks the affected rows.
- **Only** the inventory service inserts into `inventory_movements`.
- Controllers only validate and call use cases. The frontend validates too, but the backend is the authority.
- Reports use separate read-only queries (`AsNoTracking`).
- If a module grows, it can move to its own project in the solution without changing the database.

### 7.3 Security

HttpOnly, Secure and SameSite=Strict cookie; passwords hashed with ASP.NET Identity; login attempt limit; HTTPS required in production; role authorization on every endpoint; CSRF protection through SameSite plus a custom header on state-changing requests; attachments kept outside the public folder and served with authorization. The `cashier` role records sales, opens and closes the register and sees only the sales of the day; it does not see costs, margins, expenses or reports.

## 8. Stages

```
E0 Foundation ──> E1 Catalogs + Purchases ──> E2 Inventory ──┐
            └──> E3 Products + Sales + Register ──────────────┼──> E5 Dashboard and reports
            └──> E4 Expenses ─────────────────────────────────┘
                             E2 + E3 ──> P2 Recipes ──> P3 Production ──> P4 Finished bread
```

| Stage | Content | Depends on | Done when |
|---|---|---|---|
| E0 | Repository structure, Docker Compose, .NET API with EF Core and PostgreSQL, users with roles and login, React SPA with login and the visual identity, automated tests | — | Login works locally with both roles; tests pass |
| E1 | Units, ingredients, suppliers, packages, purchases, corrected seed data | E0 | Initial purchases loaded; totals match the Excel file, minus corrections |
| E2 | Initial count, purchase entries, adjustments, waste, periodic counts, minimums, inventory value | E1 + the physical count | Stock = sum of movements; a count creates correct adjustments |
| E3 | Categories, products, prices, sales screen, register, cancellation, queries | E0 | A 5-product sale in under 15 seconds on a phone; the close-out balances |
| E4 | Expenses, categories, templates, attachments | E0 | Monthly rent recorded from a template in two taps |
| E5 | Dashboard with data quality, reports, export; deployment with backups | E1–E4 | Dashboard figures match the reports; a backup restored successfully |

## 9. Design risks

| Risk | Consequence | Mitigation |
|---|---|---|
| Importing history as stock | Inventory inflated with flour already used | Historical purchases without movements; stock only from the initial count |
| Inventory without exits (no recipes) | Stock that only grows; useless alerts | Periodic counts with consumption by difference |
| Double deduction when retrying a production or purchase | Negative or false stock | Unique index per source on movements; idempotent actions; transactions |
| Double click on "Charge" | Duplicate sale | Idempotency key per sale |
| Loading the seed twice | Duplicate purchases | Idempotent seeder (checks before inserting) |
| Packaging as both purchase and expense | Duplicate costs | Catalog rule: stockable = purchase; the rest = expense |
| Using `float`/`double` | Lost cents or mismatches | `NUMERIC` in the database, `decimal` in C#, rounding tests |
| Converting incompatible units | "1 liter of flour" turned into kg with no basis | Conversion only within a dimension; explicit equivalences per supply |
| Editing or deleting confirmed operations | Unreliable history | Immutable documents; cancellation with reversal and audit trail |
| A price change affecting the past | Altered historical reports | Price, name and cost copied into every detail row |
| UTC dates without a business date | A 7 pm sale shows up the next day | Local `business_date` apart from `sold_at` in UTC |
| Sales − Purchases shown as "profit" | Decisions based on misleading figures | Separate indicators with a quality label |
| Negative stock | Corrupt average cost | Allow with a warning, do not recalculate the average on a negative balance, flag for counting |
| Slow capture at the counter | People stop using the system and data becomes incomplete | Phone-first sales screen; speed tests with the cashier |
| Undetected cash shortages | Losses nobody sees | Daily close-out with the difference recorded |
| No tested backups | Total loss | Automatic off-site backup and a monthly restore test |
| Growing scope | The MVP never ends | Short deliveries with a definition of done |

---

## 10. Proposed tests

**Unit (pure calculations)**
- Unit conversion: kg↔g, L↔ml; kg↔L rejected without an equivalence; equivalence per supply.
- Purchase line: 2 × 25 kg → 50 kg and the right cost per kg; amount rounding; zero or negative values rejected.
- Weighted average cost: a sequence of purchases and exits with a known result; zero stock; negative stock.
- Recipe cost (phase 2): an ingredient without cost → result marked incomplete.
- Sale totals: subtotal, discount, mixed payments, change.

**Integration (real Postgres)**
- Confirm a purchase → correct movements and updated average cost.
- Cancel a purchase → a reversal that leaves stock and cost as before.
- Historical purchase (seed) → no inventory movements.
- Close-out: opening amount + cash sales − withdrawals = expected cash; difference recorded.
- Count: system 10 kg, counted 7 kg → −3 kg adjustment valued at the average cost.
- A sale sent twice with the same idempotency key → one sale.
- Cancel a sale → excluded from net sales, visible in the cancellations report.
- Price change → earlier sales keep the price charged.
- Invariant: for every supply, `ingredients.current_stock == Σ inventory_movements.quantity` (test and production check).

**Seed data**
- Initial purchases add up to the Excel total once corrections are applied.
- Running the seed twice does not duplicate records.

**Reports**
- Period without a closing count → COGS and profit "not available".
- Non-operating expenses excluded from profit and shown apart in cash flow.
- A sale at 11:30 pm Monterrey time → counts on that day.

**Full flow (E2E)**: initial count → purchase → sale → expense → the dashboard balances.

**Permissions**: the `cashier` role cannot reach costs, expenses, adjustments or reports.

---

## 11. Questions

Answered on 2026-10-23:
1. Excel file: it is all there is; used as seed data, starting from scratch.
2. Initial count: the owner does it, using a private template.
3. Sales: not recorded today and no device; they will be recorded per product.
4. Users: the owner and the cashier.
5. Payments: cash and transfer.
6. Hosting: no AWS, low budget.
7. Counter connection: mobile data. The sales screen must be light (small initial load, few requests per sale) and tolerate retries without duplicating sales.

Pending at the time (they did not block E0 or E1): coffee sizes and prices, whether cups and lids are stocked, how one gas expense is classified, and whether a fixed opening amount is used. E3 and E4 answered the ones that mattered.
