import { useState } from 'react'
import { Link } from 'react-router'
import type { Ingredient } from '../catalog/types'
import { formatDate, formatMoney, formatQuantity, toNumber, unitLabel } from '../lib/format'
import { usePriceHistory, type PriceHistoryEntry } from './api'

export function PriceHistory({ ingredient }: { ingredient: Ingredient }) {
  const history = usePriceHistory(ingredient.id)
  const unit = unitLabel(ingredient.baseUnitCode)

  return (
    <section className="rounded-2xl border border-cream-200 bg-white p-5">
      <h2 className="text-lg font-semibold text-coffee-800">Historial de precios</h2>
      <p className="text-sm text-coffee-600">Costo por {unit} en cada compra. Compara proveedores y marcas.</p>
      {history.isPending && <p className="mt-3 text-coffee-600">Cargando…</p>}
      {history.isError && <p className="mt-3 text-red-800">No se pudo cargar el historial.</p>}
      {history.data?.length === 0 && <p className="mt-3 text-sm text-coffee-600">Aún no hay compras de este ingrediente.</p>}
      {history.data && history.data.length > 1 && <CostChart entries={history.data} unit={unit} />}
      {history.data && history.data.length > 0 && (
        <div className="mt-4 overflow-x-auto">
          <table className="w-full text-left text-sm">
            <thead className="text-coffee-600">
              <tr>
                <th className="py-2 pr-3 font-medium">Fecha</th>
                <th className="py-2 pr-3 font-medium">Proveedor</th>
                <th className="py-2 pr-3 font-medium">Presentación</th>
                <th className="py-2 text-right font-medium">Costo/{unit}</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-cream-200">
              {history.data.map((h) => (
                <tr key={`${h.purchaseId}-${h.packageName}-${h.unitCost}`}>
                  <td className="py-2 pr-3 whitespace-nowrap">
                    <Link to={`/compras/${h.purchaseId}`} className="underline-offset-4 hover:underline">{formatDate(h.purchasedOn)}</Link>
                  </td>
                  <td className="py-2 pr-3">{h.supplierName}</td>
                  <td className="py-2 pr-3 text-coffee-700">
                    {h.isBulk ? 'A granel' : `${h.packageName} ${formatQuantity(h.packageSize, h.unitCode)}`}
                    {h.brand && ` · ${h.brand}`}
                  </td>
                  <td className="py-2 text-right font-medium whitespace-nowrap">{formatMoney(h.unitCost)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  )
}

// One series (unit cost over time): no legend, the title names it. Hover or focus a point for its value.
function CostChart({ entries, unit }: { entries: PriceHistoryEntry[]; unit: string }) {
  const [active, setActive] = useState<number | null>(null)
  const points = [...entries].reverse()
  const width = 320
  const height = 120
  const pad = { top: 12, right: 12, bottom: 20, left: 12 }
  const costs = points.map((p) => toNumber(p.unitCost))
  const min = Math.min(...costs)
  const max = Math.max(...costs)
  const span = max - min || max || 1
  const x = (i: number) => pad.left + (i * (width - pad.left - pad.right)) / Math.max(points.length - 1, 1)
  const y = (cost: number) => pad.top + (1 - (cost - min) / span) * (height - pad.top - pad.bottom)
  const path = points.map((_, i) => `${i === 0 ? 'M' : 'L'}${x(i).toFixed(1)},${y(costs[i]).toFixed(1)}`).join(' ')
  const shown = active === null ? null : points[active]

  return (
    <figure className="mt-4">
      <svg viewBox={`0 0 ${width} ${height}`} className="h-32 w-full" role="img"
        aria-label={`Costo por ${unit}: de ${formatMoney(min)} a ${formatMoney(max)}`}>
        <line x1={pad.left} x2={width - pad.right} y1={height - pad.bottom} y2={height - pad.bottom}
          className="stroke-cream-200" strokeWidth="1" />
        <path d={path} fill="none" className="stroke-coffee-600" strokeWidth="2" strokeLinejoin="round" strokeLinecap="round" />
        {points.map((_, i) => (
          <g key={i} tabIndex={0} onMouseEnter={() => setActive(i)} onMouseLeave={() => setActive(null)}
            onFocus={() => setActive(i)} onBlur={() => setActive(null)} className="outline-none">
            <circle cx={x(i)} cy={y(costs[i])} r="12" fill="transparent" />
            <circle cx={x(i)} cy={y(costs[i])} r="4" className="fill-coffee-600 stroke-white" strokeWidth="2" />
          </g>
        ))}
        <text x={pad.left} y={height - 4} className="fill-coffee-500 text-[10px]">{formatDate(points[0].purchasedOn)}</text>
        <text x={width - pad.right} y={height - 4} textAnchor="end" className="fill-coffee-500 text-[10px]">
          {formatDate(points[points.length - 1].purchasedOn)}
        </text>
      </svg>
      <figcaption className="min-h-5 text-sm text-coffee-700" aria-live="polite">
        {shown
          ? `${formatDate(shown.purchasedOn)} · ${shown.supplierName}: ${formatMoney(shown.unitCost)}/${unit}`
          : 'Toca un punto para ver el detalle.'}
      </figcaption>
    </figure>
  )
}
