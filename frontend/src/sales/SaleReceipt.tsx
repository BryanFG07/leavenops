import { Button } from '../components/Button'
import { formatMoney } from '../lib/format'
import { paymentMethodLabels, type Sale } from './types'

const soldAt = new Intl.DateTimeFormat('es-MX', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'America/Monterrey' })

// Final summary shown after a sale is saved, built only from what the API returned.
export function SaleReceipt({ sale, onNewSale }: { sale: Sale; onNewSale: () => void }) {
  const hasDiscount = Number(sale.discount) > 0
  const cash = sale.payments.find((p) => p.method === 'cash')
  const mixed = sale.payments.length > 1

  return (
    <section aria-labelledby="receipt-title" className="mx-auto max-w-md rounded-2xl border border-cream-200 bg-white p-5">
      <div className="text-center">
        <div aria-hidden className="mx-auto flex h-14 w-14 items-center justify-center rounded-full bg-green-100 text-3xl text-green-800">✓</div>
        <h2 id="receipt-title" className="mt-2 font-display text-2xl font-bold text-coffee-800">Venta registrada</h2>
        <p className="text-lg font-semibold text-coffee-700">{sale.folio}</p>
        <p className="text-sm text-coffee-600">{soldAt.format(new Date(sale.soldAt))}</p>
        {sale.isWholesale && (
          <span className="mt-2 inline-block rounded bg-coffee-800 px-2 text-sm font-semibold text-cream-50">Mayoreo</span>
        )}
      </div>

      <ul aria-label="Productos" className="mt-4 divide-y divide-cream-100 border-y border-cream-200">
        {sale.items.map((item) => (
          <li key={item.lineNumber} className="flex items-baseline justify-between gap-3 py-2">
            <div className="min-w-0">
              <p className="font-medium text-coffee-800">{item.productName}</p>
              <p className="text-sm text-coffee-500">{item.quantity} × {formatMoney(item.unitPrice)}</p>
            </div>
            <span className="font-semibold text-coffee-800">{formatMoney(item.amount)}</span>
          </li>
        ))}
      </ul>

      <dl className="mt-3 space-y-1">
        {hasDiscount && (
          <>
            <Row label="Subtotal" value={formatMoney(sale.subtotal)} />
            <Row label={`Descuento${sale.discountReason ? ` (${sale.discountReason})` : ''}`} value={`−${formatMoney(sale.discount)}`} />
          </>
        )}
        <div className="flex items-baseline justify-between pt-1">
          <dt className="text-lg font-semibold text-coffee-800">Total</dt>
          <dd data-testid="receipt-total" className="text-2xl font-bold text-coffee-800">{formatMoney(sale.total)}</dd>
        </div>
      </dl>

      <div className="mt-4 rounded-xl bg-cream-50 p-3">
        <p className="font-semibold text-coffee-800">
          {mixed ? 'Pago mixto' : paymentMethodLabels[sale.payments[0]?.method ?? 'cash']}
        </p>
        {mixed && (
          <dl className="mt-1 space-y-1">
            {sale.payments.map((p) => <Row key={p.method} label={paymentMethodLabels[p.method]} value={formatMoney(p.amount)} />)}
          </dl>
        )}
        {sale.payments.filter((p) => p.reference).map((p) => (
          <p key={p.method} className="mt-1 text-sm text-coffee-600">Referencia: {p.reference}</p>
        ))}
        {cash?.received && (
          <dl className="mt-3 grid grid-cols-2 gap-3 text-center">
            <div>
              <dt className="text-sm text-coffee-600">Recibido</dt>
              <dd className="text-2xl font-bold text-coffee-800">{formatMoney(cash.received)}</dd>
            </div>
            <div>
              <dt className="text-sm text-coffee-600">Cambio</dt>
              <dd data-testid="receipt-change" className="text-3xl font-bold text-green-800">{formatMoney(cash.change ?? 0)}</dd>
            </div>
          </dl>
        )}
      </div>

      <Button className="mt-5 min-h-14 w-full text-lg" onClick={onNewSale} autoFocus>Nueva venta</Button>
    </section>
  )
}

function Row({ label, value }: { label: string; value: string }) {
  return (
    <div className="flex items-baseline justify-between text-coffee-700">
      <dt>{label}</dt>
      <dd>{value}</dd>
    </div>
  )
}
