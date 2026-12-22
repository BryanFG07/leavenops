# E5 · Bread produced and waste

> Status: **approved** (2026-12-15), implemented. Replaces the original E5 (dashboard), which is now E8.
> Business data in the examples is illustrative, not real.

## 1. Goal

Know how much bread was produced each day, how much was sold, how much was lost and how much is left to sell.

## 2. Scope

Includes:

- Marking which products keep stock (bread yes; coffee and prepared drinks no).
- Recording the day's production per product (pieces).
- Recording finished bread waste with a reason.
- Available stock per product, carried over from day to day until it is marked as waste.
- Automatic deduction on a sale and return when a sale is cancelled.
- Notice on the sales screen when a product is at 0 or below (the sale is not blocked).
- Daily query: produced, sold, waste and available per product.

Outside E5:

- Recipes and automatic ingredient deduction ([E6](e6-recipes.md)).
- The real cost of bread (needs recipes). Waste is shown in pieces and at its sale price, only as a reference.
- Sales for past days (E7), dashboard and profit (E8).

## 3. Decisions

All confirmed on 2026-12-15.

| # | Decision |
|---|---|
| P1 | With stock at 0 or below, the sales screen **warns but allows the sale**. |
| P2 | Admin and cashier record production and waste. |
| P3 | The cashier reverses only what they recorded the same day; the admin reverses any production or waste. |
| P4 | Waste reasons: stale · burnt or badly made · gift or courtesy · internal use · other (note required). |
| P5 | If more is sold than recorded, the available stock goes negative and is shown in red. |
| P6 | "Lleva existencia" (keeps stock) checkbox on each product. |
| P7 | Unsold bread **stays available** the next day, at the same price, until it is marked as waste. This changes the original recommendation ("produced vs. sold per day, with no stock carried over"). |

## 4. Data model

### `products` (change)

| Column | Type | Notes |
|---|---|---|
| `tracks_stock` | boolean | Default `false`. Only marked products keep stock. |
| `current_stock` | integer | Cached sum of movements. Default 0. |

### `product_movements` (insert-only)

| Column | Type | Notes |
|---|---|---|
| `id` | uuid v7 | |
| `product_id` | uuid | FK `products` |
| `business_date` | date | Business day (America/Monterrey) |
| `type` | text | `production`, `sale`, `sale_cancel`, `waste`, `reversal` |
| `quantity` | integer | Signed: production and cancellation add; sale and waste subtract |
| `waste_reason` | text null | Waste only (P4) |
| `notes` | text null | Optional |
| `unit_price` | numeric(12,2) null | Sale price in force when the waste was recorded (historical reference) |
| `sale_id` | uuid null | On `sale` and `sale_cancel` |
| `reverses_id` | uuid null | On `reversal`: the movement it corrects |
| `created_by_id`, `created_at` | | Who and when |

Invariant: `products.current_stock = Σ product_movements.quantity` for every product (as with ingredients, with its own check).

## 5. Rules

1. **Production**: a whole quantity > 0 per product. It can be recorded several times a day (a morning and an afternoon batch); they add up.
2. **Sale**: confirming a sale creates a `sale` movement for each line of a product with `tracks_stock`, in the same transaction. It is never blocked by stock (P1).
3. **Sale cancellation**: creates `sale_cancel` with the same pieces, in the same transaction.
4. **Waste**: a whole quantity > 0, required reason (P4), optional note. Stores the sale price in force.
5. **Corrections**: nothing is deleted or edited. A wrong production or waste is reversed with a `reversal` movement (P3). A sale is only corrected by cancelling it.
6. **Available** = sum of movements. It carries over to the next day by itself.
7. **Turning `tracks_stock` on or off**: when turned on, the product starts at 0 and the first production fills it. When turned off, it is no longer shown or deducted; its movements are kept.
8. Sales recorded **before** `tracks_stock` was turned on are not deducted retroactively.

## 6. Permissions

| Action | Admin | Cashier |
|---|---|---|
| Record production | Yes | Yes (P2) |
| Record waste | Yes | Yes (P2) |
| Reverse production or waste | Yes | P3 |
| See stock and the daily query | Yes | Yes |
| Mark products as keeping stock | Yes | No |

## 7. API

| Method | Route | Use |
|---|---|---|
| GET | `/api/product-stock` | Current stock per product with `tracks_stock` |
| POST | `/api/product-movements/production` | Day's production: list of `{productId, quantity}` with an idempotency key |
| POST | `/api/product-movements/waste` | Waste: `{productId, quantity, reason, notes}` with an idempotency key |
| POST | `/api/product-movements/{id}/reverse` | Reverses a production or waste |
| GET | `/api/product-movements?date=` | Movements of the day |
| GET | `/api/product-stock/daily?date=` | Per product: produced, sold, waste, available |

Errors are codes; the frontend translates them into Spanish.

## 8. Screens (designed for phones)

- **Ventas → Producción**: products that keep stock with a pieces field each, and a single save button. Below, what was recorded today, with the option to reverse it.
- **Ventas → Producción → Merma**: product, pieces, reason (buttons) and note.
- **Bread stock**: per product, available now and today's figures (produced, sold, waste). Negative values in red, with a hint to check the recorded production.
- **Vender**: each product with stock shows how many are left; at 0 or below it turns amber and adding it shows a notice, but it is added.
- **Productos**: "Lleva existencia" checkbox (admin only).

## 9. Relationship with other modules

- **Sales (E3)**: confirming and cancelling a sale create their movements in the same transaction.
- **Ingredient inventory (E2)**: unchanged in E5.
- **Recipes (E6)**: producing a product with a recipe deducts its ingredients.
- **Dashboard (E8)**: will use produced, sold and waste per day.

## 10. Automated tests

- Production adds; a sale subtracts; a cancellation returns; waste subtracts with a reason and the price in force.
- Selling with stock at 0 works and leaves the available stock negative (P5).
- Reversing a production or waste creates the opposite movement; it cannot be reversed twice.
- Products without `tracks_stock` create no movements.
- Invariant `current_stock = Σ movements`.
- Admin and cashier permissions.
- Frontend: record production, record waste, notice on the sales screen, daily query.

## 11. Technical details decided during implementation

- Production and waste are always recorded with today's date; past days come with E7.
- Both carry an idempotency key: resending the same request does not duplicate pieces.
- A production or waste is reversed once, with an optional note. Sales are not reversed here: they are cancelled.
- Cancelling a sale returns exactly the pieces that sale deducted (if stock tracking was turned off later, no movements are invented). The return counts on the day of the cancellation.
- Waste can be recorded for an inactive product that still has pieces; production only for active products.
- Turning stock tracking off keeps the movements; turning it back on continues from the previous balance.
- The daily query shows the stock available at the end of that day (sum of movements up to that date).
- A reversal or cancellation counts on the day it is made, not on the original day. A day may therefore show negative "produced" or "sold" figures when something from an earlier day was corrected; the available stock is always right.
- The query for a past day lists the products that keep stock today.
- As with ingredients, `GET /api/product-stock/verify` (admin only) recalculates the stock from the movements and reports differences.
- A sale first locks all its products, in order, and then saves; a simultaneous sale and production do not block each other.
