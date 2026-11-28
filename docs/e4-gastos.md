# E4 · Gastos

Fecha: 2026-11-27 · Estado: **borrador, pendiente de aprobación**. No hay código de E4 todavía.

Basado en `docs/propuesta-diseno.md` (secciones 2.2, 4, 5, 6.2 y 10) y en lo que E1 dejó pendiente: adjuntar la foto del ticket de compra. Las preguntas de la sección 12 necesitan tu respuesta antes de programar.

---

## 1. Objetivo

Saber cuánto cuesta operar la panadería: registrar cada gasto (renta, luz, gas, sueldos…) en pocos pasos desde el celular, con su comprobante, distinguir lo pagado de lo pendiente y no volver a capturar a mano los gastos que se repiten cada mes.

## 2. Alcance

**Incluye**
- Categorías de gasto, editables, con tipo **operativo** o **no operativo** (P7).
- Registro de gastos: fecha, categoría, descripción, monto, forma de pago y a quién se pagó.
- **Estado de pago**: pagado o por pagar, y marcar como pagado después (P5).
- **Gasto pagado con efectivo de la caja**: genera el retiro de caja en el mismo paso (P2).
- Cancelación de un gasto con motivo (no se borra).
- **Fotos o PDF de comprobantes** para gastos y, con el mismo mecanismo, para compras (pendiente de E1).
- **Gastos recurrentes**: plantillas mensuales ("Renta") que se proponen cada mes y se confirman en dos toques.
- Consultas: gastos por mes y por categoría, pagados y pendientes.

**No incluye** (llega después)
- Dashboard, utilidad y flujo de efectivo: E5 usa estos datos.
- Factura electrónica (CFDI) y cálculo de IVA (régimen pendiente de definir).
- Cuentas por pagar con proveedores de compras: las compras siguen siendo de contado (D1).
- Nómina con prestaciones o cálculo de sueldos: solo se registra lo pagado.
- Importar gastos de un Excel (ver P4).

## 3. Decisiones ya tomadas (propuesta de diseño)

| Tema | Decisión |
|---|---|
| Separación | Los retiros del dueño y las aportaciones no se mezclan con los gastos operativos, para que la utilidad no salga distorsionada. |
| Empaques | Los que se consumen por pieza (bolsas, vasos) son insumos de compra; el resto (limpieza, bolsas de basura) es gasto. |
| Fecha | Fecha del gasto (cuándo se generó) y fecha de pago, ambas locales (Monterrey). |
| Inmutabilidad | Un gasto confirmado no se borra: se cancela con motivo y queda visible. Se pueden corregir descripción, notas y comprobantes. |
| Recurrentes | El sistema **propone**; tú confirmas. Nunca se registra un gasto solo. |
| Adjuntos | Fuera de la carpeta pública y servidos solo con sesión y permiso. |
| IDs | UUID v7. Folio legible aparte: gastos `G-000001`. |

---

## 4. Modelo de datos

Dinero: `numeric(12,2)`. Todas las tablas tienen `id uuid`, `created_at` y `created_by` donde aplica.

### `expense_categories`

| Campo | Tipo | Notas |
|---|---|---|
| name | text | Única sin importar mayúsculas ni acentos. |
| type | text | `operating` (entra en la utilidad) o `non_operating` (retiro del dueño, aportación…; se muestra aparte). |
| sort_order | int | Orden en la pantalla. |
| is_active | bool | Se desactiva, no se borra. |

### `expenses`

