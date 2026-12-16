# E5 · Pan producido y merma

> Status: **approved** (2026-12-15). Replaces the original E5 (dashboard).
> Roadmap confirmed by the owner (2026-12-15): E5 pan producido y merma · E6 recetas (opcionales por producto) ·
> E7 ventas de días pasados (solo admin) · E8 dashboard, reportes, exportación y despliegue.
> Business data in examples is illustrative, not real.

## 1. Objetivo

Saber cuánto pan se produjo cada día, cuánto se vendió, cuánto se perdió y cuánto queda disponible para vender.

## 2. Alcance

Incluye:

- Marcar qué productos llevan existencia (pan sí; café o bebidas preparadas no).
- Registrar la producción del día por producto (piezas).
- Registrar merma de pan terminado con motivo.
- Existencia disponible por producto que pasa de un día a otro hasta que se marca como merma.
- Descuento automático al vender y devolución al cancelar una venta.
- Aviso en Vender cuando un producto está en 0 o menos (sin bloquear la venta).
- Consulta por día: producido, vendido, merma y disponible por producto.

Fuera de E5 (después):

- Recetas y descuento automático de ingredientes al producir.
- Costo real del pan (requiere recetas). La merma se muestra en piezas y en su valor a precio de venta, solo como referencia.
- Recetas (E6), ventas de días pasados (E7), dashboard y utilidad (E8).

## 3. Decisiones

| # | Decisión | Estado |
|---|---|---|
| P1 | Con existencia 0 o menos, Vender **avisa pero deja vender**. | Confirmada (2026-12-15) |
| P2 | Admin y cajero registran producción y merma. | Confirmada (2026-12-15) |
| P3 | El cajero revierte solo lo que él registró el mismo día; el admin revierte cualquier producción o merma. | Confirmada (2026-12-15) |
| P4 | Motivos de merma: Duro o viejo · Quemado o mal hecho · Regalo o cortesía · Consumo interno · Otro (con nota obligatoria). | Confirmada (2026-12-15) |
| P5 | Si se vende más de lo registrado, el disponible queda negativo y se muestra en rojo. | Confirmada (2026-12-15) |
| P6 | Casilla "Lleva existencia" en cada producto. | Confirmada (2026-12-15) |
| P7 | El pan no vendido **sigue disponible** al día siguiente, al mismo precio, hasta que se marca como merma. Cambia la recomendación original de la propuesta de diseño ("producido vs. vendido por día, sin existencias de un día a otro"). | Confirmada por el dueño (2026-12-15) |

## 4. Modelo de datos

### `products` (cambio)

| Columna | Tipo | Notas |
|---|---|---|
| `tracks_stock` | boolean | Default `false`. Solo los productos marcados llevan existencia. |
| `current_stock` | integer | Caché de la suma de movimientos. Default 0. |

### `product_movements` (solo inserción)

| Columna | Tipo | Notas |
|---|---|---|
| `id` | uuid v7 | |
| `product_id` | uuid | FK `products` |
| `business_date` | date | Día de operación (America/Monterrey) |
| `type` | text | `production`, `sale`, `sale_cancel`, `waste`, `reversal` |
| `quantity` | integer | Con signo: producción y cancelación suman; venta y merma restan |
| `waste_reason` | text null | Solo en merma (P4) |
| `notes` | text null | Opcional |
| `unit_price` | numeric(12,2) null | Precio de venta vigente al registrar la merma (referencia histórica) |
| `sale_id` | uuid null | En `sale` y `sale_cancel` |
| `reverses_id` | uuid null | En `reversal`: el movimiento que corrige |
| `created_by_id`, `created_at` | | Quién y cuándo |

Invariante: `products.current_stock = Σ product_movements.quantity` para cada producto (igual que en ingredientes, con su verificación).

## 5. Reglas

1. **Producción**: cantidad entera > 0 por producto. Se puede registrar varias veces en el día (por ejemplo, horneada de la mañana y de la tarde); se suman.
2. **Venta**: al confirmar una venta, cada renglón de un producto con `tracks_stock` crea un movimiento `sale` en la misma transacción. Nunca se bloquea por existencia (P1).
3. **Cancelación de venta**: crea `sale_cancel` con las mismas piezas, en la misma transacción que la cancelación.
4. **Merma**: cantidad entera > 0, motivo obligatorio (P4), nota opcional. Guarda el precio de venta vigente.
5. **Correcciones**: nada se borra ni se edita. Una producción o merma equivocada se revierte con un movimiento `reversal` (P3). Una venta solo se corrige cancelándola.
6. **Disponible** = suma de movimientos. Pasa al día siguiente sin hacer nada.
7. **Activar o desactivar `tracks_stock`**: al activar, el producto empieza en 0 y la primera producción lo llena. Al desactivar, deja de mostrarse y de descontarse; sus movimientos se conservan.
8. Las ventas registradas **antes** de activar `tracks_stock` no se descuentan de forma retroactiva.

