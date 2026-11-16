# E3 · Productos, ventas y caja

Fecha: 2026-11-16 · Estado: **diseño completo, pendiente de aprobación** (P1–P13 respondidas). No hay código de E3 todavía.

Basado en `docs/propuesta-diseno.md` (secciones 1, 2.2, 3, 4.1, 5.6, 6.2 y 10). Las preguntas de la sección 12 necesitan tu respuesta antes de programar.

---

## 1. Objetivo

Registrar cada venta en el celular en segundos, saber cuánto se vendió (por día, producto y forma de pago) y cuadrar el efectivo de la caja al final del día.

## 2. Alcance

**Incluye**
- Categorías de producto (pan dulce, pan blanco, pastelitos, cafetería…).
- Productos con precio editable e **historial de precios**.
- Cambio de precio de toda una categoría en un paso.
- **Precio de mayoreo** opcional por producto y ventas marcadas como "Mayoreo" (P11).
- Apertura de caja con fondo inicial.
- Pantalla de venta para celular: tocar productos, cantidades, total y cobro.
- Pago en efectivo (con cambio), transferencia o mixto.
- Descuento en monto, con motivo.
- Cancelación de una venta completa, con motivo.
- Retiros y depósitos de efectivo durante el día.
- Corte de caja: efectivo esperado contra contado y su diferencia.
- Consultas: ventas por día, por producto y por forma de pago.

**No incluye** (llega después)
- Descontar ingredientes al vender: no hay recetas. Las ventas **no tocan** el inventario de ingredientes (fase 2).
- Existencias de pan terminado, sobrantes y regalos (fase 4).
- Pago con tarjeta: no hay terminal (fuera del MVP).
- Factura electrónica (CFDI).
- Modo sin internet (ver pregunta P7).
- Lista o agenda de **encargos pendientes** (pedidos para hoy o mañana con fecha de entrega): idea para después. En E3 un encargo se registra como venta normal con Mayoreo al entregarlo y cobrarlo (P13).

## 3. Decisiones ya tomadas (propuesta de diseño)

| Tema | Decisión |
|---|---|
| Usuarios | Dos roles: administrador (dueño) y cajero. |
| Dispositivo | No hay equipo en mostrador: se vende desde un celular con datos móviles. |
| Detalle | Se registra **por producto** (no "pan dulce ×6"), para saber qué se vende más. |
| Pagos | Efectivo y transferencia. Se permite pago mixto. |
| Precios | Editables, nunca fijos en el código. Cada venta guarda el nombre y el precio cobrados. |
| Inmutabilidad | Una venta confirmada no se edita: se cancela con motivo y queda visible. |
| Fecha | Se guarda la hora en UTC y la **fecha de operación** local (Monterrey): una venta a las 11:30 pm cuenta en ese día. |
| Doble toque | Clave de idempotencia por venta: tocar dos veces "Cobrar" no duplica la venta. |
| IDs | UUID v7. Folios legibles aparte: ventas `V-000001`, cortes `K-000001`. |

---

## 4. Modelo de datos

Dinero: `numeric(12,2)`. Todas las tablas tienen `id uuid`, `created_at` y `created_by` donde aplica.

### `product_categories`

| Columna | Tipo | Notas |
|---|---|---|
| name | text, único | "Pan dulce" |
| sort_order | int | Orden en la pantalla de venta. |
| is_active | bool | Se desactiva, no se borra. |

### `products`

| Columna | Tipo | Notas |
|---|---|---|
| name | text, único sin mayúsculas ni acentos | "Concha" |
| category_id | uuid → product_categories | |
| current_price | numeric(12,2) | Copia del último precio vigente. |
| wholesale_price | numeric(12,2), opcional | Precio de mayoreo vigente. Si está vacío, en mayoreo se cobra el precio normal. |
| sale_unit | text | `piece`, `package`, `cup` (pieza, paquete, vaso). |
| sort_order | int | Orden dentro de su categoría. |
| is_active | bool | |

### `product_prices` (historial, solo inserción)

| Columna | Tipo | Notas |
|---|---|---|
| product_id | uuid → products | |
| price_type | text | `retail` (normal) o `wholesale` (mayoreo). |
| price | numeric(12,2), opcional | `> 0`. Vacío en `wholesale` = se quitó el precio de mayoreo. |
| effective_from | timestamptz | Desde cuándo aplica. |
| created_by | uuid → users | Quién lo cambió. |

### `cash_sessions` (una caja por día)

| Columna | Tipo | Notas |
|---|---|---|
| number | int | Folio `K-000001`. |
| business_date | date | Día de operación. |
| opened_at, opened_by | | |
| opening_amount | numeric(12,2) | Fondo inicial. |
| status | text | `open` o `closed`. Solo puede haber **una abierta**. |
| closed_at, closed_by | | |
| expected_cash | numeric(12,2) | Lo calcula el backend al cerrar. |
| counted_cash | numeric(12,2) | Lo que se contó. |
| difference | numeric(12,2) | `contado − esperado`. Negativo = faltante. |
| notes | text | Explicación de la diferencia. |

