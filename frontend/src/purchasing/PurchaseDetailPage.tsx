import { Link, useParams } from 'react-router'
import { Attachments } from '../attachments/Attachments'
import { formatDate, formatMoney, formatQuantity, unitLabel } from '../lib/format'
import { usePurchase } from './api'
import { PurchaseActions } from './PurchaseActions'
import { paymentMethodLabels, type Purchase } from './types'

export function PurchaseDetailPage() {
  const { id = '' } = useParams()
  const purchase = usePurchase(id)

  return (
    <div>
      <Link to="/compras" className="text-sm text-coffee-600 underline-offset-4 hover:underline">← Compras</Link>
      {purchase.isPending && <p className="mt-4 text-coffee-600">Cargando…</p>}
      {purchase.isError && <p className="mt-4 text-red-800">No se encontró la compra.</p>}
      {purchase.data && <PurchaseDetail purchase={purchase.data} />}
    </div>
  )
}

function PurchaseDetail({ purchase }: { purchase: Purchase }) {
  const cancelled = purchase.status === 'cancelled'

  return (
    <div className="mt-2 space-y-4">
      <header>
        <h1 className="font-display text-3xl font-bold text-coffee-800">
          Compra {purchase.folio}
          {cancelled && <span className="ml-3 align-middle text-base font-semibold text-red-800">Cancelada</span>}
        </h1>
        <p className="text-coffee-600">
          {purchase.supplierName} · {formatDate(purchase.purchasedOn)} · {paymentMethodLabels[purchase.paymentMethod]}
        </p>
        <p className="text-sm text-coffee-500">Registrada por {purchase.createdByName}</p>
      </header>

      {cancelled && (
        <section className="rounded-2xl bg-red-50 p-4 text-sm text-red-900">
          <p><strong>Motivo de cancelación:</strong> {purchase.cancelReason}</p>
          <p>Cancelada por {purchase.cancelledByName}</p>
        </section>
      )}

      <section className={`overflow-hidden rounded-2xl border border-cream-200 bg-white ${cancelled ? 'opacity-70' : ''}`}>
        <ul className="divide-y divide-cream-200">
          {purchase.items.map((item) => (
            <li key={item.id} className="px-4 py-3">
              <div className="flex items-start justify-between gap-3">
                <div className="min-w-0">
                  <p className="font-medium text-ink">{item.ingredientName}</p>
                  <p className="text-sm text-coffee-600">
                    {item.isBulk
                      ? `A granel · ${formatQuantity(item.packageCount, item.unitCode)}`
                      : `${formatQuantity(item.packageCount)} × ${item.packageName} ${formatQuantity(item.packageSize, item.unitCode)}`}
                    {item.brand && ` · ${item.brand}`}
                  </p>
                  <p className="text-sm text-coffee-600">
                    {formatQuantity(item.baseQuantity, item.baseUnitCode)} · {formatMoney(item.unitCost)}/{unitLabel(item.baseUnitCode)}
                  </p>
                </div>
                <p className="shrink-0 font-semibold text-coffee-800">{formatMoney(item.amount)}</p>
              </div>
            </li>
          ))}
        </ul>
        <div className="flex items-center justify-between bg-cream-50 px-4 py-3">
          <span className="text-coffee-700">Total</span>
          <strong className="text-lg text-coffee-800">{formatMoney(purchase.total)}</strong>
        </div>
      </section>

      {purchase.notes && <p className="rounded-2xl border border-cream-200 bg-white p-4 text-coffee-700">{purchase.notes}</p>}

      <Attachments owner="purchases" ownerId={purchase.id} />

      {!cancelled && <PurchaseActions purchase={purchase} />}
    </div>
  )
}
