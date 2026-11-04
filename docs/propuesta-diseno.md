# LeavenOps · Propuesta de diseño v0.3

Fecha: 2026-10-23 · Estado: **borrador para revisión** (no hay código todavía)

**Cambios en v0.3:** stack confirmado: React + TypeScript + Tailwind en el frontend, ASP.NET Core + EF Core en el backend, PostgreSQL y Docker (sección 7).

**Cambios en v0.2:** incorpora tus respuestas (se empieza desde cero, dos usuarios, efectivo y transferencia, hospedaje económico), elimina el importador de Excel (se usa como datos semilla), adelanta el corte de caja al MVP y pasa todos los nombres técnicos a inglés. Convención: **tablas, columnas y código en inglés; interfaz en español**.

Este documento responde a la sección 19 del brief. Todo lo que aparece como *supuesto* o *pendiente* necesita tu confirmación antes de construir el módulo correspondiente.

---

## 0. Resumen en una página

1. **El riesgo número uno no es técnico, es de datos**: sin recetas ni producción registrada, el inventario de ingredientes nunca baja. El MVP controla el inventario con **conteos físicos periódicos** (consumo por diferencia); el descuento automático por recetas llega en la fase 2.
2. **Se empieza desde cero.** El Excel actual (compras y gastos iniciales) se carga una sola vez como **datos semilla** revisados: catálogo de ingredientes, proveedores, presentaciones y últimos precios. No se construye importador. Esas compras no generan existencias: el inventario arranca con el conteo físico inicial.
3. **Utilidad honesta**: Ventas, Compras, Gastos y Flujo de efectivo son cifras exactas. Costo de lo vendido y Utilidad solo aparecen cuando hay conteo al inicio y al final del periodo; nunca se calculan como Ventas − Compras.
4. **Stack (confirmado)**: React + TypeScript + Tailwind (SPA) y una API ASP.NET Core con EF Core, organizada como monolito modular, sobre PostgreSQL y Docker. Desarrollo local sin costo; producción en un VPS de unos US$5–7 al mes con respaldos externos.
5. **MVP en 5 entregas** (catálogos y compras → inventario → ventas con corte de caja → gastos → dashboard). Recetas, producción y pan terminado después.
6. Pantalla de venta **diseñada primero para celular**, porque hoy no hay dispositivo en mostrador.

## 1. Lo confirmado, lo supuesto y lo pendiente

| Tema | Confirmado | Supuesto (validar) | Pendiente |
|---|---|---|---|
| Negocio | Panadería de barrio pequeña, en México, ya vende. Paga renta mensual + servicios (montos en `docs/private/`). | Un solo punto de venta. | Monto de servicios. |
| Productos | Lista de pan dulce, pan blanco, pastelitos, yoyos, café, con precios de referencia. | Precio por pieza; mismo precio por categoría hoy, editable por producto. | Tamaños/variantes del café. |
| Compras | Excel con las compras de un mes de varios proveedores (detalle en `docs/private/`). "Marca A" = polvo para hornear. Presentación "Mano" = "Manga" (manga repostera). | — | Completar la fila de nuez granillo. |
| Gastos | Hoja "Otros gastos": gas y pago diario del panadero (montos en `docs/private/`). | Un gasto del Excel registrado como pago al panadero es gas (ver `docs/private/`). | Confirmar. |
| Inventario | No hay existencias digitales. Harás un conteo físico en los próximos días. | — | Fecha exacta del conteo. |
| Recetas | No están registradas. | Las conoce el panadero. | Cantidades reales y rendimientos (fase 2). |
| Ventas | No se registran ventas hoy y no hay dispositivo en mostrador. Se acepta registrar **por producto**. | Se usará un celular. | — |
| Usuarios | Dos: tú (administrador) y el cajero. | El cajero no ve costos ni gastos. | — |
| Pagos | Efectivo y transferencia. Sin tarjeta. | Sin pagos mixtos frecuentes. | — |
| Fiscal | — | No se emite CFDI desde el sistema. | Régimen fiscal, si se necesita desglose de IVA. |
| Infraestructura | Sin cuenta de AWS; presupuesto bajo al inicio. En mostrador se usarán datos móviles. | — | — |

## 2. Ambigüedades, contradicciones y requisitos faltantes

### 2.1 Contradicciones o huecos que afectan el diseño

