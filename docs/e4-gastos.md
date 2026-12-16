# E4 · Gastos

Fecha: 2026-11-27 · Estado: **aprobado el 2026-11-27** (P1–P11 respondidas, sección 12). En desarrollo en `feat/e4-expenses`.

Basado en `docs/propuesta-diseno.md` (secciones 2.2, 4, 5, 6.2 y 10) y en lo que E1 dejó pendiente: adjuntar la foto del ticket de compra. Las respuestas están en la sección 12.

---

## 1. Objetivo

Saber cuánto cuesta operar la panadería: registrar cada gasto (renta, luz, gas, sueldos…) en pocos pasos desde el celular, con su comprobante, distinguir lo pagado de lo pendiente y no volver a capturar a mano los gastos que se repiten cada mes.

## 2. Alcance

**Incluye**
- Categorías de gasto, editables, con tipo **operativo** o **no operativo** (P7).
- Registro de gastos: fecha, categoría, descripción, monto, forma de pago y a quién se pagó.
- **Estado de pago**: pagado, por pagar o **pagado en parte**, con uno o varios pagos por gasto (P5, P8).
- **Saldo por persona** ("Le debes $X") y **Pagar semana** para el sueldo del panadero (P8).
- Botón **Repetir** para copiar un gasto reciente con la fecha de hoy.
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

### `people` (Personas)

A quién se paga (el panadero, un ayudante…). Se capturan en **Gastos → Personas**.

| Campo | Tipo | Notas |
|---|---|---|
| name | text | Obligatorio, hasta 80 caracteres. |
| name_key | text | Único: el nombre sin distinguir mayúsculas, acentos ni espacios repetidos. |
| daily_rate | numeric(12,2) | Opcional: pago diario habitual (> 0). Llena el monto de sus sueldos y el día de descanso sugerido. |
| notes | text | Opcional, hasta 500 caracteres. |
| is_active | bool | Se desactiva en lugar de borrarse. Solo las activas se eligen en gastos nuevos. |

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
| person_id | uuid → people | A quién se paga. Opcional en general, **obligatorio en Sueldos**. El saldo por persona agrupa por este id. |
| payee | text | Copia del nombre de la persona al registrar (historial). |
| supplier_id | uuid → suppliers | Opcional, si es un proveedor del catálogo. |
| payment_status | text | `pending`, `partial` o `paid`. Se calcula con la suma de sus pagos. |
| recurring_expense_id | uuid → recurring_expenses | Si vino de una plantilla. |
| period | text | Mes de la plantilla (`2026-11`). Único junto con la plantilla: una renta por mes. |
| notes | text | Opcional. |
| status | text | `confirmed` o `cancelled`, con quién, cuándo y motivo. |

### `expense_payments` (solo inserción)

| Campo | Tipo | Notas |
|---|---|---|
| expense_id | uuid → expenses | |
| paid_on | date | No anterior a la fecha del gasto ni futura. |
| amount | numeric(12,2) | > 0. La suma de pagos no puede pasar del monto del gasto. |
| payment_method | text | `cash`, `transfer`, `card`. |
| cash_movement_id | uuid → cash_movements | Cuando salió del efectivo de la caja (P2). |
| payment_group_id | uuid | Agrupa los pagos de un "Pagar semana" (un solo retiro de caja). |

Un gasto "pagado" al registrarlo es un gasto con un pago por el total el mismo día.

### `recurring_expenses`

| Campo | Tipo | Notas |
|---|---|---|
| category_id | uuid → expense_categories | |
| description | text | "Renta del local". |
| suggested_amount | numeric(12,2) | Monto sugerido; se puede cambiar al confirmar. |
| frequency | text | `monthly` (cada mes) o `weekly` (cada semana). Las plantillas existentes quedan mensuales. |
| day_of_month | int | Mensual: 1–28, desde ese día se propone en el mes. |
| day_of_week | int | Semanal: 1 (lunes) a 7 (domingo), desde ese día se propone en la semana. |
| person_id | uuid → people | Opcional; obligatorio si la categoría es Sueldos. |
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

