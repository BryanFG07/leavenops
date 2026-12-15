import { NavLink, Outlet } from 'react-router'
import { useCurrentUser, useLogout } from '../auth/useAuth'
import { Logo } from '../components/Logo'
import { roleLabels } from '../lib/messages'
import { navItemsFor } from './navigation'

export function AppLayout() {
  const { data: user } = useCurrentUser()
  const logout = useLogout()

  if (!user) return null

  const items = navItemsFor(user.role)
  const mobileItems = items.slice(0, 5)

  return (
    <div className="min-h-dvh md:flex">
      {/* On desktop the menu stays in place (its own scroll) while the content scrolls. */}
      <aside className="hidden w-60 shrink-0 flex-col bg-coffee-800 text-cream-100 md:sticky md:top-0 md:flex md:h-dvh md:overflow-y-auto">
        <div className="px-6 py-6">
          <Logo className="text-3xl text-cream-50" />
        </div>
        <nav className="flex-1 space-y-1 px-3">
          {items.map((item) => (
            <NavLink
              key={item.to}
              to={item.to}
              end={item.to === '/'}
              className={({ isActive }) =>
                `flex items-center gap-3 rounded-xl px-3 py-2.5 transition ${
                  isActive ? 'bg-cream-100 text-coffee-800 font-semibold' : 'hover:bg-coffee-700'
                }`
              }
            >
              <span aria-hidden className="w-5 text-center">{item.icon}</span>
              {item.label}
            </NavLink>
          ))}
        </nav>
        <div className="border-t border-coffee-700 px-6 py-4 text-sm">
          <p className="font-medium text-cream-50">{user.name}</p>
          <p className="text-cream-300">{roleLabels[user.role]}</p>
          <button onClick={() => logout.mutate()} className="mt-3 text-cream-200 underline-offset-4 hover:underline">
            Cerrar sesión
          </button>
        </div>
      </aside>

      <div className="flex min-h-dvh flex-1 flex-col">
        <header className="flex items-center justify-between bg-coffee-800 px-4 py-3 text-cream-50 md:hidden">
          <Logo className="text-2xl" />
          <button onClick={() => logout.mutate()} className="text-sm text-cream-200">
            Salir
          </button>
        </header>

        <main className="mx-auto w-full max-w-5xl flex-1 px-4 pt-6 pb-24 md:px-8 md:pb-10">
          <Outlet />
        </main>

        <nav className="fixed inset-x-0 bottom-0 grid border-t border-cream-200 bg-cream-50/95 backdrop-blur md:hidden"
          style={{ gridTemplateColumns: `repeat(${mobileItems.length}, minmax(0, 1fr))` }}
        >
          {mobileItems.map((item) => (
            <NavLink
              key={item.to}
              to={item.to}
              end={item.to === '/'}
              className={({ isActive }) =>
                `flex flex-col items-center gap-0.5 py-2.5 text-xs ${isActive ? 'font-semibold text-coffee-800' : 'text-coffee-500'}`
              }
            >
              <span aria-hidden className="text-lg leading-none">{item.icon}</span>
              {item.label}
            </NavLink>
          ))}
        </nav>
      </div>
    </div>
  )
}
