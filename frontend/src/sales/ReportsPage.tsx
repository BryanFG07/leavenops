import { useState } from 'react'
import { Link, useParams } from 'react-router'
import { SelectField, TextField } from '../components/Field'
import { ConvertMovement } from '../expenses/ConvertMovement'
import { businessToday } from '../lib/businessDate'
import { formatDate, formatMoney, formatTime } from '../lib/format'
import { generalError } from '../lib/messages'
import { useCashSessionDetail, useCashSessions, useSalesReport } from './salesApi'
import { movementTypeLabels, paymentMethodLabels, type CashSession, type PaymentMethod, type ReportGroupBy } from './types'

const groupLabels: Record<ReportGroupBy, string> = { day: 'Por día', product: 'Por producto', method: 'Por forma de pago' }

// Sales queries for the admin (section 8.6): counter and wholesale sales always shown apart.
export function ReportsPage() {
  const today = businessToday()
  const [from, setFrom] = useState(today)
  const [to, setTo] = useState(today)
  const [groupBy, setGroupBy] = useState<ReportGroupBy>('day')
  const [wholesale, setWholesale] = useState<'' | 'true' | 'false'>('')
  const report = useSalesReport({ from, to, groupBy, wholesale })
  const sessions = useCashSessions(from, to)

  return (
    <div>
      <h1 className="font-display text-3xl font-bold text-coffee-800">Consultas</h1>

      <div className="mt-4 grid grid-cols-2 gap-3 sm:grid-cols-3">
        <TextField id="report-from" required label="Desde" type="date" value={from} max={today} onChange={(e) => setFrom(e.target.value)} />
        <TextField id="report-to" required label="Hasta" type="date" value={to} max={today} onChange={(e) => setTo(e.target.value)} />
        <SelectField id="report-wholesale" label="Ventas" value={wholesale}
          onChange={(e) => setWholesale(e.target.value as '' | 'true' | 'false')}>
          <option value="">Todas</option>
          <option value="false">Solo mostrador</option>
          <option value="true">Solo mayoreo</option>
        </SelectField>
      </div>

      {report.isError && <p role="alert" className="mt-4 text-red-800">{generalError(report.error) ?? 'Revisa las fechas.'}</p>}
      {report.data && (
        <>
          <dl className="mt-4 grid grid-cols-2 gap-3 sm:grid-cols-4">
            <Card label="Ventas netas" value={formatMoney(report.data.total)} detail={`${report.data.salesCount} ventas`} />
            <Card label="Mostrador" value={formatMoney(report.data.retailTotal)} />
            <Card label="Mayoreo" value={formatMoney(report.data.wholesaleTotal)} />
            <Card label="Canceladas" value={String(report.data.cancelledCount)} />
          </dl>

          <div role="tablist" aria-label="Agrupar" className="mt-5 flex gap-1 overflow-x-auto rounded-xl bg-cream-100 p-1">
            {(Object.keys(groupLabels) as ReportGroupBy[]).map((g) => (
              <button key={g} role="tab" aria-selected={groupBy === g} onClick={() => setGroupBy(g)}
                className={`flex-1 whitespace-nowrap rounded-lg px-3 py-2 text-sm font-medium ${
                  groupBy === g ? 'bg-white text-coffee-800 shadow-sm' : 'text-coffee-600'
                }`}>
                {groupLabels[g]}
              </button>
            ))}
          </div>

          <div className="mt-3 overflow-x-auto rounded-2xl border border-cream-200 bg-white">
            <table className="w-full text-sm">
              <thead className="bg-cream-50 text-left text-coffee-600">
                <tr>
                  <th className="px-3 py-2 font-medium">{groupBy === 'day' ? 'Día' : groupBy === 'product' ? 'Producto' : 'Forma de pago'}</th>
                  <th className="px-3 py-2 text-right font-medium">Ventas</th>
                  {groupBy !== 'method' && <th className="px-3 py-2 text-right font-medium">Piezas</th>}
                  <th className="px-3 py-2 text-right font-medium">Mostrador</th>
                  <th className="px-3 py-2 text-right font-medium">Mayoreo</th>
                  <th className="px-3 py-2 text-right font-medium">Total</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-cream-100">
                {report.data.rows.length === 0 && (
                  <tr><td colSpan={6} className="px-3 py-4 text-center text-coffee-500">Sin ventas en estas fechas.</td></tr>
                )}
                {report.data.rows.map((row) => (
                  <tr key={row.key}>
                    <td className="px-3 py-2">
                      {groupBy === 'day' ? formatDate(row.label) : groupBy === 'method' ? paymentMethodLabels[row.label as PaymentMethod] : row.label}
                    </td>
                    <td className="px-3 py-2 text-right">{row.salesCount}</td>
                    {groupBy !== 'method' && <td className="px-3 py-2 text-right">{row.pieces}</td>}
                    <td className="px-3 py-2 text-right">{formatMoney(row.retailAmount)}</td>
                    <td className="px-3 py-2 text-right">{formatMoney(row.wholesaleAmount)}</td>
                    <td className="px-3 py-2 text-right font-semibold">{formatMoney(row.amount)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          {groupBy === 'product' && <p className="mt-2 text-xs text-coffee-500">Por producto, los importes son antes de descuentos.</p>}
        </>
      )}

      <h2 className="mt-8 font-display text-2xl font-bold text-coffee-800">Cortes de caja</h2>
      {sessions.isError && <p role="alert" className="mt-2 text-red-800">{generalError(sessions.error) ?? 'Revisa las fechas.'}</p>}
      {sessions.data?.length === 0 && <p className="mt-2 text-coffee-600">Sin cajas en estas fechas.</p>}
      <ul className="mt-3 divide-y divide-cream-100 rounded-2xl border border-cream-200 bg-white">
        {sessions.data?.map((s) => (
          <li key={s.id}>
            <Link to={`/reportes/cortes/${s.id}`} className="flex items-center gap-3 px-4 py-3 hover:bg-cream-50">
              <span className="flex-1">
                <span className="font-semibold text-coffee-800">{s.folio}</span>
                <span className="text-coffee-600"> · {formatDate(s.businessDate)}</span>
                <span className="block text-sm text-coffee-500">
                  {s.status === 'open' ? 'Abierta' : `Cerró ${s.closedByName}`} · {s.salesCount} ventas
                </span>
              </span>
              <DifferenceBadge session={s} />
            </Link>
          </li>
        ))}
      </ul>
    </div>
  )
}

function Card({ label, value, detail }: { label: string; value: string; detail?: string }) {
  return (
    <div className="rounded-2xl border border-cream-200 bg-white p-4">
      <dt className="text-sm text-coffee-600">{label}</dt>
      <dd className="text-xl font-bold text-coffee-800">{value}</dd>
      {detail && <dd className="text-xs text-coffee-500">{detail}</dd>}
    </div>
  )
}

function DifferenceBadge({ session }: { session: CashSession }) {
  if (session.status === 'open') return <span className="text-sm text-coffee-500">Abierta</span>
  const difference = Number(session.difference)
  if (difference === 0) return <span className="text-sm font-semibold text-green-800">Cuadra</span>
  return (
    <span className="text-sm font-semibold text-red-800">
      {difference > 0 ? 'Sobran' : 'Faltan'} {formatMoney(Math.abs(difference))}
    </span>
  )
}

export function CashSessionDetailPage() {
  const { id = '' } = useParams()
  const detail = useCashSessionDetail(id)
  const s = detail.data?.session

  return (
    <div>
      <Link to="/reportes" className="text-sm font-semibold text-coffee-700">← Consultas</Link>
      {detail.isPending && <p className="mt-3 text-coffee-600">Cargando…</p>}
      {detail.isError && <p role="alert" className="mt-3 text-red-800">{generalError(detail.error)}</p>}
      {s && detail.data && (
        <article className="mt-3 space-y-4">
          <section className="rounded-2xl border border-cream-200 bg-white p-5">
            <div className="flex flex-wrap items-baseline justify-between gap-2">
              <h1 className="font-display text-2xl font-bold text-coffee-800">Caja {s.folio}</h1>
              <DifferenceBadge session={s} />
            </div>
            <p className="text-sm text-coffee-600">
              {formatDate(s.businessDate)} · abrió {s.openedByName} a las {formatTime(s.openedAt)}
              {s.closedAt && <> · cerró {s.closedByName} a las {formatTime(s.closedAt)}</>}
            </p>
            <dl className="mt-4 grid grid-cols-2 gap-3 sm:grid-cols-4 text-sm">
              <Line label="Fondo" value={s.openingAmount} />
              <Line label={`Efectivo de ventas (${s.salesCount})`} value={s.cashSales ?? '0'} />
              <Line label="Retiros" value={s.withdrawals} />
              <Line label="Ingresos" value={s.deposits} />
              <Line label="Transferencias" value={s.transferSales} />
              {s.expectedCash && <Line label="Esperado" value={s.expectedCash} />}
              {s.countedCash && <Line label="Contado" value={s.countedCash} />}
            </dl>
            {s.notes && <p className="mt-3 text-sm text-coffee-700">Nota: {s.notes}</p>}
          </section>

          {detail.data.movements.length > 0 && (
            <section className="rounded-2xl border border-cream-200 bg-white p-5">
              <h2 className="font-semibold text-coffee-800">Retiros e ingresos</h2>
              <ul className="mt-2 divide-y divide-cream-100 text-sm">
                {detail.data.movements.map((m) => (
                  <li key={m.id} className="flex justify-between gap-3 py-2">
                    <span>{movementTypeLabels[m.type]} · {m.reason} <span className="text-coffee-500">({m.createdByName}, {formatTime(m.createdAt)})</span></span>
                    <span className="text-right">
                      <span className="block font-semibold">{m.type === 'withdrawal' ? '−' : '+'}{formatMoney(m.amount)}</span>
                      {m.type === 'withdrawal' && <ConvertMovement movementId={m.id} expenseId={m.expenseId} />}
                    </span>
                  </li>
                ))}
              </ul>
            </section>
          )}

          {detail.data.lateCancellations.length > 0 && (
            <section className="rounded-2xl border border-amber-300 bg-amber-50 p-5">
              <h2 className="font-semibold text-coffee-800">Cancelaciones después del corte</h2>
              <p className="text-xs text-coffee-600">El corte no se recalcula; estas ventas siguen dentro de su esperado.</p>
              <ul className="mt-2 divide-y divide-amber-200 text-sm">
                {detail.data.lateCancellations.map((c) => (
                  <li key={c.saleId} className="flex justify-between gap-3 py-2">
                    <span>
                      <Link to={`/ventas/hoy/${c.saleId}`} className="font-semibold underline">{c.folio}</Link> · {c.reason}
                      <span className="block text-coffee-500">{c.cancelledByName} · efectivo {formatMoney(c.cashAmount)}</span>
                    </span>
                    <span className="font-semibold">{formatMoney(c.total)}</span>
                  </li>
                ))}
              </ul>
            </section>
          )}
        </article>
      )}
    </div>
  )
}

function Line({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <dt className="text-coffee-600">{label}</dt>
      <dd className="font-semibold text-coffee-800">{formatMoney(value)}</dd>
    </div>
  )
}
