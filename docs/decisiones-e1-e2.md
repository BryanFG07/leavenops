# Decisiones tomadas en E1 y E2 (para confirmar)

Fecha: 2026-11-04. Trabajo hecho de forma autónoma mientras no estabas. Ninguna rama está en `main`: tú decides qué se integra.

Cada decisión trae mi recomendación. Las que dicen **Confirmar** cambian el comportamiento si respondes distinto; las demás son detalles técnicos que puedes dejar así.

## E1 · Catálogos y compras (rama `feat/e1-catalogs-purchases`)

**Estado (2026-11-15):** todas confirmadas (D1–D8).

| # | Decisión | Por qué | Recomendación |
|---|---|---|---|
| D1 ✔ | **Confirmada.** Como compras siempre de contado (P3), quité también el estado de pago y el monto pagado. La compra solo guarda la forma de pago (efectivo, transferencia o tarjeta), que se puede corregir después. | Sin crédito, "pendiente" y "parcial" nunca se usarían. | Dejarlo así. Si algún día hay pagos diferidos, se agrega como cuentas por pagar. |
| D2 ✔ | **Confirmada.** El catálogo inicial (ingredientes y proveedores de tu Excel) vive en un archivo privado que no se sube al repositorio. La API lo carga al arrancar solo si el catálogo está vacío. Hay un ejemplo público con datos ficticios. | El repositorio será público y no debe llevar nombres de proveedores. | Dejarlo así. |
| D3 ✔ | **Confirmada.** Categorías asignadas en el catálogo inicial: rellenos (piña, fresa, cajeta, crema pastelera, crema de avellana), decoración (ajonjolí, coco rayado, nuez granillo, granillos) e ingrediente para el resto. Incluí "Huevo" (pieza), que estaba en la plantilla de conteo. Leche y vainilla en litros. | Lo deduje de los nombres; no venía en el Excel. | Revísalo en Compras → Ingredientes y corrige lo que no cuadre. Se puede editar. |
| D4 ✔ | La advertencia de precio salta con un cambio **de 30% o más** (no "más de 30%"). | Lo más cercano a "30% más alto o más bajo". | Dejarlo así. |
| D5 ✔ | Al capturar, la pantalla calcula los kg y el costo por kg solo para mostrarlos. Las advertencias aparecen al tocar Guardar, en un cuadro para confirmar. No se llama a `preview` mientras escribes. | Ahorra datos móviles; el servidor recalcula todo de cualquier forma. | Dejarlo así. |
| D6 ✔ | "¿Guardar esta presentación?" es una casilla por renglón, desmarcada por defecto. | Evita llenar el catálogo de presentaciones de una sola vez. | Dejarlo así. |
| D7 ✔ | Límites para atrapar errores de dedo: importe máximo $1,000,000 por renglón, cantidad máxima 100,000 y mínimo 1 g, 1 ml o 0.001 pieza. Los decimales van con punto; si escribes coma, la pantalla la convierte. | Evitan errores de base de datos y cifras absurdas. | Dejarlo así. |
| D8 ✔ | El folio (`C-000001`) es consecutivo, pero puede saltarse un número si un guardado falla a medias. | Es como funciona la secuencia de PostgreSQL; evitarlo exige bloquear toda la tabla. | Aceptarlo. |

## E2 · Inventario (rama `feat/e2-inventory`, sale de E1)

**Estado (2026-11-15):** confirmadas D13 y D17. Pendientes: D9–D12, D14–D16.

El diseño completo está en `docs/e2-inventario.md` (borrador). No había diseño aprobado, así que lo escribí a partir de la propuesta.

| # | Decisión | Por qué | Recomendación |
|---|---|---|---|
| D9 | **Confirmar.** Las compras con fecha **igual o anterior** al conteo inicial no entran al inventario; las posteriores sí. | Supone que cuentas al cierre del día. | Si cuentas en la mañana antes de recibir, dímelo y cambio a "igual o posterior". |
| D10 | **Confirmar.** En el conteo inicial, cada ingrediente toma como costo el de su última compra con fecha igual o anterior al conteo. Si no hay ninguna, entra "sin costo" hasta su primera compra. | No hay otro dato real de costo, y no se inventan costos. | Dejarlo así. |
| D11 | **Confirmar.** Los conteos se guardan ya confirmados, en un solo paso. El borrador queda en el teléfono. | Evita conteos a medias en el servidor. | Dejarlo así. |
| D12 | **Confirmar.** Los conteos periódicos siempre llevan la fecha de hoy y se comparan contra la existencia en ese momento. | Un conteo con fecha pasada contaría como consumo las compras posteriores (lo detectó la revisión). | Captura las compras pendientes antes de contar. Si necesitas fechar conteos en el pasado, se puede, pero es más complejo. |
| D13 ✔ | El costo promedio se calcula en el orden en que se registran los movimientos, no por fecha del ticket. | Evita recalcular el pasado y es lo habitual. | Dejarlo así. |
| D14 | Se permiten existencias negativas: el ingrediente se marca "Revisar" y el promedio no se recalcula con saldo negativo. | Así lo dice la propuesta (sección 5.4). | Dejarlo así. |
| D15 | Solo las mermas y los ajustes manuales se revierten desde la pantalla. Las entradas de compra se revierten al cancelar la compra; los conteos, con otro conteo. | Cada reversa tiene un solo camino y nunca se duplica. | Dejarlo así. |
| D16 | Los ingredientes marcados como no inventariables (por ejemplo, algunos empaques) no generan movimientos. Un ingrediente con existencias no puede dejar de ser inventariable. | Regla del catálogo de la propuesta; así no quedan existencias atrapadas. | Dejarlo así. |
| D17 ✔ | La propuesta sugería hacer E3 (ventas) antes que E2. Hice E2 porque así se pidió. | — | Para empezar a registrar ventas cuanto antes, E3 es lo siguiente. |

## Qué no hice

- **No inventé el conteo físico.** El conteo inicial está listo para que lo captures en Inventario → "Capturar conteo inicial"; los datos de ejemplo solo están en las pruebas.
- No hice merge a `main` ni subí nada a GitHub.
- No corrí la revisión nativa de gentle-ai (RDD): pide tu consentimiento por cada cambio. Hice revisiones independientes de solo lectura y corregí lo que encontraron.
