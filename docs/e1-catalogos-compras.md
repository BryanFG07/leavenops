# E1 · Catálogos y compras

Fecha: 2026-10-25 · Estado: **aprobado** (2026-11-04)

---

## 1. Objetivo

Que puedas dejar el Excel de compras desde el primer día. Registras cada ticket en el celular o la computadora, y el sistema calcula solo la cantidad total y el costo por kg/L/pieza. Además guarda el historial de precios de cada ingrediente.

## 2. Alcance

**Incluye**
- Unidades de medida: kg, g, L, ml, pieza.
- Catálogo de ingredientes e insumos.
- Catálogo de proveedores.
- Presentaciones frecuentes ("Costal 25 kg", "Manga 1 kg"), para capturar más rápido.
- Registro de compras con varios renglones por ticket.
- Cancelación de compras con motivo.
- Lista y filtros de compras, y su detalle.
- Historial de precios por ingrediente.

**No incluye** (llega después)
- Existencias e inventario: **E2**. En E1 las compras se guardan, pero todavía no suman existencias (ver sección 9).
- Abonos a proveedores y cuentas por pagar: fase posterior. En E1 solo se marca el estado de pago.
- Adjuntar foto del ticket: E4, junto con gastos, porque usan el mismo mecanismo.
- Equivalencias entre dimensiones distintas (por ejemplo, 1 huevo = 60 g): se agregan cuando lleguen las recetas.

## 3. Decisiones confirmadas

| Tema | Decisión |
|---|---|
| Datos del Excel | **No se migran compras.** Se empieza limpio. |
| Catálogo inicial | Unidades fijas. Ingredientes y proveedores: ver pregunta P1. |
| Granillo de colores | Un solo ingrediente con dos marcas (Brillapan, Multiprimavera). |
| Marca A | Ingrediente "Polvo para hornear", marca "Marca A". |
| Presentación "Mano" | Se llama "Manga". |
| IDs | UUID v7. Las compras llevan además un folio legible: `C-000001`. |
| Permisos | Todo E1 es **solo para administrador**. El cajero no ve compras ni costos. |

---

## 4. Modelo de datos

Todas las tablas tienen `id uuid`, `created_at` y `updated_at`. Cantidades: `numeric(16,6)`. Dinero: `numeric(12,2)`. Costos unitarios: `numeric(18,6)`.

### `units` (fija, datos semilla)

| Columna | Tipo | Notas |
|---|---|---|
| code | text, único | `kg`, `g`, `l`, `ml`, `pc` |
| name | text | "Kilogramo", "Gramo"… (se muestra en español) |
| dimension | text | `mass`, `volume`, `count` |
| factor_to_base | numeric | kg=1, g=0.001, l=1, ml=0.001, pc=1 |

La unidad base de cada dimensión es **kg, L y pieza**. Solo se convierte dentro de la misma dimensión: g↔kg sí, kg↔L nunca.

### `ingredients`

| Columna | Tipo | Notas |
|---|---|---|
| name | text, único sin distinguir mayúsculas ni acentos | "Harina de trigo" |
| category | text | `ingredient`, `filling` (rellenos), `topping` (granillos, coco), `packaging`, `coffee`, `other` |
| base_unit_id | uuid → units | kg, L o pieza. **No se puede cambiar** después de la primera compra. |
| is_stockable | bool | Si cuenta para el inventario (E2). Por defecto, sí. |
| min_stock | numeric, opcional | Para las alertas de E2. Se puede llenar desde ahora. |
| last_unit_cost | numeric, derivado | Costo por unidad base de la compra más reciente. Se recalcula, no se edita. |
| last_purchased_on | date, derivado | |
| notes | text, opcional | |
| is_active | bool | Se desactiva, no se borra. |

### `suppliers`

| Columna | Tipo | Notas |
|---|---|---|
| name | text, único | Ejemplo: "Proveedor A", "Proveedor B" |
| phone | text, opcional | |
| notes | text, opcional | |
| is_active | bool | |

### `packages` (presentaciones frecuentes)

| Columna | Tipo | Notas |
|---|---|---|
| ingredient_id | uuid → ingredients | |
| name | text | "Costal", "Bolsa", "Manga", "Botecito" |
| brand | text, opcional | "Selecta", "Nevada Oro" |
| size | numeric | 25, 0.45, 1… |
| unit_id | uuid → units | Debe ser de la misma dimensión que la unidad base del ingrediente. |
| is_bulk | bool | `true` para producto a granel ("Suelto"): se captura el peso, no el número de envases. |
| is_active | bool | |