### `cash_movements` (solo inserción)

| Columna | Tipo | Notas |
|---|---|---|
| cash_session_id | uuid → cash_sessions | |
| type | text | `withdrawal` (retiro) o `deposit` (ingreso que no es venta). |
| amount | numeric(12,2) | `> 0` |
| reason | text | Obligatorio. |

### `sales`

| Columna | Tipo | Notas |
|---|---|---|
| number | int | Folio `V-000001`. |
| cash_session_id | uuid → cash_sessions | La caja abierta al vender. |
| sold_at | timestamptz | |
| business_date | date | Fecha de operación de la caja. |
| subtotal | numeric(12,2) | Σ renglones. |
| is_wholesale | bool | Venta marcada como **Mayoreo** (P11). |
| discount, discount_reason | numeric(12,2), text | Motivo obligatorio si hay descuento. |
| total | numeric(12,2) | `subtotal − discount`, **lo calcula el backend**. |
| status | text | `confirmed` o `cancelled`. |
| cancelled_at, cancelled_by, cancel_reason | | |
| idempotency_key | uuid, único | |

### `sale_items`

| Columna | Tipo | Notas |
|---|---|---|
| sale_id, line_number | | |
| product_id | uuid → products | |
| product_name | text | **Copia** del nombre cobrado. |
| unit_price | numeric(12,2) | **Copia** del precio cobrado: de mayoreo si la venta es de mayoreo y el producto lo tiene; si no, el normal. |
| price_type | text | `retail` o `wholesale`: cuál precio se cobró en este renglón. |
| quantity | int | Piezas, paquetes o vasos (ver P8). |
| amount | numeric(12,2) | `unit_price × quantity`. |

### `sale_payments`

| Columna | Tipo | Notas |
|---|---|---|
| sale_id | uuid → sales | |
| method | text | `cash` o `transfer`. |
| amount | numeric(12,2) | Parte del total pagada con ese método. |
| received | numeric(12,2), opcional | Solo efectivo: lo que dio el cliente. |
| change | numeric(12,2), opcional | `received − amount`. |
| reference | text, opcional | Transferencia (ver P9). |

**Restricciones en la base**: cantidades e importes positivos, `Σ pagos = total`, una sola caja `open`, estados válidos.

---

## 5. Cálculos y reglas

### 5.1 Una venta

```
amount_renglón = precio_vigente × cantidad
subtotal       = Σ amount_renglón
total          = subtotal − descuento          (descuento ≤ subtotal)
Σ pagos        = total
cambio         = recibido − parte_en_efectivo  (recibido ≥ parte en efectivo)
```

El navegador muestra el total al instante, pero el backend **vuelve a calcular todo con los precios vigentes** y no confía en lo que manda el teléfono.

### 5.1.1 Mayoreo (P11)

- Cada producto puede tener un **precio de mayoreo** además del normal. Es opcional.
- Al vender, un interruptor **"Mayoreo"** marca toda la venta. Con el interruptor encendido, **todos los renglones** usan el precio de mayoreo; los productos sin precio de mayoreo se cobran a su precio normal.
- No hay mínimo de piezas (puede ser 1) ni cambio automático por cantidad: solo cuenta el interruptor.
- El precio normal no cambia. El mayoreo es para **pedidos**, no para clientes de mostrador.
- Los pedidos son encargos para el mismo día o el siguiente y se pagan **completos al entregarse** (sin anticipo). Se registran como una venta normal, con Mayoreo encendido, en el momento de entregar y cobrar.
- Las ventas de mayoreo quedan identificadas en la lista, el detalle, las consultas y los reportes. Se pueden filtrar.
- El backend decide el precio de cada renglón según la marca y los precios vigentes; nunca usa el precio que manda el teléfono.

### 5.2 Validaciones

| Regla | Tipo |
|---|---|
| Hay una caja abierta | Error ("Abre la caja primero") |
| Al menos un producto; cantidades enteras > 0 | Error |
| Productos activos | Error |
| Los pagos suman exactamente el total | Error |
| Efectivo recibido ≥ parte en efectivo | Error |
| Descuento con motivo y ≤ subtotal | Error |
| Doble envío con la misma clave | Devuelve la venta ya guardada |

### 5.3 Cancelar una venta

- Se cancela completa, con motivo. Queda visible y tachada.
- Deja de contar en ventas netas y en el efectivo esperado de su caja.
- Si su caja ya se cerró, solo el administrador puede cancelarla. El corte cerrado **no se recalcula**; la cancelación aparece en un reporte de cancelaciones posteriores (ver P4).