1. **Empaques aparecen como compra (§5) y como gasto (§11).** Si se registran en ambos lados se duplican en resultados. Propuesta: los empaques que se consumen por pieza (bolsas, vasos de café, servilletas) son **insumos inventariables** y se registran como compra; los que no (bolsas de basura, material de limpieza) son **gasto**. La regla vive en el catálogo: cada insumo tiene `is_stockable` y cada categoría de gasto tiene tipo.
2. **"Cantidad efectivamente recibida" (§13.2) vs. cantidad comprada.** No hay un proceso de recepción separado. Propuesta: al confirmar una compra se asume recibida completa; si algo llegó mal se corrige con un ajuste de inventario con motivo. Un flujo de pedido → recepción parcial queda fuera hasta que haya proveedores con entrega.
3. **Inventario de ingredientes sin recetas.** El brief pide que la producción descuente ingredientes, pero las recetas no existen aún y la producción está fuera del MVP. Sin un mecanismo de salida, las existencias crecerían indefinidamente. Solución: conteos periódicos con ajuste de "consumo por diferencia" (sección 5.3).
4. **Historial de compras vs. existencias.** *(Resuelto.)* Las compras del Excel se cargan como semilla con `is_historical = true` y no generan movimientos de inventario.
5. **Agrupación de compras.** *(Resuelto.)* En la semilla, las filas se agrupan por fecha + proveedor en una sola compra con varios renglones.
6. **Precio por categoría vs. por producto.** El brief da precios por categoría (por ejemplo, un precio único para todo el pan dulce) pero pide precio por producto. Propuesta: precio por producto, con acción "cambiar precio de toda la categoría" para no editar cada producto uno por uno.
7. **Detalle de ventas vs. rapidez en mostrador.** Para saber qué se vende más se necesita el producto exacto; para vender rápido, el cajero quiere tocar "Pan dulce ×6". *(Resuelto: por producto.)*
8. **Pan terminado.** Se pide no simular existencias de pan que no se controlan, pero también se quiere saber qué pasó con las piezas no vendidas. Ambas cosas son compatibles si cada producto tiene un indicador `tracks_stock`, apagado en el MVP.

### 2.2 Requisitos que faltan en el brief

- **Corte de caja**: fondo inicial, retiros, diferencia contra efectivo esperado. *(Incluido en E3, porque el cajero maneja efectivo.)*
- **Retiros del dueño y aportaciones**: hay que separarlos de los gastos para que la utilidad no salga distorsionada.
- **Pagos mixtos**: un cliente puede pagar parte en efectivo y parte con transferencia.
- **Gastos recurrentes**: la renta y los servicios se repiten; una plantilla evita capturarlos cada mes.
- **Sin internet**: si el mostrador pierde conexión no se pueden registrar ventas. Hay que decidir si se tolera (anotar en papel y capturar después) o si se necesita modo offline (más caro de construir).
- **Zona horaria**: America/Monterrey. Se guarda en UTC y se muestra local; la "fecha de operación" de ventas y gastos se guarda como fecha local para que los reportes diarios no se corran de día.
- **Pedidos especiales / apartados**: no se mencionan; fuera de alcance salvo que existan.

---

## 3. Decisiones por módulo

| Módulo | Decisión | Estado |
|---|---|---|
| Catálogo | Unidades base kg, L, pza; equivalencias entre dimensiones solo por insumo y explícitas | Recomendado |
| Compras | Se captura el **importe** del renglón; precio por envase y costo por kg se derivan | Recomendado |
| Compras | Productos a granel ("Suelto"): se capturan kg y el importe del ticket | Recomendado |
| Compras | Excel como datos semilla, sin importador | **Decidido** |
| Inventario | Conteo inicial de los ingredientes principales en los próximos días | **Decidido** |
| Inventario | Conteos periódicos: semanal para los principales, mensual para el resto | Recomendado |
| Inventario | Costo promedio ponderado | Recomendado |
| Ventas | Registro por producto, pantalla diseñada para celular | **Decidido** |
| Ventas | Métodos: efectivo y transferencia | **Decidido** |
| Ventas | Descuento en monto con motivo; cancelación completa con motivo | Recomendado |
| Ventas | Corte de caja diario en E3 | Recomendado |
| Gastos | Categorías del brief + "Gas", "Pago panadero", y no operativas "Retiro del dueño" y "Aportación" | Recomendado |
| Usuarios | Roles `admin` y `cashier` | **Decidido** |
| Infraestructura | Local con Docker durante desarrollo; VPS económico en producción | **Decidido** (proveedor por elegir) |
| Recetas (fase 2) | Por lote con rendimiento en piezas | Recomendado |
| Producción (fase 2) | Primero producido vs. vendido por día, sin existencias de un día a otro | Recomendado |

