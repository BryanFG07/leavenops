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
  personId: 'per-1', payee: 'Panadero', supplierId: null, supplierName: null, kind: 'regular', fromCashMovement: false, recurringExpenseId: null,
  period: null, notes: null, status: 'confirmed', createdAt: '2026-12-12T15:00:00Z', createdByName: 'Ana', cancelledAt: null,
  cancelledByName: null, cancelReason: null, payments: [],
}
const summary = {
  id: 'exp-1', folio: 'G-000001', incurredOn: today, categoryName: 'Sueldos', categoryType: 'operating', description: 'Sueldo',
  personId: 'per-1', payee: 'Panadero', amount: '500', balance: '500', paymentStatus: 'pending', kind: 'regular', status: 'confirmed',
}
const baker = { id: 'per-1', name: 'Panadero', dailyRate: '500', notes: null, isActive: true }
const helper = { id: 'per-2', name: 'Ayudante', dailyRate: null, notes: null, isActive: true }
const base = {
  'GET /api/people': () => ({ status: 200, body: [baker, helper, { ...helper, id: 'per-3', name: 'Antiguo', isActive: false }] }),
  'GET /api/auth/me': () => ({ status: 200, body: adminUser }),
  'GET /api/expense-categories': () => ({ status: 200, body: [gas, wages] }),
  'GET /api/expenses?*': () => ({ status: 200, body: [summary] }),
  'GET /api/expenses/balances': () => ({ status: 200, body: [{ personId: 'per-1', payee: 'Panadero', owed: '500', pendingCount: 1, oldestIncurredOn: today }] }),
  'GET /api/cash-sessions/current': () => ({ status: 200, body: session }),
}

function body(calls: { key: string; init: RequestInit }[], key: string, index = 0) {
  return JSON.parse(calls.filter((c) => c.key === key)[index].init.body as string)
}

// A pending week as GET /api/expenses/weeks returns it.
function week(weekStart: string, weekEnd: string, daysWorked: number, suggestedRestDay: string, inProgress = false) {
  return { weekStart, weekEnd, daysWorked, dailyRate: '500', suggestedRestDay, inProgress }
}

