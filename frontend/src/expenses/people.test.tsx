import { cleanup, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { adminUser } from '../test/fixtures'
import { renderApp, stubApi } from '../test/renderApp'

afterEach(() => {
  cleanup()
  vi.restoreAllMocks()
})

const baker = { id: 'per-1', name: 'Panadero', dailyRate: '500', notes: null, isActive: true }
const base = {
  'GET /api/auth/me': () => ({ status: 200, body: adminUser }),
  'GET /api/people': () => ({ status: 200, body: [baker] }),
}

function body(calls: { key: string; init: RequestInit }[], key: string) {
  return JSON.parse(calls.find((c) => c.key === key)!.init.body as string)
}

describe('people', () => {
  it('lists people with their daily pay', async () => {
    stubApi(base)

    renderApp('/gastos/personas')

    expect(await screen.findByText('Panadero')).toBeInTheDocument()
    expect(screen.getByText('Pago diario $500.00')).toBeInTheDocument()
  })

  it('adds a person with an optional daily pay and notes', async () => {
    const calls = stubApi({ ...base, 'POST /api/people': () => ({ status: 201, body: { ...baker, id: 'per-2', name: 'Ayudante' } }) })

    renderApp('/gastos/personas')
    await userEvent.click(await screen.findByRole('button', { name: '+ Persona' }))
    await userEvent.type(screen.getByLabelText('Nombre'), 'Ayudante')
    await userEvent.type(screen.getByLabelText('Notas (opcional)'), 'Fines de semana')
    await userEvent.click(screen.getByRole('button', { name: 'Agregar persona' }))

    expect(body(calls, 'POST /api/people')).toEqual({ name: 'Ayudante', dailyRate: null, notes: 'Fines de semana' })
  })

  it('shows a repeated name and requires the name', async () => {
    const calls = stubApi({
      ...base,
      'POST /api/people': () => ({ status: 409, body: { error: 'name_taken' } }),
    })

    renderApp('/gastos/personas')
    await userEvent.click(await screen.findByRole('button', { name: '+ Persona' }))
    expect(screen.getByLabelText('Nombre')).toBeRequired()
    await userEvent.type(screen.getByLabelText('Nombre'), ' panadero ')
    await userEvent.click(screen.getByRole('button', { name: 'Agregar persona' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Ya existe un registro con ese nombre.')
    expect(calls.filter((c) => c.key === 'POST /api/people')).toHaveLength(1)
  })

  it('deactivates a person instead of deleting', async () => {
    const calls = stubApi({ ...base, 'PATCH /api/people/per-1/active': () => ({ status: 200, body: { ...baker, isActive: false } }) })

    renderApp('/gastos/personas')
    await userEvent.click(await screen.findByRole('button', { name: 'Desactivar' }))

    expect(body(calls, 'PATCH /api/people/per-1/active')).toEqual({ isActive: false })
  })
})