## 4. Alcance

### 4.1 MVP

| # | Entrega | Incluye | Valor inmediato |
|---|---|---|---|
| E1 | Catálogos + compras | Unidades, ingredientes, proveedores, presentaciones frecuentes, registro de compras, carga de los datos semilla del Excel | Dejas el Excel; historial de precios por ingrediente |
| E2 | Inventario | Conteo inicial, entradas por compra, ajustes con motivo, mermas, conteos periódicos, mínimos y alertas, valor del inventario | Saber qué hay y cuánto vale |
| E3 | Productos + ventas + caja | Categorías, productos, historial de precios, pantalla de venta para celular, cancelaciones, apertura y corte de caja, consultas por día/producto/método | Ingresos reales y control del efectivo |
| E4 | Gastos | Categorías con tipo, gastos, adjuntos, estado de pago, plantillas recurrentes | Saber cuánto cuesta operar |
| E5 | Dashboard + reportes + exportación | Indicadores con calidad del dato, reportes filtrables, exportación CSV/XLSX | Visión del mes |

### 4.2 Fuera del MVP (en orden sugerido)

1. Recetas versionadas y costo estimado por pieza y margen por producto.
2. Producción diaria con descuento automático de ingredientes.
3. Producto terminado: sobrantes, mermas, regalos, consumo interno.
4. Cuentas por pagar y abonos a proveedores.
5. Costos indirectos (gas, luz, mano de obra) prorrateados por producto.
6. Pago con tarjeta, si se agrega terminal.
7. Modo offline para mostrador (si la conexión resulta un problema real).

## 5. Cómo se calculan costos, existencias y resultados

### 5.1 Compras

Para cada renglón de compra se capturan: insumo, marca, presentación, **contenido por envase** (`package_size`) con su unidad, **número de envases** (`package_count`) e **importe** (`amount`).

```
base_quantity   = package_count × package_size × factor(unidad → unidad base del insumo)
package_price   = amount / package_count
unit_cost       = amount / base_quantity
```

Ejemplo del brief: 2 sacos de harina de 25 kg → `base_quantity = 2 × 25 × 1 = 50 kg`. Si el importe fuera $X, el costo es X/50 por kg. El total de la compra es la suma de importes de sus renglones; **nunca** se suman por separado "precio por paquete" y "precio por kg", que es el doble conteo que mencionas.

Validaciones:
- Unidad de contenido compatible con la unidad base del insumo (no se puede comprar "harina en litros" si la base es kg, salvo equivalencia explícita para ese insumo).
- Cantidades e importes mayores que cero.
- Advertencia (no error) si el costo por unidad se desvía más de cierto porcentaje del último precio de ese insumo; atrapa errores de dedo como 250 en vez de 25.

### 5.2 Existencias

- Las existencias **son la suma de movimientos**: `stock(ingredient) = Σ inventory_movements.quantity` (entradas positivas, salidas negativas).
- Por rendimiento, se guarda una copia en `ingredients.current_stock` y `ingredients.average_cost`, actualizada en la misma transacción que el movimiento, con un comando que la recalcula desde cero para verificarla.
- Los movimientos **no se editan ni se borran**. Un error se corrige con un movimiento de reversa que apunta al original.

### 5.3 Consumo de ingredientes en el MVP (sin recetas)

Cada conteo físico compara lo contado con lo que el sistema espera y genera un movimiento de ajuste por la diferencia:

```
consumo_del_periodo = existencia_inicial + entradas − mermas_registradas − existencia_contada
```

Esa diferencia se registra como movimiento tipo `count_consumption`. Cuando lleguen las recetas (fase 2), la producción generará salidas `production_consumption` y la diferencia del conteo se reducirá a la merma no explicada: un indicador muy útil para detectar desperdicio o recetas mal capturadas.

### 5.4 Valuación: costo promedio ponderado