| Campo | Tipo | Notas |
|---|---|---|
| number | int | Folio `G-000001`. |
| incurred_on | date | Fecha del gasto. No puede ser futura. |
| category_id | uuid → expense_categories | Activa al registrar. |
| description | text | Obligatoria ("Renta de noviembre", "Recarga de gas"). |
| amount | numeric(12,2) | > 0. |
| payee | text | Opcional: a quién se pagó. |
| supplier_id | uuid → suppliers | Opcional, si es un proveedor del catálogo. |
| payment_status | text | `paid` o `pending`. |
| payment_method | text | `cash`, `transfer`, `card`. Obligatorio si está pagado. |
| paid_on | date | Obligatoria si está pagado. |
| cash_movement_id | uuid → cash_movements | Cuando salió del efectivo de la caja (P2). |
| recurring_expense_id | uuid → recurring_expenses | Si vino de una plantilla. |
| period | text | Mes de la plantilla (`2026-11`). Único junto con la plantilla: una renta por mes. |
| notes | text | Opcional. |
| status | text | `confirmed` o `cancelled`, con quién, cuándo y motivo. |

### `recurring_expenses`

| Campo | Tipo | Notas |
|---|---|---|
| category_id | uuid → expense_categories | |
| description | text | "Renta del local". |
| suggested_amount | numeric(12,2) | Monto sugerido; se puede cambiar al confirmar. |
| day_of_month | int | 1–28: desde ese día se propone en el mes. |
| payee | text | Opcional. |
| is_active | bool | |

### `attachments` (comprobantes)

| Campo | Tipo | Notas |
|---|---|---|
| owner_type | text | `expense` o `purchase`. |
| owner_id | uuid | El gasto o la compra. |
| storage_key | text | Nombre interno del archivo en disco (UUID), nunca el nombre original. |
| original_name | text | Para mostrarlo. |
| content_type | text | `image/jpeg`, `image/png`, `image/webp` o `application/pdf`. |
| size_bytes | int | Máximo 5 MB. |

Los archivos viven en un volumen de Docker aparte (no en la base de datos) y entran al respaldo de E5. El navegador reduce las fotos antes de subirlas (lado largo de 1600 px), para gastar pocos datos móviles.

---

## 5. Reglas

### 5.1 Registrar un gasto
- Fecha, categoría activa, descripción y monto > 0 son obligatorios.
- **Pagado** (lo normal): forma de pago y fecha de pago (por omisión, hoy).
- **Por pagar**: sin forma ni fecha de pago. Después se marca como pagado con su forma y fecha.

### 5.2 Gasto pagado con efectivo de la caja (P2)
- Si la forma de pago es efectivo y hay una caja abierta, aparece la casilla **"Salió de la caja"**.
- Al marcarla, en la misma operación se crea un **retiro** en esa caja con el motivo "Gasto G-000123: descripción", y el gasto queda ligado al retiro. Así el corte cuadra sin capturar dos veces.
- Si se cancela el gasto y la caja sigue abierta, se registra un **ingreso** que lo compensa (no se borra el retiro). Si la caja ya se cerró, el corte no cambia (igual que una venta cancelada después del corte).
- También aparece al **marcar como pagado** un gasto que estaba por pagar (por ejemplo, la renta que se paga ese día con efectivo de la caja): el retiro se registra en la caja abierta en ese momento.
- Lo contrario no aplica: un retiro registrado por el cajero no se vuelve gasto solo; el administrador lo registra como gasto si corresponde.

### 5.3 Gastos recurrentes
- Cada plantilla activa se propone desde su día del mes en la lista **"Pendientes este mes"**.
- Confirmar: un toque para abrirla (fecha, categoría, descripción y monto ya llenos) y otro para guardar. Se puede cambiar el monto.
- Una plantilla genera como máximo un gasto por mes. Si ese gasto se cancela, la plantilla vuelve a proponerse.
- "Omitir este mes" quita la propuesta sin registrar nada.

### 5.4 Comprobantes
- Opcionales. Varios por gasto o compra. Formatos JPG, PNG, WebP y PDF, máximo 5 MB cada uno.
- Se pueden agregar o quitar después, también en gastos cancelados (quedan como evidencia).
- Se descargan solo con sesión de administrador; la URL nunca es pública.

### 5.5 Validaciones

