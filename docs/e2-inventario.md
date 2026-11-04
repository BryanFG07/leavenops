# E2 · Inventario

Fecha: 2026-11-04 · Estado: **borrador para revisión**. Lo escribí y lo implementé en una rama aparte (`feat/e2-inventory`) para que lo revises; nada de esto está en `main`. Las decisiones que necesitan tu confirmación están marcadas como **(confirmar)** y reunidas en `docs/decisiones-e1-e2.md`.

Basado en `docs/propuesta-diseno.md` (secciones 5.2–5.4, 6.2 y 10) y en la sección 9 de `docs/e1-catalogos-compras.md`.

---

## 1. Objetivo

Saber cuánto hay de cada ingrediente y cuánto vale, sin inventar datos: las existencias **arrancan con tu conteo físico inicial** y desde ahí solo cambian por movimientos trazables (compras, mermas, ajustes y conteos).

## 2. Alcance

**Incluye**
- Movimientos de inventario de solo inserción, con reversa por movimiento compensatorio.
- Conteo inicial (una sola vez) y conteos periódicos que registran el consumo por diferencia.
- Entradas automáticas por compra **posteriores** al conteo inicial, y su reversa al cancelar la compra.
- Mermas y ajustes manuales con motivo.
- Costo promedio ponderado por ingrediente y valor del inventario.
- Pantalla de existencias con alertas de mínimo y de existencia negativa.

**No incluye**
- Recetas, producción y consumo por receta (fase 2).
- Pan terminado (fase 2).
- Equivalencias entre dimensiones (1 huevo = 60 g).

## 3. Reglas

### 3.1 Existencias = suma de movimientos

```
existencia(ingrediente) = Σ inventory_movements.quantity      (entradas +, salidas −, en unidad base)
```

`ingredients.current_stock` y `ingredients.average_cost` son copias derivadas, actualizadas en la misma transacción que cada movimiento. Hay un endpoint de verificación que recalcula todo desde los movimientos y reporta diferencias.

Los movimientos **nunca se editan ni se borran**. Un error se corrige con un movimiento `reversal` que apunta al original (`reverses_id`) y tiene la cantidad y el valor contrarios. Un movimiento solo se puede revertir una vez.

### 3.2 Tipos de movimiento

| Tipo | Signo | Origen | Costo unitario |
|---|---|---|---|
| `opening` | + | Conteo inicial | Costo de la última compra con fecha igual o anterior al conteo; si no hay, queda "sin costo" |
| `purchase` | + | Renglón de compra confirmada posterior al conteo inicial | Costo unitario del renglón |
| `count_consumption` | − | Conteo periódico: se contó menos de lo esperado | Costo promedio vigente |
| `count_surplus` | + | Conteo periódico: se contó más de lo esperado | Costo promedio vigente |
| `waste` | − | Merma registrada a mano (se quemó, se echó a perder) | Costo promedio vigente |
| `adjustment` | ± | Ajuste manual con motivo | Costo promedio vigente |
| `reversal` | contrario al original | Reversa de cualquier movimiento | El del movimiento original |

Un índice único por origen (`source_type`, `source_id`, `type`) impide que una misma compra o conteo genere dos veces su movimiento. El conteo inicial y las entradas o reversas de compras se serializan con un mismo bloqueo, así que una compra guardada o cancelada mientras se guarda el conteo entra (o sale) exactamente una vez.

### 3.3 Conteo inicial

- Se captura una sola vez: fecha del conteo y cantidad contada de cada ingrediente inventariable. Los que no captures quedan en 0.
- Las compras con fecha **igual o anterior** al conteo **no** generan entrada: ya están dentro de lo contado. **(confirmar: supone que cuentas al cierre del día; si cuentas en la mañana antes de recibir, las compras de ese día deberían entrar)**.
- Las compras con fecha **posterior** generan su entrada. Si ya las habías capturado antes de confirmar el conteo, sus entradas se generan al confirmarlo. No hay que recapturar nada.
- El costo inicial de cada ingrediente es el de su última compra con fecha igual o anterior al conteo (nunca una posterior, que ya entra como compra). Si no hay ninguna, aparece como "sin costo" hasta su primera compra. **(confirmar)**

### 3.4 Conteos periódicos

- Solo después del conteo inicial y siempre con la fecha de hoy: se compara contra la existencia en ese momento, así que un conteo con fecha pasada contaría como consumo las compras posteriores. Captura las compras pendientes antes de contar.
- Solo cuentas los ingredientes que captures; no hace falta contarlo todo.
- Para cada ingrediente contado: `esperado = existencia al guardar`, `diferencia = contado − esperado`.
- Diferencia negativa → `count_consumption` (lo que se usó o se perdió sin registrar). Positiva → `count_surplus`.
- Es el mecanismo del MVP para que el inventario baje sin recetas (propuesta, sección 5.3).

### 3.5 Costo promedio ponderado

Al entrar mercancía (`opening`, `purchase`):