### 5.1 Registrar y pagar un gasto
- Fecha, categoría activa, descripción y monto > 0 son obligatorios.
- **Pagado** (lo normal): forma de pago y fecha de pago (por omisión, hoy).
- **Por pagar**: sin pago. Después se registran uno o varios pagos (por ejemplo, un adelanto) hasta cubrir el monto; mientras tanto queda **pagado en parte** con lo que falta.
- **Repetir**: copia un gasto reciente (categoría, descripción, beneficiario y monto) con la fecha de hoy.

### 5.2 Gasto pagado con efectivo de la caja (P2)
- Si la forma de pago es efectivo y hay una caja abierta, aparece la casilla **"Salió de la caja"**.
- Al marcarla, en la misma operación se crea un **retiro** en esa caja con el motivo "Gasto G-000123: descripción", y el gasto queda ligado al retiro. Así el corte cuadra sin capturar dos veces.
- Si se cancela el gasto y su caja sigue abierta **y es la de hoy**, se registra un **ingreso** que lo compensa (no se borra el retiro). Si la caja ya se cerró (o es de un día anterior y espera su corte), el corte no cambia (igual que una venta cancelada después del corte).
- Un retiro que salió por un gasto (aunque ese gasto se cancele) no se puede "Convertir en gasto": su efectivo ya se regresó o ya está ligado.
- También aparece al **registrar un pago** un gasto que estaba por pagar (por ejemplo, la renta que se paga ese día con efectivo de la caja): el retiro se registra en la caja abierta en ese momento.
- Un retiro registrado por el cajero no se vuelve gasto solo. El administrador puede **Convertir en gasto** ese retiro: se crea el gasto pagado en efectivo ligado a ese retiro, **sin** crear otro movimiento de caja. Un retiro solo se convierte una vez (si ese gasto se cancela, el retiro queda libre otra vez y la caja no cambia, porque el dinero sí salió).

### 5.3 Gastos recurrentes
- Cada plantilla activa se propone en **Pendientes** desde su día: del mes (mensual) o de la semana (semanal; la semana va de lunes a domingo, hora de Monterrey).
- Confirmar: un toque para abrirla (fecha, categoría, descripción y monto ya llenos) y otro para guardar. Se puede cambiar el monto.
- Una plantilla genera como máximo un gasto por periodo (mes o semana). Si ese gasto se cancela, la plantilla vuelve a proponerse.
- "Omitir este mes" / "Omitir esta semana" quita la propuesta de ese periodo sin registrar nada.