Al entrar una compra:

```
nuevo_costo_promedio = (existencia × costo_promedio + cantidad_entrada × costo_unitario_entrada)
                       / (existencia + cantidad_entrada)
```

Las salidas se valúan al costo promedio vigente en ese momento y ese costo **se guarda en el movimiento**. Por eso un cambio en el precio de la harina no cambia los resultados de periodos anteriores.

¿Por qué promedio y no PEPS (FIFO)? PEPS exige rastrear capas por compra, complica reversas y no aporta precisión útil en una panadería que rota la harina en días. Si la existencia llega a negativo (se usó más de lo registrado), el costo promedio no se recalcula con ese saldo y el insumo se marca para revisión.

### 5.5 Costo de recetas (fase 2)

```
costo_lote   = Σ (cantidad_ingrediente_i en unidad base × costo_promedio_actual_i)
costo_pieza  = costo_lote / rendimiento_piezas
margen_bruto = (precio_venta − costo_pieza) / precio_venta
```

- Si algún ingrediente no tiene costo conocido, el resultado se marca **incompleto** y no se muestra como cifra definitiva.
- La producción guarda el costo calculado en ese momento (snapshot) y la versión de la receta usada.
- Mano de obra, gas, luz y empaques se suman después como **costos indirectos**, separados del costo directo de ingredientes.

### 5.6 Resultados financieros

Cada indicador se calcula de forma independiente y lleva una etiqueta de calidad: **exacto**, **estimado** o **no disponible**.

| Indicador | Cálculo | Calidad en el MVP |
|---|---|---|
| Ventas netas | Σ ventas confirmadas − canceladas, por fecha de operación | Exacto |
| Cobros | Σ pagos de ventas por método | Exacto |
| Compras del periodo | Σ importes de compras confirmadas por fecha de compra | Exacto |
| Gastos operativos | Σ gastos de categorías operativas por fecha del gasto (devengado) | Exacto respecto a lo capturado |
| Costo de lo vendido (CMV) | Valor inventario inicial + compras − valor inventario final | Solo si hay conteo al inicio y al final; si no, **no disponible** |
| Utilidad bruta | Ventas netas − CMV | Igual que CMV |
| Utilidad operativa estimada | Utilidad bruta − gastos operativos | Estimada |
| Flujo de efectivo | Cobros − pagos de compras − pagos de gastos (por fecha de pago); excluye aportaciones y retiros, que se muestran aparte | Exacto respecto a lo capturado |

La diferencia Ventas − Compras **nunca** se presenta como utilidad.

### 5.7 Dinero y decimales

- Importes: `NUMERIC(12,2)`. Costos unitarios: `NUMERIC(18,6)`. Cantidades: `NUMERIC(16,6)`.
- Cálculos en C# con `decimal` (exacto en base 10), nunca con `double`/`float`. En el frontend, los importes viajan como string y se muestran formateados; los cálculos que cuentan se hacen en el backend.
- Redondeo a centavos solo al guardar importes, con medio hacia arriba.

---

## 6. Modelo de datos

Convenciones: nombres en inglés, `snake_case`, tablas en plural; claves **UUID v7** (`Guid.CreateVersion7()`, tipo `uuid`), nunca enteros autoincrementales expuestos en URLs; los folios legibles (venta 000123) son columnas aparte que no se usan para buscar por la API; `created_at/updated_at`; `user_id` en toda operación; `status` en documentos (`draft`, `confirmed`, `cancelled`). Los documentos confirmados no se editan: se cancelan con motivo y su reversa. Los valores de enums se guardan en inglés y se traducen en la interfaz.

### 6.1 Diagrama general

```
suppliers ─┐
           ├─< purchases ─< purchase_items >── ingredients ─< inventory_movements
units ─────┼──────────────────────────────────────┘  │              ▲
           └─< packages >─────────────────────────────┤              │
                                                       └─< stock_count_items >─ stock_counts

product_categories ─< products ─< product_prices
                         │
sales ─< sale_items ─────┘            cash_sessions ─< sales
  └─< sale_payments                   cash_sessions ─< cash_movements

expense_categories ─< expenses ─< attachments
recurring_expenses ─┘
users, audit_logs

(fase 2) recipes ─< recipe_items ; production_batches ──> inventory_movements ; product_movements
```

### 6.2 Tablas del MVP

