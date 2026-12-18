import { cleanup, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it } from 'vitest'
import { adminUser, flour, units } from '../test/fixtures'
import { renderApp, stubApi } from '../test/renderApp'

afterEach(cleanup)

// Example data only, not a real recipe of the business.
const sweet = { id: 'cat-sweet', name: 'Pan dulce', sortOrder: 1, isActive: true }
const concha = {
  id: 'prd-concha', name: 'Concha', categoryId: 'cat-sweet', categoryName: 'Pan dulce',
  price: '14', wholesalePrice: '12', sortOrder: 1, isActive: true, tracksStock: true, currentStock: 0,
}
const milk = { ...flour, id: 'ing-milk', name: 'Leche', baseUnitId: 'u-l', baseUnitCode: 'l' }
const recipe = {
  id: 'rec-1', productId: 'prd-concha', productName: 'Concha', version: 1, yieldPieces: 80, notes: null, isCurrent: true,
  isUsed: false, createdAt: '2026-12-17T15:00:00Z', createdByName: 'Admin', price: '14', wholesalePrice: '12',
  batchCost: '145', pieceCost: '1.8125', isComplete: true, margin: '0.8705', wholesaleMargin: '0.849',
  items: [
    { ingredientId: 'ing-flour', ingredientName: 'Harina de trigo', quantity: '5000', unitId: 'u-g', unitCode: 'g',
      baseQuantity: '5', baseUnitCode: 'kg', unitCost: '20', cost: '100', isStockable: true },
    { ingredientId: 'ing-milk', ingredientName: 'Leche', quantity: '500', unitId: 'u-ml', unitCode: 'ml',
      baseQuantity: '0.5', baseUnitCode: 'l', unitCost: null, cost: null, isStockable: true },
  ],
}
const base = {
  'GET /api/auth/me': () => ({ status: 200, body: adminUser }),
  'GET /api/product-categories': () => ({ status: 200, body: [sweet] }),
  'GET /api/products': () => ({ status: 200, body: [concha] }),
  'GET /api/ingredients': () => ({ status: 200, body: [flour, milk] }),
  'GET /api/units': () => ({ status: 200, body: units }),
  'GET /api/products/prd-concha/recipe/versions': () => ({ status: 200, body: [] }),
}

