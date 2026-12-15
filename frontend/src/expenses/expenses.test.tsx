import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { businessToday } from '../lib/businessDate'
import { adminUser, cashierUser } from '../test/fixtures'
import { renderApp, stubApi } from '../test/renderApp'

beforeEach(() => vi.spyOn(window, 'confirm').mockReturnValue(true))
afterEach(() => {
  cleanup()
  vi.restoreAllMocks()
})

const today = businessToday()
const gas = { id: 'cat-gas', name: 'Gas', type: 'operating', sortOrder: 4, isActive: true, isWages: false }
const wages = { id: 'cat-wages', name: 'Sueldos', type: 'operating', sortOrder: 5, isActive: true, isWages: true }
const session = {
  id: 'cs-1', number: 1, folio: 'K-000001', businessDate: today, status: 'open', openedAt: '2026-12-12T14:00:00Z',
  openedByName: 'Ana', openingAmount: '500', salesCount: 0, cashSales: '0', transferSales: '0', withdrawals: '0',
  deposits: '0', closedAt: null, closedByName: null, expectedCash: null, countedCash: null, difference: null, notes: null,
}
const expense = {
  id: 'exp-1', number: 1, folio: 'G-000001', incurredOn: today, categoryId: 'cat-wages', categoryName: 'Sueldos',
  categoryType: 'operating', description: 'Sueldo', amount: '500', paidAmount: '0', balance: '500', paymentStatus: 'pending',
  payee: 'Panadero', supplierId: null, supplierName: null, kind: 'regular', fromCashMovement: false, recurringExpenseId: null,
  period: null, notes: null, status: 'confirmed', createdAt: '2026-12-12T15:00:00Z', createdByName: 'Ana', cancelledAt: null,
  cancelledByName: null, cancelReason: null, payments: [],
}
const summary = {
  id: 'exp-1', folio: 'G-000001', incurredOn: today, categoryName: 'Sueldos', categoryType: 'operating', description: 'Sueldo',
  payee: 'Panadero', amount: '500', balance: '500', paymentStatus: 'pending', kind: 'regular', status: 'confirmed',
}
const base = {
  'GET /api/auth/me': () => ({ status: 200, body: adminUser }),
  'GET /api/expense-categories': () => ({ status: 200, body: [gas, wages] }),
  'GET /api/expenses?*': () => ({ status: 200, body: [summary] }),
  'GET /api/expenses/balances': () => ({ status: 200, body: [{ payee: 'Panadero', owed: '500', pendingCount: 1, oldestIncurredOn: today }] }),
  'GET /api/cash-sessions/current': () => ({ status: 200, body: session }),
}

function body(calls: { key: string; init: RequestInit }[], key: string, index = 0) {
  return JSON.parse(calls.filter((c) => c.key === key)[index].init.body as string)
}