No hace falta darlas de alta antes: **al registrar una compra con una presentación nueva, el sistema ofrece guardarla** para la próxima.

### `purchases` (encabezado del ticket)

| Columna | Tipo | Notas |
|---|---|---|
| number | int, único, secuencial | Se muestra como `C-000001`. No se usa en URLs. |
| purchased_on | date | Fecha del ticket, hora de Monterrey. |
| supplier_id | uuid → suppliers | |
| payment_method | text | `cash`, `transfer`, `card`. Siempre de contado (P3): no hay estado de pago. |
| total | numeric(12,2) | **Lo calcula el backend**: suma de los renglones. |
| status | text | `confirmed` o `cancelled` |
| cancelled_at, cancelled_by, cancel_reason | | Solo si se cancela. |
| notes | text, opcional | |
| created_by | uuid → users | |
| idempotency_key | uuid, único | Evita guardar dos veces el mismo ticket por doble envío. |

### `purchase_items` (renglones)

| Columna | Tipo | Notas |
|---|---|---|
| purchase_id | uuid → purchases | |
| line_number | int | Orden en el ticket. |
| ingredient_id | uuid → ingredients | |
| package_id | uuid → packages, opcional | Si se usó una presentación guardada. |
| brand | text, opcional | Copia: lo que decía el ticket. |
| package_name | text | Copia: "Costal". |
| package_size | numeric | Copia: 25. |
| unit_id | uuid → units | Copia: kg. |
| package_count | numeric | 2 costales, o 2.5 kg si es a granel. |
| amount | numeric(12,2) | **Importe del renglón, tal como dice el ticket.** Es el dato fuente. |
| base_quantity | numeric, calculado | 2 × 25 × 1 = 50 kg |
| unit_cost | numeric, calculado | amount / base_quantity |
| package_price | numeric, calculado | amount / package_count |

**Por qué se copian los datos de la presentación:** si mañana cambias "Costal 25 kg" a 20 kg, las compras pasadas siguen diciendo lo que realmente compraste.

**Restricciones en la base de datos** (la última barrera, aunque falle el código):
- `package_count > 0`, `package_size > 0`, `amount >= 0`
- `payment_method` y `status` solo aceptan sus valores válidos.

---

## 5. Cálculos y reglas

### 5.1 Un renglón

```
base_quantity = package_count × package_size × factor(unidad → unidad base)
unit_cost     = amount / base_quantity
package_price = amount / package_count
```

Cifras ficticias, solo para ilustrar el cálculo:

| Ejemplo | Captura | Resultado |
|---|---|---|
| 2 costales de harina de 25 kg, ticket $800.00 | count 2, size 25 kg, amount 800.00 | 50 kg · $16.00/kg · $400.00 por costal |
| 5 bolsas de levadura de 450 g, $350.00 | count 5, size 450 g, amount 350.00 | 2.25 kg · $155.56/kg · $70.00 por bolsa |
| Piloncillo a granel 2.5 kg, $125.00 | granel, count 2.5, size 1 kg, amount 125.00 | 2.5 kg · $50.00/kg |

**¿Por qué se captura el importe y no el precio unitario?** Porque el importe es lo que aparece en el ticket y lo que pagaste. Si capturaras el precio y el sistema multiplicara, los redondeos del ticket (por ejemplo, en productos a granel) harían que el total no cuadrara. Mientras capturas, la pantalla te muestra el precio por envase y por kg para que compruebes.

### 5.2 Validaciones

| Regla | Tipo |
|---|---|
| Al menos un renglón | Error |
| Ingrediente y proveedor activos | Error |
| Unidad compatible con la base del ingrediente (no se puede comprar harina en litros) | Error |
| Cantidades e importes positivos | Error |
| Fecha no futura y no anterior a un año | Error |
| Forma de pago válida (efectivo, transferencia o tarjeta) | Error |
| **Costo por unidad 30% más alto o más bajo que la compra anterior** del mismo ingrediente | **Advertencia** ("¿seguro? La última vez costó $16.00/kg"). Puedes confirmar igual. Atrapa errores de dedo, como 25 en lugar de 250. |
| Mismo proveedor, misma fecha y mismo total que otra compra | **Advertencia** de posible duplicado |

### 5.3 Corregir errores

