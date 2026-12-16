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

const session = {
  id: 'cs-1', number: 7, folio: 'K-000007', businessDate: businessToday(), status: 'open', openedAt: '2026-11-16T14:00:00Z',
  openedByName: 'Luis', openingAmount: '300', salesCount: 3, cashSales: '130', transferSales: '70', withdrawals: '80',
  deposits: '20', closedAt: null, closedByName: null, expectedCash: null, countedCash: null, difference: null, notes: null,
}
const closed = {
  ...session, status: 'closed', closedAt: '2026-11-17T02:00:00Z', closedByName: 'Luis',
  expectedCash: '370', countedCash: '365.5', difference: '-4.5',
}
const sale = {
  id: 'sale-1', number: 1, folio: 'V-000001', cashSessionId: 'cs-1', soldAt: '2026-11-16T15:00:00Z', businessDate: businessToday(),
  isWholesale: false, subtotal: '28', discount: '0', discountReason: null, total: '28', status: 'confirmed', createdByName: 'Luis',
  cancelledAt: null, cancelledByName: null, cancelReason: null,
  items: [{ lineNumber: 1, productId: 'prd-concha', productName: 'Concha', priceType: 'retail', unitPrice: '14', quantity: 2, amount: '28' }],
  payments: [{ method: 'cash', amount: '28', received: '50', change: '22', reference: null }],
}
const cashier = {
  'GET /api/auth/me': () => ({ status: 200, body: cashierUser }),
  'GET /api/cash-sessions/current': () => ({ status: 200, body: session }),
  'GET /api/cash-sessions/cs-1/movements': () => ({ status: 200, body: [] }),
}

function body(calls: { key: string; init: RequestInit }[], key: string) {
  return JSON.parse(calls.find((c) => c.key === key)!.init.body as string)
}

describe('cash register', () => {
  it('hides cash sales from the cashier before the blind count', async () => {
    stubApi({ ...cashier, 'GET /api/cash-sessions/current': () => ({ status: 200, body: { ...session, cashSales: null } }) })

    renderApp('/ventas/caja')

    expect(await screen.findByText('Caja K-000007')).toBeInTheDocument()
    expect(screen.queryByText(/Ventas en efectivo/)).not.toBeInTheDocument()
    expect(screen.getByText('Transferencias').nextSibling).toHaveTextContent('$70.00')
    expect(screen.getByText('Fondo inicial').nextSibling).toHaveTextContent('$300.00')
  })

  it('shows the register figures without the expected cash and records a withdrawal', async () => {
    const calls = stubApi({
      ...cashier,
      'GET /api/auth/me': () => ({ status: 200, body: adminUser }),
      'POST /api/cash-sessions/cs-1/movements': () => ({
        status: 201, body: { id: 'm1', type: 'withdrawal', amount: '80', reason: 'Gas', createdAt: '2026-11-16T16:00:00Z', createdByName: 'Luis' },
      }),
    })

    renderApp('/ventas/caja')
    expect(await screen.findByText('Caja K-000007')).toBeInTheDocument()
    expect(screen.getByText('Ventas en efectivo (3 ventas)').nextSibling).toHaveTextContent('$130.00')
    expect(screen.queryByText(/Esperado/)).not.toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Registrar retiro' }))
    await userEvent.type(screen.getByLabelText('Monto'), '80')
    await userEvent.type(screen.getByLabelText('Motivo'), 'Gas')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

    expect(body(calls, 'POST /api/cash-sessions/cs-1/movements')).toEqual({ type: 'withdrawal', amount: '80', reason: 'Gas' })
  })

  it('marks only the open form as selected', async () => {
    stubApi(cashier)

    renderApp('/ventas/caja')
    const withdrawal = await screen.findByRole('button', { name: 'Registrar retiro' })
    const deposit = screen.getByRole('button', { name: 'Registrar ingreso' })
    const close = screen.getByRole('button', { name: 'Hacer corte' })
    const pressed = () => [withdrawal, deposit, close].map((b) => b.getAttribute('aria-pressed'))
    expect(pressed()).toEqual(['false', 'false', 'false'])

    await userEvent.click(deposit)
    expect(pressed()).toEqual(['false', 'true', 'false'])
    expect(screen.getByRole('heading', { name: 'Registrar ingreso' })).toBeInTheDocument()

    await userEvent.click(close)
    expect(pressed()).toEqual(['false', 'false', 'true'])
    expect(screen.queryByRole('heading', { name: 'Registrar ingreso' })).not.toBeInTheDocument()

    await userEvent.click(close)
    expect(pressed()).toEqual(['false', 'false', 'false'])
    expect(screen.queryByLabelText('Efectivo contado')).not.toBeInTheDocument()
  })

  it('closes with a blind count, then shows the difference and asks why', async () => {
    const calls = stubApi({
      ...cashier,
      'POST /api/cash-sessions/cs-1/close': () => ({ status: 200, body: closed }),
      'PATCH /api/cash-sessions/cs-1/notes': () => ({ status: 200, body: { ...closed, notes: 'Faltó cambio' } }),
    })

    renderApp('/ventas/caja')
    await userEvent.click(await screen.findByRole('button', { name: 'Hacer corte' }))
    await userEvent.type(screen.getByLabelText('Efectivo contado'), '365,5')
    await userEvent.click(screen.getByRole('button', { name: 'Cerrar caja' }))

    expect(body(calls, 'POST /api/cash-sessions/cs-1/close')).toEqual({ countedCash: '365.5', notes: null })
    const result = await screen.findByRole('region', { name: 'Resultado del corte' })
    expect(within(result).getByTestId('difference')).toHaveTextContent('Faltan $4.50')
    expect(within(result).getByText('Esperado').nextSibling).toHaveTextContent('$370.00')

    await userEvent.type(within(result).getByLabelText('¿Por qué no cuadra?'), 'Faltó cambio')
    await userEvent.click(within(result).getByRole('button', { name: 'Guardar nota' }))
    expect(body(calls, 'PATCH /api/cash-sessions/cs-1/notes')).toEqual({ notes: 'Faltó cambio' })
    expect(await within(result).findByText('Nota: Faltó cambio')).toBeInTheDocument()
  })

  it('cancels a sale with a reason', async () => {
    const calls = stubApi({
      ...cashier,
      'GET /api/sales/sale-1': () => ({ status: 200, body: sale }),
      'POST /api/sales/sale-1/cancel': () => ({ status: 200, body: { ...sale, status: 'cancelled' } }),
    })

    renderApp('/ventas/hoy/sale-1')
    await userEvent.click(await screen.findByRole('button', { name: 'Cancelar venta' }))
    expect(screen.getByRole('button', { name: 'Confirmar cancelación' })).toBeDisabled()
    await userEvent.type(screen.getByLabelText('Motivo de la cancelación'), 'Se equivocó de pan')
    await userEvent.click(screen.getByRole('button', { name: 'Confirmar cancelación' }))

    expect(window.confirm).toHaveBeenCalled()
    expect(body(calls, 'POST /api/sales/sale-1/cancel')).toEqual({ reason: 'Se equivocó de pan' })
  })
})

