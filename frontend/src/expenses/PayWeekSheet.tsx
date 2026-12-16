import { useEffect, useRef, useState, type FormEvent } from 'react'
import { Button } from '../components/Button'
import { NumberField } from '../components/Field'
import { ApiError } from '../lib/api'
import { businessToday } from '../lib/businessDate'
import { formatDate, formatMoney } from '../lib/format'
import { errorMessage, generalError } from '../lib/messages'
import { centsToAmount, toCents } from '../lib/money'
import { useExpenseCategories, usePayBalance, usePayeeWeeks, useRecordExpense } from './expensesApi'
import { PaymentFields, type PaymentDraft } from './PaymentFields'
import type { RestDayWeek } from './types'

// "Pagar semana": one rest day per pending week (suggested daily pay × days worked ÷ 6, editable or $0;
// a week still in progress starts at $0), then one payment for what is owed. "Monto a pagar" starts at
// the total and can be lowered to pay only part (an abono): it goes to the oldest wages first.
export function PayWeekSheet({ personId, payee, onClose }: { personId: string; payee: string; onClose: () => void }) {
  const weeks = usePayeeWeeks(personId)
  const categories = useExpenseCategories()
  const recordRestDay = useRecordExpense()
  const payBalance = usePayBalance()
  // Typed values by week start; a week without one shows its suggestion.
  const [restDays, setRestDays] = useState<Record<string, string>>({})
  const [payment, setPayment] = useState<PaymentDraft>({ method: 'cash', fromCashRegister: false })
  const [paymentKey] = useState(() => crypto.randomUUID())
  // One key per week, so retrying after a failed payment never records a rest day twice.
  const restKeys = useRef<Record<string, string>>({})
  const [payAmount, setPayAmount] = useState<string | null>(null)
  const [done, setDone] = useState<{ paid: string; owed: string } | null>(null)

  const data = weeks.data
  const rows = (data?.weeks ?? []).map((week) => {
    const value = restDays[week.weekStart] ?? suggestion(week)
    return { week, value, cents: value.trim() === '' ? 0 : toCents(value) }
  })
  const restInvalid = rows.some((r) => Number.isNaN(r.cents))
  const restCents = rows.reduce((sum, r) => sum + (Number.isNaN(r.cents) ? 0 : r.cents), 0)
  const owedCents = data ? toCents(data.owed) : 0
  const totalCents = owedCents + restCents
  // Follows the total until the user types another amount.
  const payValue = payAmount ?? (totalCents > 0 ? centsToAmount(totalCents) : '')
  const payCents = payValue.trim() === '' ? NaN : toCents(payValue)
  const payInvalid = Number.isNaN(payCents) || payCents <= 0 || payCents > totalCents
  const salaries = categories.data?.find((c) => c.isWages)
  const busy = recordRestDay.isPending || payBalance.isPending

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') onClose() }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [onClose])

  async function submit(event: FormEvent) {
    event.preventDefault()
    if (busy || !data || restInvalid || totalCents <= 0 || payInvalid || (restCents > 0 && !salaries)) return
    const today = businessToday()
    // Oldest week first; each rest day is a wage of its own week, dated on its Sunday.
    for (const { week, cents } of rows) {
      if (cents <= 0 || !salaries) continue
      restKeys.current[week.weekStart] ??= crypto.randomUUID()
      await recordRestDay.mutateAsync({
        idempotencyKey: restKeys.current[week.weekStart],
        incurredOn: today < week.weekEnd ? today : week.weekEnd,
        categoryId: salaries.id,
        description: `Día de descanso (semana del ${formatDate(week.weekStart)})`,
        amount: centsToAmount(cents),
        personId: data.personId,
        kind: 'rest_day',
        notes: null,
        payment: null,
      })
    }
    const result = await payBalance.mutateAsync({
      idempotencyKey: paymentKey, personId: data.personId, amount: payCents === totalCents ? null : centsToAmount(payCents), paidOn: null,
      method: payment.method, fromCashRegister: payment.fromCashRegister,
    })
    setDone({ paid: result.paid, owed: result.owed })
  }

  const error = recordRestDay.error ?? payBalance.error
  const errorText = error instanceof ApiError && error.code ? errorMessage(error.code) : error ? generalError(error) ?? 'Revisa los datos.' : undefined

  return (
    <div className="fixed inset-0 z-30 flex items-end justify-center bg-ink/40 md:items-center" role="dialog" aria-modal="true" aria-label="Pagar semana">
      <form onSubmit={(e) => { void submit(e).catch(() => {}) }} className="max-h-[92dvh] w-full max-w-md overflow-y-auto rounded-t-3xl bg-cream-50 p-5 md:rounded-3xl">
        <div className="flex items-start justify-between">
          <h2 className="font-display text-2xl font-bold text-coffee-800">Pagar a {payee}</h2>
          <button type="button" onClick={onClose} aria-label="Cerrar" className="rounded-full px-3 py-1 text-coffee-600">✕</button>
        </div>

        {weeks.isPending && <p className="mt-3 text-coffee-600">Cargando…</p>}
        {done !== null && (
          <div role="status" className="mt-4 space-y-3">
            <p className="rounded-xl bg-green-50 px-4 py-3 text-green-900">
              Pagaste {formatMoney(done.paid)} a {payee}.{Number(done.owed) > 0 && <> Le debes {formatMoney(done.owed)}.</>}
            </p>
            <Button type="button" className="w-full" onClick={onClose}>Listo</Button>
          </div>
        )}
        {data && done === null && (
          <div className="mt-3 space-y-4">
            {rows.length > 0 ? (
              <fieldset className="space-y-3">
                <legend className="text-sm font-semibold text-coffee-800">Días de descanso (sugeridos; cámbialos o deja 0)</legend>
                {rows.map(({ week, value }) => (
                  <div key={week.weekStart}>
                    <NumberField id={`rest-${week.weekStart}`} allowZero value={value}
                      label={`Semana del ${formatDate(week.weekStart)} al ${formatDate(week.weekEnd)}${week.inProgress ? ' (en curso)' : ''}`}
                      onChange={(e) => setRestDays((current) => ({ ...current, [week.weekStart]: e.target.value }))} />
                    <p className="mt-1 text-xs text-coffee-600">
                      {week.daysWorked} {week.daysWorked === 1 ? 'día trabajado' : 'días trabajados'}
                      {week.dailyRate && <> × {formatMoney(week.dailyRate)} ÷ 6 = {formatMoney(week.suggestedRestDay)}</>}
                      {week.inProgress && ' · la semana no ha terminado'}
                    </p>
                  </div>
                ))}
              </fieldset>
            ) : (
              <p className="text-sm text-coffee-700">No hay días de descanso pendientes.</p>
            )}
            <dl className="space-y-1 text-sm">
              <div className="flex justify-between"><dt>Le debes</dt><dd>{formatMoney(data.owed)}</dd></div>
              {restCents > 0 && <div className="flex justify-between"><dt>Días de descanso</dt><dd>{formatMoney(restCents / 100)}</dd></div>}
              <div className="flex justify-between text-base font-bold text-coffee-800">
                <dt>Total a pagar</dt><dd data-testid="week-total">{restInvalid ? '—' : formatMoney(totalCents / 100)}</dd>
              </div>
            </dl>
            <NumberField id="pay-amount" label="Monto a pagar" required max={totalCents > 0 ? totalCents / 100 : undefined}
              value={payValue} onChange={(e) => setPayAmount(e.target.value)} />
            {!payInvalid && payCents < totalCents && (
              <p className="text-sm text-coffee-600">Abono: le seguirás debiendo {formatMoney((totalCents - payCents) / 100)}.</p>
            )}
            <PaymentFields value={payment} onChange={setPayment} />
            {restCents > 0 && !salaries && <p role="alert" className="text-sm text-red-800">No se encontró la categoría de sueldos.</p>}
            {errorText && <p role="alert" className="text-sm text-red-800">{errorText}</p>}
            <Button type="submit" className="w-full" disabled={busy || restInvalid || totalCents <= 0 || payInvalid}>
              {busy ? 'Guardando…' : `Pagar ${formatMoney((payInvalid ? totalCents : payCents) / 100)}`}
            </Button>
          </div>
        )}
      </form>
    </div>
  )
}

// A finished week starts at its suggestion; one still in progress starts at $0.
function suggestion(week: RestDayWeek) {
  return !week.inProgress && week.suggestedRestDay ? Number(week.suggestedRestDay).toFixed(2) : '0'
}
