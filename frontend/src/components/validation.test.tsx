import { cleanup, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { afterEach, describe, expect, it } from 'vitest'
import { numberProblem, sanitizeNumber } from '../lib/validation'
import { adminUser } from '../test/fixtures'
import { renderApp, stubApi } from '../test/renderApp'
import { NumberField, TextField } from './Field'

afterEach(cleanup)

describe('number rules', () => {
  it('keeps only digits and one decimal separator, up to the allowed decimals', () => {
    expect(sanitizeNumber('12a,345', 2)).toBe('12,34')
    expect(sanitizeNumber('-1.2.3', 2)).toBe('1.23')
    expect(sanitizeNumber('$1 000', 2)).toBe('1000')
    expect(sanitizeNumber('7.5', 0)).toBe('75')
    expect(sanitizeNumber('0,1234', 3)).toBe('0,123')
  })

  it('checks ranges', () => {
    expect(numberProblem('')).toBeUndefined()
    expect(numberProblem('0')).toBe('Debe ser mayor que cero.')
    expect(numberProblem('0', { allowZero: true })).toBeUndefined()
    expect(numberProblem('29', { min: 1, max: 28 })).toBe('No puede ser mayor que 28.')
    expect(numberProblem('.')).toBe('Escribe un número válido.')
  })
})

function Form({ onSave }: { onSave: () => void }) {
  const [amount, setAmount] = useState('')
  const [name, setName] = useState('')
  return (
    <form onSubmit={(e) => { e.preventDefault(); onSave() }}>
      <NumberField id="amount" label="Monto" required value={amount} onChange={(e) => setAmount(e.target.value)} />
      <TextField id="name" label="Nombre" required maxLength={10} value={name} onChange={(e) => setName(e.target.value)} />
      <button type="submit">Guardar</button>
    </form>
  )
}

describe('fields', () => {
  it('filters what is typed in a number field', async () => {
    render(<Form onSave={() => {}} />)

    await userEvent.type(screen.getByLabelText('Monto'), 'abc12,5x67')

    expect(screen.getByLabelText('Monto')).toHaveValue('12,56')
    expect(screen.getByLabelText('Monto')).toHaveAttribute('inputmode', 'decimal')
  })

  it('does not save while a field is invalid and says why in Spanish', async () => {
    let saved = 0
    render(<Form onSave={() => { saved += 1 }} />)

    await userEvent.type(screen.getByLabelText('Monto'), '0')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

    expect(saved).toBe(0)
    expect(screen.getByText('Debe ser mayor que cero.')).toBeInTheDocument()
    expect(screen.getByText('Este campo es obligatorio.')).toBeInTheDocument()

    await userEvent.clear(screen.getByLabelText('Monto'))
    await userEvent.type(screen.getByLabelText('Monto'), '15')
    await userEvent.type(screen.getByLabelText('Nombre'), 'Gas')
    expect(screen.queryByText('Debe ser mayor que cero.')).not.toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

    expect(saved).toBe(1)
  })
})

describe('forms', () => {
  it('does not send a new user with an invalid email', async () => {
    const calls = stubApi({
      'GET /api/auth/me': () => ({ status: 200, body: adminUser }),
      'GET /api/users': () => ({ status: 200, body: [] }),
    })

    renderApp('/usuarios')
    await userEvent.type(await screen.findByLabelText('Nombre'), 'Luis')
    await userEvent.type(screen.getByLabelText('Correo'), 'luis-sin-arroba')
    await userEvent.type(screen.getByLabelText('Contraseña'), 'corta')
    await userEvent.click(screen.getByRole('button', { name: /Crear|Agregar/ }))

    expect(calls.some((c) => c.key === 'POST /api/users')).toBe(false)
    expect(screen.getByText('Escribe un correo válido.')).toBeInTheDocument()
  })

  it('does not record an expense without amount and description', async () => {
    const calls = stubApi({
      'GET /api/auth/me': () => ({ status: 200, body: adminUser }),
      'GET /api/expense-categories': () => ({ status: 200, body: [{ id: 'cat', name: 'Gas', type: 'operating', sortOrder: 1, isActive: true }] }),
      'GET /api/cash-sessions/current': () => ({ status: 204 }),
    })

    renderApp('/gastos/nuevo')
    await userEvent.type(await screen.findByLabelText('Monto'), 'abc')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar gasto' }))

    expect(screen.getByLabelText('Monto')).toHaveValue('')
    expect(calls.some((c) => c.key === 'POST /api/expenses')).toBe(false)
    expect(screen.getAllByText('Este campo es obligatorio.').length).toBeGreaterThanOrEqual(2)
  })
})
