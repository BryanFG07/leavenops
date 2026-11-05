import { Link, useParams } from 'react-router'
import { formatDate, formatMoney, formatQuantity, toNumber } from '../lib/format'
import { useCount, useCounts } from './api'
import { InventoryTabs } from './InventoryTabs'

const countTypeLabels = { opening: 'Conteo inicial', periodic: 'Conteo periódico' }

export function CountsPage() {
  const counts = useCounts()

  return (
    <div>
      <InventoryTabs />
      <Link to="/inventario/conteos/nuevo"
        className="flex min-h-14 w-full items-center justify-center rounded-xl bg-coffee-800 text-lg font-semibold text-cream-50 hover:bg-coffee-700">
        + Nuevo conteo
      </Link>
      <section className="mt-4 space-y-2">
        {counts.isPending && <p className="text-coffee-600">Cargando…</p>}
        {counts.data?.length === 0 && (
          <p className="rounded-2xl border border-dashed border-cream-300 bg-white p-6 text-center text-coffee-600">Aún no hay conteos.</p>
        )}
        {counts.data?.map((c) => (
          <Link key={c.id} to={`/inventario/conteos/${c.id}`}
            className="flex items-center justify-between rounded-2xl border border-cream-200 bg-white p-4 hover:border-coffee-400">
            <div>
              <p className="font-semibold text-ink">{countTypeLabels[c.type]}</p>
              <p className="text-sm text-coffee-600">{formatDate(c.countedOn)} · {c.createdByName}</p>
            </div>
            <span className="text-sm text-coffee-700">{c.itemCount} {c.itemCount === 1 ? 'ingrediente' : 'ingredientes'}</span>
          </Link>
        ))}
      </section>
    </div>
  )
}

export function CountDetailPage() {
  const { id = '' } = useParams()
  const count = useCount(id)

  return (
    <div>
      <InventoryTabs />
      <Link to="/inventario/conteos" className="text-sm text-coffee-600 underline-offset-4 hover:underline">← Conteos</Link>
      {count.isPending && <p className="mt-4 text-coffee-600">Cargando…</p>}
      {count.isError && <p className="mt-4 text-red-800">No se encontró el conteo.</p>}
      {count.data && (
        <div className="mt-3 space-y-4">
          <header>
            <h2 className="text-2xl font-semibold text-coffee-800">{countTypeLabels[count.data.type]}</h2>
            <p className="text-coffee-600">{formatDate(count.data.countedOn)} · {count.data.createdByName}</p>
            {count.data.notes && <p className="mt-1 text-sm text-coffee-700">{count.data.notes}</p>}
          </header>
          <section className="overflow-x-auto rounded-2xl border border-cream-200 bg-white p-4">
            <table className="w-full text-left text-sm">
              <thead className="text-coffee-600">
                <tr>
                  <th className="py-2 pr-3 font-medium">Ingrediente</th>
                  {count.data.type === 'periodic' && <th className="py-2 pr-3 text-right font-medium">Esperado</th>}
                  <th className="py-2 pr-3 text-right font-medium">Contado</th>
                  {count.data.type === 'periodic' && <th className="py-2 pr-3 text-right font-medium">Diferencia</th>}
                  <th className="py-2 text-right font-medium">Costo</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-cream-200">
                {count.data.items.map((i) => (
                  <tr key={i.ingredientId}>
                    <td className="py-2 pr-3">{i.ingredientName}</td>
                    {count.data.type === 'periodic' && <td className="py-2 pr-3 text-right">{formatQuantity(i.expectedQuantity, i.baseUnitCode)}</td>}
                    <td className="py-2 pr-3 text-right">{formatQuantity(i.countedQuantity, i.baseUnitCode)}</td>
                    {count.data.type === 'periodic' && (
                      <td className={`py-2 pr-3 text-right ${toNumber(i.difference) < 0 ? 'text-red-800' : ''}`}>
                        {formatQuantity(i.difference, i.baseUnitCode)}
                      </td>
                    )}
                    <td className="py-2 text-right">{toNumber(i.unitCost) > 0 ? formatMoney(i.unitCost) : '—'}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </section>
        </div>
      )}
    </div>
  )
}
