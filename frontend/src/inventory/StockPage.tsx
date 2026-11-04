import { useState } from 'react'
import { Link } from 'react-router'
import { formatDate, formatMoney, formatQuantity, unitLabel } from '../lib/format'
import { searchKey } from '../lib/search'
import { useInventory } from './api'
import { InventoryTabs } from './InventoryTabs'

export function StockPage() {
  const inventory = useInventory()
  const [search, setSearch] = useState('')
  const key = searchKey(search)
  const items = (inventory.data?.items ?? []).filter((i) => searchKey(i.name).includes(key))
  // Before the opening count there is no stock yet, so stock alerts would only be noise.
  const showAlerts = inventory.data?.hasOpeningCount ?? false

  return (
    <div>
      <InventoryTabs />

      {inventory.data && !inventory.data.hasOpeningCount && (
        <section className="mb-4 rounded-2xl border border-coffee-400 bg-cream-100 p-5">
          <h2 className="text-lg font-semibold text-coffee-800">Falta el conteo inicial</h2>
          <p className="mt-1 text-coffee-700">
            Las existencias arrancan con tu conteo físico. Hasta entonces las compras solo guardan precios.
          </p>
          <Link to="/inventario/conteos/nuevo"
            className="mt-3 inline-flex min-h-12 items-center rounded-xl bg-coffee-800 px-5 font-semibold text-cream-50 hover:bg-coffee-700">
            Capturar conteo inicial
          </Link>
        </section>
      )}

      {inventory.data?.hasOpeningCount && (
        <div className="mb-4 flex items-baseline justify-between px-1">
          <p className="text-sm text-coffee-600">Desde el conteo del {formatDate(inventory.data.openingCountedOn)}</p>
          <p className="text-lg">
            <span className="text-coffee-600">Valor </span>
            <strong className="text-coffee-800" data-testid="inventory-value">{formatMoney(inventory.data.totalValue)}</strong>
          </p>
        </div>
      )}

      <input type="search" aria-label="Buscar ingrediente" placeholder="Buscar ingrediente…" value={search}
        onChange={(e) => setSearch(e.target.value)}
        className="w-full rounded-xl border border-cream-300 bg-white px-4 py-3 outline-none focus:border-coffee-500" />

      <section className="mt-4 overflow-hidden rounded-2xl border border-cream-200 bg-white">
        {inventory.isPending && <p className="p-4 text-coffee-600">Cargando…</p>}
        {inventory.isError && <p className="p-4 text-red-800">No se pudo cargar el inventario.</p>}
        <ul className="divide-y divide-cream-200">
          {items.map((i) => (
            <li key={i.ingredientId}>
              <Link to={`/inventario/${i.ingredientId}`} className="flex items-center justify-between gap-3 px-4 py-3 hover:bg-cream-50">
                <div className="min-w-0">
                  <p className="truncate font-medium text-ink">{i.name}</p>
                  <div className={`mt-0.5 flex flex-wrap gap-1.5 text-xs ${showAlerts ? '' : 'hidden'}`}>
                    {i.needsReview && <span className="rounded-full bg-red-50 px-2 py-0.5 text-red-800">⚠ Revisar: negativo</span>}
                    {i.belowMinimum && !i.needsReview && <span className="rounded-full bg-cream-200 px-2 py-0.5 text-coffee-800">▼ Bajo mínimo</span>}
                    {!i.hasCost && <span className="rounded-full bg-cream-100 px-2 py-0.5 text-coffee-600">Sin costo</span>}
                  </div>
                </div>
                <div className="shrink-0 text-right text-sm">
                  <p className="font-semibold text-coffee-800">{formatQuantity(i.currentStock, i.baseUnitCode)}</p>
                  <p className="text-coffee-500">
                    {i.averageCost ? `${formatMoney(i.averageCost)}/${unitLabel(i.baseUnitCode)}` : '—'}
                  </p>
                </div>
              </Link>
            </li>
          ))}
        </ul>
      </section>
    </div>
  )
}