```
nuevo_promedio = (existencia × promedio + cantidad × costo_entrada) / (existencia + cantidad)
```

- Si la existencia previa es 0 o negativa, el nuevo promedio es el costo de la entrada.
- Las salidas y los ajustes se valúan al promedio vigente y ese costo **se guarda en el movimiento**: cambiar después el precio de la harina no altera el pasado.
- Una reversa de entrada quita su valor: `(existencia × promedio − cantidad × costo) / (existencia − cantidad)` si queda existencia positiva y el resultado es mayor que 0; si no, el promedio no cambia.
- Revertir una merma o un ajuste de un ingrediente "sin costo" no le inventa costo.
- El orden de cálculo es el orden en que se registran los movimientos (no la fecha del ticket). **(confirmar; es lo habitual y evita recalcular el pasado)**

### 3.6 Existencia negativa

Se permite (se usó más de lo registrado) con advertencia: mientras la existencia sea negativa, el ingrediente aparece como **"revisar"**. El promedio no se recalcula con saldo negativo.

Un ingrediente con existencias no puede dejar de ser inventariable: primero se llevan a cero con un conteo o ajuste.

### 3.7 Cancelar una compra

Si la compra había generado entradas, al cancelarla se generan sus reversas en la misma transacción. Si no las había generado (anterior al conteo inicial o sin conteo), no pasa nada en inventario.

## 4. Modelo de datos

### `inventory_movements` (solo inserción)

| Columna | Tipo | Notas |
|---|---|---|
| ingredient_id | uuid → ingredients | |
| occurred_on | date | Fecha de operación (Monterrey). |
| type | text | Ver 3.2. |
| quantity | numeric(16,6) | Con signo, en unidad base. Nunca 0. |
| unit_cost | numeric(18,6) | Costo por unidad base aplicado. |
| total_cost | numeric(14,2) | `quantity × unit_cost`, con signo. |
| source_type, source_id | text, uuid | `purchase_item`, `stock_count_item`, `manual`. |
| reverses_id | uuid → inventory_movements, único | Solo en reversas. |
| reason | text | Obligatorio en mermas, ajustes y reversas manuales. |
| created_by | uuid → users | |

### `ingredients` (columnas nuevas, derivadas)

`current_stock numeric(16,6)`, `average_cost numeric(18,6)`. "Revisar" se calcula (`current_stock < 0`), no se guarda.

### `stock_counts` / `stock_count_items`

`stock_counts`: counted_on, type (`opening`, `periodic`), notes, created_by, created_at. Un solo `opening`.

`stock_count_items`: stock_count_id, ingredient_id, expected_quantity, counted_quantity, difference, unit_cost.

Un conteo se guarda ya confirmado en un solo paso: en el celular no conviene dejar conteos a medias en el servidor. **(confirmar)** El borrador vive en el teléfono, como en las compras.

## 5. API (solo administrador)

| Método y ruta | Qué hace |
|---|---|
| `GET /api/inventory` | Existencias, promedio, valor, mínimo y alertas por ingrediente; valor total |
| `GET /api/inventory/{ingredientId}/movements` | Movimientos del ingrediente, más reciente primero |
| `POST /api/inventory/movements` | Merma o ajuste manual con motivo |
| `POST /api/inventory/movements/{id}/reverse` | Reversa de un movimiento manual, con motivo |
| `GET /api/inventory/counts` | Conteos registrados |
| `GET /api/inventory/counts/{id}` | Detalle de un conteo |
| `POST /api/inventory/counts` | Registra un conteo (inicial o periódico) |
| `GET /api/inventory/verify` | Compara las copias derivadas contra la suma de movimientos |

## 6. Pantallas

Menú **Inventario** (con pestañas Existencias · Conteos):
- **Existencias:** lista con búsqueda; cada ingrediente muestra existencia, costo promedio, valor y alertas ("bajo mínimo", "revisar", "sin costo"). Arriba, el valor total. Si no hay conteo inicial, un aviso grande con el botón **"Capturar conteo inicial"**.
- **Detalle:** movimientos del ingrediente y botones "Registrar merma" y "Ajustar".
- **Conteo:** lista de ingredientes inventariables con un campo por ingrediente; muestra lo esperado (en periódicos) y la diferencia al instante. Borrador guardado en el teléfono.

## 7. Pruebas

- Promedio ponderado: secuencia de entradas y salidas con resultado conocido; existencia 0; existencia negativa.
- Conteo inicial: crea `opening`; compras anteriores sin entrada; compras posteriores ya capturadas reciben su entrada al confirmar; compras posteriores nuevas generan entrada.
- Conteo periódico: sistema 10 kg, contado 7 kg → `count_consumption` de −3 kg valuado al promedio.
- Cancelar compra con entrada → reversa; existencia y promedio como antes.
- Merma y ajuste con motivo; reversa única.
- Invariante: `current_stock == Σ quantity` para todo ingrediente.
- El cajero recibe 403 en todo E2.
