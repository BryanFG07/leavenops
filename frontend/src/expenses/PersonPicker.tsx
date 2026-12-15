import { useState } from 'react'
import { NumberField, SelectField, TextField } from '../components/Field'
import { decimalInput } from '../lib/format'
import { errorMessage, fieldError } from '../lib/messages'
import { ApiError } from '../lib/api'
import { usePeople, useSavePerson, type Person } from './peopleApi'

interface Props {
  id: string
  value: string
  onChange: (person: Person | null) => void
  required?: boolean
  error?: string
}

// "A quién se paga": a list of active people, plus "+ Nueva persona" to add one without leaving.
export function PersonPicker({ id, value, onChange, required, error }: Props) {
  const people = usePeople()
  const save = useSavePerson()
  const [adding, setAdding] = useState(false)
  const [name, setName] = useState('')
  const [rate, setRate] = useState('')
  const active = (people.data ?? []).filter((p) => p.isActive || p.id === value)

  function add() {
    if (name.trim() === '' || save.isPending) return
    save.mutate({ name, dailyRate: decimalInput(rate), notes: null }, {
      onSuccess: (person) => {
        onChange(person)
        setAdding(false)
        setName('')
        setRate('')
      },
    })
  }

  const saveError = save.error instanceof ApiError && save.error.code ? errorMessage(save.error.code) : undefined

  return (
    <div className="space-y-2">
      <SelectField id={id} label={required ? 'A quién se paga' : 'A quién se paga (opcional)'} required={required} value={value}
        error={error} onChange={(e) => onChange(active.find((p) => p.id === e.target.value) ?? null)}>
        <option value="">{required ? 'Elige…' : 'Nadie en particular'}</option>
        {active.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}
      </SelectField>
      {!adding ? (
        <button type="button" onClick={() => setAdding(true)} className="text-sm font-semibold text-coffee-700 underline">
          + Nueva persona
        </button>
      ) : (
        // Not a nested form: its own button saves it, so the expense form is not submitted.
        <div className="space-y-2 rounded-xl bg-cream-50 p-3">
          <TextField id={`${id}-new-name`} label="Nombre de la persona" maxLength={80} value={name}
            onChange={(e) => setName(e.target.value)} error={fieldError(save.error, 'name')} />
          <NumberField id={`${id}-new-rate`} label="Pago diario (opcional)" value={rate}
            onChange={(e) => setRate(e.target.value)} error={fieldError(save.error, 'dailyRate')} />
          {saveError && <p role="alert" className="text-sm text-red-800">{saveError}</p>}
          <div className="flex gap-2">
            <button type="button" onClick={add} disabled={name.trim() === '' || save.isPending}
              className="rounded-lg bg-coffee-800 px-3 py-2 text-sm font-semibold text-cream-50 disabled:opacity-50">Agregar persona</button>
            <button type="button" onClick={() => setAdding(false)} className="px-3 py-2 text-sm text-coffee-700">Cancelar</button>
          </div>
        </div>
      )}
    </div>
  )
}
