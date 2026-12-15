import { useState } from 'react'
import { TextField } from '../components/Field'
import { businessToday } from '../lib/businessDate'
import { formatMoney } from '../lib/format'
import { generalError } from '../lib/messages'
import { ExpensesTabs } from './ExpensesTabs'
import { useExpenseReport } from './recurringApi'
import { categoryTypeLabels } from './types'

const monthName = new Intl.DateTimeFormat('es-MX', { month: 'long', year: 'numeric', timeZone: 'UTC' })

function formatMonth(key: string) {
  const [y, m] = key.split('-').map(Number)
  return monthName.format(new Date(Date.UTC(y, m - 1, 1)))
}

// Expenses by category or by month, operating and non-operating apart (section 8.5).
export function ExpenseReportsPage() {
  const today = businessToday()
  const [from, setFrom] = useState(`${today.slice(0, 7)}-01`)
  const [to, setTo] = useState(today)
  const [groupBy, setGroupBy] = useState<'category' | 'month'>('category')
  const report = useExpenseReport(from, to, groupBy)
  const r = report.data

  return (
    <div>
      <ExpensesTabs />
      <div className="grid grid-cols-2 gap-3 sm:max-w-md">
        <TextField id="expenses-from" required label="Desde" type="date" value={from} max={today} onChange={(e) => setFrom(e.target.value)} />
        <TextField id="expenses-to" required label="Hasta" type="date" value={to} max={today} onChange={(e) => setTo(e.target.value)} />
      </div>
      {report.isError && <p role="alert" className="mt-4 text-red-800">{generalError(report.error) ?? 'Revisa las fechas.'}</p>}
      {r && (
        <>
          <dl className="mt-4 grid grid-cols-2 gap-3 sm:grid-cols-4">
            <Card label="Operativos" value={r.operatingTotal} />
            <Card label="No operativos" value={r.nonOperatingTotal} />
            <Card label="Pagado" value={r.paid} />
            <Card label="Por pagar" value={r.pending} />
          </dl>
          <div role="tablist" aria-label="Agrupar" className="mt-5 flex gap-1 rounded-xl bg-cream-100 p-1 sm:max-w-sm">
            {([['category', 'Por categoría'], ['month', 'Por mes']] as const).map(([value, label]) => (
              <button key={value} role="tab" aria-selected={groupBy === value} onClick={() => setGroupBy(value)}
                className={`flex-1 rounded-lg px-3 py-2 text-sm font-medium ${groupBy === value ? 'bg-white text-coffee-800 shadow-sm' : 'text-coffee-600'}`}>
                {label}
              </button>
            ))}
          </div>
          <div className="mt-3 overflow-x-auto rounded-2xl border border-cream-200 bg-white">
            <table className="w-full text-sm">
              <thead className="bg-cream-50 text-left text-coffee-600">
                <tr>
                  <th className="px-3 py-2 font-medium">{groupBy === 'category' ? 'Categoría' : 'Mes'}</th>
                  <th className="px-3 py-2 text-right font-medium">Gastos</th>
                  <th className="px-3 py-2 text-right font-medium">Pagado</th>
                  <th className="px-3 py-2 text-right font-medium">Por pagar</th>
                  <th className="px-3 py-2 text-right font-medium">Total</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-cream-100">
                {r.rows.length === 0 && <tr><td colSpan={5} className="px-3 py-4 text-center text-coffee-500">Sin gastos en estas fechas.</td></tr>}
                {r.rows.map((row) => (
                  <tr key={row.key}>
                    <td className="px-3 py-2">
                      {groupBy === 'category' ? row.label : formatMonth(row.label)}
                      {row.type === 'non_operating' && <span className="ml-1 text-xs text-coffee-500">({categoryTypeLabels.non_operating})</span>}
                    </td>
                    <td className="px-3 py-2 text-right">{row.count}</td>
                    <td className="px-3 py-2 text-right">{formatMoney(row.paid)}</td>
                    <td className="px-3 py-2 text-right">{formatMoney(row.pending)}</td>
                    <td className="px-3 py-2 text-right font-semibold">{formatMoney(row.amount)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}
    </div>
  )
}

function Card({ label, value }: { label: string; value: string }) {
  return (
    <div className="rounded-2xl border border-cream-200 bg-white p-4">
      <dt className="text-sm text-coffee-600">{label}</dt>
      <dd className="text-xl font-bold text-coffee-800">{formatMoney(value)}</dd>
    </div>
  )
}