**Catálogos y unidades**

| Tabla | Campos clave | Notas |
|---|---|---|
| `units` | code (kg, g, l, ml, pc), dimension (mass, volume, count), factor_to_base | Solo conversiones dentro de la misma dimensión. Datos semilla. |
| `ingredients` | name, category (ingredient, packaging, coffee, other), base_unit_id, is_stockable, min_stock, is_active, current_stock*, average_cost* | *Derivados y recalculables. Nombre único sin distinguir mayúsculas ni acentos. |
| `ingredient_conversions` | ingredient_id, from_unit_id, from_quantity, base_quantity | Ej.: 1 pza de huevo = 0.060 kg, **solo si tú la defines**. |
| `suppliers` | name, type (store, wholesaler, market), phone, notes, is_active | |
| `packages` | ingredient_id, supplier_id?, brand, name ("Costal 25 kg", "Manga 1 kg"), size, unit_id, is_bulk, last_price | Atajo de captura. `is_bulk` para producto a granel. |

**Compras**

| Tabla | Campos clave | Notas |
|---|---|---|
| `purchases` | purchased_on, supplier_id, payment_method (cash, transfer), payment_status (paid, pending, partial), amount_paid, total, status, is_historical, notes, user_id | `is_historical = true` → no genera movimientos de inventario (semilla de octubre). |
| `purchase_items` | purchase_id, ingredient_id, package_id?, brand, package_name, package_size, unit_id, package_count, amount, package_price, base_quantity, unit_cost | Los tres últimos se calculan en el backend. |

**Inventario**

| Tabla | Campos clave | Notas |
|---|---|---|
| `inventory_movements` | ingredient_id, occurred_at, type, quantity (con signo, unidad base), unit_cost, total_cost, source_type, source_id, reason, reverses_id, user_id | Tipos: `opening`, `purchase`, `adjustment`, `count_consumption`, `waste`, `expiry`, `production_consumption` (fase 2), `reversal`. Solo inserción. Índice único (source_type, source_id, ingredient_id, type) para que una operación no descuente dos veces. |
| `stock_counts` | counted_on, type (opening, periodic), status, user_id | Al confirmar, genera los ajustes. |
| `stock_count_items` | stock_count_id, ingredient_id, expected_quantity, counted_quantity, difference, unit_cost | `expected_quantity` se congela al iniciar el conteo. |

**Productos, ventas y caja**

| Tabla | Campos clave | Notas |
|---|---|---|
| `product_categories` | name, sort_order, is_active | Pan dulce, Pan blanco, Pastelitos, Cafetería… |
| `products` | name, category_id, current_price, sale_unit (piece, package, cup), tracks_stock (false en MVP), is_active, sort_order | Se desactivan, no se borran. |
| `product_prices` | product_id, price, effective_from, user_id | Historial de cambios de precio. |
| `cash_sessions` | opened_at, opened_by, opening_amount, closed_at, closed_by, expected_cash, counted_cash, difference, notes, status | Apertura y corte de caja. |
| `cash_movements` | cash_session_id, type (withdrawal, deposit), amount, reason, user_id | Retiros o ingresos de efectivo fuera de ventas. |
| `sales` | number, sold_at, business_date, cash_session_id, subtotal, discount, discount_reason, total, status, cancelled_at, cancel_reason, idempotency_key, user_id | `idempotency_key` (UUID generado en el navegador) única: un doble toque no duplica la venta. |
| `sale_items` | sale_id, product_id, product_name, quantity, unit_price, amount, estimated_unit_cost (nullable) | Se guarda el nombre y el precio cobrados. |
| `sale_payments` | sale_id, method (cash, transfer), amount, received, change | Permite pago mixto sin rediseñar. |

**Gastos y transversales**

| Tabla | Campos clave | Notas |
|---|---|---|
| `expense_categories` | name, type (operating, non_operating), is_active | No operativo: retiro del dueño, aportación, transferencia entre cuentas. |
| `expenses` | incurred_on, category_id, description, amount, payment_method, payment_status, paid_on, payee, supplier_id?, notes, status, recurring_expense_id? | |
| `recurring_expenses` | category_id, description, suggested_amount, day_of_month, is_active | "Renta" (con su monto sugerido) se propone cada mes, tú la confirmas. |
| `attachments` | attachable_type, attachable_id, path, original_name, size, mime_type | Comprobantes de gastos y tickets. |
| `users` | name, email, password, role (admin, cashier), is_active | Rol simple; migrable a permisos finos. |
| `audit_logs` | user_id, action, auditable_type, auditable_id, old_values, new_values, ip_address, created_at | Cambios de precio, cancelaciones, ajustes, cortes de caja. |

