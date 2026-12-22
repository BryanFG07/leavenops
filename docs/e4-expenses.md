# E4 · Expenses

Date: 2026-11-27 · Status: **approved and implemented** (P1–P11 answered in section 12).

Based on [design-proposal.md](design-proposal.md) (sections 2.2, 4, 5, 6.2 and 10) and on what E1 left pending: attaching the photo of the purchase ticket.

Amounts in the examples are illustrative.

---

## 1. Goal

Know what it costs to run the bakery: record each expense (rent, electricity, gas, wages…) in a few steps from a phone, with its receipt, tell what is paid from what is pending, and stop retyping the expenses that repeat.

## 2. Scope

**Includes**
- Editable expense categories, typed as **operating** or **non-operating** (P7).
- Expenses: date, category, description, amount, payment method and payee.
- **Payment status**: paid, pending or **partly paid**, with one or more payments per expense (P5, P8).
- **Balance per person** ("Le debes $X", you owe $X) and **Pagar semana** (pay the week) for the baker's wages (P8).
- **Repetir** button to copy a recent expense with today's date.
- **Expense paid with cash from the register**: creates the withdrawal in the same step (P2).
- Expense cancellation with a reason (never deleted).
- **Photos or PDF receipts** for expenses and, with the same mechanism, for purchases.
- **Recurring expenses**: templates ("Rent") proposed every period and confirmed in two taps.
- Queries: expenses by month and category, paid and pending.

**Does not include**
- Dashboard, profit and cash flow: E8 uses this data.
- Electronic invoices (CFDI) and VAT (tax regime still undefined).
- Accounts payable to purchase suppliers: purchases are always paid on the spot (D1).
- Payroll with benefits or wage calculation: only what is paid is recorded.
- Importing expenses from a spreadsheet (see P4).

## 3. Decisions already made

| Topic | Decision |
|---|---|
| Separation | Owner withdrawals and contributions are not mixed with operating expenses, so profit is not distorted. |
| Packaging | Packaging used per piece (bags, cups) is a purchased supply; the rest (cleaning, garbage bags) is an expense. |
| Date | Expense date (when it was incurred) and payment date, both local (Monterrey). |
| Immutability | A confirmed expense is not deleted: it is cancelled with a reason and stays visible. Description, notes and receipts can be corrected. |
| Recurring | The system **proposes**; the owner confirms. No expense is ever recorded by itself. |
| Attachments | Kept outside the public folder and served only with a session and permission. |
| IDs | UUID v7. Separate readable number: expenses `G-000001`. |

---

## 4. Data model

Money: `numeric(12,2)`. Every table has `id uuid`, `created_at` and, where it applies, `created_by`.

### `people`

Who gets paid (the baker, a helper…). Managed in **Gastos → Personas**.

| Field | Type | Notes |
|---|---|---|
| name | text | Required, up to 80 characters. |
| name_key | text | Unique: the name ignoring case, accents and repeated spaces. |
| daily_rate | numeric(12,2) | Optional: usual daily pay (> 0). Fills in the amount of their wages and the suggested rest day. |
| notes | text | Optional, up to 500 characters. |
| is_active | bool | Deactivated instead of deleted. Only active people can be chosen on new expenses. |

### `expense_categories`

| Field | Type | Notes |
|---|---|---|
| name | text | Unique ignoring case and accents. |
| type | text | `operating` (part of profit) or `non_operating` (owner withdrawal, contribution…; shown apart). |
| sort_order | int | Order on screen. |
| is_active | bool | Deactivated, never deleted. |

### `expenses`

| Field | Type | Notes |
|---|---|---|
| number | int | Number `G-000001`. |
| incurred_on | date | Expense date. Cannot be in the future. |
| category_id | uuid → expense_categories | Active when recorded. |
| description | text | Required ("November rent", "Gas refill"). |
| amount | numeric(12,2) | > 0. |
| person_id | uuid → people | Who gets paid. Optional in general, **required for wages**. The balance per person groups by this id. |
| payee | text | Copy of the person's name when recorded (history). |
| supplier_id | uuid → suppliers | Optional, when it is a catalog supplier. |
| payment_status | text | `pending`, `partial` or `paid`. Derived from the sum of payments. |
| recurring_expense_id | uuid → recurring_expenses | When it came from a template. |
| period | text | Template period (`2026-11`). Unique together with the template: one rent per month. |
| notes | text | Optional. |
| status | text | `confirmed` or `cancelled`, with who, when and why. |

