import { useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { useCurrentUser } from '../auth/useAuth'
import { Button } from '../components/Button'
import { ConvertMovement } from '../expenses/ConvertMovement'
import { NumberField, TextField } from '../components/Field'
import { decimalInput, formatDate, formatMoney, formatTime } from '../lib/format'
import { fieldError, generalError } from '../lib/messages'
import {
  useAddCashMovement,
  useCashMovements,
  useCashSessionNotes,
  useCloseCashSession,
  useCurrentCashSession,
} from './salesApi'
import { SalesTabs } from './SalesTabs'
import { movementTypeLabels, type CashMovementType, type CashSession } from './types'

export function CashPage() {
  const { data: user } = useCurrentUser()
  const session = useCurrentCashSession()
  // The close-out result stays on screen after the register is gone from "current".
  const [closed, setClosed] = useState<CashSession | null>(null)

  return (
    <div>
      <SalesTabs />
      {closed && <CloseResult session={closed} onDismiss={() => setClosed(null)} />}
      {session.isPending && <p className="text-coffee-600">Cargando…</p>}
      {session.isError && <p role="alert" className="text-red-800">{generalError(session.error)}</p>}
      {session.data === null && !closed && (
        <p className="rounded-2xl border border-dashed border-cream-300 bg-white p-6 text-center text-coffee-600">
          No hay caja abierta. <Link to="/ventas" className="font-semibold text-coffee-800 underline">Abrir caja</Link>
        </p>
      )}
      {session.data && <OpenRegister session={session.data} onClosed={setClosed} />}
      {user?.role === 'admin' && (
        <p className="mt-6 text-sm">
          <Link to="/reportes" className="font-semibold text-coffee-700 underline">Historial de cortes y consultas</Link>
        </p>
      )}
    </div>
  )
}

function OpenRegister({ session, onClosed }: { session: CashSession; onClosed: (s: CashSession) => void }) {
  const movements = useCashMovements(session.id)
  const isAdmin = useCurrentUser().data?.role === 'admin'
  const [form, setForm] = useState<CashMovementType | 'close' | null>(null)

  return (
    <div className="space-y-4">
      <section className="rounded-2xl border border-cream-200 bg-white p-5">
        <div className="flex flex-wrap items-baseline justify-between gap-2">
          <h2 className="font-display text-2xl font-bold text-coffee-800">Caja {session.folio}</h2>
          <p className="text-sm text-coffee-600">
            {formatDate(session.businessDate)} · abrió {session.openedByName} a las {formatTime(session.openedAt)}
          </p>
        </div>
        <dl className="mt-4 grid grid-cols-2 gap-3 sm:grid-cols-3">
          <Figure label="Fondo inicial" value={session.openingAmount} />
          {session.cashSales !== null && (
            <Figure label={`Ventas en efectivo (${session.salesCount} ventas)`} value={session.cashSales} />
          )}
          <Figure label="Transferencias" value={session.transferSales} />
          <Figure label="Retiros" value={session.withdrawals} />
          <Figure label="Ingresos" value={session.deposits} />
        </dl>
      </section>

      <div className="flex flex-wrap gap-2">
        <Button pressed={form === 'withdrawal'} onClick={() => setForm(form === 'withdrawal' ? null : 'withdrawal')}>
          Registrar retiro
        </Button>
        <Button pressed={form === 'deposit'} onClick={() => setForm(form === 'deposit' ? null : 'deposit')}>
          Registrar ingreso
        </Button>
        {/* The close-out is the main action: set apart on the right, never pre-filled as if selected. */}
        <Button pressed={form === 'close'} className="sm:ml-auto" onClick={() => setForm(form === 'close' ? null : 'close')}>
          Hacer corte
        </Button>
      </div>

      {(form === 'withdrawal' || form === 'deposit') && (
        <MovementForm key={form} sessionId={session.id} type={form} onDone={() => setForm(null)} />
      )}
      {form === 'close' && <CloseForm sessionId={session.id} onCancel={() => setForm(null)} onClosed={onClosed} />}

      {movements.data && movements.data.length > 0 && (
        <section className="rounded-2xl border border-cream-200 bg-white p-5">
          <h3 className="font-semibold text-coffee-800">Retiros e ingresos</h3>
          <ul className="mt-2 divide-y divide-cream-100 text-sm">
            {movements.data.map((m) => (
              <li key={m.id} className="flex justify-between gap-3 py-2">
                <span>
                  <span className="font-medium">{movementTypeLabels[m.type]}</span> · {m.reason}
                  <span className="block text-coffee-500">{formatTime(m.createdAt)} · {m.createdByName}</span>
                </span>
                <span className="text-right">
                  <span className="block font-semibold">{m.type === 'withdrawal' ? '−' : '+'}{formatMoney(m.amount)}</span>
                  {isAdmin && m.type === 'withdrawal' && <ConvertMovement movementId={m.id} expenseId={m.expenseId} />}
                </span>
              </li>
            ))}
          </ul>
        </section>
      )}
    </div>
  )
}

function Figure({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <dt className="text-sm text-coffee-600">{label}</dt>
      <dd className="text-lg font-semibold text-coffee-800">{formatMoney(value)}</dd>
    </div>
  )
}

function MovementForm({ sessionId, type, onDone }: { sessionId: string; type: CashMovementType; onDone: () => void }) {
  const add = useAddCashMovement(sessionId)
  const [amount, setAmount] = useState('')
  const [reason, setReason] = useState('')

  function submit(event: FormEvent) {
    event.preventDefault()
    add.mutate({ type, amount: decimalInput(amount), reason }, { onSuccess: onDone })
  }

  return (
    <form onSubmit={submit} className="space-y-3 rounded-2xl border border-cream-200 bg-white p-5">
      <h3 className="font-semibold text-coffee-800">{type === 'withdrawal' ? 'Registrar retiro' : 'Registrar ingreso'}</h3>
      <NumberField id="movement-amount" label="Monto" required value={amount}
        onChange={(e) => setAmount(e.target.value)} error={fieldError(add.error, 'amount')} />
      <TextField id="movement-reason" label="Motivo" autoComplete="off" required value={reason} maxLength={300}
        onChange={(e) => setReason(e.target.value)} error={fieldError(add.error, 'reason')} />
      {add.error && !fieldError(add.error, 'amount') && !fieldError(add.error, 'reason') && (
        <p role="alert" className="text-sm text-red-800">{generalError(add.error)}</p>
      )}
      <div className="flex gap-2">
        <Button type="submit" disabled={add.isPending}>Guardar</Button>
        <Button type="button" variant="ghost" onClick={onDone}>Cancelar</Button>
      </div>
    </form>
  )
}

// Blind count (P6): the expected cash is only shown after the counted cash is saved.
function CloseForm({ sessionId, onCancel, onClosed }: { sessionId: string; onCancel: () => void; onClosed: (s: CashSession) => void }) {
  const close = useCloseCashSession(sessionId)
  const [counted, setCounted] = useState('')
  const [notes, setNotes] = useState('')

  function submit(event: FormEvent) {
    event.preventDefault()
    if (!window.confirm('¿Cerrar la caja? Después ya no se pueden registrar ventas en ella.')) return
    close.mutate({ countedCash: decimalInput(counted), notes: notes.trim() || null }, { onSuccess: onClosed })
  }

  return (
    <form onSubmit={submit} className="space-y-3 rounded-2xl border border-coffee-300 bg-white p-5">
      <h3 className="font-semibold text-coffee-800">Corte de caja</h3>
      <p className="text-sm text-coffee-600">Cuenta todo el efectivo de la caja (incluido el fondo) y escribe el total.</p>
      <NumberField id="counted-cash" label="Efectivo contado" allowZero required value={counted}
        onChange={(e) => setCounted(e.target.value)} error={fieldError(close.error, 'countedCash')} />
      <TextField id="close-notes" label="Nota (opcional)" autoComplete="off" value={notes} maxLength={500}
        onChange={(e) => setNotes(e.target.value)} error={fieldError(close.error, 'notes')} />
      {close.error && !fieldError(close.error, 'countedCash') && !fieldError(close.error, 'notes') && (
        <p role="alert" className="text-sm text-red-800">{generalError(close.error)}</p>
      )}
      <div className="flex gap-2">
        <Button type="submit" disabled={close.isPending || counted.trim() === ''}>Cerrar caja</Button>
        <Button type="button" variant="ghost" onClick={onCancel}>Cancelar</Button>
      </div>
    </form>
  )
}

function CloseResult({ session, onDismiss }: { session: CashSession; onDismiss: () => void }) {
  const saveNotes = useCashSessionNotes(session.id)
  const [notes, setNotes] = useState('')
  const difference = Number(session.difference)
  const current = saveNotes.data ?? session

  return (
    <section aria-label="Resultado del corte" className="mb-4 rounded-2xl border border-cream-200 bg-white p-5">
      <h2 className="font-display text-2xl font-bold text-coffee-800">Caja {session.folio} cerrada</h2>
      <dl className="mt-3 grid grid-cols-3 gap-3">
        <Figure label="Esperado" value={session.expectedCash ?? '0'} />
        <Figure label="Contado" value={session.countedCash ?? '0'} />
        <div>
          <dt className="text-sm text-coffee-600">Diferencia</dt>
          <dd data-testid="difference" className={`text-lg font-bold ${difference === 0 ? 'text-green-800' : 'text-red-800'}`}>
            {difference === 0 ? 'Cuadra' : `${difference > 0 ? 'Sobran' : 'Faltan'} ${formatMoney(Math.abs(difference))}`}
          </dd>
        </div>
      </dl>
      <p className="mt-2 text-sm text-coffee-600">Transferencias del día: {formatMoney(session.transferSales)} (compáralas con la app del banco).</p>

      {difference !== 0 && !current.notes && (
        <form className="mt-4 space-y-2" onSubmit={(e) => { e.preventDefault(); saveNotes.mutate(notes) }}>
          <TextField id="difference-notes" label="¿Por qué no cuadra?" autoComplete="off" required value={notes} maxLength={500}
            onChange={(e) => setNotes(e.target.value)} error={fieldError(saveNotes.error, 'notes')} />
          <Button type="submit" disabled={saveNotes.isPending || notes.trim() === ''}>Guardar nota</Button>
        </form>
      )}
      {current.notes && <p className="mt-3 text-sm text-coffee-700">Nota: {current.notes}</p>}
      <Button variant="ghost" className="mt-3" onClick={onDismiss}>Listo</Button>
    </section>
  )
}
