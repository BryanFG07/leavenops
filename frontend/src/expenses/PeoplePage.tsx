import { useState, type FormEvent } from 'react'
import { Button } from '../components/Button'
import { NumberField, TextField } from '../components/Field'
import { decimalInput, formatMoney } from '../lib/format'
import { fieldError, generalError } from '../lib/messages'
import { ExpensesTabs } from './ExpensesTabs'
import { usePeople, useSavePerson, useSetPersonActive, type Person } from './peopleApi'

// The people the business pays. Their usual daily pay fills wage expenses and the suggested rest day.
export function PeoplePage() {
  const people = usePeople()
  const setActive = useSetPersonActive()
  const [editing, setEditing] = useState<Person | 'new' | null>(null)

  return (
    <div>
      <ExpensesTabs />
      <p className="mb-3 text-sm text-coffee-600">
        A quién se le paga (el panadero, un ayudante…). El pago diario se usa para llenar sus sueldos y sugerir el día de descanso.
      </p>
      <Button onClick={() => setEditing('new')}>+ Persona</Button>
      {editing && <PersonForm key={editing === 'new' ? 'new' : editing.id} person={editing === 'new' ? undefined : editing} onDone={() => setEditing(null)} />}
      {people.data?.length === 0 && (
        <p className="mt-4 rounded-2xl border border-dashed border-cream-300 bg-white p-6 text-center text-coffee-600">Aún no hay personas.</p>
      )}
      <ul className="mt-4 divide-y divide-cream-100 rounded-2xl border border-cream-200 bg-white">
        {people.data?.map((p) => (
          <li key={p.id} className="flex flex-wrap items-center gap-2 px-4 py-3">
            <span className={`flex-1 ${p.isActive ? '' : 'opacity-50'}`}>
              <span className="font-semibold text-coffee-800">{p.name}</span>
              <span className="block text-sm text-coffee-600">
                {p.dailyRate ? `Pago diario ${formatMoney(p.dailyRate)}` : 'Sin pago diario'}{!p.isActive && ' · desactivada'}
                {p.notes && ` · ${p.notes}`}
              </span>
            </span>
            <Button variant="ghost" onClick={() => setEditing(p)}>Editar</Button>
            <Button variant="ghost" onClick={() => setActive.mutate({ id: p.id, isActive: !p.isActive })}>{p.isActive ? 'Desactivar' : 'Activar'}</Button>
          </li>
        ))}
      </ul>
    </div>
  )
}

function PersonForm({ person, onDone }: { person?: Person; onDone: () => void }) {
  const save = useSavePerson()
  const [name, setName] = useState(person?.name ?? '')
  const [rate, setRate] = useState(person?.dailyRate ? Number(person.dailyRate).toFixed(2) : '')
  const [notes, setNotes] = useState(person?.notes ?? '')

  function submit(event: FormEvent) {
    event.preventDefault()
    save.mutate({ id: person?.id, name, dailyRate: decimalInput(rate), notes: notes.trim() || null }, { onSuccess: onDone })
  }

  return (
    <form onSubmit={submit} className="mt-4 space-y-3 rounded-2xl border border-cream-200 bg-white p-5">
      <TextField id="person-name" label="Nombre" required maxLength={80} autoComplete="off" value={name}
        onChange={(e) => setName(e.target.value)} error={fieldError(save.error, 'name')} />
      <NumberField id="person-rate" label="Pago diario (opcional)" value={rate}
        onChange={(e) => setRate(e.target.value)} error={fieldError(save.error, 'dailyRate')} />
      <TextField id="person-notes" label="Notas (opcional)" maxLength={500} autoComplete="off" value={notes}
        onChange={(e) => setNotes(e.target.value)} error={fieldError(save.error, 'notes')} />
      {generalError(save.error) && <p role="alert" className="text-sm text-red-800">{generalError(save.error)}</p>}
      <div className="flex gap-2">
        <Button type="submit" disabled={save.isPending}>{person ? 'Guardar' : 'Agregar persona'}</Button>
        <Button type="button" variant="ghost" onClick={onDone}>Cancelar</Button>
      </div>
    </form>
  )
}
