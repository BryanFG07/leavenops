import { useQuery } from '@tanstack/react-query'
import { useEffect } from 'react'
import { api } from './api'

// The system is generic; the business it runs for is configuration (Business:Name on the API).
export const DEFAULT_BUSINESS_NAME = 'LeavenOps'

export interface Business {
  name: string
  timeZone: string
  currency: string
}

export function useBusinessName(): string {
  const business = useQuery({
    queryKey: ['business'],
    queryFn: () => api<Business>('/api/business'),
    staleTime: Infinity,
    retry: false,
  })
  const name = business.data?.name || DEFAULT_BUSINESS_NAME

  useEffect(() => {
    document.title = name
  }, [name])

  return name
}