### 5.3.1 Sueldo del panadero (P8)
- Cada día que trabaja se registra un gasto "Sueldos" por pagar a su nombre (con **Repetir**, un toque). En Sueldos, "A quién se paga" es obligatorio y, si la persona tiene pago diario, el monto se llena solo (editable).
- Un **adelanto** es un pago parcial a ese día ("Salió de la caja" si se da del efectivo).
- La semana va de lunes a domingo. **Pagar semana** muestra **"Le debes $X"** (lo pendiente de todos sus días, de todas las semanas) y una línea de **día de descanso por cada semana pendiente**: cada semana con días trabajados, con días sin pagar y sin descanso registrado.
- El descanso sugerido de cada semana es **proporcional** = pago diario × días trabajados en esa semana ÷ 6, redondeado a centavos (con $500: 6 días → $500.00, 5 → $416.67, 4 → $333.33). Cuentan todos los días trabajados, pagados o no: los abonos no cambian el descanso. Cada uno se puede cambiar o dejar en $0.
- La **semana en curso** (aún no llega su domingo) aparece marcada "en curso" y empieza en $0. El domingo ya cuenta como semana terminada.
- Cada descanso se guarda como un gasto de Sueldos tipo "Día de descanso", fechado el domingo de su semana (o hoy, si la semana sigue en curso). Solo puede haber uno por persona y semana.
- Si una semana se deja en $0 y solo se abona (sigue con pendiente), la próxima vez se vuelve a sugerir su descanso.
- Total a pagar = Le debes + descansos. Un solo pago lo cubre, repartido del día más antiguo al más nuevo, con un solo retiro de caja si sale del efectivo.
- **Monto a pagar**: empieza con el total y se puede bajar para dar solo un **abono**. Se aplica a los días más antiguos primero y "Le debes" se queda con lo que falta. No puede ser mayor que el total.
- El pago diario sugerido es el de la persona; si no tiene, el del último sueldo registrado en esa semana.
- Cada día conserva su costo, así la utilidad por día no se carga toda al domingo.
- El modelo no es exclusivo del panadero: el saldo y el pago de la semana funcionan para cualquier persona con sueldos pendientes, por si después hay más empleados.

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
| Pagos que suman más que el monto del gasto | Error |
| "Salió de la caja" sin caja abierta, o con forma de pago distinta de efectivo | Error |
| Archivo de otro tipo o de más de 5 MB | Error |
| Sueldos sin persona, o persona inexistente o desactivada | Error |
| Persona con nombre repetido (sin distinguir mayúsculas ni espacios) | Error |
| Abono de Pagar semana mayor que lo pendiente | Error |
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
| `GET /api/people?active=` · `POST` · `PUT /{id}` · `PATCH /{id}/active` | Personas |
| `GET /api/expenses?from=&to=&categoryId=&personId=&status=&paymentStatus=` | Lista |
| `POST /api/expenses` | Registra (idempotente); `fromCashRegister` crea el retiro |
| `GET /api/expenses/{id}` · `PATCH /{id}` | Detalle; corrige descripción, persona (Cambiar persona en el detalle; el saldo se mueve con ella; `clearPerson` la quita con "No aplica", nunca en Sueldos) y notas |
| `POST /api/expenses/{id}/payments` | Registra un pago total o parcial; `fromCashRegister` crea el retiro |
| `GET /api/expenses/balances` | Sueldos pendientes por persona ("Le debes $X") |
| `GET /api/expenses/weeks?personId=` | Lo que se le debe a una persona y sus semanas pendientes sin descanso: días trabajados, pago diario, descanso sugerido y si está en curso |
| `POST /api/cash-movements/{id}/expense` | Convierte en gasto un retiro de caja |
| `POST /api/expenses/pay-balance` | Paga los sueldos pendientes de una persona (`personId`), del más antiguo al más nuevo; `amount` opcional para un abono (Pagar semana) |
| `POST /api/expenses/{id}/cancel` | Cancela con motivo |
| `GET /api/recurring-expenses` · `POST` · `PUT /{id}` · `PATCH /{id}/active` | Plantillas |
| `GET /api/recurring-expenses/due?month=` | Pendientes del mes |
| `POST /api/recurring-expenses/{id}/skip?period=` | Omitir este mes (`2026-12`) o esta semana (`2026-W51`) |
| `POST /api/{expenses\|purchases}/{id}/attachments` · `GET /api/attachments/{id}` · `DELETE /api/attachments/{id}` | Comprobantes |
| `GET /api/reports/expenses?from=&to=&groupBy=category\|month` | Consultas |

Todo es solo de administrador (P1).

---

## 8. Pantallas (pensadas para celular)

Menú **Gastos** (solo administrador), con pestañas:

**8.1 Gastos**
- Arriba, "Pendientes": plantillas por confirmar, gastos por pagar y saldos por persona ("Panadero – le debes $X" con **Pagar semana**).
- Lista del mes: folio, fecha, categoría, descripción, monto y estado (pagado, por pagar, pagado en parte, cancelado tachado). Botón **Repetir** en cada gasto.
- Botón **+ Gasto**.

