import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router'
import type { Role } from './types'
import { useCurrentUser } from './useAuth'
import { FullPageMessage } from '../components/FullPageMessage'

export function RequireAuth({ children, role }: { children: ReactNode; role?: Role }) {
  const { data: user, isPending, isError } = useCurrentUser()
  const location = useLocation()

  if (isPending) return <FullPageMessage>Cargando…</FullPageMessage>
  if (isError) return <FullPageMessage>No pudimos conectar con el servidor. Revisa tu conexión.</FullPageMessage>
  if (!user) return <Navigate to="/login" replace state={{ from: location.pathname }} />
  if (role && user.role !== role) return <Navigate to="/" replace />

  return children
}
