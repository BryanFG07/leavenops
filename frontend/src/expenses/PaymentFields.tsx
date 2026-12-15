import { useEffect } from 'react'
import { businessToday } from '../lib/businessDate'
import { useCurrentCashSession } from '../sales/salesApi'
import { expenseMethodLabels, type ExpensePaymentMethod } from './types'

export interface PaymentDraft {
  method: ExpensePaymentMethod
  fromCashRegister: boolean
}

// Payment method buttons plus "Salió de la caja", which only shows for cash with today's register open.
export function PaymentFields({ value, onChange }: { value: PaymentDraft; onChange: (value: PaymentDraft) => void }) {
  const session = useCurrentCashSession()
  const registerOpen = !!session.data && session.data.businessDate === businessToday()

  // A hidden checkbox never sends "from the register" (register closed or a new day).
  useEffect(() => {
    if (value.fromCashRegister && session.isSuccess && !registerOpen) onChange({ ...value, fromCashRegister: false })
  }, [value, registerOpen, session.isSuccess, onChange])

  return (
    <div className="space-y-3">
      <div role="radiogroup" aria-label="Forma de pago" className="grid grid-cols-3 gap-2">
        {(Object.keys(expenseMethodLabels) as ExpensePaymentMethod[]).map((method) => (
          <button key={method} type="button" role="radio" aria-checked={value.method === method}
            onClick={() => onChange({ method, fromCashRegister: method === 'cash' && value.fromCashRegister })}
            className={`min-h-12 rounded-xl text-sm font-semibold ${value.method === method ? 'bg-coffee-800 text-cream-50' : 'bg-white text-coffee-700'}`}>
            {expenseMethodLabels[method]}
          </button>
        ))}
      </div>
      {value.method === 'cash' && registerOpen && (
        <label className="flex items-center justify-between rounded-xl bg-white px-4 py-3">
          <span>
            <span className="font-semibold text-coffee-800">Salió de la caja</span>
            <span className="block text-sm text-coffee-500">Registra el retiro en la caja abierta para que el corte cuadre.</span>
          </span>
          <input type="checkbox" className="h-6 w-6 accent-coffee-800" checked={value.fromCashRegister}
            onChange={(e) => onChange({ ...value, fromCashRegister: e.target.checked })} />
        </label>
      )}
    </div>
  )
}
