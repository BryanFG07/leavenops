# E6 — Recetas

> Estado: **aprobado** (2026-12-17). Hoja de ruta: E5 inventario de pan y merma (hecho) · **E6 recetas** · E7 ventas de días
> pasados (solo admin) · E8 dashboard y reportes.

## 1. Objetivo

Saber cuánto cuesta hacer cada pan y cuánto deja, y que el inventario de ingredientes baje solo cuando se registra la
producción de un pan con receta. La receta es **opcional**: un pan sin receta funciona igual que hoy.

## 2. Alcance

Entra:

- Receta por producto, capturada **por tanda** (ingredientes de la tanda + piezas que rinde) o **por pieza** (lo que lleva
  una pieza; se guarda como tanda con rendimiento 1).
- Costo por tanda y por pieza, y margen contra el precio de venta y, si existe, contra el de mayoreo.
- Versiones de la receta.
- Descuento de ingredientes al registrar producción (E5) y regreso al revertirla.

Fuera de E6: subrecetas o masas base, costos indirectos (mano de obra, gas, luz, empaques) y reportes (E8).

No hay recetas reales todavía: las pruebas y la E2E usan datos de ejemplo marcados como tal.

## 3. Decisiones

| # | Decisión | Estado |
|---|---|---|
| P1 | Receta opcional por producto, por tanda o por pieza (pieza = tanda con rendimiento 1). Mismo modelo de datos. | Confirmada (2026-12-17) |
| P2 | Al registrar producción de un pan con receta se descuentan sus ingredientes en la misma transacción; al revertirla regresan. | Confirmada |
| P3 | Recetas, costos y márgenes: solo el admin los captura y los ve. | Confirmada |
| P4 | Costo con el costo promedio ponderado actual de cada ingrediente; si falta alguno, el resultado es "incompleto". | Confirmada |
| P5 | Si se cambia una receta que ya se usó, se crea una versión nueva y la anterior se conserva. Cada producción guarda su versión. | Confirmada |
| P6 | Unidades g/kg, ml/L o pieza, convertidas a la unidad base del ingrediente; unidades incompatibles se rechazan. | Confirmada |
| P7 | Si un ingrediente queda negativo al producir, solo se avisa; la producción no se bloquea. | Confirmada |

## 4. Modelo

- `recipes`: id, product_id, version (1, 2, …), yield_pieces (entero ≥ 1), notes, retired_at, created_by_id, created_at.
  La versión vigente de un producto es la que no tiene `retired_at` (a lo más una por producto).
- `recipe_items`: id, recipe_id, line_number, ingredient_id, quantity (en la unidad capturada), unit_id,
  base_quantity (convertida a la unidad base del ingrediente).
- `product_movements` (E5) suma `recipe_id` (versión usada) y `ingredients_cost` (costo de los ingredientes descontados,
  foto del momento) en los movimientos de producción.
- `inventory_movements` (E2) suma el tipo `production` y el origen `product_movement`: cada ingrediente descontado apunta
  al movimiento de producción que lo originó.

## 5. Reglas

- Costo de una línea = base_quantity × costo promedio actual del ingrediente. Costo por tanda = suma; por pieza = tanda ÷
  rendimiento. Margen = (precio − costo por pieza) ÷ precio.
- Guardar una receta que no se ha usado la edita; guardar una que ya se usó crea la versión siguiente.
- Quitar la receta la retira (no se borra); el pan vuelve a funcionar sin receta.
- Al producir N piezas: cada ingrediente baja base_quantity × N ÷ rendimiento, valuado al costo promedio (no mueve el
  promedio). Revertir la producción regresa exactamente lo descontado, al mismo costo.

## 6. Pantallas

- **Productos → Receta** (solo admin): capturar por tanda o por pieza, ingredientes con cantidad y unidad, costo por línea,
  por tanda y por pieza, margen normal y de mayoreo, aviso de "incompleto" y versiones anteriores.
- **Productos**: cada pan con receta muestra su costo por pieza y margen.
- **Producción**: si al guardar algún ingrediente queda negativo, aparece un aviso con sus nombres.

## 7. Detalles técnicos decididos al implementar

- **Antes del conteo inicial** la producción no mueve ingredientes (igual que las compras), pero sí guarda versión y costo.
  Si el conteo inicial se registra con fecha pasada, descuenta en ese momento lo que usaron las producciones posteriores
  a esa fecha (no revertidas).
- **Costo de un ingrediente**: promedio ponderado; si todavía no tiene (antes del conteo inicial o ingredientes que no
  llevan inventario), el último costo de compra. Lo que se descuenta del inventario se valúa al promedio; si no tiene
  promedio, el costo de esa producción queda incompleto.
- **Ingredientes que no llevan inventario**: cuentan en el costo, no se descuentan.
- **Aviso de faltante**: lo ven admin y cajero, solo con el nombre del ingrediente que esta producción dejó en negativo
  (si ya estaba negativo no se repite).
- **Producción parcial**: se descuenta la proporción (piezas ÷ rendimiento).
- **Revertir** regresa cada ingrediente al costo con que salió; una salida que no tenía costo no altera el promedio.
- **Límite**: a lo más 100 kg, L o piezas de un ingrediente por pieza producida.
- Editar una receta aún no usada la corrige en el lugar; la versión solo sube cuando ya se usó.
- El costo de versiones anteriores se muestra con los precios de hoy; cada producción guarda el suyo.
- El conteo inicial no descuenta las producciones del mismo día del conteo (igual que las compras): se asume que lo
  contado ya refleja lo usado ese día. Las posteriores se descuentan al promedio vigente al guardar el conteo.
- Si un ingrediente deja de llevar inventario (solo se permite con existencia en cero), revertir una producción
  anterior no le regresa nada.
- La unidad base de un ingrediente queda fija en cuanto está en una receta o tiene movimientos de inventario.
- El costo de ingredientes de una producción se redondea una vez al total; los movimientos se redondean por renglón,
  así que pueden diferir por centavos.
