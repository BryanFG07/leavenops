import { useState } from 'react'
import { Link } from 'react-router'
import { Button } from '../components/Button'
import { businessToday } from '../lib/businessDate'
import { formatDate, formatMoney } from '../lib/format'
import { generalError } from '../lib/messages'
import { toCents } from '../lib/money'
import { ExpensesTabs } from './ExpensesTabs'
import { useBalances, useExpenseCategories, useExpenses, usePendingExpenses } from './expensesApi'
import { scheduleLabel, useDueRecurring, useSkipRecurring } from './recurringApi'
import { PayWeekSheet } from './PayWeekSheet'
import { paymentStatusLabels, type ExpenseSummary } from './types'

function monthRange(month: string) {
  const [y, m] = month.split('-').map(Number)
  const last = new Date(Date.UTC(y, m, 0)).getUTCDate()
  return { from: `${month}-01`, to: `${month}-${String(last).padStart(2, '0')}` }
}

function yearAgo(today: string) {
  return `${Number(today.slice(0, 4)) - 1}${today.slice(4)}`
}

export function ExpensesPage() {
  const today = businessToday()
  const [month, setMonth] = useState(today.slice(0, 7))
  const { from, to } = monthRange(month)
  const expenses = useExpenses(from, to)
  const pending = usePendingExpenses(yearAgo(today), today)
  const balances = useBalances()
  const categories = useExpenseCategories()
  const [paying, setPaying] = useState<{ personId: string; payee: string } | null>(null)
  const due = useDueRecurring()
  const skip = useSkipRecurring()

  const confirmed = (expenses.data ?? []).filter((e) => e.status === 'confirmed')
  const totalCents = confirmed.reduce((sum, e) => sum + toCents(e.amount), 0)
  // Wages are paid per person with "Pagar semana"; everything else pending is listed one by one.
  const wagesNames = new Set((categories.data ?? []).filter((c) => c.isWages).map((c) => c.name))
  const withoutPayee = (pending.data ?? []).filter((e) => !(e.personId && wagesNames.has(e.categoryName)))

  return (
    <div>
      <ExpensesTabs />
      <Link to="/gastos/nuevo" className="inline-flex min-h-12 items-center rounded-xl bg-coffee-800 px-5 font-semibold text-cream-50 hover:bg-coffee-700">
        + Gasto
      </Link>

      {((balances.data?.length ?? 0) > 0 || withoutPayee.length > 0 || (due.data?.length ?? 0) > 0) && (
        <section aria-label="Pendientes" className="mt-5 rounded-2xl border border-amber-200 bg-amber-50 p-4">
          <h2 className="font-semibold text-coffee-800">Pendientes</h2>
          <ul className="mt-2 space-y-2">
            {due.data?.map((d) => (
              <li key={d.template.id} className="flex flex-wrap items-center justify-between gap-2 rounded-xl bg-white px-4 py-3">
                <span>
                  <span className="font-semibold text-coffee-800">{d.template.description}</span>
                  <span className="block text-sm text-coffee-600">Recurrente · {scheduleLabel(d.template)} · sugerido {formatMoney(d.template.suggestedAmount)}</span>
                </span>
                <span className="flex gap-2">
                  <Link to={`/gastos/nuevo?plantilla=${d.template.id}&fecha=${d.suggestedDate}`}
                    className="inline-flex min-h-12 items-center rounded-xl bg-coffee-800 px-4 font-semibold text-cream-50">Registrar</Link>
                  <Button variant="ghost" onClick={() => skip.mutate({ id: d.template.id, period: d.period })}>{d.template.frequency === 'weekly' ? 'Omitir esta semana' : 'Omitir este mes'}</Button>
                </span>
              </li>
            ))}
            {balances.data?.map((b) => (
              <li key={b.personId} className="flex flex-wrap items-center justify-between gap-2 rounded-xl bg-white px-4 py-3">
                <span>
                  <span className="font-semibold text-coffee-800">{b.payee}</span>
                  <span className="block text-sm text-coffee-600">
                    Le debes <strong>{formatMoney(b.owed)}</strong> · {b.pendingCount} {b.pendingCount === 1 ? 'gasto' : 'gastos'} desde {formatDate(b.oldestIncurredOn)}
                  </span>
                </span>
                <Button onClick={() => setPaying({ personId: b.personId, payee: b.payee })}>Pagar semana</Button>
              </li>
            ))}
            {withoutPayee.map((e) => (
              <li key={e.id}>
                <Link to={`/gastos/${e.id}`} className="flex justify-between gap-3 rounded-xl bg-white px-4 py-3">
                  <span>{e.description} <span className="text-sm text-coffee-500">· {formatDate(e.incurredOn)}</span></span>
                  <span className="font-semibold">{formatMoney(e.balance)}</span>
                </Link>
              </li>
            ))}
          </ul>
        </section>
      )}

      <div className="mt-6 flex flex-wrap items-end justify-between gap-3">
        <label className="block">
          <span className="mb-1.5 block text-sm font-medium text-coffee-800">Mes</span>
          <input type="month" value={month} max={today.slice(0, 7)} onChange={(e) => e.target.value && setMonth(e.target.value)}
            className="rounded-xl border border-cream-300 bg-white px-4 py-2.5" />
        </label>
        <p className="text-coffee-700">{confirmed.length} {confirmed.length === 1 ? 'gasto' : 'gastos'} · <strong>{formatMoney(totalCents / 100)}</strong></p>
      </div>

      {expenses.isPending && <p className="mt-3 text-coffee-600">Cargando…</p>}
      {expenses.isError && <p role="alert" className="mt-3 text-red-800">{generalError(expenses.error)}</p>}
      {expenses.data?.length === 0 && (
        <p className="mt-3 rounded-2xl border border-dashed border-cream-300 bg-white p-6 text-center text-coffee-600">Sin gastos este mes.</p>
      )}
      {expenses.data && expenses.data.length > 0 && (
        <ul className="mt-3 divide-y divide-cream-100 rounded-2xl border border-cream-200 bg-white">
          {expenses.data.map((e) => <ExpenseRow key={e.id} expense={e} />)}
        </ul>
      )}

      {paying && <PayWeekSheet personId={paying.personId} payee={paying.payee} onClose={() => setPaying(null)} />}
    </div>
  )
}

function ExpenseRow({ expense: e }: { expense: ExpenseSummary }) {
  const cancelled = e.status === 'cancelled'
  return (
    <li className="flex items-center gap-2 px-4 py-3">
      <Link to={`/gastos/${e.id}`} className="min-w-0 flex-1">
        <p className={`truncate font-semibold text-coffee-800 ${cancelled ? 'line-through opacity-60' : ''}`}>{e.description}</p>
        <p className="text-sm text-coffee-600">
          {e.folio} · {formatDate(e.incurredOn)} · {e.categoryName}{e.payee && ` · ${e.payee}`}
          {cancelled
            ? <span className="ml-2 text-xs font-semibold text-red-800">Cancelado</span>
            : e.paymentStatus !== 'paid' && <span className="ml-2 rounded bg-amber-100 px-1.5 text-xs font-semibold text-amber-900">{paymentStatusLabels[e.paymentStatus]}</span>}
        </p>
      </Link>
      <span className={`font-semibold text-coffee-800 ${cancelled ? 'line-through opacity-60' : ''}`}>{formatMoney(e.amount)}</span>
      <Link to={`/gastos/nuevo?repetir=${e.id}`} aria-label={`Repetir ${e.description}`}
        className="rounded-lg bg-cream-100 px-2 py-1 text-sm font-semibold text-coffee-700">Repetir</Link>
    </li>
  )
}