| Regla | Tipo |
|---|---|
| Monto > 0, máximo $1,000,000 | Error |
| Fecha del gasto no futura ni de hace más de un año | Error |
| Fecha de pago no anterior a la fecha del gasto ni futura | Error |
| "Salió de la caja" sin caja abierta, o con forma de pago distinta de efectivo | Error |
| Archivo de otro tipo o de más de 5 MB | Error |
| Doble envío con la misma clave | Devuelve el gasto ya guardado |

---

## 6. Permisos

| Acción | Administrador | Cajero |
|---|---|---|
| Ver, registrar, pagar y cancelar gastos | Sí | No (P1) |
| Categorías y gastos recurrentes | Sí | No |
| Comprobantes de gastos y compras | Sí | No |
| Retiros de caja (E3) | Sí | Sí, como hasta ahora |

---

## 7. API

| Método y ruta | Qué hace |
|---|---|
| `GET /api/expense-categories` · `POST` · `PUT /{id}` · `PATCH /{id}/active` | Categorías |
| `GET /api/expenses?from=&to=&categoryId=&status=&paymentStatus=` | Lista |
| `POST /api/expenses` | Registra (idempotente); `fromCashRegister` crea el retiro |
| `GET /api/expenses/{id}` · `PATCH /{id}` | Detalle; corrige descripción, beneficiario y notas |
| `POST /api/expenses/{id}/pay` | Marca como pagado (forma y fecha); `fromCashRegister` crea el retiro |
| `POST /api/expenses/{id}/cancel` | Cancela con motivo |
| `GET /api/recurring-expenses` · `POST` · `PUT /{id}` · `PATCH /{id}/active` | Plantillas |
| `GET /api/recurring-expenses/due?month=` | Pendientes del mes |
| `POST /api/recurring-expenses/{id}/skip?month=` | Omitir este mes |
| `POST /api/{expenses\|purchases}/{id}/attachments` · `GET /api/attachments/{id}` · `DELETE /api/attachments/{id}` | Comprobantes |
| `GET /api/reports/expenses?from=&to=&groupBy=category\|month` | Consultas |

Todo es solo de administrador (P1).

---

## 8. Pantallas (pensadas para celular)

Menú **Gastos** (solo administrador), con pestañas:

**8.1 Gastos**
- Arriba, "Pendientes este mes" con las plantillas por confirmar y los gastos por pagar.
- Lista del mes: folio, fecha, categoría, descripción, monto y estado (pagado, por pagar, cancelado tachado).
- Botón **+ Gasto**.

**8.2 Nuevo gasto**
- Categoría (botones grandes con las más usadas), monto, descripción y fecha (hoy por omisión).
- Pagado / Por pagar; forma de pago; casilla "Salió de la caja" si aplica.
- "Tomar foto" o "Subir archivo" para el comprobante.

**8.3 Detalle del gasto**
- Datos, comprobantes (miniaturas), "Marcar como pagado", "Cancelar gasto".

**8.4 Recurrentes y categorías**
- Lista de plantillas con monto sugerido y día; categorías con su tipo.

**8.5 Consultas**
- Por rango de fechas: total por categoría y por mes, separando operativos de no operativos, pagados y pendientes.

**En Compras (E1)**: el detalle de una compra muestra sus comprobantes y permite agregar la foto del ticket.

---

## 9. Relación con otros módulos

- **Caja (E3)**: un gasto pagado con efectivo de la caja crea su retiro (5.2). Los retiros siguen existiendo solos para lo que no es gasto (por ejemplo, depositar al banco).
- **Compras (E1)**: comparten el mecanismo de comprobantes. Una compra **no** es un gasto: no se registra dos veces.
- **Dashboard (E5)**: gastos operativos por fecha del gasto (para la utilidad) y pagos por fecha de pago (para el flujo de efectivo). Los no operativos se muestran aparte.

---

## 10. Datos iniciales

