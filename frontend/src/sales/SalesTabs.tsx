import { NavLink } from 'react-router'
import { useCurrentUser } from '../auth/useAuth'

const tabs = [
  { to: '/ventas', label: 'Vender', end: true, adminOnly: false },
  { to: '/ventas/hoy', label: 'Ventas de hoy', end: false, adminOnly: false },
  { to: '/ventas/caja', label: 'Caja', end: false, adminOnly: false },
  { to: '/ventas/produccion', label: 'Producción', end: false, adminOnly: false },
  { to: '/ventas/productos', label: 'Productos', end: false, adminOnly: true },
]

export function SalesTabs({ title = 'Ventas' }: { title?: string }) {
  const { data: user } = useCurrentUser()
  const visible = tabs.filter((tab) => !tab.adminOnly || user?.role === 'admin')

  return (
    <div className="mb-4">
      <h1 className="font-display text-3xl font-bold text-coffee-800">{title}</h1>
      <nav aria-label="Secciones de ventas" className="mt-3 flex gap-1 overflow-x-auto rounded-xl bg-cream-100 p-1">
        {visible.map((tab) => (
          <NavLink key={tab.to} to={tab.to} end={tab.end}
            className={({ isActive }) =>
              `flex-1 whitespace-nowrap rounded-lg px-3 py-2 text-center text-sm font-medium transition ${
                isActive ? 'bg-white text-coffee-800 shadow-sm' : 'text-coffee-600 hover:text-coffee-800'
              }`
            }>
            {tab.label}
          </NavLink>
        ))}
      </nav>
    </div>
  )
}