**8.2 Nuevo gasto**
- Categoría (botones grandes con las más usadas), monto, descripción y fecha (hoy por omisión).
- "A quién se paga": lista de personas activas con **+ Nueva persona** para agregar una sin salir. Obligatorio en Sueldos.

**Personas**: nombre, pago diario y notas opcionales; editar y activar/desactivar.
- Pagado / Por pagar; forma de pago; casilla "Salió de la caja" si aplica.
- "Tomar foto" o "Subir archivo" para el comprobante.

**8.3 Detalle del gasto**
- Datos, pagos registrados, comprobantes (miniaturas), "Registrar pago", "Cancelar gasto".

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

- **Categorías** (P3, aprobadas): Renta, Luz, Agua, Gas, Sueldos, Internet y teléfono, Limpieza, Mantenimiento y Otros (operativas); Retiro del dueño (no operativa). Editables.
- **Gastos de octubre**: no se cargan (P4). Los gastos empiezan cuando empieces a usar E4.
- **Gastos recurrentes**: sin plantillas precargadas; las das de alta tú (P6).

---

## 11. Pruebas automáticas

**Reglas**
- Gasto pagado sin forma o fecha de pago → rechazado; por pagar → pago parcial (queda en parte) → pago final (queda pagado); pagos que exceden el monto → rechazado.
- Pagar semana reparte el pago del día más antiguo al más nuevo y hace un solo retiro de caja; un abono deja pendiente lo que falta.
- Cada semana pendiente sin descanso trae su sugerido; las semanas con descanso o pagadas por completo no aparecen; la semana en curso se marca; un segundo descanso en la misma semana se rechaza.
- Sueldos sin persona → rechazado; el pago diario de la persona llena la semana; nombres de persona únicos.
- La migración convierte los textos de "A quién se paga" en personas (normalizando espacios y mayúsculas) y liga los gastos y plantillas.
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

## 12. Respuestas (2026-11-27)

| # | Pregunta | Respuesta |
|---|---|---|
| P1 | ¿Quién registra gastos? | **Solo el administrador.** El cajero sigue registrando retiros de caja con motivo. |
| P2 | ¿Un gasto pagado con efectivo de la caja genera el retiro? | **Sí**, con la casilla "Salió de la caja", al registrar el gasto o al registrar un pago. |
| P3 | Categorías iniciales | **La propuesta** (sección 10), editable. |
| P4 | ¿Cargar los gastos de octubre del Excel? | **No.** Se empieza desde otra fecha. |
| P5 | ¿Gastos por pagar? | **Sí, simple**, ampliado por P8 con pagos parciales: pagado, por pagar o pagado en parte. Sin vencimientos. |
| P6 | Gastos que se repiten cada mes | **Sin plantillas precargadas**: el dueño las da de alta cuando tenga las fechas. |
| P7 | ¿Fijos y variables? | **No por ahora**; se puede agregar en E5 como etiqueta de la categoría. |
| P8 | Pago del panadero | Pago diario o acumulado a la semana (lunes a domingo), con adelantos parciales y día de descanso pagado completo o en parte. Se resuelve con 5.3.1. |
| P9 | Aportaciones del dueño | **Fuera de E4.** Los gastos pagados con dinero personal se registran como gasto; el efectivo que entra a la caja va como "Registrar ingreso" (E3). La inversión total queda para E5 o después. |
| P10 | ¿Comprobantes obligatorios? | **Opcionales.** |
| P11 | Gasto dudoso del Excel | **No aplica**: octubre no se carga (P4). |

---

## 13. Estimación

E4 completo (backend, pantallas y pruebas) en **3 entregas**:
1. Categorías y gastos: registrar, pagado, por pagar o en parte, pagos parciales, "Salió de la caja", Repetir, saldo por persona y Pagar semana, cancelar.
2. Comprobantes: subir, ver y quitar fotos o PDF en gastos y en compras.
3. Gastos recurrentes ("Pendientes este mes") y consultas por categoría y por mes.