function weeks(owed: string, list: ReturnType<typeof week>[]) {
  return { status: 200, body: { personId: 'per-1', payee: 'Panadero', owed, weeks: list } }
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
    const gasBill = { ...summary, id: 'exp-7', categoryName: 'Gas', description: 'Recarga de gas', personId: null, payee: 'Gasera', amount: '900', balance: '900' }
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

    expect(body(calls, 'POST /api/expenses')).toMatchObject({ categoryId: 'cat-wages', personId: 'per-1', amount: '500.00', payment: null })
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
      'GET /api/expenses/weeks?*': () => weeks('2500', [week('2026-12-07', '2026-12-13', 5, '416.67')]),
      'POST /api/expenses': () => ({ status: 201, body: expense }),
      'POST /api/expenses/pay-balance': () => ({ status: 200, body: { payee: 'Panadero', paid: '2916.67', owed: '0', expenses: [] } }),
    })

    renderApp('/gastos')
    await userEvent.click(await screen.findByRole('button', { name: 'Pagar semana' }))
    expect(await screen.findByLabelText(/^Semana del/)).toHaveValue('416.67')
    expect(screen.getByTestId('week-total')).toHaveTextContent('$2,916.67')
    await userEvent.click(screen.getByRole('button', { name: 'Pagar $2,916.67' }))

    expect(await screen.findByText('Pagaste $2,916.67 a Panadero.')).toBeInTheDocument()
    expect(body(calls, 'POST /api/expenses')).toMatchObject({
      kind: 'rest_day', amount: '416.67', personId: 'per-1', categoryId: 'cat-wages', incurredOn: '2026-12-13', payment: null,
    })
    expect(body(calls, 'POST /api/expenses/pay-balance')).toMatchObject({ personId: 'per-1', amount: null, method: 'cash' })
  })

  it('adds a rest day for each pending week, oldest first', async () => {
    const calls = stubApi({
      ...base,
      'GET /api/expenses/weeks?*': () => weeks('5500', [
        week('2026-11-30', '2026-12-06', 6, '500'),
        week('2026-12-07', '2026-12-13', 5, '416.67'),
      ]),
      'POST /api/expenses': () => ({ status: 201, body: expense }),
      'POST /api/expenses/pay-balance': () => ({ status: 200, body: { payee: 'Panadero', paid: '6416.67', owed: '0', expenses: [] } }),
    })

    renderApp('/gastos')
    await userEvent.click(await screen.findByRole('button', { name: 'Pagar semana' }))
    const [first, second] = await screen.findAllByLabelText(/^Semana del/)
    expect([first, second].map((f) => (f as HTMLInputElement).value)).toEqual(['500.00', '416.67'])
    expect(screen.getByTestId('week-total')).toHaveTextContent('$6,416.67')
    await userEvent.click(screen.getByRole('button', { name: 'Pagar $6,416.67' }))

    await screen.findByText('Pagaste $6,416.67 a Panadero.')
    expect([0, 1].map((i) => body(calls, 'POST /api/expenses', i))).toMatchObject([
      { kind: 'rest_day', amount: '500.00', incurredOn: '2026-12-06' },
      { kind: 'rest_day', amount: '416.67', incurredOn: '2026-12-13' },
    ])
  })

  it('starts the week in progress at $0', async () => {
    stubApi({
      ...base,
      'GET /api/expenses/weeks?*': () => weeks('1000', [week('2026-12-14', '2026-12-20', 2, '166.67', true)]),
    })

    renderApp('/gastos')
    await userEvent.click(await screen.findByRole('button', { name: 'Pagar semana' }))

    expect(await screen.findByLabelText(/\(en curso\)$/)).toHaveValue('0')
    expect(screen.getByTestId('week-total')).toHaveTextContent('$1,000.00')
  })

  it('does not count the rest day twice after a failed payment', async () => {
    let restRecorded = false
    stubApi({
      ...base,
      // Once recorded, the week has its rest day and leaves the list; it is part of what is owed.
      'GET /api/expenses/weeks?*': () => restRecorded
        ? weeks('2916.67', [])
        : weeks('2500', [week('2026-12-07', '2026-12-13', 5, '416.67')]),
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
    expect(screen.getByText('No hay días de descanso pendientes.')).toBeInTheDocument()
  })

  it('skips the rest day when set to zero', async () => {
    const calls = stubApi({
      ...base,
      'GET /api/expenses/weeks?*': () => weeks('2000', [week('2026-12-07', '2026-12-13', 4, '333.33')]),
      'POST /api/expenses/pay-balance': () => ({ status: 200, body: { payee: 'Panadero', paid: '2000', owed: '0', expenses: [] } }),
    })

    renderApp('/gastos')
    await userEvent.click(await screen.findByRole('button', { name: 'Pagar semana' }))
    const rest = await screen.findByLabelText(/^Semana del/)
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

    expect(body(calls, 'POST /api/cash-movements/mov-1/expense')).toEqual({ categoryId: 'cat-gas', personId: null })
  })

  it('asks who is paid for wages and fills the amount from the daily pay', async () => {
    const calls = stubApi({ ...base, 'POST /api/expenses': () => ({ status: 201, body: expense }) })

    renderApp('/gastos/nuevo')
    await userEvent.click(await screen.findByRole('button', { name: 'Sueldos' }))
    const person = screen.getByLabelText('A quién se paga')
    expect(person).toBeRequired()
    // Only active people can be chosen.
    expect(within(person).queryByRole('option', { name: 'Antiguo' })).not.toBeInTheDocument()
    await userEvent.selectOptions(person, 'per-1')
    expect(screen.getByLabelText('Monto')).toHaveValue('500.00')
    await userEvent.clear(screen.getByLabelText('Monto'))
    await userEvent.type(screen.getByLabelText('Monto'), '450')
    await userEvent.type(screen.getByLabelText('Descripción'), 'Sueldo del lunes')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar gasto' }))

    expect(body(calls, 'POST /api/expenses')).toMatchObject({ categoryId: 'cat-wages', personId: 'per-1', amount: '450' })
  })

  it('adds a new person from the expense form', async () => {
    const calls = stubApi({ ...base, 'POST /api/people': () => ({ status: 201, body: { id: 'per-9', name: 'Repartidor', dailyRate: '300', notes: null, isActive: true } }) })

    renderApp('/gastos/nuevo')
    await userEvent.click(await screen.findByRole('button', { name: 'Sueldos' }))
    await userEvent.click(screen.getByRole('button', { name: '+ Nueva persona' }))
    await userEvent.type(screen.getByLabelText('Nombre de la persona'), 'Repartidor')
    await userEvent.type(screen.getByLabelText('Pago diario (opcional)'), '300')
    await userEvent.click(screen.getByRole('button', { name: 'Agregar persona' }))

    expect(body(calls, 'POST /api/people')).toEqual({ name: 'Repartidor', dailyRate: '300', notes: null })
    await waitFor(() => expect(screen.getByLabelText('Monto')).toHaveValue('300.00'))
  })

  it('pays only part of the week and keeps the rest owed', async () => {
    const calls = stubApi({
      ...base,
      'GET /api/expenses/weeks?*': () => weeks('2000', []),
      'POST /api/expenses/pay-balance': () => ({ status: 200, body: { personId: 'per-1', payee: 'Panadero', paid: '1500', owed: '500', expenses: [] } }),
    })

    renderApp('/gastos')
    await userEvent.click(await screen.findByRole('button', { name: 'Pagar semana' }))
    const amount = await screen.findByLabelText('Monto a pagar')
    expect(amount).toHaveValue('2000.00')
    await userEvent.clear(amount)
    await userEvent.type(amount, '1500')
    expect(screen.getByText('Abono: le seguirás debiendo $500.00.')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Pagar $1,500.00' }))

    expect(await screen.findByText('Pagaste $1,500.00 a Panadero. Le debes $500.00.')).toBeInTheDocument()
    expect(body(calls, 'POST /api/expenses/pay-balance')).toMatchObject({ personId: 'per-1', amount: '1500.00' })
  })

  it('does not pay more than the week total', async () => {
    const calls = stubApi({
      ...base,
      'GET /api/expenses/weeks?*': () => weeks('2000', []),
    })

    renderApp('/gastos')
    await userEvent.click(await screen.findByRole('button', { name: 'Pagar semana' }))
    const amount = await screen.findByLabelText('Monto a pagar')
    await userEvent.clear(amount)
    await userEvent.type(amount, '2500')

    expect(screen.getByRole('button', { name: 'Pagar $2,000.00' })).toBeDisabled()
    expect(calls.some((c) => c.key === 'POST /api/expenses/pay-balance')).toBe(false)
  })

  it('asks who was paid when a withdrawal becomes wages', async () => {
    const calls = stubApi({
      ...base,
      'GET /api/cash-sessions/cs-1/movements': () => ({
        status: 200,
        body: [{ id: 'mov-1', type: 'withdrawal', amount: '500', reason: 'Sueldo', createdAt: '2026-12-12T16:00:00Z', createdByName: 'Luis', expenseId: null }],
      }),
      'POST /api/cash-movements/mov-1/expense': () => ({ status: 201, body: expense }),
    })

    renderApp('/ventas/caja')
    await userEvent.click(await screen.findByRole('button', { name: 'Convertir en gasto' }))
    await userEvent.selectOptions(screen.getByLabelText('Categoría del gasto'), 'cat-wages')
    expect(screen.getByRole('button', { name: 'Convertir' })).toBeDisabled()
    await userEvent.selectOptions(screen.getByLabelText('A quién se paga'), 'per-1')
    await userEvent.click(screen.getByRole('button', { name: 'Convertir' }))

    expect(body(calls, 'POST /api/cash-movements/mov-1/expense')).toEqual({ categoryId: 'cat-wages', personId: 'per-1' })
  })

  it('changes who an expense is paid to', async () => {
    let current: object = expense
    const calls = stubApi({
      ...base,
      'GET /api/expenses/exp-1': () => ({ status: 200, body: current }),
      'PATCH /api/expenses/exp-1': () => {
        current = { ...expense, personId: 'per-2', payee: 'Ayudante' }
        return { status: 200, body: current }
      },
    })

    renderApp('/gastos/exp-1')
    await userEvent.click(await screen.findByRole('button', { name: 'Cambiar persona' }))
    expect(screen.getByRole('button', { name: 'Guardar persona' })).toBeDisabled()
    await userEvent.selectOptions(screen.getByLabelText('A quién se paga'), 'per-2')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar persona' }))

    expect(body(calls, 'PATCH /api/expenses/exp-1')).toEqual({ personId: 'per-2' })
    expect(await screen.findByText(/Ayudante/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Guardar persona' })).not.toBeInTheDocument()
  })

  it('removes the person with "No aplica", but not from wages', async () => {
    const gasBill = { ...expense, categoryId: 'cat-gas', categoryName: 'Gas', personId: 'per-2', payee: 'Ayudante' }
    let current: object = gasBill
    const calls = stubApi({
      ...base,
      'GET /api/expenses/exp-1': () => ({ status: 200, body: current }),
      'PATCH /api/expenses/exp-1': () => {
        current = { ...gasBill, personId: null, payee: null }
        return { status: 200, body: current }
      },
    })

    renderApp('/gastos/exp-1')
    await userEvent.click(await screen.findByRole('button', { name: 'Cambiar persona' }))
    const picker = screen.getByLabelText('A quién se paga (opcional)')
    await userEvent.selectOptions(picker, 'No aplica')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar persona' }))

    expect(body(calls, 'PATCH /api/expenses/exp-1')).toEqual({ clearPerson: true })
    expect(await screen.findByRole('button', { name: 'Asignar persona' })).toBeInTheDocument()
  })

  it('keeps the person required when changing it on wages', async () => {
    stubApi({ ...base, 'GET /api/expenses/exp-1': () => ({ status: 200, body: expense }) })

    renderApp('/gastos/exp-1')
    await userEvent.click(await screen.findByRole('button', { name: 'Cambiar persona' }))
    const picker = screen.getByLabelText('A quién se paga')
    expect(picker).toBeRequired()
    expect(within(picker).queryByRole('option', { name: 'No aplica' })).not.toBeInTheDocument()
  })

  it('offers "No aplica" when the person is optional', async () => {
    stubApi(base)

    renderApp('/gastos/nuevo')
    await userEvent.click(await screen.findByRole('button', { name: 'Gas' }))

    expect(within(screen.getByLabelText('A quién se paga (opcional)')).getByRole('option', { name: 'No aplica' })).toHaveValue('')
  })

  it('keeps the cashier out', async () => {
    stubApi({ 'GET /api/auth/me': () => ({ status: 200, body: cashierUser }) })

    const router = renderApp('/gastos')

    await waitFor(() => expect(router.state.location.pathname).toBe('/'))
  })
})