### 5.4 Corte de caja

```
efectivo_esperado = fondo_inicial
                  + Σ pagos en efectivo de ventas confirmadas de la caja
                  + Σ depósitos − Σ retiros
diferencia        = efectivo_contado − efectivo_esperado
```

- Al cerrar, se captura el efectivo contado. El sistema calcula la diferencia y pide una nota si no es cero.
- Una caja cerrada no acepta ventas ni movimientos. Para vender de nuevo se abre otra.
- Las transferencias no entran al efectivo esperado: se muestran aparte para comparar con la app del banco.

### 5.5 Precios

- Cambiar un precio (normal o de mayoreo) inserta un renglón en el historial y actualiza el precio vigente. Las ventas pasadas no cambian.
- "Cambiar precio de toda la categoría" actualiza todos los productos activos de esa categoría en un paso (cada uno con su renglón de historial).

---

## 6. Permisos

| Acción | Administrador | Cajero |
|---|---|---|
| Vender, cobrar | Sí | Sí |
| Abrir caja, retiros y depósitos, corte | Sí | Sí |
| Ver ventas del día de su caja | Sí | Sí |
| Cancelar una venta de la caja abierta | Sí | Sí, con motivo (P4) |
| Cancelar una venta de una caja cerrada | Sí | No |
| Marcar una venta como Mayoreo | Sí | Sí (P12) |
| Productos, categorías y precios | Sí | No |
| Consultas de días anteriores y reportes | Sí | No |
| Ver costos, compras, inventario, gastos | Sí | No |

---

## 7. API

| Método y ruta | Quién | Qué hace |
|---|---|---|
| `GET /api/product-categories` · `POST` · `PUT /{id}` · `PATCH /{id}/active` | Lectura: ambos. Cambios: admin | Categorías |
| `GET /api/products?categoryId=&active=` | Ambos | Productos con precio vigente |
| `POST /api/products` · `PUT /{id}` · `PATCH /{id}/active` | Admin | Alta y edición |
| `POST /api/products/{id}/price` | Admin | Cambia precio normal o de mayoreo (historial) |
| `POST /api/product-categories/{id}/price` | Admin | Cambia precio de toda la categoría |
| `GET /api/products/{id}/price-history` | Admin | Historial de precios |
| `GET /api/cash-sessions/current` | Ambos | Caja abierta (o ninguna) con sus totales |
| `POST /api/cash-sessions` | Ambos | Abre caja con fondo |
| `POST /api/cash-sessions/{id}/movements` | Ambos | Retiro o depósito |
| `POST /api/cash-sessions/{id}/close` | Ambos | Corte: efectivo contado y nota |
| `GET /api/cash-sessions?from=&to=` · `GET /{id}` | Admin | Historial de cortes |
| `POST /api/sales` | Ambos | Registra la venta (idempotente) |
| `GET /api/sales?date=&productId=&method=&status=&wholesale=` · `GET /{id}` | Ambos (cajero: solo su caja abierta) | Lista y detalle |
| `POST /api/sales/{id}/cancel` | Ver permisos | Cancela con motivo |
| `GET /api/reports/sales?from=&to=&groupBy=day|product|method&wholesale=` | Admin | Consultas (separando mayoreo y mostrador) |

---

## 8. Pantallas

Menú **Ventas** (para ambos roles) y **Productos** (solo administrador).

**8.1 Vender** (la pantalla principal del cajero, pensada para 5 productos en menos de 15 segundos)
- Arriba, pestañas por categoría. Abajo, una cuadrícula de botones grandes: nombre y precio.
- Tocar un producto lo agrega; tocarlo otra vez suma uno. En el resumen, botones − y + por renglón.
- Barra fija abajo: número de piezas, total y botón **Cobrar**.
- Si no hay caja abierta, en lugar de la cuadrícula aparece **"Abrir caja"**, con el campo del fondo inicial vacío (P3).

**8.2 Cobrar**
- Botones grandes: **Efectivo**, **Transferencia**, **Mixto**.
- Efectivo: botones de billetes rápidos ($50, $100, $200, $500, exacto) y el **cambio** calculado en grande.
- Interruptor **Mayoreo**: al encenderlo, los precios del ticket cambian a los de mayoreo y el total se recalcula.
- Descuento opcional (monto y motivo).
- "Confirmar" guarda la venta y deja la pantalla lista para la siguiente.

**8.3 Ventas de hoy**
- Lista de ventas de la caja abierta: folio, hora, total y forma de pago. Las canceladas, tachadas.
- Detalle con "Cancelar venta" (motivo y confirmación).

**8.4 Caja**
- Fondo, ventas en efectivo, transferencias, retiros y depósitos de la caja abierta.
- Botones "Registrar retiro" y "Registrar ingreso".
- **Corte a ciegas** (P6): primero capturas el efectivo contado y después ves el esperado y la diferencia.