### `expense_payments` (insert-only)

| Field | Type | Notes |
|---|---|---|
| expense_id | uuid → expenses | |
| paid_on | date | Not before the expense date and not in the future. |
| amount | numeric(12,2) | > 0. Payments cannot add up to more than the expense. |
| payment_method | text | `cash`, `transfer`, `card`. |
| cash_movement_id | uuid → cash_movements | When it came from the register's cash (P2). |
| payment_group_id | uuid | Groups the payments of one "Pagar semana" (a single withdrawal). |

An expense recorded as paid is an expense with one payment for the full amount on the same day.

### `recurring_expenses`

| Field | Type | Notes |
|---|---|---|
| category_id | uuid → expense_categories | |
| description | text | "Shop rent". |
| suggested_amount | numeric(12,2) | Can be changed on confirmation. |
| frequency | text | `monthly` or `weekly`. |
| day_of_month | int | Monthly: 1–28, proposed from that day on. |
| day_of_week | int | Weekly: 1 (Monday) to 7 (Sunday), proposed from that day on. |
| person_id | uuid → people | Optional; required when the category is wages. |
| is_active | bool | |

### `attachments` (receipts)

| Field | Type | Notes |
|---|---|---|
| owner_type | text | `expense` or `purchase`. |
| owner_id | uuid | The expense or purchase. |
| storage_key | text | Internal file name on disk (UUID), never the original name. |
| original_name | text | For display. |
| content_type | text | `image/jpeg`, `image/png`, `image/webp` or `application/pdf`. |
| size_bytes | int | 5 MB at most. |

Files live in a separate Docker volume (not in the database) and are part of the backup. The browser shrinks photos before uploading them (long side 1600 px) to save mobile data.

---

## 5. Rules

### 5.1 Recording and paying an expense
- Date, active category, description and an amount > 0 are required.
- **Paid** (the usual case): payment method and payment date (today by default).
- **Pending**: no payment. One or more payments are recorded later (an advance, for example) until the amount is covered; meanwhile it is **partly paid** and shows what is missing.
- **Repeat**: copies a recent expense (category, description, payee and amount) with today's date.

### 5.2 Expense paid with register cash (P2)
- If the payment method is cash and a register is open, the **"Salió de la caja"** (came from the register) checkbox appears.
- Checking it creates a **withdrawal** in that register in the same operation, with the reason "Gasto G-000123: description", linked to the expense. The close-out balances without capturing it twice.
- If the expense is cancelled while its register is still open **and is today's**, a compensating **deposit** is recorded (the withdrawal is not deleted). If the register is closed (or belongs to an earlier day and awaits its close-out), the close-out does not change.
- A withdrawal created by an expense (even a cancelled one) cannot be converted into an expense: its cash was already returned or is already linked.
- The checkbox also appears when **recording a payment** of a pending expense: the withdrawal goes to the register open at that moment.
- A withdrawal recorded by the cashier does not become an expense by itself. The administrator can **convert it into an expense**: a paid cash expense linked to that withdrawal, **without** another cash movement. A withdrawal converts only once (if that expense is cancelled, the withdrawal is free again and the register does not change, because the money did leave).

### 5.3 Recurring expenses
- Each active template is proposed under **Pendientes** from its day: of the month or of the week (weeks run Monday to Sunday, Monterrey time).
- Confirming takes one tap to open it (date, category, description and amount prefilled) and another to save. The amount can be changed.
- A template creates at most one expense per period. If that expense is cancelled, the template is proposed again.
- "Skip this month" or "skip this week" removes the proposal for that period without recording anything.

