import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from '../lib/api'

// Someone the business pays (Gastos → Personas).
export interface Person {
  id: string
  name: string
  dailyRate: string | null
  notes: string | null
  isActive: boolean
}

const PEOPLE_KEY = ['people'] as const

export function usePeople() {
  return useQuery({ queryKey: PEOPLE_KEY, queryFn: () => api<Person[]>('/api/people') })
}

export function useSavePerson() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, ...body }: { id?: string; name: string; dailyRate: string | null; notes: string | null }) =>
      id ? api<Person>(`/api/people/${id}`, { method: 'PUT', body }) : api<Person>('/api/people', { method: 'POST', body }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: PEOPLE_KEY }),
  })
}

export function useSetPersonActive() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, isActive }: { id: string; isActive: boolean }) =>
      api<Person>(`/api/people/${id}/active`, { method: 'PATCH', body: { isActive } }),
    onSuccess: () => queryClient.invalidateQueries({ queryKey: PEOPLE_KEY }),
  })
}
