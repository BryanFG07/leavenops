import { cleanup, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it } from 'vitest'
import { adminUser, flour, sesame, supplier, units } from '../test/fixtures'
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
      minStock: null,
      notes: '',
    })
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
