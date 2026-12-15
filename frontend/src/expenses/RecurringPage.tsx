import { useState, type FormEvent } from 'react'
import { Button } from '../components/Button'
import { NumberField, SelectField, TextField } from '../components/Field'
import { decimalInput, formatMoney } from '../lib/format'
import { fieldError, generalError } from '../lib/messages'
import { ExpensesTabs } from './ExpensesTabs'
import { useExpenseCategories } from './expensesApi'
import { PersonPicker } from './PersonPicker'
import {
  scheduleLabel, useRecurringExpenses, useSaveRecurring, useSetRecurringActive, weekdayNames,
  type RecurringExpense, type RecurringFrequency,
} from './recurringApi'

// Monthly templates (rent, power, internet…). They show up in "Pendientes" from their day of the month.
export function RecurringPage() {
  const templates = useRecurringExpenses()
  const setActive = useSetRecurringActive()
  const [editing, setEditing] = useState<RecurringExpense | 'new' | null>(null)

  return (
    <div>
      <ExpensesTabs />
      <p className="mb-3 text-sm text-coffee-600">
        Cada plantilla aparece en Pendientes desde su día (del mes o de la semana). Tú confirmas el monto real; nunca se registra sola.
      </p>
      <Button onClick={() => setEditing('new')}>+ Gasto recurrente</Button>
      {editing && (
        <RecurringForm key={editing === 'new' ? 'new' : editing.id} template={editing === 'new' ? undefined : editing} onDone={() => setEditing(null)} />
      )}
      {templates.data?.length === 0 && (
        <p className="mt-4 rounded-2xl border border-dashed border-cream-300 bg-white p-6 text-center text-coffee-600">Aún no hay gastos recurrentes.</p>
      )}
      <ul className="mt-4 divide-y divide-cream-100 rounded-2xl border border-cream-200 bg-white">
        {templates.data?.map((t) => (
          <li key={t.id} className="flex flex-wrap items-center gap-2 px-4 py-3">
            <span className={`flex-1 ${t.isActive ? '' : 'opacity-50'}`}>
              <span className="font-semibold text-coffee-800">{t.description}</span>
              <span className="block text-sm text-coffee-600">
                {scheduleLabel(t)} · {t.categoryName} · sugerido {formatMoney(t.suggestedAmount)}{t.payee && ` · ${t.payee}`}{!t.isActive && ' · desactivado'}
              </span>
            </span>
            <Button variant="ghost" onClick={() => setEditing(t)}>Editar</Button>
            <Button variant="ghost" onClick={() => setActive.mutate({ id: t.id, isActive: !t.isActive })}>{t.isActive ? 'Desactivar' : 'Activar'}</Button>
          </li>
        ))}
      </ul>
    </div>
  )
}

function RecurringForm({ template, onDone }: { template?: RecurringExpense; onDone: () => void }) {
  const categories = useExpenseCategories()
  const save = useSaveRecurring()
  const [categoryId, setCategoryId] = useState(template?.categoryId ?? '')
  const [description, setDescription] = useState(template?.description ?? '')
  const [amount, setAmount] = useState(template ? Number(template.suggestedAmount).toFixed(2) : '')
  const [frequency, setFrequency] = useState<RecurringFrequency>(template?.frequency ?? 'monthly')
  const [day, setDay] = useState(template?.dayOfMonth ? String(template.dayOfMonth) : '')
  const [weekday, setWeekday] = useState(template?.dayOfWeek ? String(template.dayOfWeek) : '1')
  const [personId, setPersonId] = useState(template?.personId ?? '')
  const wages = categories.data?.find((c) => c.id === categoryId)?.isWages ?? false

  function submit(event: FormEvent) {
    event.preventDefault()
    save.mutate({
      id: template?.id, categoryId, description, suggestedAmount: decimalInput(amount), frequency,
      dayOfMonth: frequency === 'monthly' && day.trim() !== '' ? Number(day) : null,
      dayOfWeek: frequency === 'weekly' ? Number(weekday) : null,
      personId: personId || null,
    }, { onSuccess: onDone })
  }

  return (
    <form onSubmit={submit} className="mt-4 space-y-3 rounded-2xl border border-cream-200 bg-white p-5">
      <SelectField id="recurring-category" label="Categoría" required value={categoryId} onChange={(e) => setCategoryId(e.target.value)}
        error={fieldError(save.error, 'categoryId')}>
        <option value="">Elige…</option>
        {categories.data?.filter((c) => c.isActive || c.id === categoryId).map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
      </SelectField>
      <TextField id="recurring-description" label="Descripción" autoComplete="off" required value={description} maxLength={200}
        onChange={(e) => setDescription(e.target.value)} error={fieldError(save.error, 'description')} />
      <NumberField id="recurring-amount" label="Monto sugerido" required value={amount}
        onChange={(e) => setAmount(e.target.value)} error={fieldError(save.error, 'suggestedAmount')} />
      <div role="radiogroup" aria-label="Frecuencia" className="grid grid-cols-2 gap-2">
        {([['monthly', 'Cada mes'], ['weekly', 'Cada semana']] as const).map(([value, label]) => (
          <button key={value} type="button" role="radio" aria-checked={frequency === value} onClick={() => setFrequency(value)}
            className={`min-h-12 rounded-xl text-sm font-semibold ${frequency === value ? 'bg-coffee-800 text-cream-50' : 'bg-cream-100 text-coffee-700'}`}>
            {label}
          </button>
        ))}
      </div>
      {frequency === 'monthly' ? (
        <NumberField id="recurring-day" label="Día del mes (1 a 28)" decimals={0} min={1} max={28} required value={day}
          onChange={(e) => setDay(e.target.value)} error={fieldError(save.error, 'dayOfMonth')} />
      ) : (
        <SelectField id="recurring-weekday" label="Día de la semana" value={weekday} onChange={(e) => setWeekday(e.target.value)}
          error={fieldError(save.error, 'dayOfWeek')}>
          {weekdayNames.map((name, i) => <option key={name} value={String(i + 1)}>{name[0].toUpperCase() + name.slice(1)}</option>)}
        </SelectField>
      )}
      <PersonPicker id="recurring-person" value={personId} required={wages} onChange={(p) => setPersonId(p?.id ?? '')}
        error={fieldError(save.error, 'personId')} />
      {generalError(save.error) && <p role="alert" className="text-sm text-red-800">{generalError(save.error)}</p>}
      <div className="flex gap-2">
        <Button type="submit" disabled={save.isPending}>{template ? 'Guardar' : 'Agregar'}</Button>
        <Button type="button" variant="ghost" onClick={onDone}>Cancelar</Button>
      </div>
    </form>
  )
}
