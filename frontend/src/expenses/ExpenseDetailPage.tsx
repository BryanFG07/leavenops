import { useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router'
import { Attachments } from '../attachments/Attachments'
import { Button } from '../components/Button'
import { NumberField, TextField } from '../components/Field'
import { ApiError } from '../lib/api'
import { businessToday } from '../lib/businessDate'
import { decimalInput, formatDate, formatMoney } from '../lib/format'
import { errorMessage, fieldError, generalError } from '../lib/messages'
import { ExpensesTabs } from './ExpensesTabs'
import { useAddPayment, useCancelExpense, useChangeExpensePerson, useExpense, useExpenseCategories } from './expensesApi'
import { PaymentFields, type PaymentDraft } from './PaymentFields'
import { PersonPicker } from './PersonPicker'
import { categoryTypeLabels, expenseMethodLabels, paymentStatusLabels, type Expense } from './types'

export function ExpenseDetailPage() {
  const { id = '' } = useParams()
  const expense = useExpense(id)
  const e = expense.data

  return (
    <div>
      <ExpensesTabs />
      <Link to="/gastos" className="text-sm font-semibold text-coffee-700">← Gastos</Link>
      {expense.isPending && <p className="mt-3 text-coffee-600">Cargando…</p>}
      {expense.isError && <p role="alert" className="mt-3 text-red-800">{generalError(expense.error)}</p>}
      {e && (
        <article className="mt-3 space-y-4">
          <section className="rounded-2xl border border-cream-200 bg-white p-5">
            <div className="flex flex-wrap items-baseline justify-between gap-2">
              <h2 className="font-display text-2xl font-bold text-coffee-800">{e.description}</h2>
              <span className="text-2xl font-bold text-coffee-800">{formatMoney(e.amount)}</span>
            </div>
            <p className="text-sm text-coffee-600">
              {e.folio} · {formatDate(e.incurredOn)} · {e.categoryName} ({categoryTypeLabels[e.categoryType]})
              {e.payee && <> · {e.payee}</>}{e.kind === 'rest_day' && ' · Día de descanso'}
            </p>
            {e.status === 'cancelled' ? (
              <p className="mt-2 rounded-xl bg-red-50 px-3 py-2 text-sm text-red-900">Cancelado por {e.cancelledByName}: {e.cancelReason}</p>
            ) : (
              <p className="mt-2 font-semibold text-coffee-800">
                {paymentStatusLabels[e.paymentStatus]}
                {e.paymentStatus !== 'paid' && <> · falta <span data-testid="balance">{formatMoney(e.balance)}</span></>}
              </p>
            )}
            {e.fromCashMovement && <p className="mt-1 text-sm text-coffee-600">Registrado desde un retiro de caja.</p>}
            {e.notes && <p className="mt-2 text-sm text-coffee-700">Nota: {e.notes}</p>}
            {e.status === 'confirmed' && <ChangePerson expense={e} />}
          </section>

          {e.payments.length > 0 && (
            <section className="rounded-2xl border border-cream-200 bg-white p-5">
              <h3 className="font-semibold text-coffee-800">Pagos</h3>
              <ul className="mt-2 divide-y divide-cream-100 text-sm">
                {e.payments.map((p) => (
                  <li key={p.id} className="flex justify-between gap-3 py-2">
                    <span>{formatDate(p.paidOn)} · {expenseMethodLabels[p.method]}{p.fromCashRegister && ' · salió de la caja'}</span>
                    <span className="font-semibold">{formatMoney(p.amount)}</span>
                  </li>
                ))}
              </ul>
            </section>
          )}

          {e.status === 'confirmed' && e.paymentStatus !== 'paid' && <PaymentForm expense={e} />}

          <Attachments owner="expenses" ownerId={e.id} />

          <div className="flex flex-wrap gap-2">
            <Link to={`/gastos/nuevo?repetir=${e.id}`} className="inline-flex min-h-12 items-center rounded-xl bg-cream-100 px-5 font-semibold text-coffee-800">
              Repetir
            </Link>
            {e.status === 'confirmed' && <CancelExpense id={e.id} />}
          </div>
        </article>
      )}
    </div>
  )
}

// A full or partial payment (an advance). An empty amount pays the whole balance.
function PaymentForm({ expense }: { expense: Expense }) {
  const pay = useAddPayment(expense.id)
  const [amount, setAmount] = useState('')
  const [paidOn, setPaidOn] = useState(businessToday())
  const [payment, setPayment] = useState<PaymentDraft>({ method: 'cash', fromCashRegister: false })
  const [idempotencyKey, setIdempotencyKey] = useState(() => crypto.randomUUID())

  function submit(event: FormEvent) {
    event.preventDefault()
    if (pay.isPending) return
    pay.mutate({ idempotencyKey, amount: decimalInput(amount), paidOn, method: payment.method, fromCashRegister: payment.fromCashRegister }, {
      onSuccess: () => {
        setAmount('')
        setPayment((p) => ({ ...p, fromCashRegister: false }))
        setIdempotencyKey(crypto.randomUUID())
      },
    })
  }

  const general = pay.error instanceof ApiError && pay.error.code ? errorMessage(pay.error.code)
    : fieldError(pay.error, 'paidOn') ?? fieldError(pay.error, 'fromCashRegister') ?? fieldError(pay.error, 'method') ?? generalError(pay.error)

  return (
    <form onSubmit={submit} className="space-y-3 rounded-2xl border border-cream-200 bg-white p-5">
      <h3 className="font-semibold text-coffee-800">Registrar pago</h3>
      <NumberField id="payment-amount" label={`Monto (vacío = todo lo que falta, ${formatMoney(expense.balance)})`}
        max={Number(expense.balance)} value={amount} onChange={(e) => setAmount(e.target.value)} error={fieldError(pay.error, 'amount')} />
      <TextField id="payment-date" label="Fecha de pago" type="date" required value={paidOn} max={businessToday()} min={expense.incurredOn}
        onChange={(e) => setPaidOn(e.target.value)} />
      <PaymentFields value={payment} onChange={setPayment} />
      {general && <p role="alert" className="text-sm text-red-800">{general}</p>}
      <Button type="submit" disabled={pay.isPending}>Registrar pago</Button>
    </form>
  )
}

function CancelExpense({ id }: { id: string }) {
  const cancel = useCancelExpense(id)
  const [open, setOpen] = useState(false)
  const [reason, setReason] = useState('')

  function submit(event: FormEvent) {
    event.preventDefault()
    if (window.confirm('¿Cancelar este gasto? Si salió de la caja y la caja sigue abierta, el efectivo se regresa con un ingreso.')) {
      cancel.mutate(reason)
    }
  }

  if (!open) return <Button variant="ghost" className="text-red-800" onClick={() => setOpen(true)}>Cancelar gasto</Button>

  return (
    <form onSubmit={submit} className="w-full space-y-3 rounded-xl bg-cream-50 p-4">
      <TextField id="expense-cancel-reason" label="Motivo de la cancelación" autoComplete="off" required value={reason} maxLength={300}
        onChange={(e) => setReason(e.target.value)} error={fieldError(cancel.error, 'reason')} />
      {cancel.error && !fieldError(cancel.error, 'reason') && <p role="alert" className="text-sm text-red-800">{generalError(cancel.error)}</p>}
      <div className="flex gap-2">
        <Button type="submit" disabled={cancel.isPending || reason.trim() === ''}>Confirmar cancelación</Button>
        <Button type="button" variant="ghost" onClick={() => setOpen(false)}>No cancelar</Button>
      </div>
    </form>
  )
}

// Picks who the expense is paid to from the people list; what is owed moves with it.
function ChangePerson({ expense }: { expense: Expense }) {
  const change = useChangeExpensePerson(expense.id)
  const [open, setOpen] = useState(false)
  const [personId, setPersonId] = useState(expense.personId ?? '')
  // Wages always say who was paid; other expenses can go back to "No aplica".
  const wages = useExpenseCategories().data?.find((c) => c.id === expense.categoryId)?.isWages ?? false

  if (!open) {
    return (
      <button type="button" onClick={() => setOpen(true)} className="mt-2 text-sm font-semibold text-coffee-700 underline">
        {expense.personId ? 'Cambiar persona' : 'Asignar persona'}
      </button>
    )
  }

  function submit(event: FormEvent) {
    event.preventDefault()
    if ((wages && !personId) || personId === (expense.personId ?? '') || change.isPending) return
    change.mutate(personId, { onSuccess: () => setOpen(false) })
  }

  const error = change.error instanceof ApiError && change.error.code ? errorMessage(change.error.code)
    : fieldError(change.error, 'personId') ?? generalError(change.error)

  return (
    <form onSubmit={submit} className="mt-3 space-y-2 rounded-xl bg-cream-50 p-3">
      <PersonPicker id="change-person" value={personId} required={wages} onChange={(p) => setPersonId(p?.id ?? '')} />
      {error && <p role="alert" className="text-sm text-red-800">{error}</p>}
      <div className="flex gap-2">
        <Button type="submit" disabled={(wages && !personId) || personId === (expense.personId ?? '') || change.isPending}>Guardar persona</Button>
        <Button type="button" variant="ghost" onClick={() => setOpen(false)}>Cancelar</Button>
      </div>
    </form>
  )
}
