import { Link } from 'react-router'
import { useCurrentUser } from '../auth/useAuth'
import { navItemsFor } from '../layouts/navigation'

export function HomePage() {
  const { data: user } = useCurrentUser()
  if (!user) return null

  const modules = navItemsFor(user.role).filter((item) => item.to !== '/')

  return (
    <div>
      <h1 className="font-display text-3xl font-bold text-coffee-800">Hola, {user.name}</h1>
      <p className="mt-1 text-coffee-600">¿Qué quieres hacer hoy?</p>

      <div className="mt-6 grid grid-cols-2 gap-3 sm:grid-cols-3">
        {modules.map((item) => (
          <Link
            key={item.to}
            to={item.to}
            className="flex min-h-28 flex-col justify-between rounded-2xl border border-cream-200 bg-white p-4 transition hover:border-coffee-400 hover:shadow-sm"
          >
            <span aria-hidden className="text-2xl text-coffee-400">{item.icon}</span>
            <span className="font-semibold text-coffee-800">{item.label}</span>
          </Link>
        ))}
      </div>
    </div>
  )
}
