# E1 · Catalogs and purchases

Date: 2026-10-25 · Status: **approved** (2026-11-04), implemented

---

## 1. Goal

Replace the purchases spreadsheet from day one. Each ticket is recorded on a phone or computer, and the system works out the total quantity and the cost per kg, L or piece. It also keeps the price history of every ingredient.

## 2. Scope

**Includes**
- Units of measure: kg, g, L, ml, piece.
- Catalog of ingredients and supplies.
- Supplier catalog.
- Frequent packages ("Sack 25 kg", "Piping bag 1 kg") for faster capture.
- Purchases with several lines per ticket.
- Purchase cancellation with a reason.
- Purchase list, filters and detail.
- Price history per ingredient.

**Does not include**
- Stock and inventory: **E2**. In E1 purchases are saved but add no stock yet (see section 9).
- Supplier installments and accounts payable: a later phase.
- Photo of the ticket: E4, together with expenses, because they share the mechanism.
- Equivalences between dimensions (for example, 1 egg = 60 g).

## 3. Confirmed decisions

| Topic | Decision |
|---|---|
| Spreadsheet data | **Purchases are not migrated.** Clean start. |
| Initial catalog | Fixed units. Ingredients and suppliers: see P1. |
| Same product, several brands | One ingredient with several brands (Brand A, Brand B). |
| IDs | UUID v7. Purchases also have a readable number: `C-000001`. |
| Permissions | All of E1 is **admin only**. The cashier sees no purchases or costs. |

---

## 4. Data model

Every table has `id uuid`, `created_at` and `updated_at`. Quantities: `numeric(16,6)`. Money: `numeric(12,2)`. Unit costs: `numeric(18,6)`.

### `units` (fixed, seed data)

| Column | Type | Notes |
|---|---|---|
| code | text, unique | `kg`, `g`, `l`, `ml`, `pc` |
| name | text | Shown in Spanish ("Kilogramo", "Gramo"…) |
| dimension | text | `mass`, `volume`, `count` |
| factor_to_base | numeric | kg=1, g=0.001, l=1, ml=0.001, pc=1 |

The base unit of each dimension is **kg, L and piece**. Conversion only happens within a dimension: g↔kg yes, kg↔L never.

### `ingredients`

| Column | Type | Notes |
|---|---|---|
| name | text, unique ignoring case and accents | "Wheat flour" |
| category | text | `ingredient`, `filling`, `topping`, `packaging`, `coffee`, `other` |
| base_unit_id | uuid → units | kg, L or piece. **Cannot change** after the first purchase. |
| is_stockable | bool | Whether it counts for inventory (E2). Default yes. |
| min_stock | numeric, optional | For the E2 alerts. |
| last_unit_cost | numeric, derived | Cost per base unit of the latest purchase. Recalculated, never edited. |
| last_purchased_on | date, derived | |
| notes | text, optional | |
| is_active | bool | Deactivated, never deleted. |

### `suppliers`

| Column | Type | Notes |
|---|---|---|
| name | text, unique | Example: "Supplier A", "Supplier B" |
| phone | text, optional | |
| notes | text, optional | |
| is_active | bool | |

### `packages` (frequent packages)

| Column | Type | Notes |
|---|---|---|
| ingredient_id | uuid → ingredients | |
| name | text | "Sack", "Bag", "Piping bag", "Jar" |
| brand | text, optional | "Brand A" |
| size | numeric | 25, 0.45, 1… |
| unit_id | uuid → units | Same dimension as the ingredient's base unit. |
| is_bulk | bool | `true` for loose product: the weight is captured, not the number of packages. |
| is_active | bool | |

They need no setup: **when a purchase uses a new package, the system offers to save it** for next time.

### `purchases` (ticket header)

| Column | Type | Notes |
|---|---|---|
| number | int, unique, sequential | Shown as `C-000001`. Not used in URLs. |
| purchased_on | date | Ticket date, Monterrey time. |
| supplier_id | uuid → suppliers | |
| payment_method | text | `cash`, `transfer`, `card`. Always paid on the spot (P3): there is no payment status. |
| total | numeric(12,2) | **Calculated by the backend**: sum of the lines. |
| status | text | `confirmed` or `cancelled` |
| cancelled_at, cancelled_by, cancel_reason | | Only when cancelled. |
| notes | text, optional | |
| created_by | uuid → users | |
| idempotency_key | uuid, unique | Prevents saving the same ticket twice. |

### `purchase_items` (lines)