- **No se edita una compra guardada.** Se **cancela** con un motivo y se captura de nuevo.
- La compra cancelada sigue visible (tachada) en la lista y en la bitácora.
- Al cancelar, el último costo del ingrediente se recalcula desde las compras que siguen vigentes.
- **Excepción práctica:** la forma de pago y las notas sí se pueden corregir, porque no afectan cantidades ni costos.

### 5.4 Último costo e historial

- `last_unit_cost` = costo por unidad base de la compra confirmada más reciente.
- El historial de precios muestra todas las compras del ingrediente: fecha, proveedor, marca, presentación y costo por kg. Así ves con qué proveedor conviene más comprar.
- El **costo promedio** para valuar inventario es parte de E2, porque depende de las existencias.

---

## 6. API

Todas requieren sesión de **administrador**.

| Método y ruta | Qué hace |
|---|---|
| `GET /api/units` | Lista de unidades |
| `GET /api/ingredients?search=&category=&active=` | Lista con búsqueda; incluye último costo |
| `POST /api/ingredients` | Alta |
| `PUT /api/ingredients/{id}` | Edición (nombre, categoría, mínimo, notas) |
| `PATCH /api/ingredients/{id}/active` | Activar o desactivar |
| `GET /api/ingredients/{id}/price-history` | Historial de precios |
| `GET /api/suppliers` · `POST` · `PUT /{id}` · `PATCH /{id}/active` | Igual que ingredientes |
| `GET /api/packages?ingredientId=` · `POST` · `PUT /{id}` · `PATCH /{id}/active` | Presentaciones |
| `GET /api/purchases?from=&to=&supplierId=&ingredientId=&status=&page=` | Lista paginada con filtros |
| `GET /api/purchases/{id}` | Detalle con renglones |
| `POST /api/purchases/preview` | Calcula renglones, total y **advertencias** sin guardar |
| `POST /api/purchases` | Guarda (con clave de idempotencia contra doble envío) |
| `PATCH /api/purchases/{id}` | Corrige forma de pago y notas |
| `POST /api/purchases/{id}/cancel` | Cancela con motivo |

**Flujo de guardado:** mientras capturas, la pantalla calcula al instante los kg y el costo por kg solo para mostrarlos (sin gastar datos móviles). Al guardar, el backend **vuelve a calcular todo**; nunca confía en los números que manda el navegador. Si hay advertencias, responde "falta confirmar" con la lista; la pantalla las muestra y, si confirmas, reenvía la misma compra con la confirmación. `preview` hace lo mismo sin guardar y queda disponible para otras pantallas.

Los números usan punto decimal. La pantalla convierte "2,5" en "2.5"; la API rechaza la coma en lugar de leerla como miles.

**Código del backend** (módulos que ya vimos):
```
Modules/Catalog/      UnitsController, IngredientsController, SuppliersController, PackagesController
                      Unit, Ingredient, Supplier, Package (+ sus Configuration)
Modules/Purchasing/   PurchasesController
                      Purchase, PurchaseItem (+ Configuration)
                      PurchaseCalculator   cálculos puros, fáciles de probar
                      RecordPurchase       caso de uso: validar, calcular y guardar en una transacción
                      CancelPurchase       caso de uso
Shared/               UnitConverter, BusinessClock (fecha de hoy en Monterrey)
```

---

## 7. Pantallas

Diseñadas primero para celular. Menú: **Compras** (con pestañas Compras · Ingredientes · Proveedores).

**7.1 Compras (lista)**
- Tarjetas por compra: folio, fecha, proveedor, total y forma de pago. Las canceladas aparecen tachadas.
- Filtros: rango de fechas (por defecto, este mes), proveedor e ingrediente.
- Total del periodo filtrado arriba.
- Botón grande **"+ Nueva compra"**.

**7.2 Nueva compra**: pensada para capturar un ticket en menos de un minuto
1. **Encabezado:** fecha (hoy por defecto), proveedor (el último usado preseleccionado) y forma de pago.
2. **Renglones:** "+ Agregar producto"
   - Buscas el ingrediente escribiendo ("har…" → Harina de trigo).
   - Aparecen sus presentaciones guardadas como botones ("Costal 25 kg Selecta"). Tocas una y se llenan tamaño, unidad y marca.
   - Capturas **cuántos** y el **importe** del ticket.
   - Debajo ves al instante: "50 kg · $16.00/kg · $400.00 c/u".
   - Si no hay presentación guardada, capturas tamaño y unidad a mano, y al guardar se ofrece "¿Guardar esta presentación?".