### 6.3 Tablas de fase 2 (diseñadas para no romper el MVP)

- `recipes` (product_id, version, yield_pieces, effective_from, status, notes) y `recipe_items` (recipe_id, ingredient_id, quantity, unit_id). Una receta usada en producción no se edita: se crea la siguiente versión.
- `production_batches` (produced_on, product_id, recipe_id, batches, expected_pieces, good_pieces, defective_pieces, ingredients_cost, cost_per_piece, status). Al confirmar genera los movimientos `production_consumption` en la misma transacción.
- `product_movements` (product_id, occurred_at, type: production, sale, waste, giveaway, internal_use, leftover, adjustment; quantity; source) para cuadrar "produje 100, vendí 85, merma 5, ¿y las 10?".

## 7. Arquitectura

### 7.1 Stack confirmado

| Pieza | Elección | Por qué |
|---|---|---|
| Frontend | React + TypeScript con Vite, React Router y TanStack Query | El frontend más demandado; SPA ligera para uso con datos móviles. |
| Estilos | Tailwind CSS con paleta propia (crema, café, negro), mobile-first | La venta se hará desde celular. |
| Backend | ASP.NET Core Web API (.NET 10 LTS) con **Controllers** | `decimal` nativo, tipado estricto, alta demanda en Monterrey. |
| Acceso a datos | Entity Framework Core + Npgsql, nombres `snake_case` (EFCore.NamingConventions) | Migraciones, transacciones y restricciones explícitas. |
| Validación | DTOs + FluentValidation (o DataAnnotations para casos simples) | El backend es la autoridad. |
| Autenticación | Cookie HttpOnly de ASP.NET Core con roles `admin` y `cashier`; contraseñas con `PasswordHasher` de ASP.NET Identity; límite de intentos de login | Mismo dominio para API y SPA: sin tokens en el navegador. |
| Base de datos | PostgreSQL 16+ | NUMERIC exacto, CHECK, índices parciales, migraciones transaccionales. |
| Pruebas | xUnit + `WebApplicationFactory` contra PostgreSQL real | Los cálculos de dinero se prueban contra la base real. |
| Excel | ClosedXML o similar | Exportación XLSX/CSV. |
| Idioma | Código y base de datos en inglés; textos de interfaz en español | Convención del proyecto. |
| Infraestructura | Docker Compose: `db` (postgres), `api` (.NET), `web` (nginx con la SPA y proxy `/api`) | Mismo entorno en desarrollo y producción. |
| Hospedaje | Desarrollo: tu computadora, $0. Producción: un VPS pequeño (Hetzner, DigitalOcean o similar), unos US$5–7/mes | Presupuesto bajo. |
| Respaldos | `pg_dump` diario cifrado a almacenamiento externo con capa gratuita (Cloudflare R2 o Backblaze B2); retención 30 días + mensual 12 meses; **prueba de restauración mensual** | Un respaldo no probado no es respaldo. |

### 7.2 Organización del código (monolito modular)

```
leavenops/
  backend/
    src/LeavenOps.Api/
      Modules/
        Auth/          (users, login, roles)
        Catalog/       (ingredients, units, suppliers, packages)
        Purchasing/    (purchases)
        Inventory/     (movements, stock counts, valuation)
        Sales/         (products, prices, sales, payments, cash sessions)
        Expenses/
        Reporting/     (read-only queries, dashboard, exports)
        Production/    (fase 2)
      Shared/          (Money, Quantity, UnitConverter, Audit, persistence)
    tests/LeavenOps.Api.Tests/
  frontend/            (React + TS + Tailwind)
  docs/
  docker-compose.yml
```

