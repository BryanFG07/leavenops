import { useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router'
import { useCurrentUser } from '../auth/useAuth'
import { Button } from '../components/Button'
import { TextField } from '../components/Field'
import { formatDate, formatMoney, formatTime } from '../lib/format'
import { toCents } from '../lib/money'
import { fieldError, generalError } from '../lib/messages'
import { useCancelSale, useSale, useSales } from './salesApi'
import { SalesTabs } from './SalesTabs'
import { paymentMethodLabels, type SaleSummary } from './types'

// Sales of the open register (the cashier) or of today (the admin).
export function TodaySalesPage() {
  const sales = useSales()
  const isAdmin = useCurrentUser().data?.role === 'admin'
  const confirmed = (sales.data ?? []).filter((s) => s.status === 'confirmed')
  const total = confirmed.reduce((sum, s) => sum + toCents(s.total), 0) / 100

  return (
    <div>
      <SalesTabs />
      {sales.isPending && <p className="text-coffee-600">Cargando…</p>}
      {sales.isError && <p role="alert" className="text-red-800">{generalError(sales.error)}</p>}
      {sales.data?.length === 0 && (
        <p className="rounded-2xl border border-dashed border-cream-300 bg-white p-6 text-center text-coffee-600">Aún no hay ventas.</p>
      )}
      {sales.data && sales.data.length > 0 && (
        <>
          <p className="mb-3 text-coffee-700">
            {confirmed.length} {confirmed.length === 1 ? 'venta' : 'ventas'}
            {/* The cashier gets no day total before the blind count (D21). */}
            {isAdmin && <> · <strong>{formatMoney(total)}</strong></>}
          </p>
          <ul className="divide-y divide-cream-100 rounded-2xl border border-cream-200 bg-white">
            {sales.data.map((sale) => <SaleRow key={sale.id} sale={sale} />)}
          </ul>
        </>
      )}
    </div>
  )
}

function SaleRow({ sale }: { sale: SaleSummary }) {
  const cancelled = sale.status === 'cancelled'
  return (
    <li>
      <Link to={`/ventas/hoy/${sale.id}`} className="flex items-center gap-3 px-4 py-3 hover:bg-cream-50">
        <div className="min-w-0 flex-1">
          <p className={`font-semibold text-coffee-800 ${cancelled ? 'line-through opacity-60' : ''}`}>
            {sale.folio} <span className="font-normal text-coffee-500">· {formatTime(sale.soldAt)}</span>
          </p>
          <p className="text-sm text-coffee-600">
            {sale.methods.map((m) => paymentMethodLabels[m]).join(' + ')} · {sale.pieces} {sale.pieces === 1 ? 'pza' : 'pzas'}
            {sale.isWholesale && <span className="ml-2 rounded bg-coffee-100 px-1.5 text-xs font-semibold text-coffee-800">Mayoreo</span>}
            {cancelled && <span className="ml-2 text-xs font-semibold text-red-800">Cancelada</span>}
          </p>
        </div>
        <span className={`font-semibold text-coffee-800 ${cancelled ? 'line-through opacity-60' : ''}`}>{formatMoney(sale.total)}</span>
      </Link>
    </li>
  )
}

export function SaleDetailPage() {
  const { id = '' } = useParams()
  const sale = useSale(id)

  return (
    <div>
      <SalesTabs />
      <Link to="/ventas/hoy" className="text-sm font-semibold text-coffee-700">← Ventas de hoy</Link>
      {sale.isPending && <p className="mt-3 text-coffee-600">Cargando…</p>}
      {sale.isError && <p role="alert" className="mt-3 text-red-800">{generalError(sale.error)}</p>}
      {sale.data && (
        <article className="mt-3 rounded-2xl border border-cream-200 bg-white p-5">
          <header className="flex flex-wrap items-baseline justify-between gap-2">
            <h2 className="font-display text-2xl font-bold text-coffee-800">{sale.data.folio}</h2>
            <p className="text-sm text-coffee-600">
              {formatDate(sale.data.businessDate)} · {formatTime(sale.data.soldAt)} · {sale.data.createdByName}
            </p>
          </header>
          {sale.data.isWholesale && <p className="mt-1 text-sm font-semibold text-coffee-800">Mayoreo</p>}
          {sale.data.status === 'cancelled' && (
            <p className="mt-2 rounded-xl bg-red-50 px-3 py-2 text-sm text-red-900">
              Cancelada por {sale.data.cancelledByName}: {sale.data.cancelReason}
            </p>
          )}

          <table className="mt-4 w-full text-sm">
            <tbody className="divide-y divide-cream-100">
              {sale.data.items.map((item) => (
                <tr key={item.lineNumber}>
                  <td className="py-2">{item.quantity} × {item.productName}</td>
                  <td className="py-2 text-right text-coffee-600">
                    {formatMoney(item.unitPrice)}{item.priceType === 'wholesale' && ' (mayoreo)'}
                  </td>
                  <td className="py-2 text-right font-medium">{formatMoney(item.amount)}</td>
                </tr>
              ))}
            </tbody>
          </table>

          <dl className="mt-4 space-y-1 text-sm">
            {sale.data.discount !== '0' && Number(sale.data.discount) > 0 && (
              <>
                <Row label="Subtotal" value={formatMoney(sale.data.subtotal)} />
                <Row label={`Descuento (${sale.data.discountReason})`} value={`−${formatMoney(sale.data.discount)}`} />
              </>
            )}
            <Row label="Total" value={formatMoney(sale.data.total)} strong />
            {sale.data.payments.map((p) => (
              <Row key={p.method} label={paymentMethodLabels[p.method] + (p.reference ? ` · ref. ${p.reference}` : '')}
                value={formatMoney(p.amount) + (p.received ? ` (recibido ${formatMoney(p.received)}, cambio ${formatMoney(p.change)})` : '')} />
            ))}
          </dl>

          {sale.data.status === 'confirmed' && <CancelSale id={sale.data.id} />}
        </article>
      )}
    </div>
  )
}

// Cancels the whole sale with a reason (P4), after an explicit confirmation.
function CancelSale({ id }: { id: string }) {
  const cancel = useCancelSale(id)
  const [open, setOpen] = useState(false)
  const [reason, setReason] = useState('')

  function submit(event: FormEvent) {
    event.preventDefault()
    if (window.confirm('¿Cancelar esta venta? Deja de contar en las ventas y en la caja.')) cancel.mutate(reason)
  }

  if (!open) {
    return (
      <Button variant="ghost" className="mt-5 text-red-800" onClick={() => setOpen(true)}>Cancelar venta</Button>
    )
  }

  return (
    <form onSubmit={submit} className="mt-5 space-y-3 rounded-xl bg-cream-50 p-4">
      <TextField id="cancel-reason" label="Motivo de la cancelación" autoComplete="off" required value={reason} maxLength={300}
        onChange={(e) => setReason(e.target.value)} error={fieldError(cancel.error, 'reason')} />
      {cancel.error && !fieldError(cancel.error, 'reason') && (
        <p role="alert" className="text-sm text-red-800">{generalError(cancel.error)}</p>
      )}
      <div className="flex gap-2">
        <Button type="submit" disabled={cancel.isPending || reason.trim() === ''}>Confirmar cancelación</Button>
        <Button type="button" variant="ghost" onClick={() => setOpen(false)}>No cancelar</Button>
      </div>
    </form>
  )
}

function Row({ label, value, strong }: { label: string; value: string; strong?: boolean }) {
  return (
    <div className={`flex justify-between gap-3 ${strong ? 'text-base font-bold text-coffee-800' : 'text-coffee-700'}`}>
      <dt>{label}</dt>
      <dd className="text-right">{value}</dd>
    </div>
  )
}
