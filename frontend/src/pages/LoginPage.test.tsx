import { cleanup, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it } from 'vitest'
import { renderApp, stubApi } from '../test/renderApp'

const admin = { id: '0192f3a1-7c4e-7b2a-9f1d-3e8c5a6b2d10', name: 'Ana', email: 'admin@leavenops.local', role: 'admin', isActive: true }
const cashier = { ...admin, id: '0192f3a1-7c4e-7b2a-9f1d-3e8c5a6b2d11', name: 'Cajero', role: 'cashier' }

afterEach(cleanup)

describe('login flow', () => {
  it('redirects anonymous users to the login page', async () => {
    stubApi({ 'GET /api/auth/me': () => ({ status: 401 }) })

    const router = renderApp('/')

    expect(await screen.findByRole('heading', { name: 'Iniciar sesión' })).toBeInTheDocument()
    expect(router.state.location.pathname).toBe('/login')
  })

  it('logs in and lands on the home page, sending the client header', async () => {
    let loggedIn = false
    const calls = stubApi({
      'GET /api/auth/me': () => (loggedIn ? { status: 200, body: admin } : { status: 401 }),
      'POST /api/auth/login': () => {
        loggedIn = true
        return { status: 200, body: admin }
      },
    })

    renderApp('/login')
    await userEvent.type(await screen.findByLabelText('Correo'), 'admin@leavenops.local')
    await userEvent.type(screen.getByLabelText('Contraseña'), 'secret123')
    await userEvent.click(screen.getByRole('button', { name: 'Entrar' }))

    expect(await screen.findByRole('heading', { name: 'Hola, Ana' })).toBeInTheDocument()
    const login = calls.find((c) => c.key === 'POST /api/auth/login')!
    expect((login.init.headers as Record<string, string>)['X-LeavenOps-Client']).toBe('web')
  })

  it('shows a Spanish message on wrong credentials', async () => {
    stubApi({
      'GET /api/auth/me': () => ({ status: 401 }),
      'POST /api/auth/login': () => ({ status: 401, body: { error: 'invalid_credentials' } }),
    })

    renderApp('/login')
    await userEvent.type(await screen.findByLabelText('Correo'), 'admin@leavenops.local')
    await userEvent.type(screen.getByLabelText('Contraseña'), 'wrong')
    await userEvent.click(screen.getByRole('button', { name: 'Entrar' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Correo o contraseña incorrectos.')
  })

  it('shows the configured business name in the logo and the page title', async () => {
    stubApi({
      'GET /api/auth/me': () => ({ status: 401 }),
      'GET /api/business': () => ({ status: 200, body: { name: 'Panadería Centro', timeZone: 'America/Monterrey', currency: 'MXN' } }),
    })

    renderApp('/login')

    expect(await screen.findByText('Centro')).toHaveClass('text-coffee-400')
    await waitFor(() => expect(document.title).toBe('Panadería Centro'))
  })

  it('keeps cashiers out of admin-only modules', async () => {
    stubApi({ 'GET /api/auth/me': () => ({ status: 200, body: cashier }) })

    const router = renderApp('/usuarios')

    await waitFor(() => expect(router.state.location.pathname).toBe('/'))
    expect(screen.queryAllByRole('link', { name: /Usuarios/ })).toHaveLength(0)
  })
})
