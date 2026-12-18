import { cleanup, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it } from 'vitest'
import { adminUser } from '../test/fixtures'
import { renderApp, stubApi } from '../test/renderApp'

afterEach(cleanup)

const sweet = { id: 'cat-sweet', name: 'Pan dulce', sortOrder: 1, isActive: true }
const concha = {
  id: 'prd-concha', name: 'Concha', categoryId: 'cat-sweet', categoryName: 'Pan dulce',
  price: '14', wholesalePrice: '12', sortOrder: 1, isActive: true,
}
const oreja = { ...concha, id: 'prd-oreja', name: 'Oreja', wholesalePrice: null }
const base = {
  'GET /api/auth/me': () => ({ status: 200, body: adminUser }),
  'GET /api/product-categories': () => ({ status: 200, body: [sweet] }),
  'GET /api/products': () => ({ status: 200, body: [concha, oreja] }),
}

describe('products', () => {
  it('lists products by category with regular and wholesale prices', async () => {
    stubApi(base)

    renderApp('/ventas/productos')

    const row = (await screen.findByText('Concha')).closest('button')!
    expect(within(row).getByText('$14.00')).toBeInTheDocument()
    expect(within(row).getByText('Mayoreo $12.00')).toBeInTheDocument()
    expect(within(screen.getByText('Oreja').closest('button')!).getByText('Sin mayoreo')).toBeInTheDocument()
  })

  it('filters products by name', async () => {
    stubApi(base)

    renderApp('/ventas/productos')
    await screen.findByText('Concha')
    await userEvent.type(screen.getByLabelText('Buscar producto'), 'ore')
    expect(screen.getByText('Oreja')).toBeInTheDocument()
    expect(screen.queryByText('Concha')).not.toBeInTheDocument()

    await userEvent.type(screen.getByLabelText('Buscar producto'), 'zz')
    expect(screen.getByText('Sin resultados')).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Pan dulce' })).not.toBeInTheDocument()
  })

  it('creates a product with an optional wholesale price, accepting a decimal comma', async () => {
    const calls = stubApi({ ...base, 'POST /api/products': () => ({ status: 201, body: concha }) })

    renderApp('/ventas/productos')
    await userEvent.click(await screen.findByRole('button', { name: '+ Producto' }))
    await userEvent.type(screen.getByLabelText('Nombre'), 'Cuernito')
    await userEvent.type(screen.getByLabelText('Precio'), '15,5')
    await userEvent.click(screen.getByRole('button', { name: 'Agregar producto' }))

    const body = JSON.parse(calls.find((c) => c.key === 'POST /api/products')!.init.body as string)
    expect(body).toEqual({ name: 'Cuernito', categoryId: 'cat-sweet', price: '15.5', wholesalePrice: null })
  })

  it('changes the wholesale price of a product', async () => {
    const calls = stubApi({
      ...base,
      'GET /api/products/prd-concha/price-history': () => ({ status: 200, body: [] }),
      'POST /api/products/prd-concha/price': () => ({ status: 200, body: concha }),
    })

    renderApp('/ventas/productos')
    await userEvent.click((await screen.findByText('Concha')).closest('button')!)
    await userEvent.type(screen.getByLabelText('Precio de mayoreo (hoy $12.00)'), '11')
    const wholesaleForm = screen.getByLabelText('Precio de mayoreo (hoy $12.00)').closest('form')!
    await userEvent.click(within(wholesaleForm).getByRole('button', { name: 'Cambiar' }))

    const body = JSON.parse(calls.find((c) => c.key === 'POST /api/products/prd-concha/price')!.init.body as string)
    expect(body).toEqual({ type: 'wholesale', price: '11' })
  })

  it('refreshes the recipe cost and margin after a price change', async () => {
    let margin = '0.8705'
    stubApi({
      ...base,
      'GET /api/recipes/costs': () => ({ status: 200, body: [{ productId: 'prd-concha', pieceCost: '1.8125', isComplete: true, margin, wholesaleMargin: null }] }),
      'GET /api/products/prd-concha/price-history': () => ({ status: 200, body: [] }),
      'POST /api/products/prd-concha/price': () => { margin = '0.9094'; return { status: 200, body: concha } },
    })

    renderApp('/ventas/productos')
    expect(await screen.findByText(/margen 87\.1 %/)).toBeInTheDocument()
    await userEvent.click(screen.getByText('Concha').closest('button')!)
    await userEvent.type(screen.getByLabelText('Precio de mayoreo (hoy $12.00)'), '20')
    const wholesaleForm = screen.getByLabelText('Precio de mayoreo (hoy $12.00)').closest('form')!
    await userEvent.click(within(wholesaleForm).getByRole('button', { name: 'Cambiar' }))

    expect(await screen.findByText(/margen 90\.9 %/)).toBeInTheDocument()
  })

  it('applies one price to a whole category', async () => {
    const calls = stubApi({
      ...base,
      'POST /api/product-categories/cat-sweet/price': () => ({ status: 200, body: { updatedProducts: 2 } }),
    })

    renderApp('/ventas/productos')
    await userEvent.click(await screen.findByRole('button', { name: 'Precio a toda la categoría' }))
    await userEvent.type(screen.getByLabelText('Nuevo precio para todos'), '15')
    await userEvent.click(screen.getByRole('button', { name: 'Aplicar a Pan dulce' }))

    const body = JSON.parse(calls.find((c) => c.key === 'POST /api/product-categories/cat-sweet/price')!.init.body as string)
    expect(body).toEqual({ type: 'retail', price: '15' })
  })

  it('turns on "Lleva existencia" for a product', async () => {
    const calls = stubApi({
      ...base,
      'GET /api/products/prd-concha/price-history': () => ({ status: 200, body: [] }),
      'PATCH /api/products/prd-concha/stock-tracking': () => ({ status: 200, body: { ...concha, tracksStock: true } }),
    })

    renderApp('/ventas/productos')
    await userEvent.click((await screen.findByText('Concha')).closest('button')!)
    const checkbox = screen.getByRole('checkbox', { name: /Lleva existencia/ })
    expect(checkbox).not.toBeChecked()
    await userEvent.click(checkbox)

    const body = JSON.parse(calls.find((c) => c.key === 'PATCH /api/products/prd-concha/stock-tracking')!.init.body as string)
    expect(body).toEqual({ tracksStock: true })
  })
})