**8.5 Productos** (administrador)
- Categorías con su orden y productos con precio vigente.
- Cambiar precio de un producto (normal y de mayoreo) o de toda la categoría; historial de precios.

**8.6 Consultas** (administrador)
- Por rango de fechas: ventas por día, por producto (piezas e importe) y por forma de pago, separando mayoreo y mostrador. Cortes de caja con su diferencia.

---

## 9. Relación con otros módulos

- **Inventario (E2)**: ninguna por ahora. Las ventas no descuentan ingredientes; eso llega con recetas y producción (fase 2).
- **Gastos (E4)**: los retiros de caja para pagar un gasto se registran aquí como retiro; en E4 se podrá ligar el retiro al gasto.
- **Dashboard (E5)**: ventas netas y cobros por método salen de aquí, con calidad "exacto".

---

## 10. Datos iniciales

- No hay datos iniciales de productos (P1): las categorías, los productos y sus precios los das de alta tú en la pantalla de Productos. Nada se inventa.

---

## 11. Pruebas automáticas

**Cálculos**
- 3 conchas a $X + 2 cafés a $Y → total correcto; descuento con motivo; descuento mayor al subtotal → rechazado.
- Pago mixto: la suma debe ser igual al total; cambio = recibido − parte en efectivo.
- Venta de mayoreo: usa el precio de mayoreo de cada producto y el normal donde no lo hay, desde 1 pieza.

**API (PostgreSQL real)**
- Sin caja abierta → no se puede vender. Solo una caja abierta a la vez.
- Doble envío con la misma clave → una sola venta.
- El precio y el total que manda el teléfono se ignoran; manda el precio vigente.
- Cambiar un precio no altera ventas pasadas.
- Cancelar → excluida de ventas y del efectivo esperado; no se puede cancelar dos veces.
- Corte: fondo + efectivo − retiros + depósitos = esperado; la diferencia se guarda; caja cerrada no acepta ventas.
- Venta a las 11:30 pm de Monterrey → cuenta en ese día.
- Permisos de la sección 6 (el cajero recibe 403 donde corresponde).

**Pantallas**
- Tocar productos arma el ticket y el total; el cambio se calcula al instante.
- Doble toque en "Confirmar" no duplica la venta.
- Sin caja abierta se pide abrirla.

---

## 12. Respuestas (2026-11-16)

| # | Pregunta | Respuesta |
|---|---|---|
| P1 | Lista de categorías, productos y precios. | **Los capturas tú** en la pantalla de Productos. No hay datos iniciales de productos. |
| P2 | Café: tamaños y precios. | **Un solo tamaño por tipo de café** por ahora. Cada tamaño es un producto, así que agregar más después no cambia nada. |
| P3 | Fondo de caja. | **Varía cada día**: se captura al abrir la caja, con el campo vacío (sin prellenar). |
| P4 | ¿El cajero cancela ventas? | **Sí**, con motivo, solo de la caja abierta. Las de días cerrados, solo el administrador. |
| P5 | ¿El cajero da descuentos? | **Sí**, con motivo obligatorio. |
| P6 | Corte a ciegas. | **Sí**: primero captura lo contado y después ve la diferencia. |
| P7 | Sin internet. | Se anota en papel y se captura al volver la señal. **Sin modo sin conexión.** |
| P8 | Unidades de venta. | **Todo por pieza** (cantidades enteras). |
| P9 | Referencia de transferencia. | **Campo opcional.** |
| P10 | Caja diaria. | **Una caja por día.** La puede abrir y cerrar el cajero o el administrador. |
| P11 | Mayoreo. | **Marca manual (opción C).** Cada producto tiene un precio de mayoreo opcional. Un interruptor "Mayoreo" en la venta aplica ese precio a todos los renglones, sin mínimo de piezas. Solo para pedidos; las ventas de mayoreo se identifican en consultas y reportes. Ver 5.1.1. |
| P12 | ¿El cajero puede marcar Mayoreo? | **Sí.** |
| P13 | ¿Qué son los pedidos? | **Encargos para el mismo día o el siguiente, pagados completos al entregarse, sin anticipo.** En E3 se registran como venta con Mayoreo al entregar y cobrar. La agenda de encargos pendientes queda para después. |

## 13. Estimación

E3 completo (backend, pantallas y pruebas) en **3 entregas**:
1. Productos y precios: categorías, productos, precio normal y de mayoreo, cambio de precio individual y por categoría, historial.
2. Caja y venta: abrir caja, pantalla de venta con interruptor Mayoreo, cobro (efectivo, transferencia, mixto), ventas del día.
3. Cancelaciones, retiros y depósitos, corte de caja a ciegas y consultas (separando mayoreo y mostrador).
