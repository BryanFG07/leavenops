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
  await userEvent.click(await screen.findByRole('button', { name: 'Costal 25 kg Selecta' }))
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
    await userEvent.click(screen.getByRole('button', { name: 'Guardar compra' }))

    expect(await screen.findByText('Debe ser mayor que cero.')).toBeInTheDocument()
    expect(screen.getByText('Este campo es obligatorio.')).toBeInTheDocument()
    expect(screen.getByRole('alert')).toHaveTextContent('Revisa los campos marcados.')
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
  })
})