Reglas:
- Cada operación que cambia dinero o inventario es un caso de uso explícito (`ConfirmPurchase`, `RecordSale`, `CancelSale`, `ConfirmStockCount`, `CloseCashSession`) que corre dentro de una transacción de base de datos con bloqueo de las filas afectadas.
- **Solo** `InventoryService` inserta en `inventory_movements`.
- Los controllers solo validan y llaman casos de uso. El frontend también valida, pero el backend es la autoridad.
- Reportes en consultas de solo lectura separadas (`AsNoTracking`).
- Si un módulo crece, se puede extraer a su propio proyecto de la solución sin cambiar la base de datos.

### 7.3 Seguridad

Cookie HttpOnly, Secure y SameSite=Strict; contraseñas con hash de ASP.NET Identity; límite de intentos de login; HTTPS obligatorio en producción; autorización por rol en cada endpoint; protección CSRF por SameSite + encabezado propio en peticiones que modifican; adjuntos fuera de la carpeta pública y servidos con autorización. El rol `cashier` registra ventas, abre y cierra caja y ve solo las ventas del día; no ve costos, márgenes, gastos ni reportes.

## 8. Etapas e implementación

```
E0 Fundación ──> E1 Catálogos + Compras ──> E2 Inventario ──┐
            └──> E3 Productos + Ventas + Caja ───────────────┼──> E5 Dashboard y reportes
            └──> E4 Gastos ──────────────────────────────────┘
                             E2 + E3 ──> F2 Recetas ──> F3 Producción ──> F4 Pan terminado
```

| Etapa | Contenido | Depende de | Criterio de terminado |
|---|---|---|---|
| E0 | Estructura del repositorio, Docker Compose, API .NET con EF Core y PostgreSQL, usuarios con roles y login, SPA React con login y layout con la identidad visual, pruebas automáticas | — | Login funcionando en local con ambos roles; pruebas en verde |
| E1 | Unidades, ingredientes, proveedores, presentaciones, compras, datos semilla del Excel corregidos | E0 | Las compras iniciales cargadas; los totales cuadran con el Excel, menos correcciones |
| E2 | Conteo inicial, entradas por compra, ajustes, mermas, conteos periódicos, mínimos, valor de inventario | E1 + tu conteo físico | Existencias = suma de movimientos; conteo genera ajustes correctos |
| E3 | Categorías, productos, precios, pantalla de venta, caja, cancelación, consultas | E0 | Una venta de 5 productos en menos de 15 segundos en celular; corte de caja cuadra |
| E4 | Gastos, categorías, plantillas, adjuntos, gastos semilla de octubre | E0 | Renta del mes registrada desde plantilla en dos toques |
| E5 | Dashboard con calidad del dato, reportes, exportación; despliegue al VPS con respaldos | E1–E4 | Cifras del dashboard cuadran con los reportes; un respaldo restaurado con éxito |

Como hoy no se registran ventas, conviene **adelantar E3** justo después de E1 para empezar a capturar ventas cuanto antes; E2 puede esperar al conteo físico.

## 9. Riesgos de diseño

| Riesgo | Consecuencia | Mitigación |
|---|---|---|
| Importar el historial como existencias | Inventario inflado con harina que ya se usó | Compras históricas sin movimientos; existencias solo desde el conteo inicial |
| Inventario sin salidas (no hay recetas) | Existencias que solo suben; alertas inútiles | Conteos periódicos con consumo por diferencia |
| Doble descuento al reintentar una producción o compra | Existencias negativas o falsas | Índice único por origen en movimientos; Acciones idempotentes; transacciones |
| Doble clic en "Cobrar" | Venta duplicada | Clave de idempotencia por venta |
| Cargar la semilla dos veces | Compras duplicadas | Seeder idempotente (verifica antes de insertar) |
| Empaques como compra y como gasto | Costos duplicados | Regla en catálogo: inventariable = compra; resto = gasto |
| Uso de `float`/`double` | Centavos perdidos o descuadres | `NUMERIC` en la base, `decimal` en C#, pruebas de redondeo |
| Conversión de unidades incompatibles | "1 litro de harina" convertido a kg sin sustento | Conversión solo dentro de la misma dimensión; equivalencias por insumo explícitas |
| Editar o borrar operaciones confirmadas | Historial no confiable | Documentos inmutables; cancelación con reversa y bitácora |
| Cambio de precio afecta el pasado | Reportes históricos alterados | Precio, nombre y costo copiados en cada detalle |
| Fechas en UTC sin fecha de operación | Una venta de las 7 pm aparece al día siguiente | `business_date` local separada de `sold_at` en UTC |
| Ventas − Compras como "ganancia" | Decisiones con cifras engañosas | Indicadores separados con etiqueta de calidad |
| Existencia negativa | Costo promedio corrupto | Permitir con advertencia, no recalcular promedio con saldo negativo, marcar el insumo para conteo |
| Captura lenta en mostrador | Se deja de usar el sistema y los datos quedan incompletos | Pantalla de venta diseñada para celular; pruebas de velocidad con el cajero |
| Faltantes de efectivo sin detectar | Pérdidas que nadie ve | Corte de caja diario con diferencia registrada |
| Sin respaldos probados | Pérdida total | Respaldo automático externo y prueba de restauración mensual |
| Alcance que crece | Nunca se termina el MVP | Entregas cortas con criterio de terminado |