### 5.3.1 The baker's wages (P8)
- Each worked day is recorded as a pending wages expense in their name (one tap with **Repetir**). For wages the payee is required and, if the person has a daily rate, the amount is filled in (editable).
- An **advance** is a partial payment of that day (from the register if it is paid with its cash).
- The week runs Monday to Sunday. **Pagar semana** shows **"Le debes $X"** (what is pending for all their days, from every week) and one **rest day** line per pending week: each week with worked days, unpaid days and no rest day recorded.
- The suggested rest day is **proportional** = daily rate × days worked that week ÷ 6, rounded to cents (at $500: 6 days → $500.00, 5 → $416.67, 4 → $333.33). All worked days count, paid or not: partial payments do not change it. Each one can be changed or left at $0.
- The **current week** (its Sunday has not arrived) is marked as in progress and starts at $0. On Sunday the week already counts as finished.
- Each rest day is saved as a wages expense, dated the Sunday of its week (or today if the week is in progress). Only one per person and week.
- If a week is left at $0 and only partly paid, its rest day is suggested again next time.
- Total to pay = balance + rest days. One payment covers it, spread from the oldest day to the newest, with a single withdrawal if it comes from the register.
- **Amount to pay**: starts at the total and can be lowered for a partial payment, applied to the oldest days first. It cannot exceed the total.
- The suggested daily rate is the person's; without one, that of their last wage that week.
- Each day keeps its own cost, so daily profit is not all charged to Sunday.
- The model is not exclusive to the baker: it works for anyone with pending wages.

### 5.4 Receipts
- Optional. Several per expense or purchase. JPG, PNG, WebP and PDF, 5 MB each at most.
- They can be added or removed later, also on cancelled expenses (kept as evidence).
- Downloaded only with an administrator session; the URL is never public.

### 5.5 Validations

| Rule | Type |
|---|---|
| Amount > 0, $1,000,000 at most | Error |
| Expense date not in the future and not older than one year | Error |
| Payment date not before the expense date and not in the future | Error |
| Payments adding up to more than the expense | Error |
| "From the register" without an open register, or with a method other than cash | Error |
| File of another type or over 5 MB | Error |
| Wages without a person, or with a missing or inactive person | Error |
| Person with a repeated name (ignoring case and spaces) | Error |
| Weekly partial payment above the balance | Error |
| Double submission with the same key | Returns the expense already saved |

---

## 6. Permissions

| Action | Administrator | Cashier |
|---|---|---|
| See, record, pay and cancel expenses | Yes | No (P1) |
| Categories and recurring expenses | Yes | No |
| Expense and purchase receipts | Yes | No |
| Cash withdrawals (E3) | Yes | Yes, as before |

---

## 7. API

| Method and route | What it does |
|---|---|
| `GET /api/expense-categories` · `POST` · `PUT /{id}` · `PATCH /{id}/active` | Categories |
| `GET /api/people?active=` · `POST` · `PUT /{id}` · `PATCH /{id}/active` | People |
| `GET /api/expenses?from=&to=&categoryId=&personId=&status=&paymentStatus=` | List |
| `POST /api/expenses` | Records (idempotent); `fromCashRegister` creates the withdrawal |
| `GET /api/expenses/{id}` · `PATCH /{id}` | Detail; corrects description, person (the balance moves with it; `clearPerson` removes it, never for wages) and notes |
| `POST /api/expenses/{id}/payments` | Records a full or partial payment; `fromCashRegister` creates the withdrawal |
| `GET /api/expenses/balances` | Pending wages per person |
| `GET /api/expenses/weeks?personId=` | What a person is owed and their pending weeks without a rest day: worked days, daily rate, suggested rest day and whether the week is in progress |
| `POST /api/cash-movements/{id}/expense` | Converts a cash withdrawal into an expense |
| `POST /api/expenses/pay-balance` | Pays a person's pending wages (`personId`), oldest first; optional `amount` for a partial payment |
| `POST /api/expenses/{id}/cancel` | Cancels with a reason |
| `GET /api/recurring-expenses` · `POST` · `PUT /{id}` · `PATCH /{id}/active` | Templates |
| `GET /api/recurring-expenses/due?month=` | Pending for the month |
| `POST /api/recurring-expenses/{id}/skip?period=` | Skips a month (`2026-12`) or a week (`2026-W51`) |
| `POST /api/{expenses\|purchases}/{id}/attachments` · `GET /api/attachments/{id}` · `DELETE /api/attachments/{id}` | Receipts |
| `GET /api/reports/expenses?from=&to=&groupBy=category\|month` | Queries |

Everything is administrator only (P1).

---

## 8. Screens (designed for phones)

**Gastos** menu (administrator only), with tabs:

**8.1 Expenses**
- At the top, pending items: templates to confirm, unpaid expenses and balances per person, with **Pagar semana**.
- List of the month: number, date, category, description, amount and status. **Repetir** button on each expense.
- **+ Gasto** button.

