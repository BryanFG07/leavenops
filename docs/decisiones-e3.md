# Decisiones tomadas en E3 (para confirmar)

Fecha: 2026-11-16. Rama `feat/e3-sales-cash`. El diseño aprobado está en `docs/e3-ventas-caja.md`; aquí van solo los puntos que el diseño no cubría.

Cada decisión trae mi recomendación. Las que dicen **Confirmar** cambian el comportamiento si respondes distinto; las demás son detalles técnicos que puedes dejar así.

| # | Decisión | Por qué | Recomendación |
|---|---|---|---|
| D18 ✔ | **Confirmada (2026-11-27).** Si la caja de un día anterior sigue abierta (se olvidó el corte), no deja vender hasta hacer su corte. La pantalla de Vender avisa y lleva a Caja. | Así cada venta cuenta en el día correcto y cada corte corresponde a un solo día. | Dejarlo así. |
| D19 ✔ | **Confirmada (2026-11-27)** como opción para casos excepcionales; lo normal es una caja por día. Se puede abrir otra caja el mismo día después de cerrar una (por ejemplo, si se cerró por error). Nunca puede haber dos abiertas a la vez. | Bloquearlo dejaría sin poder vender el resto del día. | Dejarlo así; en Consultas se ven todas las cajas del día. |
| D20 ✔ | **Confirmada (2026-11-27).** El corte no exige nota. Si hay diferencia, al terminar el corte la pantalla la muestra y pide "¿Por qué no cuadra?"; la nota se guarda aparte y el conteo ya no cambia. | Si el servidor rechazara el corte por falta de nota, el cajero descubriría que no cuadra y podría corregir la cifra contada, y el corte dejaría de ser a ciegas. | Dejarlo así. |
| D21 | En la pantalla Caja, el cajero ve el fondo, las ventas en efectivo, las transferencias, los retiros y los ingresos (como dice el diseño, 8.4), pero no el total esperado ni la diferencia hasta cerrar. | Es lo que pide el diseño. Con esas cifras se podría sumar el esperado a mano. | Si quieres un corte más estricto, puedo ocultar al cajero las ventas en efectivo y mostrarlas solo al administrador. |
| D22 | Un cajero que intenta cancelar una venta de una caja ya cerrada recibe "La caja ya se cerró"; solo el administrador puede hacerlo (P4). La venta cancelada después del corte aparece en el detalle del corte como "Cancelaciones después del corte" y el corte no se recalcula. | Lo pide el diseño (5.3). | Dejarlo así. |
| D23 | El descuento debe ser **menor** que el subtotal: el total de una venta siempre es mayor que cero. | Una venta de $0 no deja rastro de pago; para regalar pan conviene no registrarlo como venta. | Dejarlo así. |
| D24 | Cada venta acepta como máximo un pago en efectivo y uno por transferencia (eso es "Mixto"). El recibido y el cambio solo existen en el efectivo; la referencia, solo en la transferencia. | Cubre los tres casos del diseño sin pantallas extra. | Dejarlo así. |
| D25 | Si en el mismo ticket aparece dos veces el mismo producto, se junta en un solo renglón. Máximo 100 renglones y 9,999 piezas por producto. | Evita errores de dedo y tickets duplicados. | Dejarlo así. |
| D26 | El cajero puede consultar la lista de productos y precios (solo lectura), porque la necesita para vender. Cambiar productos y precios sigue siendo solo del administrador. | Sin esa lectura, la pantalla de Vender no podría mostrar los productos. | Dejarlo así. |
| D27 | La lista de "Ventas de hoy": el cajero ve las ventas de la caja abierta; el administrador ve las de la fecha de hoy (todas las cajas del día). | Cumple "el cajero ve solo su día" sin mostrarle cajas cerradas. | Dejarlo así. |
| D28 | En Consultas, "Por producto" muestra el importe de cada renglón **antes** del descuento de la venta. Las ventas netas (arriba) sí descuentan. | Un descuento es de toda la venta y no se puede repartir con exactitud entre productos. | Dejarlo así; la pantalla lo aclara. |
| D29 | Límites: fondo, montos de pagos, retiros e ingresos hasta $1,000,000; rangos de consulta de hasta un año. Los folios (`V-000001`, `K-000001`) pueden saltarse un número si un guardado falla a medias (igual que D8). | Atrapan errores de dedo. | Dejarlo así. |