describe('reports', () => {
  const report = {
    from: businessToday(), to: businessToday(), groupBy: 'day', salesCount: 2, total: '110', retailTotal: '30',
    wholesaleTotal: '80', cancelledCount: 1,
    rows: [{ key: businessToday(), label: businessToday(), salesCount: 2, pieces: 13, amount: '110', retailAmount: '30', wholesaleAmount: '80' }],
  }

  it('separates counter and wholesale sales and lists the close-outs', async () => {
    const calls = stubApi({
      'GET /api/auth/me': () => ({ status: 200, body: adminUser }),
      'GET /api/reports/sales*': () => ({ status: 200, body: report }),
      'GET /api/cash-sessions?*': () => ({ status: 200, body: [closed] }),
    })

    renderApp('/reportes')

    expect((await screen.findByText('Mostrador', { selector: 'dt' })).nextSibling).toHaveTextContent('$30.00')
    expect(screen.getByText('Mayoreo', { selector: 'dt' }).nextSibling).toHaveTextContent('$80.00')
    expect(screen.getByRole('link', { name: /K-000007/ })).toHaveTextContent('Faltan $4.50')

    await userEvent.selectOptions(screen.getByLabelText('Ventas'), 'true')
    await userEvent.click(screen.getByRole('tab', { name: 'Por producto' }))
    expect(calls.some((c) => c.key.includes('groupBy=product') && c.key.includes('wholesale=true'))).toBe(true)
  })

  it('keeps the cashier out', async () => {
    stubApi({ 'GET /api/auth/me': () => ({ status: 200, body: cashierUser }) })

    const router = renderApp('/reportes')

    await waitFor(() => expect(router.state.location.pathname).toBe('/'))
    expect(screen.queryByText('Consultas')).not.toBeInTheDocument()
  })
})
