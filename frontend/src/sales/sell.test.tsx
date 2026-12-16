import { cleanup, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it } from 'vitest'
import { businessToday } from '../lib/businessDate'
import { cashierUser } from '../test/fixtures'
import { renderApp, stubApi } from '../test/renderApp'

afterEach(cleanup)

const sweet = { id: 'cat-sweet', name: 'Pan dulce', sortOrder: 1, isActive: true }
const drinks = { id: 'cat-drinks', name: 'Café', sortOrder: 2, isActive: true }
const concha = {
  id: 'prd-concha', name: 'Concha', categoryId: 'cat-sweet', categoryName: 'Pan dulce',
  price: '14', wholesalePrice: '12', sortOrder: 1, isActive: true,
}
const oreja = { ...concha, id: 'prd-oreja', name: 'Oreja', price: '10.50', wholesalePrice: null }
const coffee = { ...concha, id: 'prd-coffee', name: 'Americano', categoryId: 'cat-drinks', categoryName: 'Café', price: '25', wholesalePrice: null }
const session = {
  id: 'cs-1', number: 1, folio: 'K-000001', businessDate: businessToday(), status: 'open', openedAt: '2026-11-16T14:00:00Z',
  openedByName: 'Luis', openingAmount: '500', salesCount: 0, cashSales: '0', transferSales: '0', withdrawals: '0',
  deposits: '0', closedAt: null, closedByName: null, expectedCash: null, countedCash: null, difference: null, notes: null,
}
const savedSale = {
  id: 'sale-1', number: 1, folio: 'V-000001', cashSessionId: 'cs-1', soldAt: '2026-11-16T15:00:00Z', businessDate: businessToday(),
  isWholesale: false, subtotal: '38.5', discount: '0', discountReason: null, total: '38.5', status: 'confirmed', createdByName: 'Luis',
  cancelledAt: null, cancelledByName: null, cancelReason: null, items: [],
  payments: [{ method: 'cash', amount: '38.5', received: '100', change: '61.5', reference: null }],
}
const base = {
  'GET /api/auth/me': () => ({ status: 200, body: cashierUser }),
  'GET /api/product-categories': () => ({ status: 200, body: [sweet, drinks] }),
  'GET /api/products': () => ({ status: 200, body: [concha, oreja, coffee] }),
  'GET /api/cash-sessions/current': () => ({ status: 200, body: session }),
}

function postedSale(calls: { key: string; init: RequestInit }[]) {
  return JSON.parse(calls.find((c) => c.key === 'POST /api/sales')!.init.body as string)
}

