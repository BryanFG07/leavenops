# E6 · Recipes

> Status: **approved** (2026-12-17), implemented.

## 1. Goal

Know what each bread costs to make and how much it leaves, and have ingredient inventory go down by itself when the
production of a bread with a recipe is recorded. A recipe is **optional**: a bread without one works as before.

## 2. Scope

Included:

- One recipe per product, captured **per batch** (batch ingredients + pieces it yields) or **per piece** (what one piece
  takes; stored as a batch with a yield of 1).
- Cost per batch and per piece, and margin against the sale price and, when there is one, the wholesale price.
- Recipe versions.
- Ingredient deduction when production (E5) is recorded, and return when it is reversed.

Outside E6: sub-recipes or base doughs, indirect costs (labor, gas, electricity, packaging) and reports (E8).

Tests use example data marked as such, not real recipes.

## 3. Decisions

All confirmed on 2026-12-17.

| # | Decision |
|---|---|
| P1 | Optional recipe per product, per batch or per piece (piece = batch with a yield of 1). Same data model. |
| P2 | Recording the production of a bread with a recipe deducts its ingredients in the same transaction; reversing it returns them. |
| P3 | Recipes, costs and margins: only the admin captures and sees them. |
| P4 | Cost uses the current weighted average cost of each ingredient; if any is missing, the result is "incomplete". |
| P5 | Changing a recipe that was already used creates a new version and keeps the old one. Each production stores its version. |
| P6 | Units g/kg, ml/L or piece, converted to the ingredient's base unit; incompatible units are rejected. |
| P7 | If an ingredient goes negative on production, there is only a notice; production is not blocked. |

## 4. Model

- `recipes`: id, product_id, version (1, 2, …), yield_pieces (integer ≥ 1), notes, retired_at, created_by_id, created_at.
  The current version of a product is the one without `retired_at` (at most one per product).
- `recipe_items`: id, recipe_id, line_number, ingredient_id, quantity (in the captured unit), unit_id,
  base_quantity (converted to the ingredient's base unit).
- `product_movements` (E5) gains `recipe_id` (version used) and `ingredients_cost` (cost of the deducted ingredients, a
  snapshot) on production movements.
- `inventory_movements` (E2) gains the `production` type and the `product_movement` source: each deducted ingredient
  points to the production movement that caused it.

## 5. Rules

- Line cost = base_quantity × the ingredient's current average cost. Batch cost = sum; piece cost = batch ÷ yield.
  Margin = (price − piece cost) ÷ price.
- Saving a recipe that has not been used edits it; saving one already used creates the next version.
- Removing the recipe retires it (it is not deleted); the bread works without a recipe again.
- Producing N pieces: each ingredient goes down by base_quantity × N ÷ yield, valued at the average cost (the average does
  not move). Reversing the production returns exactly what was deducted, at the same cost.

## 6. Screens

- **Productos → Receta** (admin only): capture per batch or per piece, ingredients with quantity and unit, cost per line,
  batch and piece, normal and wholesale margin, "incomplete" notice and earlier versions.
- **Productos**: each bread with a recipe shows its cost per piece and margin.
- **Producción**: if saving leaves an ingredient negative, a notice lists its name.

## 7. Technical details decided during implementation

- **Before the initial count** production moves no ingredients (like purchases), but it does store the version and cost.
  If the initial count is recorded with a past date, it deducts at that moment what later productions used (those not
  reversed).
- **Ingredient cost**: weighted average; if there is none yet (before the initial count, or ingredients that keep no
  stock), the last purchase cost. What is deducted from inventory is valued at the average; without one, the cost of that
  production is incomplete.
- **Ingredients that keep no stock**: they count in the cost and are not deducted.
- **Shortage notice**: seen by admin and cashier, only with the names of the ingredients this production took negative (an
  ingredient already negative is not repeated).
- **Partial production**: the proportion is deducted (pieces ÷ yield).
- **Reversing** returns each ingredient at the cost it left with; an exit without cost does not change the average.
- **Limit**: at most 100 kg, L or pieces of an ingredient per piece produced.
- Editing a recipe not yet used corrects it in place; the version only goes up once it has been used.
- The cost of earlier versions is shown at today's prices; each production keeps its own.
- The initial count does not deduct productions made on the count day (like purchases): what was counted is assumed to
  reflect what was used that day. Later ones are deducted at the average in force when the count is saved.
- If an ingredient stops keeping stock (only allowed at zero), reversing an earlier production returns nothing to it.
- An ingredient's base unit is fixed as soon as it is in a recipe or has inventory movements.
- The ingredient cost of a production is rounded once, on the total; movements are rounded per line, so they may differ by
  cents.
