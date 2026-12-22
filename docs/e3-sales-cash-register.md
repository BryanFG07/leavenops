# E3 · Products, sales and cash register

Date: 2026-11-16 · Status: **approved and implemented** (2026-11-27). Points this design did not cover are in [decisions-e3.md](decisions-e3.md).

Based on [design-proposal.md](design-proposal.md) (sections 1, 2.2, 3, 4.1, 5.6, 6.2 and 10).

---

## 1. Goal

Record each sale on a phone in seconds, know how much was sold (by day, product and payment method) and balance the cash in the register at the end of the day.

## 2. Scope

**Includes**
- Product categories (sweet bread, white bread, small cakes, coffee…).
- Products with an editable price and a **price history**.
- Price change for a whole category in one step.
- Optional **wholesale price** per product and sales marked as wholesale ("Mayoreo", P11).
- Register opening with an opening amount.
- Phone sales screen: tap products, quantities, total and checkout.
- Payment in cash (with change), by transfer or mixed.
- Discount as an amount, with a reason.
- Cancellation of a whole sale, with a reason.
- Cash withdrawals and deposits during the day.
- Close-out: expected cash against counted cash, and the difference.
- Queries: sales by day, by product and by payment method.

**Does not include**
- Deducting ingredients on a sale. Sales **never touch** ingredient inventory.
- Finished bread stock and leftovers (added in [E5](e5-production-waste.md)).
- Card payments: there is no terminal.
- Electronic invoices (CFDI).
- Offline mode (see P7).
- A list of **pending orders** with delivery dates: an idea for later. In E3 an order is recorded as a normal wholesale sale when it is delivered and paid (P13).

## 3. Decisions already made

| Topic | Decision |
|---|---|
| Users | Two roles: administrator (owner) and cashier. |
| Device | No equipment at the counter: sales happen on a phone with mobile data. |
| Detail | Recorded **per product** (not "sweet bread ×6"), to know what sells best. |
| Payments | Cash and transfer. Mixed payments are allowed. |
| Prices | Editable, never fixed in code. Each sale stores the name and price charged. |
| Immutability | A confirmed sale is not edited: it is cancelled with a reason and stays visible. |
| Date | The time is stored in UTC, plus the local **business date** (Monterrey): a sale at 11:30 pm counts on that day. |
| Double tap | Idempotency key per sale: tapping "Cobrar" twice does not duplicate it. |
| IDs | UUID v7. Separate readable numbers: sales `V-000001`, close-outs `K-000001`. |

---

## 4. Data model

Money: `numeric(12,2)`. Every table has `id uuid`, `created_at` and, where it applies, `created_by`.

### `product_categories`

| Column | Type | Notes |
|---|---|---|
| name | text, unique | "Sweet bread" |
| sort_order | int | Order on the sales screen. |
| is_active | bool | Deactivated, never deleted. |

### `products`

| Column | Type | Notes |
|---|---|---|
| name | text, unique ignoring case and accents | "Concha" |
| category_id | uuid → product_categories | |
| current_price | numeric(12,2) | Copy of the latest price in force. |
| wholesale_price | numeric(12,2), optional | Current wholesale price. If empty, wholesale charges the normal price. |
| sale_unit | text | `piece`, `package`, `cup`. |
| sort_order | int | Order within its category. |
| is_active | bool | |

### `product_prices` (history, insert-only)

| Column | Type | Notes |
|---|---|---|
| product_id | uuid → products | |
| price_type | text | `retail` (normal) or `wholesale`. |
| price | numeric(12,2), optional | `> 0`. Empty on `wholesale` = the wholesale price was removed. |
| effective_from | timestamptz | When it starts to apply. |
| created_by | uuid → users | Who changed it. |

### `cash_sessions` (one register per day)

