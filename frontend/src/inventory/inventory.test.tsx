import { cleanup, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { adminUser } from '../test/fixtures'
import { renderApp, stubApi } from '../test/renderApp'

beforeEach(() => localStorage.clear())
afterEach(cleanup)

const flourStock = {
  ingredientId: 'ing-flour', name: 'Harina de trigo', category: 'ingredient', baseUnitCode: 'kg', isActive: true,
  currentStock: '10', averageCost: '16', stockValue: '160', minStock: '20', belowMinimum: true, needsReview: false, hasCost: true,
}
const eggStock = {
  ...flourStock, ingredientId: 'ing-egg', name: 'Huevo', baseUnitCode: 'pc', currentStock: '0', averageCost: null,
  stockValue: '0', minStock: null, belowMinimum: false, hasCost: false,
}
const withOpening = { hasOpeningCount: true, openingCountedOn: '2026-11-01', totalValue: '160', items: [flourStock, eggStock] }
const withoutOpening = { hasOpeningCount: false, openingCountedOn: null, totalValue: '0', items: [flourStock, eggStock] }
const me = { 'GET /api/auth/me': () => ({ status: 200, body: adminUser }) }
const savedCount = { id: 'cnt-1', countedOn: '2026-11-03', type: 'opening', notes: null, createdByName: 'Ana',
  createdAt: '2026-11-03T20:00:00Z', items: [] }

describe('stock', () => {
  it('asks for the opening count before showing stock values', async () => {
    stubApi({ ...me, 'GET /api/inventory': () => ({ status: 200, body: withoutOpening }) })

    renderApp('/inventario')

    expect(await screen.findByRole('heading', { name: 'Falta el conteo inicial' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Capturar conteo inicial' })).toHaveAttribute('href', '/inventario/conteos/nuevo')
    expect(screen.queryByTestId('inventory-value')).not.toBeInTheDocument()
  })

  it('shows stock, average cost, total value and alerts', async () => {
    stubApi({ ...me, 'GET /api/inventory': () => ({ status: 200, body: withOpening }) })

    renderApp('/inventario')

    const flour = (await screen.findByText('Harina de trigo')).closest('a')!
    expect(within(flour).getByText('10 kg')).toBeInTheDocument()
    expect(within(flour).getByText('$16.00/kg')).toBeInTheDocument()
    expect(within(flour).getByText('▼ Bajo mínimo')).toBeInTheDocument()
    expect(within(screen.getByText('Huevo').closest('a')!).getByText('Sin costo')).toBeInTheDocument()
    expect(screen.getByTestId('inventory-value')).toHaveTextContent('$160.00')
  })
})

describe('counts', () => {
  it('records the opening count with only the captured ingredients after confirming', async () => {
    const calls = stubApi({
      ...me,
      'GET /api/inventory': () => ({ status: 200, body: withoutOpening }),
      'POST /api/inventory/counts': () => ({ status: 201, body: savedCount }),
      'GET /api/inventory/counts/cnt-1': () => ({ status: 200, body: savedCount }),
    })

    renderApp('/inventario/conteos/nuevo')
    expect(await screen.findByRole('heading', { name: 'Conteo inicial' })).toBeInTheDocument()
    await userEvent.type(screen.getByLabelText('Harina de trigo'), '12,5')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar conteo' }))
    expect(calls.some((c) => c.key === 'POST /api/inventory/counts')).toBe(false)
    expect(screen.getByTestId('count-summary')).toHaveTextContent('¿Guardar el conteo inicial con 1 ingredientes?')
    await userEvent.click(screen.getByRole('button', { name: 'Sí, guardar' }))

    expect(await screen.findByRole('heading', { name: 'Conteo inicial', level: 2 })).toBeInTheDocument()
    const body = JSON.parse(calls.find((c) => c.key === 'POST /api/inventory/counts')!.init.body as string)
    expect(body).toMatchObject({ type: 'opening', items: [{ ingredientId: 'ing-flour', countedQuantity: '12.5' }] })
    expect(localStorage.getItem('leavenops.countDraft.v1')).toBeNull()
  })

  it('shows the expected stock and the difference in a periodic count', async () => {
    stubApi({ ...me, 'GET /api/inventory': () => ({ status: 200, body: withOpening }) })

    renderApp('/inventario/conteos/nuevo')
    expect(await screen.findByRole('heading', { name: 'Conteo periódico' })).toBeInTheDocument()
    await userEvent.type(screen.getByLabelText('Harina de trigo'), '7')

    const row = screen.getByLabelText('Harina de trigo').closest('li')!
    expect(row).toHaveTextContent('Esperado 10 kg · -3 kg')
  })
})

describe('movements', () => {
  it('records waste with a reason', async () => {
    const calls = stubApi({
      ...me,
      'GET /api/inventory': () => ({ status: 200, body: withOpening }),
      'GET /api/inventory/ing-flour/movements': () => ({ status: 200, body: [] }),
      'POST /api/inventory/movements': () => ({ status: 201, body: {} }),
    })

    renderApp('/inventario/ing-flour')
    await userEvent.type(await screen.findByLabelText('Cantidad (kg)'), '0,5')
    await userEvent.type(screen.getByLabelText('Motivo'), 'se quemó')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar movimiento' }))

    const post = calls.find((c) => c.key === 'POST /api/inventory/movements')!
    expect(JSON.parse(post.init.body as string)).toEqual({ ingredientId: 'ing-flour', type: 'waste', quantity: '0.5', reason: 'se quemó' })
  })
})
