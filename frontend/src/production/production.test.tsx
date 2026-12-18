import { cleanup, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { businessToday } from '../lib/businessDate'
import { adminUser, cashierUser } from '../test/fixtures'
import { renderApp, stubApi } from '../test/renderApp'

afterEach(() => {
  cleanup()
  vi.restoreAllMocks()
})

const today = businessToday()
const stockItem = (productId: string, name: string, available: number, extra = {}) => ({
  productId, name, categoryName: 'Pan dulce', isActive: true, price: '14', produced: 0, sold: 0, waste: 0, available, ...extra,
})
const concha = stockItem('prd-concha', 'Concha', 12, { produced: 20, sold: 6, waste: 2 })
const oreja = stockItem('prd-oreja', 'Oreja', -2, { sold: 2 })
const movement = (id: string, type: string, quantity: number, createdById: string, extra = {}) => ({
  id, productId: 'prd-concha', productName: 'Concha', businessDate: today, type, quantity, wasteReason: null, notes: null,
  unitPrice: null, saleId: null, reversesId: null, isReversed: false, createdById, createdByName: 'Luis',
  createdAt: '2026-12-15T14:00:00Z', ...extra,
})

function stub(user: typeof adminUser, movements: unknown[] = [], items = [concha, oreja], extra = {}) {
  return stubApi({
    'GET /api/auth/me': () => ({ status: 200, body: user }),
    'GET /api/product-stock': () => ({ status: 200, body: { date: today, items } }),
    'GET /api/product-movements': () => ({ status: 200, body: movements }),
    ...extra,
  })
}

const posted = (calls: { key: string; init: RequestInit }[], key: string) =>
  JSON.parse(calls.find((c) => c.key === key)!.init.body as string)

describe('production', () => {
  it('shows the available stock per product, with negatives in red and a hint', async () => {
    stub(cashierUser)

    renderApp('/ventas/produccion')

    const row = (await screen.findByText('Concha')).closest('li')!
    expect(within(row).getByText('Hoy: producido 20 · vendido 6 · merma 2')).toBeInTheDocument()
    expect(screen.getByTestId('available-prd-concha')).toHaveTextContent('12')
    const negative = screen.getByText('Oreja').closest('li')!
    expect(within(negative).getByText(/revisa la producción registrada/)).toBeInTheDocument()
    expect(screen.getByTestId('available-prd-oreja').parentElement).toHaveClass('text-red-800')
  })

  it('explains how to start when no product tracks stock', async () => {
    stub(adminUser, [], [])

    renderApp('/ventas/produccion')

    expect(await screen.findByText(/Ningún producto lleva existencia/)).toBeInTheDocument()
  })

  it('saves the day production in one request with only the products that have pieces', async () => {
    const calls = stub(cashierUser, [], [concha, oreja], {
      'POST /api/product-movements/production': () => ({ status: 201, body: [] }),
    })

    renderApp('/ventas/produccion')
    await userEvent.click(await screen.findByRole('button', { name: 'Registrar producción' }))
    await userEvent.click(screen.getByRole('button', { name: 'Guardar producción' }))
    expect(screen.getByText('Captura las piezas de al menos un producto.')).toBeInTheDocument()
    expect(calls.some((c) => c.key === 'POST /api/product-movements/production')).toBe(false)

    await userEvent.type(screen.getByLabelText('Concha'), '30')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar producción' }))

    const body = posted(calls, 'POST /api/product-movements/production')
    expect(body.items).toEqual([{ productId: 'prd-concha', quantity: 30 }])
    expect(body.idempotencyKey).toMatch(/^[0-9a-f-]{36}$/)
    expect(await screen.findByRole('status')).toHaveTextContent('Producción guardada.')
  })

  it('records waste with a reason and asks for a note when the reason is Otro', async () => {
    const calls = stub(cashierUser, [], [concha, oreja], {
      'POST /api/product-movements/waste': () => ({ status: 201, body: [] }),
    })

    renderApp('/ventas/produccion')
    await userEvent.click(await screen.findByRole('button', { name: 'Registrar merma' }))
    await userEvent.selectOptions(screen.getByLabelText('Producto'), 'prd-concha')
    await userEvent.type(screen.getByLabelText('Piezas'), '3')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar merma' }))
    expect(screen.getByText('Elige el motivo.')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Otro' }))
    expect(screen.getByLabelText('Nota')).toBeRequired()
    await userEvent.type(screen.getByLabelText('Nota'), 'Se cayó la charola')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar merma' }))

    expect(posted(calls, 'POST /api/product-movements/waste')).toMatchObject({
      productId: 'prd-concha', quantity: 3, reason: 'other', notes: 'Se cayó la charola',
    })
    expect(await screen.findByRole('status')).toHaveTextContent('Merma registrada.')
  })

  it('lets the cashier reverse only their own entries of today', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true)
    const calls = stub(cashierUser, [
      movement('mv-own', 'production', 10, cashierUser.id),
      movement('mv-admin', 'production', 8, adminUser.id, { createdByName: 'Admin' }),
      movement('mv-done', 'waste', -1, cashierUser.id, { isReversed: true, wasteReason: 'stale' }),
    ], [concha], { 'POST /api/product-movements/mv-own/reverse': () => ({ status: 201, body: {} }) })

    renderApp('/ventas/produccion')

    const list = within(await screen.findByRole('region', { name: 'Registrado hoy' }))
    const own = (await list.findByText(/\+10/)).closest('li')!
    expect(within(own).getByRole('button', { name: 'Revertir' })).toBeInTheDocument()
    expect(within(list.getByText(/\+8/).closest('li')!).queryByRole('button', { name: 'Revertir' })).not.toBeInTheDocument()
    const done = list.getByText(/Duro o viejo/).closest('li')!
    expect(within(done).getByText(/Revertido/)).toBeInTheDocument()
    expect(within(done).queryByRole('button', { name: 'Revertir' })).not.toBeInTheDocument()

    await userEvent.click(within(own).getByRole('button', { name: 'Revertir' }))
    expect(calls.some((c) => c.key === 'POST /api/product-movements/mv-own/reverse')).toBe(true)
  })

  it('lets the admin reverse anyone else entries', async () => {
    stub(adminUser, [movement('mv-cashier', 'waste', -2, cashierUser.id, { wasteReason: 'burnt' })], [concha])

    renderApp('/ventas/produccion')

    const row = (await screen.findByText(/Quemado o mal hecho/)).closest('li')!
    expect(within(row).getByRole('button', { name: 'Revertir' })).toBeInTheDocument()
  })

  it('shows a server error on the product it belongs to, counting only the products sent', async () => {
    stub(cashierUser, [], [concha, oreja], {
      'POST /api/product-movements/production': () => ({
        status: 400, body: { errors: { 'items[0].productId': ['not_tracked'] } },
      }),
    })

    renderApp('/ventas/produccion')
    await userEvent.click(await screen.findByRole('button', { name: 'Registrar producción' }))
    await userEvent.type(screen.getByLabelText('Oreja'), '5')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar producción' }))

    const orejaField = screen.getByLabelText('Oreja')
    expect(await screen.findByText('Este producto no lleva existencia.')).toBeInTheDocument()
    expect(orejaField).toHaveAttribute('aria-invalid', 'true')
    expect(screen.getByLabelText('Concha')).not.toHaveAttribute('aria-invalid')
  })

  it('warns about ingredients a recipe left below zero, while the production is saved', async () => {
    stub(cashierUser, [], [concha], {
      'POST /api/product-movements/production': () => ({
        status: 201,
        body: [movement('mv-1', 'production', 40, cashierUser.id, { recipeVersion: 1, shortIngredients: ['Harina de trigo', 'Leche'] })],
      }),
    })

    renderApp('/ventas/produccion')
    await userEvent.click(await screen.findByRole('button', { name: 'Registrar producción' }))
    await userEvent.type(screen.getByLabelText('Concha'), '40')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar producción' }))

    expect(await screen.findByText('Producción guardada.')).toBeInTheDocument()
    expect(screen.getByRole('alert')).toHaveTextContent('quedaron en negativo: Harina de trigo, Leche')
  })

  it('shows the recipe version of a production and, to the admin, its ingredient cost', async () => {
    stub(adminUser, [movement('mv-1', 'production', 40, cashierUser.id, { recipeVersion: 2, ingredientsCost: '72.5' })])

    renderApp('/ventas/produccion')

    const row = (await screen.findByText(/receta v2/)).closest('li')!
    expect(row).toHaveTextContent('ingredientes $72.50')
  })
})
