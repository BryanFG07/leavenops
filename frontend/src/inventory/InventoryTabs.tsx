import { NavLink } from 'react-router'

const tabs = [
  { to: '/inventario', label: 'Existencias', end: true },
  { to: '/inventario/conteos', label: 'Conteos', end: false },
]

export function InventoryTabs() {
  return (
    <div className="mb-6">
      <h1 className="font-display text-3xl font-bold text-coffee-800">Inventario</h1>
      <nav aria-label="Secciones de inventario" className="mt-4 flex gap-1 rounded-xl bg-cream-100 p-1">
        {tabs.map((tab) => (
          <NavLink key={tab.to} to={tab.to} end={tab.end}
            className={({ isActive }) =>
              `flex-1 rounded-lg px-3 py-2 text-center text-sm font-medium transition ${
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