---

## 10. Pruebas propuestas

**Unitarias (cálculos puros)**
- Conversión de unidades: kg↔g, L↔ml; rechazo kg↔L sin equivalencia; equivalencia por insumo.
- Renglón de compra: 2 × 25 kg → 50 kg y costo/kg correcto; redondeo de importes; valores en cero o negativos rechazados.
- Costo promedio ponderado: secuencia de compras y salidas con resultado conocido; existencia en cero; existencia negativa.
- Costo de receta (fase 2): ingrediente sin costo → resultado marcado incompleto.
- Totales de venta: subtotal, descuento, pagos mixtos, cambio.

**De integración (con Postgres real)**
- Confirmar compra → movimientos correctos y costo promedio actualizado.
- Cancelar compra → reversa que deja existencias y costo como antes.
- Compra histórica (semilla) → sin movimientos de inventario.
- Corte de caja: fondo + ventas en efectivo − retiros = efectivo esperado; diferencia registrada.
- Conteo: sistema 10 kg, contado 7 kg → ajuste de −3 kg valuado al costo promedio.
- Venta con misma clave de idempotencia dos veces → una sola venta.
- Cancelar venta → excluida de ventas netas, visible en reporte de cancelaciones.
- Cambio de precio → ventas anteriores conservan el precio cobrado.
- Invariante: para todo insumo, `ingredients.current_stock == Σ inventory_movements.quantity` (prueba y comando de verificación en producción).

**Datos semilla**
- Las compras iniciales suman lo mismo que el Excel una vez aplicadas las correcciones.
- Ejecutar la semilla dos veces no duplica registros.

**Reportes**
- Periodo sin conteo final → CMV y utilidad "no disponible".
- Gastos no operativos excluidos de la utilidad e incluidos en flujo aparte.
- Venta a las 11:30 pm hora de Monterrey → cuenta en ese día.

**Flujo completo (E2E)**: conteo inicial → compra → venta → gasto → dashboard cuadra.

**Permisos**: el rol `cashier` no accede a costos, gastos, ajustes ni reportes.

---

## 11. Preguntas resueltas y pendientes

Resueltas el 2026-10-23:
1. Excel: es todo lo que hay; se usa como datos semilla y se empieza desde cero.
2. Conteo inicial: lo harás en los próximos días (plantilla en `docs/private/plantilla-conteo-inicial.xlsx`, no versionada).
3. Ventas: hoy no se registran ni hay dispositivo; se registrarán por producto.
4. Usuarios: tú y el cajero.
5. Pagos: efectivo y transferencia.
6. Hospedaje: sin AWS, presupuesto bajo.
7. Conexión en mostrador: datos móviles. La pantalla de venta debe ser ligera (carga inicial pequeña y peticiones mínimas por venta) y tolerar reintentos sin duplicar ventas.

Pendientes (no bloquean E0 ni E1):
- Tamaños y precios del café; si vasos y tapas se controlan como insumo.
- Confirmar la clasificación del gasto de gas señalado en `docs/private/`.
- ¿Hoy se maneja un fondo de caja fijo al abrir?

## 12. Siguiente paso

Con tu aprobación de esta v0.2:

1. Inicio **E0** en `C:\Projects\leavenops`: estructura del proyecto con Docker, API ASP.NET Core + EF Core, PostgreSQL, SPA React + TS + Tailwind, login con roles y la identidad visual base.
2. Sigo con **E1** (catálogos, compras y datos semilla) y después **E3** (ventas y caja).
3. Cuando tengas el conteo físico, construimos **E2** (inventario).