describe('expenses', () => {
  it('lists the month and what is owed per person', async () => {
    stubApi(base)

    renderApp('/gastos')

    const pending = await screen.findByRole('region', { name: 'Pendientes' })
    expect(within(pending).getByText('Panadero')).toBeInTheDocument()
    expect(within(pending).getByText('$500.00')).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Repetir Sueldo' })).toHaveAttribute('href', '/gastos/nuevo?repetir=exp-1')
  })

  it('lists other pending expenses one by one, without "Pagar semana"', async () => {
    const gasBill = { ...summary, id: 'exp-7', categoryName: 'Gas', description: 'Recarga de gas', payee: 'Gasera', amount: '900', balance: '900' }
    stubApi({
      ...base,
      'GET /api/expenses?*': () => ({ status: 200, body: [gasBill] }),
      'GET /api/expenses/balances': () => ({ status: 200, body: [] }),
    })

    renderApp('/gastos')

    const pending = await screen.findByRole('region', { name: 'Pendientes' })
    // The stub answers the same list for the pending and the partly paid queries.
    expect(within(pending).getAllByRole('link', { name: /Recarga de gas/ })[0]).toHaveAttribute('href', '/gastos/exp-7')
    expect(within(pending).queryByRole('button', { name: 'Pagar semana' })).not.toBeInTheDocument()
  })

  it('records a cash expense that came out of the register', async () => {
    const calls = stubApi({ ...base, 'POST /api/expenses': () => ({ status: 201, body: { ...expense, id: 'exp-2' } }), 'GET /api/expenses/exp-2': () => ({ status: 200, body: expense }) })

    renderApp('/gastos/nuevo')
    await userEvent.click(await screen.findByRole('button', { name: 'Gas' }))
    await userEvent.type(screen.getByLabelText('Monto'), '350,5')
    await userEvent.type(screen.getByLabelText('Descripción'), 'Recarga de gas')
    await userEvent.click(screen.getByRole('checkbox'))
    await userEvent.click(screen.getByRole('button', { name: 'Guardar gasto' }))

    expect(body(calls, 'POST /api/expenses')).toMatchObject({
      categoryId: 'cat-gas', amount: '350.5', description: 'Recarga de gas', incurredOn: today, kind: 'regular',
      payment: { method: 'cash', fromCashRegister: true, amount: null },
    })
  })

  it('repeats an expense as pending with the same data', async () => {
    const calls = stubApi({ ...base, 'GET /api/expenses/exp-1': () => ({ status: 200, body: expense }), 'POST /api/expenses': () => ({ status: 201, body: expense }) })

    renderApp('/gastos/nuevo?repetir=exp-1')
    expect(await screen.findByLabelText('Monto')).toHaveValue('500.00')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar gasto' }))

    expect(body(calls, 'POST /api/expenses')).toMatchObject({ categoryId: 'cat-wages', payee: 'Panadero', amount: '500.00', payment: null })
  })

  it('registers an advance as a partial payment', async () => {
    let current: object = expense
    const calls = stubApi({
      ...base,
      'GET /api/expenses/exp-1': () => ({ status: 200, body: current }),
      'POST /api/expenses/exp-1/payments': () => {
        current = { ...expense, paidAmount: '200', balance: '300', paymentStatus: 'partial' }
        return { status: 200, body: current }
      },
    })

    renderApp('/gastos/exp-1')
    await userEvent.type(await screen.findByLabelText(/^Monto/), '200')
    await userEvent.click(screen.getByRole('button', { name: 'Registrar pago' }))

    expect(body(calls, 'POST /api/expenses/exp-1/payments')).toMatchObject({ amount: '200', method: 'cash', paidOn: today })
    expect(await screen.findByTestId('balance')).toHaveTextContent('$300.00')
  })

  it('pays the week with the suggested rest day', async () => {
    const calls = stubApi({
      ...base,
      'GET /api/expenses/week?*': () => ({
        status: 200,
        body: { payee: 'Panadero', weekStart: '2026-12-07', weekEnd: '2026-12-13', daysWorked: 5, dailyRate: '500', suggestedRestDay: '416.67', hasRestDay: false, owed: '2500' },
      }),
      'POST /api/expenses': () => ({ status: 201, body: expense }),
      'POST /api/expenses/pay-balance': () => ({ status: 200, body: { payee: 'Panadero', paid: '2916.67', owed: '0', expenses: [] } }),
    })

    renderApp('/gastos')
    await userEvent.click(await screen.findByRole('button', { name: 'Pagar semana' }))
    expect(await screen.findByLabelText(/Día de descanso/)).toHaveValue('416.67')
    expect(screen.getByTestId('week-total')).toHaveTextContent('$2,916.67')
    await userEvent.click(screen.getByRole('button', { name: 'Pagar $2,916.67' }))

    expect(await screen.findByText('Pagaste $2,916.67 a Panadero.')).toBeInTheDocument()
    expect(body(calls, 'POST /api/expenses')).toMatchObject({ kind: 'rest_day', amount: '416.67', payee: 'Panadero', categoryId: 'cat-wages', payment: null })
    expect(body(calls, 'POST /api/expenses/pay-balance')).toMatchObject({ payee: 'Panadero', amount: null, method: 'cash' })
  })

  it('does not count the rest day twice after a failed payment', async () => {
    let restRecorded = false
    stubApi({
      ...base,
      'GET /api/expenses/week?*': () => ({
        status: 200,
        body: {
          payee: 'Panadero', weekStart: '2026-12-07', weekEnd: '2026-12-13', daysWorked: 5, dailyRate: '500', suggestedRestDay: '416.67',
          hasRestDay: restRecorded, owed: restRecorded ? '2916.67' : '2500',
        },
      }),
      'POST /api/expenses': () => {
        restRecorded = true
        return { status: 201, body: expense }
      },
      'POST /api/expenses/pay-balance': () => ({ status: 409, body: { error: 'no_open_cash_session' } }),
    })

    renderApp('/gastos')
    await userEvent.click(await screen.findByRole('button', { name: 'Pagar semana' }))
    await userEvent.click(await screen.findByRole('button', { name: 'Pagar $2,916.67' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Abre la caja primero.')
    await waitFor(() => expect(screen.getByTestId('week-total')).toHaveTextContent('$2,916.67'))
    expect(screen.getByText('El día de descanso de esta semana ya está registrado.')).toBeInTheDocument()
  })

  it('skips the rest day when set to zero', async () => {
    const calls = stubApi({
      ...base,
      'GET /api/expenses/week?*': () => ({
        status: 200,
        body: { payee: 'Panadero', weekStart: '2026-12-07', weekEnd: '2026-12-13', daysWorked: 4, dailyRate: '500', suggestedRestDay: '333.33', hasRestDay: false, owed: '2000' },
      }),
      'POST /api/expenses/pay-balance': () => ({ status: 200, body: { payee: 'Panadero', paid: '2000', owed: '0', expenses: [] } }),
    })

    renderApp('/gastos')
    await userEvent.click(await screen.findByRole('button', { name: 'Pagar semana' }))
    const rest = await screen.findByLabelText(/Día de descanso/)
    await userEvent.clear(rest)
    await userEvent.type(rest, '0')
    await userEvent.click(screen.getByRole('button', { name: 'Pagar $2,000.00' }))

    await screen.findByText('Pagaste $2,000.00 a Panadero.')
    expect(calls.some((c) => c.key === 'POST /api/expenses')).toBe(false)
  })

  it('lets the admin convert a cashier withdrawal into an expense', async () => {
    const calls = stubApi({
      ...base,
      'GET /api/cash-sessions/cs-1/movements': () => ({
        status: 200,
        body: [{ id: 'mov-1', type: 'withdrawal', amount: '75', reason: 'Pago de gas', createdAt: '2026-12-12T16:00:00Z', createdByName: 'Luis', expenseId: null }],
      }),
      'POST /api/cash-movements/mov-1/expense': () => ({ status: 201, body: expense }),
    })

    renderApp('/ventas/caja')
    await userEvent.click(await screen.findByRole('button', { name: 'Convertir en gasto' }))
    await userEvent.selectOptions(screen.getByLabelText('Categoría del gasto'), 'cat-gas')
    await userEvent.click(screen.getByRole('button', { name: 'Convertir' }))

    expect(body(calls, 'POST /api/cash-movements/mov-1/expense')).toEqual({ categoryId: 'cat-gas' })
  })

  it('keeps the cashier out', async () => {
    stubApi({ 'GET /api/auth/me': () => ({ status: 200, body: cashierUser }) })

    const router = renderApp('/gastos')

    await waitFor(() => expect(router.state.location.pathname).toBe('/'))
  })
})
