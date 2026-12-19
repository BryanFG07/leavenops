# E2 · Inventory

Date: 2026-11-04 · Status: **approved** (decisions D9–D17 confirmed on 2026-11-15), implemented. The decisions are explained in [decisions-e1-e2.md](decisions-e1-e2.md).

Based on [design-proposal.md](design-proposal.md) (sections 5.2–5.4, 6.2 and 10) and section 9 of [e1-catalogs-purchases.md](e1-catalogs-purchases.md).

---

## 1. Goal

Know how much there is of each ingredient and what it is worth, without inventing data: stock **starts with the initial physical count** and from then on only changes through traceable movements (purchases, waste, adjustments and counts).

## 2. Scope

**Includes**
- Insert-only inventory movements, reversed with a compensating movement.
- Initial count (once) and periodic counts that record consumption by difference.
- Automatic entries for purchases **after** the initial count, and their reversal when the purchase is cancelled.
- Waste and manual adjustments with a reason.
- Weighted average cost per ingredient and inventory value.
- Stock screen with minimum and negative stock alerts.

**Does not include**
- Recipes, production and consumption by recipe (added in [E6](e6-recipes.md)).
- Finished bread (added in [E5](e5-production-waste.md)).
- Equivalences between dimensions (1 egg = 60 g).

## 3. Rules

### 3.1 Stock = sum of movements

```
stock(ingredient) = Σ inventory_movements.quantity      (entries +, exits −, in base unit)
```

`ingredients.current_stock` and `ingredients.average_cost` are derived copies, updated in the same transaction as each movement. A verification endpoint recalculates everything from the movements and reports differences.

Movements are **never edited or deleted**. A mistake is corrected with a `reversal` movement that points to the original (`reverses_id`) and has the opposite quantity and value. A movement can be reversed only once.

### 3.2 Movement types

| Type | Sign | Source | Unit cost |
|---|---|---|---|
| `opening` | + | Initial count | Cost of the last purchase dated on or before the count; if none, "no cost" |
| `purchase` | + | Line of a confirmed purchase after the initial count | Unit cost of the line |
| `count_consumption` | − | Periodic count: less was counted than expected | Current average cost |
| `count_surplus` | + | Periodic count: more was counted than expected | Current average cost |
| `waste` | − | Waste recorded by hand (burnt, spoiled) | Current average cost |
| `adjustment` | ± | Manual adjustment with a reason | Current average cost |
| `reversal` | opposite of the original | Reversal of any movement | That of the original movement |

A unique index per source (`source_type`, `source_id`, `type`) prevents a purchase or count from creating its movement twice. The initial count and the purchase entries or reversals are serialized with the same lock, so a purchase saved or cancelled while the count is being saved enters (or leaves) exactly once.

### 3.3 Initial count

- Captured once: count date and counted quantity of each stockable ingredient. Any not captured stay at 0.
- Purchases dated **on or before** the count create **no** entry: they are already included in what was counted (D9, assumes counting at the end of the day).
- Purchases dated **after** it create their entry. If they were captured before the count was confirmed, their entries are created on confirmation.
- The initial cost of each ingredient is that of its last purchase dated on or before the count (never a later one, which already enters as a purchase). If there is none, it shows "no cost" until its first purchase (D10).

### 3.4 Periodic counts

- Only after the initial count and always dated today: they compare against the stock at that moment, so a backdated count would treat later purchases as consumption. Pending purchases should be captured before counting.
- Only the captured ingredients are counted; a full count is not required.
- For each one: `expected = stock when saving`, `difference = counted − expected`.
- Negative difference → `count_consumption` (used or lost without a record). Positive → `count_surplus`.

### 3.5 Weighted average cost

When goods come in (`opening`, `purchase`):

```
new_average = (stock × average + quantity × entry_cost) / (stock + quantity)
```