| Column | Type | Notes |
|---|---|---|
| number | int | Number `K-000001`. |
| business_date | date | Business day. |
| opened_at, opened_by | | |
| opening_amount | numeric(12,2) | Opening cash. |
| status | text | `open` or `closed`. Only **one can be open**. |
| closed_at, closed_by | | |
| expected_cash | numeric(12,2) | Calculated by the backend on close. |
| counted_cash | numeric(12,2) | What was counted. |
| difference | numeric(12,2) | `counted − expected`. Negative = shortage. |
| notes | text | Explanation of the difference. |

### `cash_movements` (insert-only)

| Column | Type | Notes |
|---|---|---|
| cash_session_id | uuid → cash_sessions | |
| type | text | `withdrawal` or `deposit` (cash in that is not a sale). |
| amount | numeric(12,2) | `> 0` |
| reason | text | Required. |

### `sales`

| Column | Type | Notes |
|---|---|---|
| number | int | Number `V-000001`. |
| cash_session_id | uuid → cash_sessions | The register open at the time. |
| sold_at | timestamptz | |
| business_date | date | Business date of the register. |
| subtotal | numeric(12,2) | Σ lines. |
| is_wholesale | bool | Sale marked as wholesale (P11). |
| discount, discount_reason | numeric(12,2), text | The reason is required with a discount. |
| total | numeric(12,2) | `subtotal − discount`, **calculated by the backend**. |
| status | text | `confirmed` or `cancelled`. |
| cancelled_at, cancelled_by, cancel_reason | | |
| idempotency_key | uuid, unique | |

### `sale_items`

| Column | Type | Notes |
|---|---|---|
| sale_id, line_number | | |
| product_id | uuid → products | |
| product_name | text | **Copy** of the name charged. |
| unit_price | numeric(12,2) | **Copy** of the price charged: wholesale if the sale is wholesale and the product has one; otherwise the normal price. |
| price_type | text | `retail` or `wholesale`: which price this line used. |
| quantity | int | Pieces, packages or cups (see P8). |
| amount | numeric(12,2) | `unit_price × quantity`. |

### `sale_payments`

| Column | Type | Notes |
|---|---|---|
| sale_id | uuid → sales | |
| method | text | `cash` or `transfer`. |
| amount | numeric(12,2) | Part of the total paid with that method. |
| received | numeric(12,2), optional | Cash only: what the customer handed over. |
| change | numeric(12,2), optional | `received − amount`. |
| reference | text, optional | Transfer (see P9). |

**Database constraints**: positive quantities and amounts, `Σ payments = total`, a single `open` register, valid statuses.

---

## 5. Calculations and rules

### 5.1 One sale

```
line_amount = current_price × quantity
subtotal    = Σ line_amount
total       = subtotal − discount          (discount < subtotal, D23)
Σ payments  = total
change      = received − cash_part         (received ≥ cash part)
```

The browser shows the total instantly, but the backend **recalculates everything with the prices in force** and does not trust what the phone sends.

### 5.1.1 Wholesale (P11)

- Each product may have a **wholesale price** besides the normal one. It is optional.
- A **"Mayoreo"** switch marks the whole sale. With it on, **every line** uses the wholesale price; products without one are charged at their normal price.
- There is no minimum quantity (it can be 1) and no automatic change by quantity: only the switch counts.
- Wholesale is for **orders**, not for counter customers.
- Orders are for the same or the next day and are paid **in full on delivery**, with no deposit. They are recorded as a normal sale with the switch on, at the moment of delivery and payment.
- Wholesale sales are identified in the list, the detail, queries and reports, and can be filtered.
- The backend picks the price of each line from the flag and the prices in force; it never uses the price sent by the phone.

### 5.2 Validations

| Rule | Type |
|---|---|
| There is an open register | Error |
| At least one product; whole quantities > 0 | Error |
| Active products | Error |
| Payments add up exactly to the total | Error |
| Cash received ≥ cash part | Error |
| Discount with a reason and below the subtotal | Error |
| Double submission with the same key | Returns the sale already saved |

### 5.3 Cancelling a sale

