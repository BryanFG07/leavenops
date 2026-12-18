import { MutationCache, QueryClient, type DefaultOptions } from '@tanstack/react-query'

// Recipe costs and margins depend on prices, ingredient averages and stock that many screens change, so any
// successful change refreshes them. Only recipe queries on screen are refetched.
export function createQueryClient(queries: DefaultOptions['queries'] = {}): QueryClient {
  const client: QueryClient = new QueryClient({
    defaultOptions: { queries },
    mutationCache: new MutationCache({
      onSuccess: () => client.invalidateQueries({ queryKey: ['recipes'] }),
    }),
  })
  return client
}
