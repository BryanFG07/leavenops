import { cleanup, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it } from 'vitest'
import { adminUser, flour, flourSack, sesame, supplier, units } from '../test/fixtures'
import { renderApp, stubApi } from '../test/renderApp'

afterEach(cleanup)

const base = {
  'GET /api/auth/me': () => ({ status: 200, body: adminUser }),
  'GET /api/units': () => ({ status: 200, body: units }),
}

describe('ingredients', () => {
  it('lists ingredients with their last cost and searches ignoring accents', async () => {
    stubApi({ ...base, 'GET /api/ingredients': () => ({ status: 200, body: [sesame, flour] }) })

    renderApp('/compras/ingredientes')

    const flourRow = (await screen.findByText('Harina de trigo')).closest('a')!
    expect(within(flourRow).getByText('$16.00/kg')).toBeInTheDocument()
    expect(screen.getByText('Sin compras')).toBeInTheDocument()

    await userEvent.type(screen.getByLabelText('Buscar ingrediente'), 'ajonjoli')

    expect(screen.getByText('Ajonjolí')).toBeInTheDocument()
    expect(screen.queryByText('Harina de trigo')).not.toBeInTheDocument()
  })

  it('creates an ingredient with the chosen base unit', async () => {
    const calls = stubApi({
      ...base,
      'GET /api/ingredients': () => ({ status: 200, body: [] }),
      'POST /api/ingredients': () => ({ status: 201, body: { ...flour, id: 'new', name: 'Leche', baseUnitCode: 'l' } }),
    })

    renderApp('/compras/ingredientes')
    await userEvent.click(await screen.findByRole('button', { name: '+ Nuevo ingrediente' }))
    await userEvent.type(screen.getByLabelText('Nombre'), 'Leche')
    await userEvent.selectOptions(await screen.findByLabelText('Unidad base'), 'u-l')
    await userEvent.click(screen.getByRole('button', { name: 'Agregar ingrediente' }))

    const post = calls.find((c) => c.key === 'POST /api/ingredients')!
    expect(JSON.parse(post.init.body as string)).toEqual({
      name: 'Leche',
      category: 'ingredient',
      baseUnitId: 'u-l',
      isStockable: true,
      minStock: null,
      notes: '',
    })
  })

  it('marks an ingredient as not kept in stock, and explains why it cannot while it has stock', async () => {
    const calls = stubApi({
      ...base,
      'GET /api/ingredients/ing-flour': () => ({ status: 200, body: flour }),
      'GET /api/packages?*': () => ({ status: 200, body: [] }),
      'GET /api/ingredients/ing-flour/price-history': () => ({ status: 200, body: [] }),
      'PUT /api/ingredients/ing-flour': () => ({ status: 409, body: { error: 'has_stock' } }),
    })

    renderApp('/compras/ingredientes/ing-flour')
    await userEvent.click(await screen.findByRole('button', { name: 'Editar' }))
    const checkbox = screen.getByRole('checkbox', { name: /Lleva inventario/ })
    expect(checkbox).toBeChecked()
    await userEvent.click(checkbox)
    await userEvent.click(screen.getByRole('button', { name: 'Guardar cambios' }))

    const put = calls.find((c) => c.key === 'PUT /api/ingredients/ing-flour')!
    expect(JSON.parse(put.init.body as string).isStockable).toBe(false)
    expect(await screen.findByText('Tiene existencias: primero llévalas a cero con un conteo o ajuste.')).toBeInTheDocument()
  })

  it('adds a presentation and leaves the form clean, without errors', async () => {
    const saved = { ...flourSack, id: 'pkg-new', name: 'Bulto 25 kg', brand: 'Molino A' }
    let packages = [flourSack]
    const calls = stubApi({
      ...base,
      'GET /api/ingredients/ing-flour': () => ({ status: 200, body: flour }),
      'GET /api/packages?*': () => ({ status: 200, body: packages }),
      'GET /api/ingredients/ing-flour/price-history': () => ({ status: 200, body: [] }),
      'POST /api/packages': () => {
        packages = [flourSack, saved]
        return { status: 201, body: saved }
      },
    })

    renderApp('/compras/ingredientes/ing-flour')
    const name = await screen.findByLabelText('Nombre', { selector: '#package-name' })
    await userEvent.type(name, 'Bulto 25 kg')
    await userEvent.type(screen.getByLabelText('Marca (opcional)'), 'Molino A')
    await userEvent.type(screen.getByLabelText('Contenido'), '25')
    await userEvent.click(screen.getByRole('button', { name: '+ Agregar presentación' }))

    expect(JSON.parse(calls.find((c) => c.key === 'POST /api/packages')!.init.body as string))
      .toMatchObject({ ingredientId: 'ing-flour', name: 'Bulto 25 kg', brand: 'Molino A', size: '25' })
    // The size is not repeated when the name already says it.
    expect(await screen.findByText('Bulto 25 kg · Molino A')).toBeInTheDocument()
    expect(screen.getByText('Costal · 25 kg · Selecta')).toBeInTheDocument()
    expect(name).toHaveValue('')
    expect(screen.getByLabelText('Contenido')).toHaveValue('')
    expect(screen.queryByText('Este campo es obligatorio.')).not.toBeInTheDocument()
  })

  it('shows the Spanish message for a duplicate name', async () => {
    stubApi({
      ...base,
      'GET /api/ingredients': () => ({ status: 200, body: [] }),
      'POST /api/ingredients': () => ({ status: 409, body: { error: 'name_taken' } }),
    })

    renderApp('/compras/ingredientes')
    await userEvent.click(await screen.findByRole('button', { name: '+ Nuevo ingrediente' }))
    await userEvent.type(screen.getByLabelText('Nombre'), 'harina de trigo')
    await userEvent.click(screen.getByRole('button', { name: 'Agregar ingrediente' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Ya existe un registro con ese nombre.')
  })
})

describe('suppliers', () => {
  it('lists suppliers and edits one', async () => {
    const calls = stubApi({
      ...base,
      'GET /api/suppliers': () => ({ status: 200, body: [supplier] }),
      'PUT /api/suppliers/sup-1': () => ({ status: 200, body: { ...supplier, phone: '81 1111 2222' } }),
    })

    renderApp('/compras/proveedores')
    await userEvent.click(await screen.findByRole('button', { name: 'Editar' }))
    await userEvent.type(screen.getByLabelText('Teléfono (opcional)'), '81 1111 2222')
    await userEvent.click(screen.getByRole('button', { name: 'Guardar' }))

    const put = calls.find((c) => c.key === 'PUT /api/suppliers/sup-1')!
    expect(JSON.parse(put.init.body as string)).toMatchObject({ name: 'Proveedor A', phone: '81 1111 2222' })
  })
})