- If the previous stock is 0 or negative, the new average is the entry cost.
- Exits and adjustments are valued at the current average, and that cost **is stored in the movement**: a later change in the price of flour does not alter the past.
- Reversing an entry removes its value: `(stock × average − quantity × cost) / (stock − quantity)` when positive stock remains and the result is above 0; otherwise the average does not change.
- Reversing waste or an adjustment of an ingredient with no cost does not invent one.
- Movements are processed in the order they are recorded, not by ticket date (D13).

### 3.6 Negative stock

Allowed with a warning (more was used than recorded): while stock is negative, the ingredient shows **"revisar"** (review). The average is not recalculated on a negative balance.

An ingredient with stock cannot stop being stockable: its stock is first taken to zero with a count or adjustment.

### 3.7 Cancelling a purchase

If the purchase had created entries, cancelling it creates their reversals in the same transaction. If it had not (before the initial count, or no count yet), inventory does not change.

## 4. Data model

### `inventory_movements` (insert-only)

| Column | Type | Notes |
|---|---|---|
| ingredient_id | uuid → ingredients | |
| occurred_on | date | Business date (Monterrey). |
| type | text | See 3.2. |
| quantity | numeric(16,6) | Signed, in base unit. Never 0. |
| unit_cost | numeric(18,6) | Cost applied per base unit. |
| total_cost | numeric(14,2) | `quantity × unit_cost`, signed. |
| source_type, source_id | text, uuid | `purchase_item`, `stock_count_item`, `manual`. |
| reverses_id | uuid → inventory_movements, unique | Only on reversals. |
| reason | text | Required for waste, adjustments and manual reversals. |
| created_by | uuid → users | |

### `ingredients` (new derived columns)

`current_stock numeric(16,6)`, `average_cost numeric(18,6)`. "Review" is calculated (`current_stock < 0`), not stored.

### `stock_counts` / `stock_count_items`

`stock_counts`: counted_on, type (`opening`, `periodic`), notes, created_by, created_at. Only one `opening`.

`stock_count_items`: stock_count_id, ingredient_id, expected_quantity, counted_quantity, difference, unit_cost.

A count is saved already confirmed, in one step (D11). The draft lives on the phone, as with purchases.

## 5. API (admin only)

| Method and route | What it does |
|---|---|
| `GET /api/inventory` | Stock, average, value, minimum and alerts per ingredient; total value |
| `GET /api/inventory/{ingredientId}/movements` | Ingredient movements, newest first |
| `POST /api/inventory/movements` | Waste or manual adjustment with a reason |
| `POST /api/inventory/movements/{id}/reverse` | Reverses a manual movement, with a reason |
| `GET /api/inventory/counts` | Recorded counts |
| `GET /api/inventory/counts/{id}` | Count detail |
| `POST /api/inventory/counts` | Records a count (initial or periodic) |
| `GET /api/inventory/verify` | Compares the derived copies with the sum of movements |

## 6. Screens

**Inventario** menu (tabs Existencias · Conteos):
- **Stock:** searchable list; each ingredient shows stock, average cost, value and alerts (below minimum, review, no cost). Total value at the top. Without an initial count, a large notice with the **"Capturar conteo inicial"** button.
- **Detail:** ingredient movements and buttons to record waste and adjust.
- **Count:** stockable ingredients with one field each; shows the expected quantity (periodic counts) and the difference instantly. The draft is kept on the phone.

## 7. Tests

- Weighted average: a sequence of entries and exits with a known result; zero stock; negative stock.
- Initial count: creates `opening`; earlier purchases without entry; later purchases already captured get their entry on confirmation; new later purchases create their entry.
- Periodic count: system 10 kg, counted 7 kg → `count_consumption` of −3 kg valued at the average.
- Cancel a purchase with an entry → reversal; stock and average as before.
- Waste and adjustment with a reason; single reversal.
- Invariant: `current_stock == Σ quantity` for every ingredient.
- The cashier gets 403 on all of E2.