| Column | Type | Notes |
|---|---|---|
| purchase_id | uuid → purchases | |
| line_number | int | Order in the ticket. |
| ingredient_id | uuid → ingredients | |
| package_id | uuid → packages, optional | When a saved package was used. |
| brand | text, optional | Copy of what the ticket said. |
| package_name | text | Copy: "Sack". |
| package_size | numeric | Copy: 25. |
| unit_id | uuid → units | Copy: kg. |
| package_count | numeric | 2 sacks, or 2.5 kg in bulk. |
| amount | numeric(12,2) | **Line amount exactly as on the ticket.** It is the source figure. |
| base_quantity | numeric, calculated | 2 × 25 × 1 = 50 kg |
| unit_cost | numeric, calculated | amount / base_quantity |
| package_price | numeric, calculated | amount / package_count |

**Why package data is copied:** if "Sack 25 kg" is changed to 20 kg later, past purchases still say what was really bought.

**Database constraints** (the last barrier, even if the code fails):
- `package_count > 0`, `package_size > 0`, `amount >= 0`
- `payment_method` and `status` only accept their valid values.

---

## 5. Calculations and rules

### 5.1 One line

```
base_quantity = package_count × package_size × factor(unit → base unit)
unit_cost     = amount / base_quantity
package_price = amount / package_count
```

Fictional figures, only to illustrate the calculation:

| Example | Captured | Result |
|---|---|---|
| 2 sacks of flour of 25 kg, ticket $800.00 | count 2, size 25 kg, amount 800.00 | 50 kg · $16.00/kg · $400.00 per sack |
| 5 bags of yeast of 450 g, $350.00 | count 5, size 450 g, amount 350.00 | 2.25 kg · $155.56/kg · $70.00 per bag |
| Bulk brown sugar 2.5 kg, $125.00 | bulk, count 2.5, size 1 kg, amount 125.00 | 2.5 kg · $50.00/kg |

**Why capture the amount and not the unit price?** Because the amount is what the ticket shows and what was paid. If the price were captured and multiplied, the rounding on the ticket (in bulk products, for example) would make the total differ. While capturing, the screen shows the price per package and per kg as a check.

### 5.2 Validations

| Rule | Type |
|---|---|
| At least one line | Error |
| Active ingredient and supplier | Error |
| Unit compatible with the ingredient's base (flour cannot be bought in liters) | Error |
| Positive quantities and amounts | Error |
| Date not in the future and not older than one year | Error |
| Valid payment method (cash, transfer or card) | Error |
| **Unit cost 30% higher or lower than the previous purchase** of the same ingredient | **Warning** ("Are you sure? Last time it cost $16.00/kg"). It can be confirmed anyway. Catches typos such as 25 instead of 250. |
| Same supplier, date and total as another purchase | **Warning** of a possible duplicate |

### 5.3 Correcting mistakes

- **A saved purchase is not edited.** It is **cancelled** with a reason and captured again.
- The cancelled purchase stays visible (struck through) in the list.
- On cancellation, the ingredient's last cost is recalculated from the purchases still in force.
- **Practical exception:** the payment method and the notes can be corrected, because they affect no quantities or costs.

### 5.4 Last cost and history

- `last_unit_cost` = cost per base unit of the latest confirmed purchase.
- The price history lists every purchase of the ingredient: date, supplier, brand, package and cost per kg. It shows which supplier is the better deal.
- The **average cost** used to value inventory belongs to E2, because it depends on stock.

---

## 6. API

Every endpoint requires an **admin** session.

| Method and route | What it does |
|---|---|
| `GET /api/units` | Unit list |
| `GET /api/ingredients?search=&category=&active=` | Searchable list; includes the last cost |
| `POST /api/ingredients` | Create |
| `PUT /api/ingredients/{id}` | Edit (name, category, minimum, notes) |
| `PATCH /api/ingredients/{id}/active` | Activate or deactivate |
| `GET /api/ingredients/{id}/price-history` | Price history |
| `GET /api/suppliers` · `POST` · `PUT /{id}` · `PATCH /{id}/active` | Same as ingredients |
| `GET /api/packages?ingredientId=` · `POST` · `PUT /{id}` · `PATCH /{id}/active` | Packages |
| `GET /api/purchases?from=&to=&supplierId=&ingredientId=&status=&page=` | Paged list with filters |
| `GET /api/purchases/{id}` | Detail with lines |
| `POST /api/purchases/preview` | Calculates lines, total and **warnings** without saving |
| `POST /api/purchases` | Saves (with an idempotency key against double submission) |
| `PATCH /api/purchases/{id}` | Corrects the payment method and notes |
| `POST /api/purchases/{id}/cancel` | Cancels with a reason |

**Save flow:** while capturing, the screen works out the kg and the cost per kg only to display them (no mobile data used). On save, the backend **recalculates everything** and never trusts the figures sent by the browser. If there are warnings, it answers "confirmation needed" with the list; the screen shows them and, once confirmed, resends the same purchase with the confirmation. `preview` does the same without saving.

Numbers use a decimal point. The screen converts "2,5" to "2.5"; the API rejects the comma instead of reading it as thousands.

