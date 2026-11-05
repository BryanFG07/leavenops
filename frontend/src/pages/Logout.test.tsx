import { cleanup, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, describe, expect, it } from 'vitest'
import { adminUser } from '../test/fixtures'
import { renderApp, stubApi } from '../test/renderApp'

afterEach(cleanup)

describe('logout', () => {
  it.each(['/', '/usuarios', '/inventario/conteos'])('returns to the login page from %s', async (path) => {
    let loggedIn = true
    stubApi({
      'GET /api/auth/me': () => (loggedIn ? { status: 200, body: adminUser } : { status: 401 }),
      'POST /api/auth/logout': () => {
        loggedIn = false
        return { status: 204 }
      },
      'GET /api/users': () => ({ status: 200, body: [adminUser] }),
      'GET /api/inventory/counts': () => ({ status: 200, body: [] }),
    })

    const router = renderApp(path)
    await userEvent.click((await screen.findAllByRole('button', { name: /Salir|Cerrar sesión/ }))[0])

    expect(await screen.findByRole('heading', { name: 'Iniciar sesión' })).toBeInTheDocument()
    expect(router.state.location.pathname).toBe('/login')
  })
})
