import { QueryClientProvider } from '@tanstack/react-query'
import { render } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router'
import { createQueryClient } from '../lib/queryClient'
import { routes } from '../router'

export function renderApp(path: string) {
  const queryClient = createQueryClient({ retry: false })
  const router = createMemoryRouter(routes, { initialEntries: [path] })
  render(
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
    </QueryClientProvider>,
  )
  return router
}

type Result = { status: number; body?: unknown }
type Handler = (init: RequestInit) => Result | Promise<Result>

// Minimal fetch stub keyed by "METHOD /path". A key ending in "*" matches any URL with that prefix.
export function stubApi(handlers: Record<string, Handler>) {
  const calls: { key: string; init: RequestInit }[] = []
  globalThis.fetch = (async (input: RequestInfo | URL, init: RequestInit = {}) => {
    const key = `${init.method ?? 'GET'} ${String(input)}`
    calls.push({ key, init })
    const prefixKey = Object.keys(handlers).find((k) => k.endsWith('*') && key.startsWith(k.slice(0, -1)))
    const handler = handlers[key] ?? (prefixKey ? handlers[prefixKey] : undefined)
    const result = handler ? await handler(init) : { status: 404, body: { error: 'not_stubbed' } }
    const body = result.body === undefined || result.status === 204 ? null : JSON.stringify(result.body)
    return new Response(body, { status: result.status })
  }) as typeof fetch
  return calls
}
