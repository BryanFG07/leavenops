import { useState, type FormEvent } from 'react'
import { useNavigate, useSearchParams } from 'react-router'
import { Button } from '../components/Button'
import { NumberField, TextField } from '../components/Field'
import { ApiError } from '../lib/api'
import { businessToday } from '../lib/businessDate'
import { decimalInput } from '../lib/format'
import { errorMessage, fieldError, generalError } from '../lib/messages'
import { ExpensesTabs } from './ExpensesTabs'
import { useExpense, useExpenseCategories, useRecordExpense } from './expensesApi'
import { useRecurringExpenses, type RecurringExpense } from './recurringApi'
import { PaymentFields, type PaymentDraft } from './PaymentFields'
import type { Expense } from './types'

// "Repetir" opens this page with ?repetir=<id>: same category, description, payee and amount, dated today.
export function NewExpensePage() {
  const [params] = useSearchParams()
  const repeatId = params.get('repetir') ?? undefined
  const templateId = params.get('plantilla')
  const source = useExpense(repeatId)
  const templates = useRecurringExpenses()
  const template = templateId ? templates.data?.find((t) => t.id === templateId) : undefined

  if ((repeatId && source.isPending) || (templateId && templates.isPending)) {
    return <><ExpensesTabs /><p className="text-coffee-600">Cargando…</p></>
  }
  return (
    <ExpenseForm key={source.data?.id ?? template?.id ?? 'new'} source={source.data} template={template}
      date={params.get('fecha') ?? undefined} />
  )
}

// From a recurring template: same fields prefilled, so confirming takes one more tap.
function ExpenseForm({ source, template, date }: { source?: Expense; template?: RecurringExpense; date?: string }) {
  const navigate = useNavigate()
  const categories = useExpenseCategories()
  const record = useRecordExpense()
  const [idempotencyKey] = useState(() => crypto.randomUUID())
  const [paymentKey] = useState(() => crypto.randomUUID())
  const [categoryId, setCategoryId] = useState(source?.categoryId ?? template?.categoryId ?? '')
  const [amount, setAmount] = useState(source ? Number(source.amount).toFixed(2) : template ? Number(template.suggestedAmount).toFixed(2) : '')
  const [description, setDescription] = useState(source?.description ?? template?.description ?? '')
  const [payee, setPayee] = useState(source?.payee ?? template?.payee ?? '')
  const [incurredOn, setIncurredOn] = useState(template && date ? date : businessToday())
  const [paid, setPaid] = useState(source ? source.paymentStatus === 'paid' : true)
  const [payment, setPayment] = useState<PaymentDraft>({ method: 'cash', fromCashRegister: false })
  const [notes, setNotes] = useState('')

  const active = (categories.data ?? []).filter((c) => c.isActive)

  function submit(event: FormEvent) {
    event.preventDefault()
    if (record.isPending) return
    record.mutate({
      idempotencyKey,
      incurredOn,
      categoryId,
      description,
      amount: decimalInput(amount),
      payee: payee.trim() || null,
      kind: 'regular',
      notes: notes.trim() || null,
      recurringExpenseId: template?.id ?? null,
      payment: paid
        ? { idempotencyKey: paymentKey, amount: null, paidOn: null, method: payment.method, fromCashRegister: payment.fromCashRegister }
        : null,
    }, { onSuccess: (expense) => navigate(`/gastos/${expense.id}`) })
  }

  const general = record.error instanceof ApiError && record.error.code ? errorMessage(record.error.code)
    : fieldError(record.error, 'payment.paidOn') ?? fieldError(record.error, 'payment.method') ?? fieldError(record.error, 'payment.fromCashRegister')
      ?? fieldError(record.error, 'payment.amount') ?? fieldError(record.error, 'notes') ?? fieldError(record.error, 'kind')
      ?? generalError(record.error)

  return (
    <div>
      <ExpensesTabs />
      <form onSubmit={submit} className="mx-auto max-w-lg space-y-4 rounded-2xl border border-cream-200 bg-white p-5">
        <h2 className="font-display text-2xl font-bold text-coffee-800">{source ? 'Repetir gasto' : template ? 'Gasto recurrente' : 'Nuevo gasto'}</h2>

        <fieldset>
          <legend className="mb-1.5 text-sm font-medium text-coffee-800">Categoría</legend>
          <div className="flex flex-wrap gap-2">
            {active.map((c) => (
              <button key={c.id} type="button" aria-pressed={categoryId === c.id} onClick={() => setCategoryId(c.id)}
                className={`rounded-full px-4 py-2 text-sm font-medium ${categoryId === c.id ? 'bg-coffee-800 text-cream-50' : 'bg-cream-100 text-coffee-700'}`}>
                {c.name}
              </button>
            ))}
          </div>
          {fieldError(record.error, 'categoryId') && <p className="mt-1 text-sm text-red-800">{fieldError(record.error, 'categoryId')}</p>}
        </fieldset>

        <NumberField id="expense-amount" label="Monto" required value={amount}
          onChange={(e) => setAmount(e.target.value)} error={fieldError(record.error, 'amount')} />
        <TextField id="expense-description" label="Descripción" autoComplete="off" required value={description} maxLength={200}
          onChange={(e) => setDescription(e.target.value)} error={fieldError(record.error, 'description')} />
        <TextField id="expense-payee" label="A quién se paga (opcional)" autoComplete="off" value={payee} maxLength={80}
          onChange={(e) => setPayee(e.target.value)} error={fieldError(record.error, 'payee')} />
        <TextField id="expense-date" label="Fecha del gasto" type="date" required value={incurredOn} max={businessToday()}
          onChange={(e) => setIncurredOn(e.target.value)} error={fieldError(record.error, 'incurredOn')} />

        <div role="radiogroup" aria-label="Estado de pago" className="grid grid-cols-2 gap-2">
          {([[true, 'Pagado'], [false, 'Por pagar']] as const).map(([value, label]) => (
            <button key={label} type="button" role="radio" aria-checked={paid === value} onClick={() => setPaid(value)}
              className={`min-h-12 rounded-xl text-sm font-semibold ${paid === value ? 'bg-coffee-800 text-cream-50' : 'bg-cream-100 text-coffee-700'}`}>
              {label}
            </button>
          ))}
        </div>
        {paid && <PaymentFields value={payment} onChange={setPayment} />}

        <TextField id="expense-notes" label="Notas (opcional)" autoComplete="off" value={notes} maxLength={500}
          onChange={(e) => setNotes(e.target.value)} />

        {general && <p role="alert" className="text-sm text-red-800">{general}</p>}
        <Button type="submit" className="w-full" disabled={record.isPending}>{record.isPending ? 'Guardando…' : 'Guardar gasto'}</Button>
      </form>
    </div>
  )
}