- The whole sale is cancelled, with a reason. It stays visible, struck through.
- It stops counting in net sales and in the expected cash of its register.
- If its register is already closed, only the administrator can cancel it. The closed close-out **is not recalculated**; the cancellation is listed as made after the close-out (see P4).

### 5.4 Close-out

```
expected_cash = opening_amount
              + Σ cash payments of confirmed sales in the register
              + Σ deposits − Σ withdrawals
difference    = counted_cash − expected_cash
```

- On close, the counted cash is captured. The system calculates the difference and asks for a note when it is not zero.
- A closed register accepts no sales or movements. To sell again, another one is opened.
- Transfers are not part of the expected cash: they are shown apart to compare with the bank app.

### 5.5 Prices

- Changing a price (normal or wholesale) inserts a history row and updates the price in force. Past sales do not change.
- "Change the price of the whole category" updates every active product in it in one step (each with its history row).

---

## 6. Permissions

| Action | Administrator | Cashier |
|---|---|---|
| Sell, charge | Yes | Yes |
| Open the register, withdrawals and deposits, close-out | Yes | Yes |
| See the day's sales of their register | Yes | Yes |
| Cancel a sale of the open register | Yes | Yes, with a reason (P4) |
| Cancel a sale of a closed register | Yes | No |
| Mark a sale as wholesale | Yes | Yes (P12) |
| Products, categories and prices | Yes | No (read-only list, D26) |
| Queries for past days and reports | Yes | No |
| See costs, purchases, inventory, expenses | Yes | No |

---

## 7. API

| Method and route | Who | What it does |
|---|---|---|
| `GET /api/product-categories` · `POST` · `PUT /{id}` · `PATCH /{id}/active` | Read: both. Changes: admin | Categories |
| `GET /api/products?categoryId=&active=` | Both | Products with the price in force |
| `POST /api/products` · `PUT /{id}` · `PATCH /{id}/active` | Admin | Create and edit |
| `POST /api/products/{id}/price` | Admin | Changes the normal or wholesale price (history) |
| `POST /api/product-categories/{id}/price` | Admin | Changes the price of the whole category |
| `GET /api/products/{id}/price-history` | Admin | Price history |
| `GET /api/cash-sessions/current` | Both | Open register (or none) with its totals |
| `POST /api/cash-sessions` | Both | Opens a register with an opening amount |
| `POST /api/cash-sessions/{id}/movements` | Both | Withdrawal or deposit |
| `POST /api/cash-sessions/{id}/close` | Both | Close-out: counted cash and note |
| `GET /api/cash-sessions?from=&to=` · `GET /{id}` | Admin | Close-out history |
| `POST /api/sales` | Both | Records the sale (idempotent) |
| `GET /api/sales?date=&productId=&method=&status=&wholesale=` · `GET /{id}` | Both (cashier: only their open register) | List and detail |
| `POST /api/sales/{id}/cancel` | See permissions | Cancels with a reason |
| `GET /api/reports/sales?from=&to=&groupBy=day\|product\|method&wholesale=` | Admin | Queries (wholesale and counter sales apart) |

---

## 8. Screens

**Ventas** menu (both roles) and **Productos** (administrator only).