**Backend code**
```
Modules/Catalog/      UnitsController, IngredientsController, SuppliersController, PackagesController
                      Unit, Ingredient, Supplier, Package (+ their Configuration)
Modules/Purchasing/   PurchasesController
                      Purchase, PurchaseItem (+ Configuration)
                      PurchaseCalculator   pure calculations, easy to test
                      RecordPurchase       use case: validate, calculate and save in one transaction
                      CancelPurchase       use case
Shared/               UnitConverter, BusinessClock (today's date in Monterrey)
```

---

## 7. Screens

Designed for phones first. Menu: **Compras** (tabs Compras · Ingredientes · Proveedores).

**7.1 Purchases (list)**
- One card per purchase: number, date, supplier, total and payment method. Cancelled ones are struck through.
- Filters: date range (this month by default), supplier and ingredient.
- Total of the filtered period at the top.
- Large **"+ Nueva compra"** button.

**7.2 New purchase**: meant to capture a ticket in under a minute
1. **Header:** date (today by default), supplier (last one used preselected) and payment method.
2. **Lines:** "+ Agregar producto"
   - Find the ingredient by typing ("har…" → Harina de trigo).
   - Its saved packages appear as buttons. Tapping one fills in size, unit and brand.
   - Capture **how many** and the ticket **amount**.
   - The result shows instantly: "50 kg · $16.00/kg · $400.00 each".
   - Without a saved package, size and unit are typed in, and the screen offers to save the package.
3. **Summary fixed at the bottom:** number of products and total. A mismatch with the ticket is noticed before saving.
4. **Save:** warnings (very different price or possible duplicate) appear in a dialog to confirm.

If the screen is closed halfway, the draft stays on the phone and is offered on return. It is only a convenience: nothing is stored on the server.

**7.3 Purchase detail**
- Header, lines with unit cost, and totals.
- Actions: correct the payment method or notes, and cancel (asks for a reason and confirmation).

**7.4 Ingredients**
- Searchable list: name, category, last unit cost and date of the last purchase.
- Create and edit in a short panel: name, category, base unit and optional minimum.
- Detail: saved packages and **price history** (a table and a simple chart of cost per kg over time).

**7.5 Suppliers**
- Simple list, create and edit: name, phone and notes.

---

## 8. Initial data

- **Always:** the 5 units (kg, g, L, ml, piece).
- **Optional (P1):** ingredients and suppliers from a private catalog file, **without purchases**. See [`seed-catalog.example.json`](seed-catalog.example.json) for the format.

---

## 9. Relationship with E2 (inventory)

In E1 purchases are saved but **create no stock**, because there is no initial count yet. Once E2 arrives:
- The physical count is recorded with its date.
- Purchases **before** that date remain as price history (already included in what was counted).
- Purchases **after** it create their inventory entry automatically.

Nothing has to be captured again and no stock has to be fixed by hand.

---

## 10. Automated tests

**Calculations (no database)**
- 2 × 25 kg → 50 kg and $16.00/kg for an amount of $800.00 (fictional figures).
- 5 × 450 g → 2.25 kg (g→kg conversion).
- Bulk 2.5 kg → correct cost per kg.
- kg ↔ L rejected.
- Rounding: amounts to 2 decimals; unit costs to 6.

**API (real PostgreSQL)**
- Save a purchase: total = sum of lines, next number, ingredient's last cost updated.
- The total sent by the browser is ignored; the backend's wins.
- Double submission with the same idempotency key → one purchase.
- ±30% price warning and possible duplicate warning.
- Cancel → the purchase is cancelled, not deleted; the last cost is recalculated.
- A cancelled purchase cannot be cancelled or corrected again.
- The base unit of an ingredient with purchases cannot change.
- The cashier gets 403 on every E1 endpoint.
- Duplicate names ("harina de trigo" and "Harina de Trigo") → rejected.

**Screens**
- Choosing a package fills in size, unit and brand.
- The summary shows the total of the lines.
- Warnings ask for confirmation before saving.

---

## 11. Answers (2026-11-04)

| # | Question | Answer |
|---|---|---|
| P1 | Load the spreadsheet's ingredients and suppliers as the initial catalog, without purchases? | **Yes.** The real names live in a private, unversioned file that is loaded at startup when the catalog is empty. |
| P2 | Are the ingredient categories right: ingredient, filling, topping, packaging, coffee, other? | **Yes.** |
| P3 | Any purchases on credit? | **No, always paid on the spot.** `credit` and the payment status are removed: every purchase is paid when recorded. |
| P4 | 30% threshold for the price warning? | **Yes, 30%.** |

## 12. Deliveries

1. Catalogs: units, ingredients, suppliers and packages.
2. Purchase capture, list and detail.
3. Cancellation, payment method and notes correction, price history and warnings.