- **Categorías**: no se inventan. Propongo un arranque (P3) que puedes editar.
- **Gastos de octubre** del Excel: están en `docs/private/`. Se cargan solo si tú lo decides (P4).

---

## 11. Pruebas automáticas

**Reglas**
- Gasto pagado sin forma o fecha de pago → rechazado; por pagar → luego se marca como pagado.
- "Salió de la caja" crea el retiro en la caja abierta y el corte lo descuenta; sin caja abierta → rechazado.
- Cancelar un gasto con retiro: con la caja abierta crea el ingreso que lo compensa; con la caja cerrada el corte no cambia.
- Una plantilla propone un gasto por mes; confirmar dos veces no duplica; omitir lo quita del mes.
- Doble envío con la misma clave → un solo gasto.

**Comprobantes**
- Tipo o tamaño no permitido → rechazado. Un cajero o un usuario sin sesión no puede descargar uno.

**Permisos**
- El cajero recibe 403 en todo `/api/expenses`, `/api/recurring-expenses` y comprobantes.

**Pantallas**
- Registrar un gasto en pocos toques; confirmar una plantilla en dos toques; la casilla de caja solo aparece con efectivo y caja abierta.

---

## 12. Preguntas

| # | Pregunta | Mi recomendación |
|---|---|---|
| P1 | ¿Quién registra gastos? | **Solo el administrador.** El cajero sigue registrando retiros de caja con motivo, y tú decides cuáles son gasto. |
| P2 | Si un gasto se paga con efectivo de la caja, ¿se registra el retiro automáticamente? | **Sí**, con la casilla "Salió de la caja" (5.2), para no capturar dos veces y que el corte cuadre. |
| P3 | ¿Con qué categorías empezamos? | Propuesta editable. Operativas: Renta, Luz, Agua, Gas, Sueldos, Internet y teléfono, Limpieza, Mantenimiento, Otros. No operativas: Retiro del dueño. |
| P4 | ¿Cargamos los gastos de octubre del Excel? | **No**, igual que con las compras: se empieza desde cero. Si los quieres para comparar, se cargan una sola vez. |
| P5 | ¿Hay gastos que se deben y se pagan después (por pagar)? | Sí, dejarlo simple: pagado o por pagar, sin fecha de vencimiento ni abonos. |
| P6 | ¿Qué gastos se repiten cada mes y en qué día? | Dime cuáles (renta, luz, internet…). Las plantillas son mensuales; el monto sugerido se ajusta al confirmar. |
| P7 | ¿Quieres clasificar los gastos como fijos y variables, además de operativos y no operativos? | **No por ahora**: los fijos ya quedan cubiertos con las plantillas recurrentes. Se puede agregar después sin romper nada. |
| P8 | El pago del panadero es diario. ¿Cómo se paga y quieres registrarlo como gasto cada día? | Como gasto "Sueldos" con "Salió de la caja" si se paga del efectivo del día. Si es siempre el mismo monto, se puede agilizar con un botón de gasto frecuente. |
| P9 | Las aportaciones (dinero que tú metes al negocio) ¿se registran? | **Fuera de E4**: no son gastos. Si metes efectivo a la caja, ya existe el ingreso de caja (E3); el resto se ve en E5. |
| P10 | ¿Los comprobantes son obligatorios? | **Opcionales**, para no frenar la captura. |
| P11 | Hay un gasto del Excel con la clasificación dudosa (detalle en `docs/private/`). | Confírmalo si decides cargar los gastos de octubre (P4). |

---

## 13. Estimación

E4 completo (backend, pantallas y pruebas) en **3 entregas**:
1. Categorías y gastos: registrar, pagado o por pagar, marcar como pagado, cancelar y "Salió de la caja".
2. Comprobantes: subir, ver y quitar fotos o PDF en gastos y en compras.
3. Gastos recurrentes ("Pendientes este mes") y consultas por categoría y por mes.
