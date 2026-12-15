import { cleanup, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it } from 'vitest'
import { adminUser } from '../test/fixtures'
import { renderApp, stubApi } from '../test/renderApp'

afterEach(cleanup)

const rent = {
  id: 'rec-1', categoryId: 'cat-rent', categoryName: 'Renta', description: 'Renta del local', suggestedAmount: '4000',
  frequency: 'monthly', dayOfMonth: 1, dayOfWeek: null, personId: 'per-1', payee: 'Arrendador', isActive: true,
}
const base = {
  'GET /api/auth/me': () => ({ status: 200, body: adminUser }),
  'GET /api/expense-categories': () => ({ status: 200, body: [{ id: 'cat-rent', name: 'Renta', type: 'operating', sortOrder: 1, isActive: true }] }),
  'GET /api/expenses?*': () => ({ status: 200, body: [] }),
  'GET /api/expenses/balances': () => ({ status: 200, body: [] }),
  'GET /api/recurring-expenses/due': () => ({ status: 200, body: [{ template: rent, period: '2026-12', suggestedDate: '2026-12-01' }] }),
  'GET /api/recurring-expenses': () => ({ status: 200, body: [rent] }),
  'GET /api/people': () => ({ status: 200, body: [{ id: 'per-1', name: 'Arrendador', dailyRate: null, notes: null, isActive: true }] }),
  'GET /api/cash-sessions/current': () => ({ status: 204 }),
}

describe('recurring expenses', () => {
  it('confirms a due template in two taps with its data prefilled', async () => {
    const calls = stubApi({ ...base, 'POST /api/expenses': () => ({ status: 201, body: { id: 'exp-9' } }) })

    renderApp('/gastos')
    const pending = await screen.findByRole('region', { name: 'Pendientes' })
    await userEvent.click(within(pending).getByRole('link', { name: 'Registrar' }))
    expect(await screen.findByLabelText('Monto')).toHaveValue('4000.00')
    expect(screen.getByLabelText('Fecha del gasto')).toHaveValue('2026-12-01')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar gasto' }))

    const body = JSON.parse(calls.find((c) => c.key === 'POST /api/expenses')!.init.body as string)
    expect(body).toMatchObject({
      recurringExpenseId: 'rec-1', categoryId: 'cat-rent', description: 'Renta del local', amount: '4000.00',
      personId: 'per-1', incurredOn: '2026-12-01',
    })
  })

  it('skips a template for this month', async () => {
    const calls = stubApi({ ...base, 'POST /api/recurring-expenses/rec-1/skip?period=2026-12': () => ({ status: 204 }) })

    renderApp('/gastos')
    await userEvent.click(await screen.findByRole('button', { name: 'Omitir este mes' }))

    expect(calls.some((c) => c.key === 'POST /api/recurring-expenses/rec-1/skip?period=2026-12')).toBe(true)
  })

  it('creates a template with its day of the month', async () => {
    const calls = stubApi({ ...base, 'POST /api/recurring-expenses': () => ({ status: 201, body: rent }) })

    renderApp('/gastos/recurrentes')
    await userEvent.click(await screen.findByRole('button', { name: '+ Gasto recurrente' }))
    await userEvent.selectOptions(screen.getByLabelText('Categoría'), 'cat-rent')
    await userEvent.type(screen.getByLabelText('Descripción'), 'Internet')
    await userEvent.type(screen.getByLabelText('Monto sugerido'), '499')
    await userEvent.type(screen.getByLabelText('Día del mes (1 a 28)'), '10')
    await userEvent.click(screen.getByRole('button', { name: 'Agregar' }))

    expect(JSON.parse(calls.find((c) => c.key === 'POST /api/recurring-expenses')!.init.body as string)).toEqual({
      categoryId: 'cat-rent', description: 'Internet', suggestedAmount: '499', frequency: 'monthly', dayOfMonth: 10, dayOfWeek: null, personId: null,
    })
  })

  it('creates a weekly template and offers to skip it this week', async () => {
    const gasWeekly = { ...rent, id: 'rec-2', description: 'Gas', frequency: 'weekly', dayOfMonth: null, dayOfWeek: 1 }
    const calls = stubApi({
      ...base,
      'GET /api/recurring-expenses/due': () => ({ status: 200, body: [{ template: gasWeekly, period: '2026-W51', suggestedDate: '2026-12-14' }] }),
      'POST /api/recurring-expenses': () => ({ status: 201, body: gasWeekly }),
      'POST /api/recurring-expenses/rec-2/skip?period=2026-W51': () => ({ status: 204 }),
    })

    renderApp('/gastos/recurrentes')
    await userEvent.click(await screen.findByRole('button', { name: '+ Gasto recurrente' }))
    await userEvent.selectOptions(screen.getByLabelText('Categoría'), 'cat-rent')
    await userEvent.type(screen.getByLabelText('Descripción'), 'Gas')
    await userEvent.type(screen.getByLabelText('Monto sugerido'), '350')
    await userEvent.click(screen.getByRole('radio', { name: 'Cada semana' }))
    await userEvent.selectOptions(screen.getByLabelText('Día de la semana'), '3')
    await userEvent.click(screen.getByRole('button', { name: 'Agregar' }))

    expect(JSON.parse(calls.find((c) => c.key === 'POST /api/recurring-expenses')!.init.body as string)).toMatchObject({
      frequency: 'weekly', dayOfWeek: 3, dayOfMonth: null,
    })

    cleanup()
    renderApp('/gastos')
    const pending = await screen.findByRole('region', { name: 'Pendientes' })
    expect(within(pending).getByText(/Cada lunes/)).toBeInTheDocument()
    await userEvent.click(within(pending).getByRole('button', { name: 'Omitir esta semana' }))
    expect(calls.some((c) => c.key === 'POST /api/recurring-expenses/rec-2/skip?period=2026-W51')).toBe(true)
  })

  it('reports expenses by category with operating and non-operating apart', async () => {
    stubApi({
      ...base,
      'GET /api/reports/expenses?*': () => ({
        status: 200,
        body: {
          from: '2026-12-01', to: '2026-12-12', groupBy: 'category', operatingTotal: '4600', nonOperatingTotal: '1000', paid: '5000', pending: '600',
          rows: [{ key: 'cat-rent', label: 'Renta', type: 'operating', count: 2, amount: '4600', paid: '4000', pending: '600' }],
        },
      }),
    })

    renderApp('/gastos/consultas')

    expect((await screen.findByText('Operativos', { selector: 'dt' })).nextSibling).toHaveTextContent('$4,600.00')
    expect(screen.getByText('No operativos', { selector: 'dt' }).nextSibling).toHaveTextContent('$1,000.00')
    expect(screen.getByRole('cell', { name: 'Renta' })).toBeInTheDocument()
  })
})