**8.2 New expense**
- Category (large buttons for the most used), amount, description and date (today by default).
- Payee: list of active people, with **+ Nueva persona** to add one without leaving. Required for wages.
- Paid or pending; payment method; register checkbox when it applies.
- Take a photo or upload a file for the receipt.

**People**: name, optional daily rate and notes; edit, activate and deactivate.

**8.3 Expense detail**
- Data, recorded payments, receipts (thumbnails), record a payment, cancel the expense.

**8.4 Recurring expenses and categories**
- Templates with suggested amount and day; categories with their type.

**8.5 Queries**
- By date range: total by category and by month, operating and non-operating apart, paid and pending.

**In Purchases (E1)**: the purchase detail shows its receipts and lets the administrator add the ticket photo.

---

## 9. Relationship with other modules

- **Cash register (E3)**: an expense paid with register cash creates its withdrawal (5.2). Withdrawals still exist on their own for what is not an expense (a bank deposit, for example).
- **Purchases (E1)**: they share the receipt mechanism. A purchase **is not** an expense and is never recorded twice.
- **Dashboard (E8)**: operating expenses by expense date (for profit) and payments by payment date (for cash flow). Non-operating ones are shown apart.

---

## 10. Initial data

- **Categories** (P3, approved): Renta, Luz, Agua, Gas, Sueldos, Internet y teléfono, Limpieza, Mantenimiento and Otros (operating); Retiro del dueño (non-operating). Editable.
- **Past expenses**: not loaded (P4). Expenses start when E4 is first used.
- **Recurring expenses**: no preloaded templates (P6).

---

## 11. Automated tests

**Rules**
- Paid expense without a method or payment date → rejected; pending → partial payment → final payment; payments above the amount → rejected.
- Paying the week spreads the payment from the oldest day to the newest with a single withdrawal; a partial payment leaves the rest pending.
- Each pending week without a rest day brings its suggestion; weeks with one, or fully paid, do not appear; the current week is marked; a second rest day in the same week is rejected.
- Wages without a person → rejected; the person's daily rate fills in the week; unique person names.
- The migration turns the old payee texts into people (normalizing spaces and case) and links expenses and templates.
- "From the register" creates the withdrawal in the open register and the close-out deducts it; with no open register → rejected.
- Cancelling an expense with a withdrawal: with the register open it creates the compensating deposit; with it closed the close-out does not change.
- A template proposes one expense per period; confirming twice does not duplicate; skipping removes it from the period.
- Double submission with the same key → one expense.

**Receipts**
- Type or size not allowed → rejected. A cashier or a user without a session cannot download one.

**Permissions**
- The cashier gets 403 on `/api/expenses`, `/api/recurring-expenses` and receipts.

**Screens**
- Recording an expense in a few taps; confirming a template in two; the register checkbox only appears with cash and an open register.

---

## 12. Answers (2026-11-27)

| # | Question | Answer |
|---|---|---|
| P1 | Who records expenses? | **Only the administrator.** The cashier keeps recording cash withdrawals with a reason. |
| P2 | Does an expense paid with register cash create the withdrawal? | **Yes**, through the checkbox, when recording the expense or a payment. |
| P3 | Initial categories | **As proposed** (section 10), editable. |
| P4 | Load past expenses from the spreadsheet? | **No.** Start from a later date. |
| P5 | Pending expenses? | **Yes, simple**, extended by P8 with partial payments. No due dates. |
| P6 | Expenses that repeat every month | **No preloaded templates**: the owner creates them once the dates are known. |
| P7 | Fixed and variable? | **Not for now**; it can be added later as a category label. |
| P8 | Baker's pay | Paid daily or accumulated over the week (Monday to Sunday), with partial advances and a rest day paid in full or in part. Solved by 5.3.1. |
| P9 | Owner contributions | **Out of E4.** Expenses paid with personal money are recorded as expenses; cash put into the register is recorded as a deposit (E3). |
| P10 | Required receipts? | **Optional.** |
| P11 | A doubtful row in the spreadsheet | **Does not apply**: past expenses are not loaded (P4). |

---

## 13. Deliveries

1. Categories and expenses: record, paid, pending or partly paid, partial payments, register cash, repeat, balance per person and weekly payment, cancel.
2. Receipts: upload, view and remove photos or PDFs on expenses and purchases.
3. Recurring expenses and queries by category and month.
