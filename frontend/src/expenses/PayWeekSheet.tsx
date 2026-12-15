import { useEffect, useState, type FormEvent } from 'react'
import { Button } from '../components/Button'
import { NumberField } from '../components/Field'
import { ApiError } from '../lib/api'
import { businessToday } from '../lib/businessDate'
import { formatDate, formatMoney } from '../lib/format'
import { errorMessage, generalError } from '../lib/messages'
import { centsToAmount, toCents } from '../lib/money'
import { useExpenseCategories, usePayBalance, usePayeeWeek, useRecordExpense } from './expensesApi'
import { PaymentFields, type PaymentDraft } from './PaymentFields'

// "Pagar semana": optionally adds the rest day (suggested daily pay × days worked ÷ 6, editable or $0)
// and then pays what is owed to the person in one payment. "Monto a pagar" starts at the total and can be
// lowered to pay only part (an abono): it goes to the oldest wages first and the rest stays owed.
export function PayWeekSheet({ personId, payee, onClose }: { personId: string; payee: string; onClose: () => void }) {
  const week = usePayeeWeek(personId)
  const categories = useExpenseCategories()
  const recordRestDay = useRecordExpense()
  const payBalance = usePayBalance()
  const [restDay, setRestDay] = useState<string | null>(null)
  const [payment, setPayment] = useState<PaymentDraft>({ method: 'cash', fromCashRegister: false })
  const [keys] = useState(() => ({ restDay: crypto.randomUUID(), payment: crypto.randomUUID() }))
  const [payAmount, setPayAmount] = useState<string | null>(null)
  const [done, setDone] = useState<{ paid: string; owed: string } | null>(null)

  const w = week.data
  // The suggestion fills the field once; "0" or empty means no rest day this week.
  const restValue = restDay ?? (w && !w.hasRestDay && w.suggestedRestDay ? Number(w.suggestedRestDay).toFixed(2) : '0')
  // Once the rest day is recorded (also after a failed payment), it is part of "owed" already.
  const restCents = w?.hasRestDay || restValue.trim() === '' ? 0 : toCents(restValue)
  const owedCents = w ? toCents(w.owed) : 0
  const totalCents = owedCents + (Number.isNaN(restCents) ? 0 : restCents)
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
    if (busy || !w || Number.isNaN(restCents) || totalCents <= 0 || payInvalid || (restCents > 0 && !salaries)) return
    if (restCents > 0 && salaries) {
      await recordRestDay.mutateAsync({
        idempotencyKey: keys.restDay,
        incurredOn: businessToday() < w.weekEnd ? businessToday() : w.weekEnd,
        categoryId: salaries.id,
        description: `Día de descanso (semana del ${formatDate(w.weekStart)})`,
        amount: centsToAmount(restCents),
        personId: w.personId,
        kind: 'rest_day',
        notes: null,
        payment: null,
      })
    }
    const result = await payBalance.mutateAsync({
      idempotencyKey: keys.payment, personId: w.personId, amount: payCents === totalCents ? null : centsToAmount(payCents), paidOn: null,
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

        {week.isPending && <p className="mt-3 text-coffee-600">Cargando…</p>}
        {done !== null && (
          <div role="status" className="mt-4 space-y-3">
            <p className="rounded-xl bg-green-50 px-4 py-3 text-green-900">
              Pagaste {formatMoney(done.paid)} a {payee}.{Number(done.owed) > 0 && <> Le debes {formatMoney(done.owed)}.</>}
            </p>
            <Button type="button" className="w-full" onClick={onClose}>Listo</Button>
          </div>
        )}
        {w && done === null && (
          <div className="mt-3 space-y-4">
            <p className="text-sm text-coffee-600">
              Semana del {formatDate(w.weekStart)} al {formatDate(w.weekEnd)}: {w.daysWorked} {w.daysWorked === 1 ? 'día trabajado' : 'días trabajados'}
              {w.dailyRate && <> a {formatMoney(w.dailyRate)}</>}.
            </p>
            {w.hasRestDay ? (
              <p className="text-sm text-coffee-700">El día de descanso de esta semana ya está registrado.</p>
            ) : (
              <NumberField id="rest-day" label="Día de descanso (sugerido; cámbialo o deja 0)" allowZero
                value={restValue} onChange={(e) => setRestDay(e.target.value)} />
            )}
            <dl className="space-y-1 text-sm">
              <div className="flex justify-between"><dt>Pendiente</dt><dd>{formatMoney(w.owed)}</dd></div>
              {restCents > 0 && <div className="flex justify-between"><dt>Día de descanso</dt><dd>{formatMoney(restCents / 100)}</dd></div>}
              <div className="flex justify-between text-base font-bold text-coffee-800">
                <dt>Total a pagar</dt><dd data-testid="week-total">{Number.isNaN(restCents) ? '—' : formatMoney(totalCents / 100)}</dd>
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
            <Button type="submit" className="w-full" disabled={busy || Number.isNaN(restCents) || totalCents <= 0 || payInvalid}>
              {busy ? 'Guardando…' : `Pagar ${formatMoney((payInvalid ? totalCents : payCents) / 100)}`}
            </Button>
          </div>
        )}
      </form>
    </div>
  )
}