describe('recipes', () => {
  it('shows cost per batch and piece, both margins and each ingredient cost', async () => {
    stubApi({ ...base, 'GET /api/products/prd-concha/recipe': () => ({ status: 200, body: recipe }) })

    renderApp('/ventas/productos/prd-concha/receta')

    expect(await screen.findByText('Costo por tanda (80 pzas)')).toBeInTheDocument()
    expect(screen.getByText('$145.00')).toBeInTheDocument()
    expect(screen.getByText('$1.81')).toBeInTheDocument()
    expect(screen.getByText('87.1 %')).toBeInTheDocument()
    expect(screen.getByText('84.9 %')).toBeInTheDocument()
    const milkRow = screen.getByText('Leche').closest('tr')!
    expect(within(milkRow).getByText('Sin costo')).toBeInTheDocument()
  })

  it('says so when the recipe cannot be loaded', async () => {
    stubApi({ ...base, 'GET /api/products/prd-concha/recipe': () => ({ status: 500, body: {} }) })

    renderApp('/ventas/productos/prd-concha/receta')

    expect(await screen.findByText('No se pudo cargar la receta. Intenta de nuevo.')).toBeInTheDocument()
  })

  it('warns that the cost is incomplete and gives no margin', async () => {
    stubApi({
      ...base,
      'GET /api/products/prd-concha/recipe': () => ({ status: 200, body: { ...recipe, isComplete: false, margin: null, wholesaleMargin: null } }),
    })

    renderApp('/ventas/productos/prd-concha/receta')

    expect(await screen.findByText(/Costo incompleto/)).toBeInTheDocument()
    expect(screen.getAllByText('—')).toHaveLength(2)
  })

  it('captures a per-piece recipe as a batch of one, with units compatible with each ingredient', async () => {
    const calls = stubApi({
      ...base,
      'GET /api/products/prd-concha/recipe': () => ({ status: 204 }),
      'PUT /api/products/prd-concha/recipe': () => ({ status: 200, body: recipe }),
    })

    renderApp('/ventas/productos/prd-concha/receta')
    await userEvent.click(await screen.findByRole('button', { name: 'Agregar receta' }))
    await userEvent.click(screen.getByRole('button', { name: 'Por pieza' }))
    expect(screen.queryByLabelText('Piezas que rinde la tanda')).not.toBeInTheDocument()
    await userEvent.selectOptions(screen.getByLabelText('Ingrediente'), 'ing-milk')
    const unitOptions = within(screen.getByLabelText('Unidad')).getAllByRole('option').map((o) => o.textContent)
    expect(unitOptions).toEqual(['L', 'ml'])
    await userEvent.selectOptions(screen.getByLabelText('Unidad'), 'u-ml')
    await userEvent.type(screen.getByLabelText('Cantidad'), '25,5')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar receta' }))

    const body = JSON.parse(calls.find((c) => c.key === 'PUT /api/products/prd-concha/recipe')!.init.body as string)
    expect(body).toEqual({ yieldPieces: 1, notes: null, items: [{ ingredientId: 'ing-milk', quantity: '25.5', unitId: 'u-ml' }] })
  })

  it('captures a batch recipe with its yield and shows the server field errors per line', async () => {
    const calls = stubApi({
      ...base,
      'GET /api/products/prd-concha/recipe': () => ({ status: 204 }),
      'PUT /api/products/prd-concha/recipe': () => ({
        status: 400, body: { errors: { 'items[1].unitId': ['incompatible_unit'] } },
      }),
    })

    renderApp('/ventas/productos/prd-concha/receta')
    await userEvent.click(await screen.findByRole('button', { name: 'Agregar receta' }))
    await userEvent.type(screen.getByLabelText('Piezas que rinde la tanda'), '80')
    await userEvent.selectOptions(screen.getByLabelText('Ingrediente'), 'ing-flour')
    await userEvent.type(screen.getByLabelText('Cantidad'), '5')
    await userEvent.click(screen.getByRole('button', { name: '+ Ingrediente' }))
    const second = screen.getAllByTestId('recipe-line')[1]
    await userEvent.selectOptions(within(second).getByLabelText('Ingrediente'), 'ing-milk')
    await userEvent.type(within(second).getByLabelText('Cantidad'), '0.5')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar receta' }))

    const body = JSON.parse(calls.find((c) => c.key === 'PUT /api/products/prd-concha/recipe')!.init.body as string)
    expect(body.yieldPieces).toBe(80)
    expect(body.items).toEqual([
      { ingredientId: 'ing-flour', quantity: '5', unitId: 'u-kg' },
      { ingredientId: 'ing-milk', quantity: '0.5', unitId: 'u-l' },
    ])
    expect(await within(second).findByText('Esa unidad no corresponde al ingrediente.')).toBeInTheDocument()
  })

  it('tells that saving a used recipe creates a new version', async () => {
    stubApi({ ...base, 'GET /api/products/prd-concha/recipe': () => ({ status: 200, body: { ...recipe, isUsed: true } }) })

    renderApp('/ventas/productos/prd-concha/receta')
    await userEvent.click(await screen.findByRole('button', { name: 'Editar receta' }))

    expect(screen.getByText(/al guardar se crea la versión 2/)).toBeInTheDocument()
    expect(screen.getByLabelText('Piezas que rinde la tanda')).toHaveValue('80')
  })

  it('shows the cost per piece and margin in the products list', async () => {
    stubApi({
      ...base,
      'GET /api/recipes/costs': () => ({
        status: 200,
        body: [{ productId: 'prd-concha', version: 1, yieldPieces: 80, pieceCost: '1.8125', isComplete: true, margin: '0.8705', wholesaleMargin: null }],
      }),
    })

    renderApp('/ventas/productos')

    expect(await screen.findByTestId('recipe-cost')).toHaveTextContent('Costo $1.81/pza · margen 87.1 %')
  })
})