## 6. Permisos

| Acción | Admin | Cajero |
|---|---|---|
| Registrar producción | Sí | Sí (P2) |
| Registrar merma | Sí | Sí (P2) |
| Revertir producción o merma | Sí | P3 |
| Ver existencias y consulta por día | Sí | Sí |
| Marcar productos con existencia | Sí | No |

## 7. API

| Método | Ruta | Uso |
|---|---|---|
| GET | `/api/product-stock` | Existencia actual por producto con `tracks_stock` |
| POST | `/api/product-movements/production` | Producción del día: lista de `{productId, quantity}` con clave de idempotencia |
| POST | `/api/product-movements/waste` | Merma: `{productId, quantity, reason, notes}` con clave de idempotencia |
| POST | `/api/product-movements/{id}/reverse` | Revierte una producción o merma |
| GET | `/api/product-movements?date=` | Movimientos del día |
| GET | `/api/product-stock/daily?date=` | Por producto: producido, vendido, merma, disponible |

Errores como códigos; el frontend los traduce a español.

## 8. Pantallas (pensadas para celular)

- **Ventas → Producción**: lista de productos con existencia y un campo de piezas por cada uno; un solo botón "Guardar producción". Debajo, lo registrado hoy con opción de revertir.
- **Ventas → Producción → Merma**: producto, piezas, motivo (botones) y nota.
- **Existencias de pan**: por producto, disponible ahora y lo de hoy (producido, vendido, merma). Los negativos en rojo con el texto "revisa la producción registrada".
- **Vender**: cada producto con existencia muestra "quedan N"; en 0 o menos se ve en ámbar y al agregarlo aparece un aviso, pero se agrega.
- **Productos**: casilla "Lleva existencia" (solo admin).

## 9. Relación con otros módulos

- **Ventas (E3)**: confirmar y cancelar una venta crean sus movimientos en la misma transacción.
- **Inventario de ingredientes (E2)**: sin cambios en E5. El descuento por recetas llega después.
- **Recetas (E6)**: al producir un producto con receta se descontarán sus ingredientes.
- **Dashboard (E8)**: usará producido, vendido y merma por día.

## 10. Pruebas automáticas

- Producción suma; venta resta; cancelación devuelve; merma resta con motivo y precio vigente.
- Vender con existencia 0 funciona y deja el disponible en negativo (según P5).
- Revertir una producción o merma crea el movimiento contrario; no se puede revertir dos veces.
- Productos sin `tracks_stock` no generan movimientos.
- Invariante `current_stock = Σ movimientos`.
- Permisos de admin y cajero.
- Frontend: registrar producción, registrar merma, aviso en Vender, consulta por día.

## 11. Estimación

Una entrega similar a E4 en tamaño backend y algo menor en pantallas.

## 12. Detalles técnicos decididos al implementar

- La producción y la merma siempre se registran con la fecha de hoy; capturar días pasados llega con E7.
- Producción y merma llevan clave de idempotencia: reenviar la misma petición no duplica piezas.
- Una producción o merma se revierte una sola vez, con nota opcional. Las ventas no se revierten aquí: se cancelan.
- Cancelar una venta devuelve exactamente las piezas que esa venta descontó (si después se apagó "Lleva existencia", no inventa movimientos). La devolución cuenta en el día en que se cancela.
- Se puede registrar merma de un producto inactivo que aún tiene piezas; producción solo de productos activos.
- Apagar "Lleva existencia" conserva los movimientos; al volver a encenderlo, el disponible sigue desde lo que tenía.
- La consulta por día muestra el disponible al cierre de ese día (suma de movimientos hasta esa fecha).
- Una reversa o una cancelación cuenta en el día en que se hace, no en el día original. Por eso un día puede mostrar "producido" o "vendido" negativo si se corrigió algo de un día anterior; el disponible siempre es correcto.
- La consulta de un día pasado lista los productos que hoy llevan existencia.
- Igual que en ingredientes, `GET /api/product-stock/verify` (solo admin) recalcula el disponible desde los movimientos y reporta diferencias.
- Al vender se bloquean primero, en orden, todos los productos del ticket y después se guarda la venta; así una venta y una producción simultáneas no se bloquean entre sí.