describe('sell', () => {
  it('asks to open the register with an empty opening amount', async () => {
    const calls = stubApi({
      ...base,
      'GET /api/cash-sessions/current': () => ({ status: 204 }),
      'POST /api/cash-sessions': () => ({ status: 201, body: session }),
    })

    renderApp('/ventas')
    const amount = await screen.findByLabelText('Fondo inicial')
    expect(amount).toHaveValue('')
    await userEvent.type(amount, '350,5')
    await userEvent.click(screen.getByRole('button', { name: 'Abrir caja' }))

    expect(JSON.parse(calls.find((c) => c.key === 'POST /api/cash-sessions')!.init.body as string)).toEqual({ openingAmount: '350.5' })
    expect(await screen.findByRole('button', { name: /^Concha/ })).toBeInTheDocument()
  })

  it('searches products in every category ignoring accents and case', async () => {
    stubApi(base)

    renderApp('/ventas')
    expect(await screen.findByRole('button', { name: /^Concha/ })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^Americano/ })).not.toBeInTheDocument()

    const search = screen.getByLabelText('Buscar producto')
    await userEvent.type(search, 'AMÉR')
    expect(screen.getByRole('button', { name: /^Americano/ })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: /^Concha/ })).not.toBeInTheDocument()
    expect(screen.getAllByRole('tab').every((t) => t.getAttribute('aria-selected') === 'false')).toBe(true)

    await userEvent.click(screen.getByRole('button', { name: /^Americano/ }))
    expect(search).toHaveValue('AMÉR')
    expect(within(screen.getByRole('complementary', { name: 'Ticket' })).getByText('Americano')).toBeInTheDocument()

    await userEvent.type(search, 'xyz')
    expect(screen.getByText('Sin resultados')).toBeInTheDocument()

    await userEvent.click(screen.getByRole('button', { name: 'Limpiar búsqueda' }))
    expect(search).toHaveValue('')
    expect(screen.getByRole('button', { name: /^Concha/ })).toBeInTheDocument()
    expect(screen.getByRole('tab', { name: 'Pan dulce' })).toHaveAttribute('aria-selected', 'true')
  })

  it('builds the ticket from taps and charges cash with change', async () => {
    const calls = stubApi({ ...base, 'POST /api/sales': () => ({ status: 201, body: savedSale }) })

    renderApp('/ventas')
    await userEvent.click(await screen.findByRole('button', { name: /^Concha/ }))
    await userEvent.click(screen.getByRole('button', { name: /^Concha/ }))
    await userEvent.click(screen.getByRole('button', { name: /^Oreja/ }))
    const ticket = screen.getByRole('complementary', { name: 'Ticket' })
    expect(within(ticket).getByText('$38.50')).toBeInTheDocument()

    await userEvent.click(screen.getAllByRole('button', { name: 'Cobrar' })[0])
    await userEvent.click(screen.getByRole('button', { name: '$100' }))
    expect(screen.getByTestId('change')).toHaveTextContent('$61.50')
    await userEvent.click(screen.getByRole('button', { name: 'Confirmar $38.50' }))

    const body = postedSale(calls)
    expect(body).toMatchObject({
      isWholesale: false,
      items: [{ productId: 'prd-concha', quantity: 2 }, { productId: 'prd-oreja', quantity: 1 }],
      discount: null,
      payments: [{ method: 'cash', amount: '38.50', received: '100.00', reference: null }],
    })
    expect(body.idempotencyKey).toMatch(/^[0-9a-f-]{36}$/)
    const receipt = await screen.findByRole('region', { name: 'Venta registrada' })
    expect(receipt).toHaveTextContent('V-000001')
    expect(within(receipt).getByTestId('receipt-change')).toHaveTextContent('$61.50')
    expect(screen.queryByRole('button', { name: 'Cobrar' })).not.toBeInTheDocument()

    await userEvent.click(within(receipt).getByRole('button', { name: 'Nueva venta' }))
    expect(screen.queryByRole('region', { name: 'Venta registrada' })).not.toBeInTheDocument()
    expect(within(screen.getByRole('complementary', { name: 'Ticket' })).getByText('Toca un producto para agregarlo.')).toBeInTheDocument()
  })

  it('shows the final summary of a mixed wholesale sale with a discount', async () => {
    const sale = {
      ...savedSale, isWholesale: true, subtotal: '52', discount: '4', discountReason: 'Pan del día anterior', total: '48',
      items: [
        { lineNumber: 1, productId: 'prd-concha', productName: 'Concha', priceType: 'wholesale', unitPrice: '12', quantity: 1, amount: '12' },
        { lineNumber: 2, productId: 'prd-coffee', productName: 'Americano', priceType: 'retail', unitPrice: '20', quantity: 2, amount: '40' },
      ],
      payments: [
        { method: 'cash', amount: '28', received: '30', change: '2', reference: null },
        { method: 'transfer', amount: '20', received: null, change: null, reference: 'ABC123' },
      ],
    }
    stubApi({ ...base, 'POST /api/sales': () => ({ status: 201, body: sale }) })

    renderApp('/ventas')
    await userEvent.click(await screen.findByRole('button', { name: /^Concha/ }))
    await userEvent.click(screen.getAllByRole('button', { name: 'Cobrar' })[0])
    await userEvent.click(screen.getByRole('button', { name: 'Confirmar $14.00' }))

    const receipt = await screen.findByRole('region', { name: 'Venta registrada' })
    const items = within(receipt).getAllByRole('listitem')
    expect(items[0]).toHaveTextContent('Concha1 × $12.00$12.00')
    expect(items[1]).toHaveTextContent('Americano2 × $20.00$40.00')
    expect(receipt).toHaveTextContent('Mayoreo')
    expect(receipt).toHaveTextContent('Descuento (Pan del día anterior)−$4.00')
    expect(within(receipt).getByTestId('receipt-total')).toHaveTextContent('$48.00')
    expect(receipt).toHaveTextContent('Pago mixto')
    expect(receipt).toHaveTextContent('Efectivo$28.00')
    expect(receipt).toHaveTextContent('Transferencia$20.00')
    expect(receipt).toHaveTextContent('Referencia: ABC123')
    expect(receipt).toHaveTextContent('Recibido$30.00')
    expect(within(receipt).getByTestId('receipt-change')).toHaveTextContent('$2.00')
  })

  it('uses wholesale prices where they exist when Mayoreo is on', async () => {
    const calls = stubApi({ ...base, 'POST /api/sales': () => ({ status: 201, body: savedSale }) })

    renderApp('/ventas')
    await userEvent.click(await screen.findByRole('button', { name: /^Concha/ }))
    await userEvent.click(screen.getByRole('button', { name: /^Oreja/ }))
    await userEvent.click(screen.getAllByRole('button', { name: 'Cobrar' })[0])
    await userEvent.click(screen.getByRole('switch'))
    await userEvent.click(screen.getByRole('radio', { name: 'Transferencia' }))
    await userEvent.type(screen.getByLabelText('Referencia de transferencia (opcional)'), '4455')
    await userEvent.click(screen.getByRole('button', { name: 'Confirmar $22.50' }))

    expect(postedSale(calls)).toMatchObject({
      isWholesale: true,
      payments: [{ method: 'transfer', amount: '22.50', received: null, reference: '4455' }],
    })
  })

  it('splits a mixed payment into cash and transfer', async () => {
    const calls = stubApi({ ...base, 'POST /api/sales': () => ({ status: 201, body: savedSale }) })

    renderApp('/ventas')
    await userEvent.click(await screen.findByRole('tab', { name: 'Café' }))
    await userEvent.click(screen.getByRole('button', { name: /^Americano/ }))
    await userEvent.click(screen.getByRole('button', { name: /Agregar uno de Americano/ }))
    await userEvent.click(screen.getAllByRole('button', { name: 'Cobrar' })[0])
    await userEvent.click(screen.getByRole('radio', { name: 'Mixto' }))
    await userEvent.type(screen.getByLabelText('Parte en efectivo'), '20')
    expect(screen.getByText('$30.00')).toBeInTheDocument()
    await userEvent.click(screen.getByRole('button', { name: 'Confirmar $50.00' }))

    expect(postedSale(calls).payments).toEqual([
      { method: 'cash', amount: '20.00', received: null, reference: null },
      { method: 'transfer', amount: '30.00', received: null, reference: null },
    ])
  })

  it('needs a reason for a discount', async () => {
    const calls = stubApi({ ...base, 'POST /api/sales': () => ({ status: 201, body: savedSale }) })

    renderApp('/ventas')
    await userEvent.click(await screen.findByRole('button', { name: /^Concha/ }))
    await userEvent.click(screen.getAllByRole('button', { name: 'Cobrar' })[0])
    await userEvent.click(screen.getByRole('button', { name: 'Agregar descuento' }))
    await userEvent.type(screen.getByLabelText('Descuento'), '4')
    expect(screen.getByText('Escribe el motivo del descuento.')).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Confirmar $10.00' })).toBeDisabled()
    await userEvent.type(screen.getByLabelText('Motivo'), 'Pan del día anterior')
    await userEvent.click(screen.getByRole('button', { name: 'Confirmar $10.00' }))

    expect(postedSale(calls)).toMatchObject({ discount: '4.00', discountReason: 'Pan del día anterior' })
  })

  it('saves the sale once on a double tap and retries with the same key', async () => {
    let release: (r: { status: number; body?: unknown }) => void = () => {}
    let attempt = 0
    const calls = stubApi({
      ...base,
      'POST /api/sales': () => {
        attempt += 1
        return attempt === 1 ? { status: 500, body: {} } : new Promise((resolve) => { release = resolve })
      },
    })

    renderApp('/ventas')
    await userEvent.click(await screen.findByRole('button', { name: /^Concha/ }))
    await userEvent.click(screen.getAllByRole('button', { name: 'Cobrar' })[0])
    await userEvent.click(screen.getByRole('button', { name: 'Confirmar $14.00' }))
    expect(await screen.findByRole('alert')).toHaveTextContent('Algo salió mal')
    const confirm = screen.getByRole('button', { name: 'Confirmar $14.00' })
    await userEvent.dblClick(confirm)
    release({ status: 201, body: savedSale })

    const posts = calls.filter((c) => c.key === 'POST /api/sales')
    expect(posts).toHaveLength(2)
    expect(JSON.parse(posts[1].init.body as string).idempotencyKey).toBe(JSON.parse(posts[0].init.body as string).idempotencyKey)
    expect(await screen.findByRole('region', { name: 'Venta registrada' })).toHaveTextContent('V-000001')
  })

  it('lists the sales of the register, cancelled ones struck through', async () => {
    stubApi({
      ...base,
      'GET /api/sales': () => ({
        status: 200,
        body: [
          { id: 's2', folio: 'V-000002', soldAt: '2026-11-16T16:00:00Z', businessDate: businessToday(), isWholesale: true, total: '120',
            status: 'confirmed', pieces: 10, methods: ['cash', 'transfer'], createdByName: 'Luis' },
          { id: 's1', folio: 'V-000001', soldAt: '2026-11-16T15:00:00Z', businessDate: businessToday(), isWholesale: false, total: '14',
            status: 'cancelled', pieces: 1, methods: ['cash'], createdByName: 'Luis' },
        ],
      }),
    })

    renderApp('/ventas/hoy')

    // The cashier gets no day total before the blind count (D21).
    expect(await screen.findByText(/1 venta/)).not.toHaveTextContent('$')
    expect(screen.getByText('$120.00')).toBeInTheDocument()
    expect(screen.getByText('Efectivo + Transferencia', { exact: false })).toBeInTheDocument()
    expect(screen.getByText('Mayoreo')).toBeInTheDocument()
    expect(screen.getByText('Cancelada')).toBeInTheDocument()
  })

  it('shows the pieces left of products that track stock and only warns when selling past them', async () => {
    stubApi({
      ...base,
      'GET /api/products': () => ({
        status: 200,
        body: [{ ...concha, tracksStock: true, currentStock: 1 }, { ...oreja, tracksStock: true, currentStock: 0 }, coffee],
      }),
    })

    renderApp('/ventas')
    const conchaCard = (await screen.findByText('Concha')).closest('button')!
    expect(within(conchaCard).getByText('quedan 1')).not.toHaveClass('bg-amber-100')
    expect(within(screen.getByText('Oreja').closest('button')!).getByText('quedan 0')).toHaveClass('bg-amber-100')

    await userEvent.click(conchaCard)
    expect(within(conchaCard).getByText('quedan 0')).toHaveClass('bg-amber-100')
    expect(screen.queryByText(/se vende igual/)).not.toBeInTheDocument()

    await userEvent.click(conchaCard)
    const ticket = within(screen.getByRole('complementary', { name: 'Ticket' }))
    expect(ticket.getByText('Solo hay 1 registradas; se vende igual.')).toBeInTheDocument()
    expect(within(conchaCard).getByText('quedan -1')).toBeInTheDocument()
    expect(screen.getAllByRole('button', { name: 'Cobrar' })[0]).toBeEnabled()
    await userEvent.click(screen.getByRole('tab', { name: 'Café' }))
    expect(screen.getByText('Americano').closest('button')!.textContent).not.toMatch(/quedan/)
  })

  // jsdom applies no CSS, so this pins the classes: a "hidden" on the button itself loses to its inline-flex.
  it('shows one Cobrar per screen size: the ticket one only on desktop, the bar one only on mobile', async () => {
    stubApi(base)

    renderApp('/ventas')
    await screen.findByText('Concha')

    const [desktop, mobile] = screen.getAllByRole('button', { name: 'Cobrar' })
    expect(desktop.closest('[data-testid="desktop-checkout"]')).toHaveClass('hidden', 'md:block')
    expect(desktop).not.toHaveClass('hidden')
    expect(mobile.closest('.md\\:hidden')).not.toBeNull()
  })
})
