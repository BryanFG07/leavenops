# Decisions made in E1 and E2

Date: 2026-11-04 · All confirmed by the owner on 2026-11-15.

These are the points the designs left open and how each one was settled.

## E1 · Catalogs and purchases

Design: [e1-catalogs-purchases.md](e1-catalogs-purchases.md)

| # | Decision | Why |
|---|---|---|
| D1 | Purchases are always paid on the spot (P3), so payment status and amount paid were removed. A purchase only stores the payment method (cash, transfer or card), which can be corrected later. | Without credit, "pending" and "partial" would never be used. Deferred payments can be added later as accounts payable. |
| D2 | The initial catalog (ingredients and suppliers) lives in a private file that is not in the repository. The API loads it at startup only when the catalog is empty. There is a public example with fictional data. | The repository must not carry supplier names. |
| D3 | Categories assigned in the initial catalog: fillings, toppings, and "ingredient" for the rest. Milk and vanilla are measured in liters; eggs by piece. | Deduced from the names; the spreadsheet did not have them. Editable. |
| D4 | The price warning appears at a change of **30% or more** (not "more than 30%"). | Closest to "30% higher or lower". |
| D5 | While capturing, the screen works out the kg and the cost per kg only to display them. Warnings appear on save, in a dialog to confirm. `preview` is not called while typing. | Saves mobile data; the server recalculates everything anyway. |
| D6 | "Save this package?" is a checkbox per line, unchecked by default. | Keeps one-off packages out of the catalog. |
| D7 | Limits that catch typos: $1,000,000 per line, quantity up to 100,000, and at least 1 g, 1 ml or 0.001 piece. Decimals use a point; a comma is converted on screen. | Avoids database errors and absurd figures. |
| D8 | The number (`C-000001`) is sequential but may skip one if a save fails halfway. | It is how PostgreSQL sequences work; avoiding it means locking the whole table. |

## E2 · Inventory

Design: [e2-inventory.md](e2-inventory.md)

| # | Decision | Why |
|---|---|---|
| D9 | Purchases dated **on or before** the initial count do not enter inventory; later ones do. | Assumes counting at the end of the day. |
| D10 | In the initial count, each ingredient takes the cost of its last purchase dated on or before the count. Without one, it enters with "no cost" until its first purchase. | There is no other real cost figure, and costs are never invented. |
| D11 | Counts are saved already confirmed, in one step. The draft stays on the phone. | Avoids half-finished counts on the server. |
| D12 | Periodic counts are always dated today and compared with the stock at that moment. | A backdated count would treat later purchases as consumption. Capture pending purchases before counting. |
| D13 | The average cost is calculated in the order movements are recorded, not by ticket date. | Avoids recalculating the past and is the usual practice. |
| D14 | Negative stock is allowed: the ingredient is flagged for review and the average is not recalculated on a negative balance. | As stated in the proposal (section 5.4). |
| D15 | Only waste and manual adjustments are reversed from the screen. Purchase entries are reversed by cancelling the purchase; counts, with another count. | Each reversal has a single path and is never duplicated. |
| D16 | Ingredients marked as not stockable (some packaging, for example) create no movements. An ingredient with stock cannot stop being stockable. | Keeps stock from being stranded. |
| D17 | E2 was built before E3, although the proposal suggested the opposite. | Requested by the owner. |