3. **Resumen fijo abajo:** número de productos y total. Si ese total no coincide con el del ticket, lo notas antes de guardar.
4. **Guardar:** si hay advertencias (precio muy distinto o posible duplicado), aparecen en un cuadro para confirmar.

Si cierras la pantalla a medias, el borrador se guarda en el teléfono y te lo ofrece al volver. Es solo una comodidad: no se guarda en el servidor.

**7.3 Detalle de compra**
- Encabezado, renglones con costo por unidad y totales.
- Acciones: "Corregir forma de pago o notas" y "Cancelar compra" (pide motivo y confirmación).

**7.4 Ingredientes**
- Lista con búsqueda: nombre, categoría, último costo por unidad y fecha de la última compra.
- Alta y edición en un panel corto: nombre, categoría, unidad base y mínimo opcional.
- Detalle: presentaciones guardadas e **historial de precios** (tabla y una gráfica sencilla de costo por kg en el tiempo).

**7.5 Proveedores**
- Lista simple y alta o edición: nombre, teléfono y notas.

---

## 8. Datos iniciales

- **Siempre:** las 5 unidades (kg, g, L, ml, pieza).
- **Opcional (P1):** los ingredientes y proveedores que ya aparecen en tu Excel (detalle en `docs/private/`), **sin compras**. Te ahorra dar de alta cada uno a mano. Si prefieres empezar en blanco, los das de alta tú conforme compres.

---

## 9. Relación con E2 (inventario)

En E1 las compras se guardan, pero **no generan existencias**, porque todavía no hay conteo inicial. Cuando llegue E2:
- Haces tu conteo físico con fecha, por ejemplo el 3 de noviembre.
- Las compras **anteriores** a esa fecha quedan como historial de precios (ya están contadas dentro de lo que había en el conteo).
- Las compras **posteriores** generan su entrada de inventario automáticamente.

Así no hay que recapturar nada ni corregir existencias a mano.

---

## 10. Pruebas automáticas

**Cálculos (sin base de datos)**
- 2 × 25 kg → 50 kg y $16.00/kg con importe $800.00 (cifras ficticias).
- 5 × 450 g → 2.25 kg (conversión g→kg).
- Granel 2.5 kg → costo por kg correcto.
- Rechazo de kg ↔ L.
- Redondeos: importes a 2 decimales; costos unitarios a 6.

**API (con PostgreSQL real)**
- Guardar compra: total = suma de renglones, folio consecutivo y último costo del ingrediente actualizado.
- El total que manda el navegador se ignora; manda el del backend.
- Doble envío con la misma clave de idempotencia → una sola compra.
- Advertencia de precio ±30% y de posible duplicado.
- Cancelar → la compra queda cancelada, no se borra; el último costo se recalcula.
- Una compra cancelada no se puede volver a cancelar ni corregir.
- No se puede cambiar la unidad base de un ingrediente con compras.
- El cajero recibe 403 en todos los endpoints de E1.
- Nombres duplicados ("harina de trigo" y "Harina de Trigo") → rechazados.

**Pantallas**
- Seleccionar una presentación llena tamaño, unidad y marca.
- El resumen muestra el total de los renglones.
- Las advertencias piden confirmación antes de guardar.

---

## 11. Respuestas (2026-11-04)

| # | Pregunta | Respuesta |
|---|---|---|
| P1 | ¿Cargo los ingredientes y proveedores de tu Excel como catálogo inicial, sin compras? | **Sí.** Los nombres reales viven en un archivo privado (no versionado) que se carga al iniciar si el catálogo está vacío. |
| P2 | ¿Las categorías de ingrediente te sirven: ingrediente, relleno, decoración, empaque, cafetería, otro? | **Sí.** |
| P3 | ¿Compras a crédito con algún proveedor (pagar después)? | **No, siempre de contado.** Se quita `credit` y también el estado de pago: toda compra queda pagada al registrarse. |
| P4 | ¿Umbral de advertencia de precio del 30%? | **Sí, 30%.** |

## 12. Estimación

E1 completo (backend, pantallas y pruebas) en **2 o 3 entregas** que puedes revisar por separado:
1. Catálogos: unidades, ingredientes, proveedores y presentaciones.
2. Registro, lista y detalle de compras.
3. Cancelación, corrección de forma de pago y notas, historial de precios y advertencias.