**8.1 Sell** (the cashier's main screen, meant for 5 products in under 15 seconds)
- Category tabs at the top. Below, a grid of large buttons with name and price.
- Tapping a product adds it; tapping again adds one more. The summary has − and + buttons per line.
- Fixed bar at the bottom: number of pieces, total and the **Cobrar** (charge) button.
- With no open register, **"Abrir caja"** appears instead of the grid, with the opening amount empty (P3).

**8.2 Checkout**
- Large buttons: cash, transfer, mixed.
- Cash: quick bill buttons and the **change** in large type.
- **Mayoreo** switch: turning it on changes the ticket to wholesale prices and recalculates the total.
- Optional discount (amount and reason).
- Confirming saves the sale and leaves the screen ready for the next one.

**8.3 Today's sales**
- Sales of the open register: number, time, total and payment method. Cancelled ones are struck through.
- Detail with the cancel action (reason and confirmation).

**8.4 Register**
- Opening amount, cash sales, transfers, withdrawals and deposits of the open register.
- Buttons to record a withdrawal and a deposit.
- **Blind close-out** (P6): the counted cash is captured first; the expected cash and the difference are shown afterwards.

**8.5 Products** (administrator)
- Ordered categories and products with the price in force.
- Change the price of one product (normal and wholesale) or of a whole category; price history.

**8.6 Queries** (administrator)
- By date range: sales by day, by product (pieces and amount) and by payment method, with wholesale and counter sales apart. Close-outs with their difference.

---

## 9. Relationship with other modules

- **Inventory (E2)**: none. Sales do not deduct ingredients.
- **Expenses (E4)**: a withdrawal used to pay an expense is recorded here; E4 links it to the expense.
- **Dashboard (E8)**: net sales and collections by method come from here, with "exact" quality.

---

## 10. Initial data

- There is no initial product data (P1): the owner creates the categories, products and prices on the Products screen. Nothing is invented.

---

## 11. Automated tests

**Calculations**
- 3 conchas at $X + 2 coffees at $Y → correct total; discount with a reason; discount above the subtotal → rejected.
- Mixed payment: the sum must equal the total; change = received − cash part.
- Wholesale sale: uses each product's wholesale price, and the normal one where there is none, from 1 piece.

**API (real PostgreSQL)**
- No open register → no sale. Only one open register at a time.
- Double submission with the same key → one sale.
- The price and total sent by the phone are ignored; the price in force wins.
- Changing a price does not alter past sales.
- Cancel → excluded from sales and expected cash; cannot be cancelled twice.
- Close-out: opening + cash − withdrawals + deposits = expected; the difference is stored; a closed register accepts no sales.
- A sale at 11:30 pm in Monterrey → counts on that day.
- The permissions of section 6 (the cashier gets 403 where it applies).

**Screens**
- Tapping products builds the ticket and the total; change is calculated instantly.
- A double tap on confirm does not duplicate the sale.
- With no open register, the screen asks to open one.

---

## 12. Answers (2026-11-16)

| # | Question | Answer |
|---|---|---|
| P1 | List of categories, products and prices. | **The owner captures them** on the Products screen. No initial product data. |
| P2 | Coffee: sizes and prices. | **One size per type of coffee** for now. Each size is a product, so adding more changes nothing. |
| P3 | Opening amount. | **It varies daily**: captured when opening the register, never prefilled. |
| P4 | Can the cashier cancel sales? | **Yes**, with a reason, only in the open register. Closed days: administrator only. |
| P5 | Can the cashier give discounts? | **Yes**, with a required reason. |
| P6 | Blind close-out. | **Yes**: the count is captured first, then the difference is shown. |
| P7 | No internet. | Written on paper and captured when the signal returns. **No offline mode.** |
| P8 | Sale units. | **Everything by piece** (whole quantities). |
| P9 | Transfer reference. | **Optional field.** |
| P10 | Daily register. | **One register per day.** The cashier or the administrator can open and close it. |
| P11 | Wholesale. | **Manual flag (option C).** Each product has an optional wholesale price. A switch on the sale applies it to every line, with no minimum quantity. For orders only; wholesale sales are identified in queries and reports. See 5.1.1. |
| P12 | Can the cashier mark a sale as wholesale? | **Yes.** |
| P13 | What are the orders? | **For the same or the next day, paid in full on delivery, no deposit.** In E3 they are recorded as a wholesale sale on delivery. An agenda of pending orders is left for later. |

## 13. Deliveries

1. Products and prices: categories, products, normal and wholesale price, single and category price change, history.
2. Register and sale: open the register, sales screen with the wholesale switch, checkout (cash, transfer, mixed), today's sales.
3. Cancellations, withdrawals and deposits, blind close-out and queries (wholesale and counter sales apart).
