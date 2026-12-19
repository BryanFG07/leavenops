# Decisions made in E3

Date: 2026-11-16. The approved design is in [e3-sales-cash-register.md](e3-sales-cash-register.md); this file only covers the points it left open.

D18–D21 change behavior and were confirmed by the owner on 2026-11-27. D22–D29 are technical details kept as recommended.

| # | Decision | Why |
|---|---|---|
| D18 | If the register of an earlier day is still open (the close-out was forgotten), nothing can be sold until it is closed. The sales screen says so and leads to the register. | Each sale counts on the right day and each close-out covers a single day. |
| D19 | Another register can be opened on the same day after closing one (closed by mistake, for example). It is for exceptional cases; one register per day is the norm. Two can never be open at once. | Blocking it would stop sales for the rest of the day. |
| D20 | The close-out does not require a note. If there is a difference, the screen shows it afterwards and asks why; the note is stored apart and the count no longer changes. | If the server rejected the close-out for a missing note, the cashier would learn that it does not balance and could adjust the count, and it would no longer be blind. |
| D21 | While the register is open, the cashier does **not** see cash sales, on screen or in the API (`cashSales` is empty for that role), nor the day's total. They still see the opening amount, their withdrawals and deposits, and transfers. After closing they see the expected cash and the difference. The administrator sees everything. | The cashier cannot work out the expected cash before counting. Individual sale amounts stay visible, because they are needed to review or cancel a sale. |
| D22 | A cashier who tries to cancel a sale from a closed register is told it is closed; only the administrator can (P4). A sale cancelled after the close-out is listed in its detail and the close-out is not recalculated. | Required by the design (5.3). |
| D23 | The discount must be **lower** than the subtotal: a sale total is always above zero. | A $0 sale leaves no payment trace. |
| D24 | Each sale accepts at most one cash payment and one transfer ("mixed"). Received and change only exist for cash; the reference, only for transfers. | Covers the three cases in the design without extra screens. |
| D25 | If a product appears twice on a ticket, it is merged into one line. At most 100 lines and 9,999 pieces per product. | Avoids typos and duplicate lines. |
| D26 | The cashier can read the list of products and prices, because it is needed to sell. Changing them is still administrator only. | Without it the sales screen could not show the products. |
| D27 | "Today's sales": the cashier sees the sales of the open register; the administrator sees those dated today (every register of the day). | The cashier sees only their own day, never closed registers. |
| D28 | In the queries, "by product" shows each line amount **before** the sale discount. Net sales (at the top) do deduct it. | A discount applies to the whole sale and cannot be split exactly among products. The screen explains it. |
| D29 | Limits: opening amount, payments, withdrawals and deposits up to $1,000,000; query ranges of up to one year. Numbers (`V-000001`, `K-000001`) may skip one if a save fails halfway (as in D8). | They catch typos. |
