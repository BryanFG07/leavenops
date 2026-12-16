import { cleanup, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { adminUser, flour, flourSack, sesame, supplier, units } from '../test/fixtures'
import { renderApp, stubApi } from '../test/renderApp'

beforeEach(() => localStorage.clear())
afterEach(cleanup)

const savedPurchase = {
  id: 'pur-1',
  number: 7,
  folio: 'C-000007',
  purchasedOn: '2026-11-02',
  supplierId: 'sup-1',
  supplierName: 'Proveedor A',
  paymentMethod: 'cash',
  total: '800',
  status: 'confirmed',
  notes: null,
  createdAt: '2026-11-02T15:00:00Z',
  createdByName: 'Ana',
  cancelledAt: null,
  cancelledByName: null,
  cancelReason: null,
  items: [{
    id: 'item-1', lineNumber: 1, ingredientId: 'ing-flour', ingredientName: 'Harina de trigo', baseUnitCode: 'kg',
    packageId: 'pkg-sack', brand: 'Selecta', packageName: 'Costal', packageSize: '25', unitId: 'u-kg', unitCode: 'kg',
    isBulk: false, packageCount: '2', amount: '800', baseQuantity: '50', unitCost: '16', packagePrice: '400',
  }],
}

const catalog = {
  'GET /api/auth/me': () => ({ status: 200, body: adminUser }),
  'GET /api/units': () => ({ status: 200, body: units }),
  'GET /api/ingredients': () => ({ status: 200, body: [flour, sesame] }),
  'GET /api/suppliers': () => ({ status: 200, body: [supplier] }),
  'GET /api/packages?ingredientId=ing-flour&active=true': () => ({ status: 200, body: [flourSack] }),
  'GET /api/packages?ingredientId=ing-sesame&active=true': () => ({ status: 200, body: [] }),
}

async function addFlourWithSack() {
  await userEvent.type(await screen.findByLabelText('Ingrediente'), 'har')
  await userEvent.click(screen.getByRole('button', { name: 'Harina de trigo' }))
  await userEvent.click(await screen.findByRole('button', { name: 'Costal · 25 kg · Selecta' }))
}

describe('new purchase', () => {
  it('fills size, unit and brand when a saved package is selected', async () => {
    stubApi(catalog)

    renderApp('/compras/nueva')
    await addFlourWithSack()

    expect(screen.getByLabelText('Contenido')).toHaveValue('25')
    expect(screen.getByLabelText('Marca (opcional)')).toHaveValue('Selecta')
    expect(screen.getByLabelText('Presentación')).toHaveValue('Costal')
    expect((screen.getByLabelText('Unidad') as HTMLSelectElement).value).toBe('u-kg')
  })

  it('shows instant line figures and the total of the lines', async () => {
    stubApi(catalog)

    renderApp('/compras/nueva')
    await addFlourWithSack()
    await userEvent.type(screen.getByLabelText('Cuántos'), '2')
    await userEvent.type(screen.getByLabelText('Importe del ticket'), '800')

    await userEvent.click(screen.getByRole('button', { name: '+ Agregar producto' }))
    const second = screen.getByRole('group', { name: 'Producto 2' })
    await userEvent.type(within(second).getByLabelText('Ingrediente'), 'ajon')
    await userEvent.click(within(second).getByRole('button', { name: 'Ajonjolí' }))
    await userEvent.click(within(second).getByLabelText('A granel (capturas el peso)'))
    await userEvent.type(within(second).getByLabelText('Cantidad'), '2.5')
    await userEvent.type(within(second).getByLabelText('Importe del ticket'), '125')

    expect(screen.getByTestId('line-0-figures')).toHaveTextContent('50 kg · $16.00/kg · $400.00 c/u')
    expect(screen.getByTestId('line-1-figures')).toHaveTextContent('2.5 kg · $50.00/kg')
    expect(screen.getByTestId('purchase-summary')).toHaveTextContent('2 productos · $925.00')
  })

  it('saves with an idempotency key and opens the purchase', async () => {
    const calls = stubApi({
      ...catalog,
      'POST /api/purchases': () => ({ status: 201, body: savedPurchase }),
      'GET /api/purchases/pur-1': () => ({ status: 200, body: savedPurchase }),
    })

    renderApp('/compras/nueva')
    await addFlourWithSack()
    await userEvent.selectOptions(screen.getByLabelText('Proveedor'), 'sup-1')
    await userEvent.type(screen.getByLabelText('Cuántos'), '2')
    await userEvent.type(screen.getByLabelText('Importe del ticket'), '800')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar compra' }))

    expect(await screen.findByRole('heading', { name: /Compra C-000007/ })).toBeInTheDocument()
    const body = JSON.parse(calls.find((c) => c.key === 'POST /api/purchases')!.init.body as string)
    expect(body.idempotencyKey).toMatch(/^[0-9a-f-]{36}$/)
    expect(body.supplierId).toBe('sup-1')
    expect(body.items).toEqual([{
      ingredientId: 'ing-flour', packageId: 'pkg-sack', packageName: 'Costal', brand: 'Selecta', packageSize: '25',
      unitId: 'u-kg', isBulk: false, packageCount: '2', amount: '800',
    }])
    expect(localStorage.getItem('leavenops.purchaseDraft.v1')).toBeNull()
    expect(localStorage.getItem('leavenops.lastSupplierId')).toBe('sup-1')
  })

  it('shows field errors returned by the API under the line', async () => {
    stubApi({
      ...catalog,
      'POST /api/purchases': () => ({
        status: 400,
        body: { errors: { 'items[0].amount': ['must_be_positive'], supplierId: ['required'] } },
      }),
    })

    renderApp('/compras/nueva')
    await addFlourWithSack()
    await userEvent.selectOptions(screen.getByLabelText('Proveedor'), 'sup-1')
    await userEvent.type(screen.getByLabelText('Cuántos'), '2')
    await userEvent.type(screen.getByLabelText('Importe del ticket'), '800')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar compra' }))

    expect(await screen.findByText('Debe ser mayor que cero.')).toBeInTheDocument()
    expect(screen.getByText('Este campo es obligatorio.')).toBeInTheDocument()
    expect(screen.getByRole('alert')).toHaveTextContent('Revisa los campos marcados.')
  })

  it('blocks a purchase without supplier, sends decimal commas as points, and a new key after an edit', async () => {
    let attempts = 0
    const calls = stubApi({
      ...catalog,
      'POST /api/purchases': () => {
        attempts += 1
        return attempts === 1
          ? { status: 400, body: { errors: { 'items[0].amount': ['too_large'] } } }
          : { status: 201, body: savedPurchase }
      },
      'GET /api/purchases/pur-1': () => ({ status: 200, body: savedPurchase }),
    })

    renderApp('/compras/nueva')
    await userEvent.type(await screen.findByLabelText('Ingrediente'), 'ajon')
    await userEvent.click(screen.getByRole('button', { name: 'Ajonjolí' }))
    await userEvent.click(screen.getByLabelText('A granel (capturas el peso)'))
    await userEvent.type(screen.getByLabelText('Cantidad'), '2,5')
    await userEvent.type(screen.getByLabelText('Importe del ticket'), '125')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar compra' }))
    expect(await screen.findByText('Este campo es obligatorio.')).toBeInTheDocument()
    expect(calls.some((c) => c.key === 'POST /api/purchases')).toBe(false)
    await userEvent.selectOptions(screen.getByLabelText(/^Proveedor/), 'sup-1')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar compra' }))
    await screen.findByText('El valor es demasiado grande.')
    await userEvent.type(screen.getByLabelText('Importe del ticket'), '0')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar compra' }))
    await screen.findByRole('heading', { name: /Compra C-000007/ })

    const [first, second] = calls.filter((c) => c.key === 'POST /api/purchases').map((c) => JSON.parse(c.init.body as string))
    expect(first.supplierId).toBe('sup-1')
    expect(first.items[0]).toMatchObject({ packageCount: '2.5', amount: '125', packageSize: '1', isBulk: true })
    expect(second.supplierId).toBe('sup-1')
    expect(second.idempotencyKey).not.toBe(first.idempotencyKey)
  })

  it('does not save presentations again when the API returns an earlier purchase', async () => {
    const calls = stubApi({
      ...catalog,
      'POST /api/purchases': () => ({ status: 200, body: savedPurchase }),
      'GET /api/purchases/pur-1': () => ({ status: 200, body: savedPurchase }),
    })

    renderApp('/compras/nueva')
    await userEvent.type(await screen.findByLabelText('Ingrediente'), 'ajon')
    await userEvent.click(screen.getByRole('button', { name: 'Ajonjolí' }))
    await userEvent.type(screen.getByLabelText('Presentación'), 'Bolsa')
    await userEvent.type(screen.getByLabelText('Contenido'), '1')
    await userEvent.click(screen.getByLabelText('Guardar esta presentación para la próxima'))
    await userEvent.selectOptions(screen.getByLabelText('Proveedor'), 'sup-1')
    await userEvent.type(screen.getByLabelText('Cuántos'), '2')
    await userEvent.type(screen.getByLabelText('Importe del ticket'), '800')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar compra' }))
    await screen.findByRole('heading', { name: /Compra C-000007/ })

    expect(calls.some((c) => c.key === 'POST /api/packages')).toBe(false)
  })

  it('offers to resume an unfinished purchase', async () => {
    stubApi(catalog)
    localStorage.setItem('leavenops.purchaseDraft.v1', JSON.stringify({
      idempotencyKey: 'k', purchasedOn: '2026-11-01', supplierId: '', paymentMethod: 'cash', notes: 'pendiente',
      lines: [{ key: 'l1', ingredientId: 'ing-flour', packageId: null, packageName: 'Bulto', brand: '', packageSize: '25',
        unitId: 'u-kg', isBulk: false, packageCount: '1', amount: '', savePackage: false }],
    }))

    renderApp('/compras/nueva')
    await userEvent.click(await screen.findByRole('button', { name: 'Continuar' }))

    expect(screen.getByLabelText('Presentación')).toHaveValue('Bulto')
    expect(screen.getByLabelText('Notas (opcional)')).toHaveValue('pendiente')
  })
})

describe('warnings', () => {
  it('asks for confirmation and resends with the same idempotency key', async () => {
    let attempts = 0
    const calls = stubApi({
      ...catalog,
      'POST /api/purchases': () => {
        attempts += 1
        return attempts === 1
          ? {
              status: 409,
              body: {
                error: 'confirmation_required',
                warnings: [{ code: 'price_change', lineNumber: 1, ingredientId: 'ing-flour', previousUnitCost: '16',
                  unitCost: '160', purchaseId: null, folio: null }],
              },
            }
          : { status: 201, body: savedPurchase }
      },
      'GET /api/purchases/pur-1': () => ({ status: 200, body: savedPurchase }),
    })

    renderApp('/compras/nueva')
    await addFlourWithSack()
    await userEvent.selectOptions(screen.getByLabelText('Proveedor'), 'sup-1')
    await userEvent.type(screen.getByLabelText('Cuántos'), '2')
    await userEvent.type(screen.getByLabelText('Importe del ticket'), '8000')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar compra' }))

    const dialog = await screen.findByRole('alertdialog')
    expect(dialog).toHaveTextContent('Harina de trigo (producto 1): ¿seguro? Ahora cuesta $160.00/kg y la última vez costó $16.00/kg.')
    expect(screen.queryByRole('heading', { name: /Compra C-000007/ })).not.toBeInTheDocument()

    await userEvent.click(within(dialog).getByRole('button', { name: 'Guardar de todos modos' }))

    expect(await screen.findByRole('heading', { name: /Compra C-000007/ })).toBeInTheDocument()
    const posts = calls.filter((c) => c.key === 'POST /api/purchases').map((c) => JSON.parse(c.init.body as string))
    expect(posts.map((p) => p.acknowledgeWarnings)).toEqual([false, true])
    expect(posts[1].idempotencyKey).toBe(posts[0].idempotencyKey)
  })

  it('lets the user go back and review instead of saving', async () => {
    const calls = stubApi({
      ...catalog,
      'POST /api/purchases': () => ({
        status: 409,
        body: { error: 'confirmation_required', warnings: [{ code: 'possible_duplicate', lineNumber: null, ingredientId: null,
          previousUnitCost: null, unitCost: null, purchaseId: 'pur-0', folio: 'C-000006' }] },
      }),
    })

    renderApp('/compras/nueva')
    await addFlourWithSack()
    await userEvent.selectOptions(screen.getByLabelText('Proveedor'), 'sup-1')
    await userEvent.type(screen.getByLabelText('Cuántos'), '2')
    await userEvent.type(screen.getByLabelText('Importe del ticket'), '800')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar compra' }))
    const dialog = await screen.findByRole('alertdialog')
    expect(dialog).toHaveTextContent('Ya existe la compra C-000006')
    await userEvent.click(within(dialog).getByRole('button', { name: 'Revisar' }))

    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument()
    expect(calls.filter((c) => c.key === 'POST /api/purchases')).toHaveLength(1)
  })
})

describe('purchase detail', () => {
  it('cancels a purchase with a reason after confirming', async () => {
    const calls = stubApi({
      ...catalog,
      'GET /api/purchases/pur-1': () => ({ status: 200, body: savedPurchase }),
      'POST /api/purchases/pur-1/cancel': () => ({
        status: 200,
        body: { ...savedPurchase, status: 'cancelled', cancelReason: 'Importe mal capturado', cancelledByName: 'Ana',
          cancelledAt: '2026-11-03T15:00:00Z' },
      }),
    })

    renderApp('/compras/pur-1')
    await userEvent.click(await screen.findByRole('button', { name: 'Cancelar compra' }))
    await userEvent.type(screen.getByLabelText('Motivo'), 'Importe mal capturado')
    const submit = screen.getAllByRole('button', { name: 'Cancelar compra' }).at(-1)!
    await userEvent.click(submit)
    expect(calls.some((c) => c.key === 'POST /api/purchases/pur-1/cancel')).toBe(false)
    await userEvent.click(screen.getByRole('button', { name: 'Sí, cancelar C-000007' }))

    expect(await screen.findByText('Cancelada', { selector: 'span' })).toBeInTheDocument()
    expect(screen.getByText(/Importe mal capturado/)).toBeInTheDocument()
    const cancel = calls.find((c) => c.key === 'POST /api/purchases/pur-1/cancel')!
    expect(JSON.parse(cancel.init.body as string)).toEqual({ reason: 'Importe mal capturado' })
  })
})

describe('price history', () => {
  it('lists every purchase of the ingredient with its unit cost', async () => {
    stubApi({
      ...catalog,
      'GET /api/ingredients/ing-flour': () => ({ status: 200, body: flour }),
      'GET /api/ingredients/ing-flour/price-history': () => ({
        status: 200,
        body: [
          { purchaseId: 'pur-2', folio: 'C-000008', purchasedOn: '2026-11-02', supplierName: 'Proveedor B', brand: 'Molino A',
            packageName: 'Costal', packageSize: '25', unitCode: 'kg', isBulk: false, packageCount: '1', amount: '390',
            baseQuantity: '25', unitCost: '15.6' },
          { purchaseId: 'pur-1', folio: 'C-000007', purchasedOn: '2026-10-15', supplierName: 'Proveedor A', brand: 'Selecta',
            packageName: 'Costal', packageSize: '25', unitCode: 'kg', isBulk: false, packageCount: '2', amount: '800',
            baseQuantity: '50', unitCost: '16' },
        ],
      }),
    })

    renderApp('/compras/ingredientes/ing-flour')

    const rows = await screen.findAllByRole('row')
    expect(rows[1]).toHaveTextContent('Proveedor B')
    expect(rows[1]).toHaveTextContent('Costal 25 kg · Molino A')
    expect(rows[1]).toHaveTextContent('$15.60')
    expect(rows[2]).toHaveTextContent('$16.00')
    expect(screen.getByRole('img', { name: 'Costo por kg: de $15.60 a $16.00' })).toBeInTheDocument()
  })
})

describe('purchase list', () => {
  it('shows the period total and each purchase', async () => {
    stubApi({
      ...catalog,
      'GET /api/purchases?*': () => ({
        status: 200,
        body: {
          items: [
            { id: 'pur-1', number: 7, folio: 'C-000007', purchasedOn: '2026-11-02', supplierId: 'sup-1',
              supplierName: 'Proveedor A', paymentMethod: 'transfer', total: '800', status: 'confirmed', itemCount: 1 },
          ],
          page: 1, pageSize: 20, totalCount: 1, periodTotal: '800',
        },
      }),
    })

    renderApp('/compras')

    const card = await screen.findByRole('link', { name: /Proveedor A/ })
    expect(card).toHaveAttribute('href', '/compras/pur-1')
    expect(within(card).getByText('Transferencia')).toBeInTheDocument()
    expect(within(card).getByText(/C-000007/)).toBeInTheDocument()
    expect(screen.getByTestId('period-total')).toHaveTextContent('$800.00')
    expect(screen.getByText('1 compra')).toBeInTheDocument()
  })
})
