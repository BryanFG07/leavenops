import { useMemo, useState, type FormEvent } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { Link } from 'react-router'
import { Button } from '../components/Button'
import { NumberField } from '../components/Field'
import { SearchField } from '../components/SearchField'
import { searchKey } from '../lib/search'
import { businessToday } from '../lib/businessDate'
import { decimalInput, formatDate, formatMoney } from '../lib/format'
import { fieldError, generalError } from '../lib/messages'
import { CheckoutSheet } from './CheckoutSheet'
import { productKeys, useProductCategories, useProducts } from './productsApi'
import { useCurrentCashSession, useOpenCashSession } from './salesApi'
import { SaleReceipt } from './SaleReceipt'
import { SalesTabs } from './SalesTabs'
import { ticketTotals, type TicketLine } from './ticket'
import type { Product, Sale } from './types'

export function SellPage() {
  const session = useCurrentCashSession()

  if (session.isPending) return <><SalesTabs /><p className="text-coffee-600">Cargando…</p></>
  if (session.isError) return <><SalesTabs /><p role="alert" className="text-red-800">{generalError(session.error)}</p></>

  return (
    <div>
      <SalesTabs />
      {!session.data && <OpenCashForm />}
      {session.data && session.data.businessDate !== businessToday() && (
        <div role="alert" className="rounded-2xl border border-amber-300 bg-amber-50 p-5 text-coffee-800">
          <p className="font-semibold">La caja abierta es del {formatDate(session.data.businessDate)}.</p>
          <p className="mt-1 text-sm">Haz el corte de esa caja antes de vender hoy.</p>
          <Link to="/ventas/caja" className="mt-3 inline-block font-semibold text-coffee-800 underline">Ir a Caja</Link>
        </div>
      )}
      {session.data && session.data.businessDate === businessToday() && <Register />}
    </div>
  )
}

// The opening amount varies every day, so the field starts empty (P3).
function OpenCashForm() {
  const open = useOpenCashSession()
  const [amount, setAmount] = useState('')

  function submit(event: FormEvent) {
    event.preventDefault()
    open.mutate(decimalInput(amount))
  }

  return (
    <form onSubmit={submit} className="mx-auto max-w-sm space-y-4 rounded-2xl border border-cream-200 bg-white p-6">
      <div>
        <h2 className="font-display text-2xl font-bold text-coffee-800">Abrir caja</h2>
        <p className="mt-1 text-sm text-coffee-600">Cuenta el efectivo con el que empiezas el día.</p>
      </div>
      <NumberField id="opening-amount" label="Fondo inicial" allowZero required value={amount}
        onChange={(e) => setAmount(e.target.value)} error={fieldError(open.error, 'openingAmount')} />
      {open.error && !fieldError(open.error, 'openingAmount') && (
        <p role="alert" className="text-sm text-red-800">{generalError(open.error)}</p>
      )}
      <Button type="submit" className="w-full" disabled={open.isPending}>Abrir caja</Button>
    </form>
  )
}

function Register() {
  const categories = useProductCategories()
  const products = useProducts()
  const [lines, setLines] = useState<TicketLine[]>([])
  const [wholesale, setWholesale] = useState(false)
  const [categoryId, setCategoryId] = useState<string | null>(null)
  const [query, setQuery] = useState('')
  const [checkingOut, setCheckingOut] = useState(false)
  const [lastSale, setLastSale] = useState<Sale | null>(null)

  const sellable = useMemo(() => (products.data ?? []).filter((p) => p.isActive), [products.data])
  const tabs = (categories.data ?? []).filter((c) => c.isActive && sellable.some((p) => p.categoryId === c.id))
  // While there is search text, results come from every category and no tab is selected.
  const key = searchKey(query)
  const activeTab = key ? undefined : (tabs.find((c) => c.id === categoryId) ?? tabs[0])
  const visible = key
    ? sellable.filter((p) => searchKey(p.name).includes(key))
    : sellable.filter((p) => p.categoryId === activeTab?.id)
  // Lines always use the latest product data, so a price changed by the admin reaches the ticket.
  const current = lines.map((l) => ({ ...l, product: sellable.find((p) => p.id === l.product.id) ?? l.product }))
  const totals = ticketTotals(current, wholesale)
  const queryClient = useQueryClient()

  function add(product: Product) {
    setLastSale(null)
    setLines((current) =>
      current.some((l) => l.product.id === product.id)
        ? current.map((l) => (l.product.id === product.id ? { ...l, quantity: l.quantity + 1 } : l))
        : [...current, { product, quantity: 1 }],
    )
  }

  function change(productId: string, delta: number) {
    setLines((current) =>
      current
        .map((l) => (l.product.id === productId ? { ...l, quantity: l.quantity + delta } : l))
        .filter((l) => l.quantity > 0),
    )
  }

  function done(sale: Sale) {
    setLastSale(sale)
    setLines([])
    setWholesale(false)
    setCheckingOut(false)
  }

  if (categories.isPending || products.isPending) return <p className="text-coffee-600">Cargando productos…</p>
  if (sellable.length === 0) {
    return (
      <p className="rounded-2xl border border-dashed border-cream-300 bg-white p-6 text-center text-coffee-600">
        Aún no hay productos para vender. El administrador los da de alta en Productos.
      </p>
    )
  }

  // The ticket is already empty; "Nueva venta" goes back to the register.
  if (lastSale) return <SaleReceipt sale={lastSale} onNewSale={() => setLastSale(null)} />

  return (
    <div className="pb-24 md:grid md:grid-cols-[1fr_20rem] md:gap-6 md:pb-0">
      <div>

        <SearchField label="Buscar producto" value={query} onChange={setQuery} className="mb-2" />

        <div role="tablist" aria-label="Categorías" className="flex gap-2 overflow-x-auto pb-2">
          {tabs.map((c) => (
            <button key={c.id} role="tab" aria-selected={c.id === activeTab?.id} onClick={() => { setQuery(''); setCategoryId(c.id) }}
              className={`whitespace-nowrap rounded-full px-4 py-2 text-sm font-medium ${
                c.id === activeTab?.id ? 'bg-coffee-800 text-cream-50' : 'bg-cream-100 text-coffee-700'
              }`}>
              {c.name}
            </button>
          ))}
        </div>

        {key && visible.length === 0 && <p className="mt-2 text-coffee-600">Sin resultados</p>}
        <div className="mt-2 grid grid-cols-2 gap-2 sm:grid-cols-3 lg:grid-cols-4">
          {visible.map((p) => {
            const quantity = lines.find((l) => l.product.id === p.id)?.quantity
            const price = wholesale && p.wholesalePrice ? p.wholesalePrice : p.price
            // Pieces left after this ticket. Only a warning: selling never blocks (P1).
            const left = p.currentStock - (quantity ?? 0)
            return (
              <button key={p.id} onClick={() => add(p)}
                className="relative flex min-h-24 flex-col justify-between rounded-2xl border border-cream-200 bg-white p-3 text-left shadow-sm active:bg-cream-100">
                <span className="font-semibold text-coffee-800">{p.name}</span>
                <span className="text-coffee-600">{formatMoney(price)}</span>
                {p.tracksStock && (
                  <span className={`mt-1 self-start rounded px-1.5 text-xs font-semibold ${
                    left <= 0 ? 'bg-amber-100 text-amber-900' : 'bg-cream-100 text-coffee-700'
                  }`}>
                    quedan {left}
                  </span>
                )}
                {quantity && (
                  <span aria-label={`${quantity} en el ticket`}
                    className="absolute top-2 right-2 rounded-full bg-coffee-800 px-2 text-sm font-bold text-cream-50">
                    {quantity}
                  </span>
                )}
              </button>
            )
          })}
        </div>
      </div>

      <aside aria-label="Ticket" className="mt-4 md:mt-0">
        <div className="rounded-2xl border border-cream-200 bg-white p-4 md:sticky md:top-4">
          <h2 className="font-semibold text-coffee-800">Ticket</h2>
          {lines.length === 0 && <p className="mt-2 text-sm text-coffee-500">Toca un producto para agregarlo.</p>}
          <ul className="mt-2 divide-y divide-cream-100">
            {totals.lines.map((l) => (
              <li key={l.product.id} className="flex items-center gap-2 py-2">
                <div className="min-w-0 flex-1">
                  <p className="truncate font-medium text-coffee-800">{l.product.name}</p>
                  <p className="text-sm text-coffee-500">{formatMoney(l.unitCents / 100)} c/u</p>
                  {l.product.tracksStock && l.quantity > l.product.currentStock && (
                    <p role="status" className="text-sm text-amber-800">
                      {l.product.currentStock <= 0 ? 'Sin piezas registradas' : `Solo hay ${l.product.currentStock} registradas`}; se vende igual.
                    </p>
                  )}
                </div>
                <button aria-label={`Quitar uno de ${l.product.name}`} onClick={() => change(l.product.id, -1)}
                  className="h-10 w-10 rounded-full bg-cream-100 text-xl text-coffee-800">−</button>
                <span className="w-6 text-center font-semibold">{l.quantity}</span>
                <button aria-label={`Agregar uno de ${l.product.name}`} onClick={() => change(l.product.id, 1)}
                  className="h-10 w-10 rounded-full bg-cream-100 text-xl text-coffee-800">+</button>
              </li>
            ))}
          </ul>
          <div className="mt-3 hidden items-center justify-between md:flex">
            <span className="text-coffee-600">
              {totals.pieces} {totals.pieces === 1 ? 'pza' : 'pzas'}{wholesale && ' · Mayoreo'}
            </span>
            <span className="text-xl font-bold text-coffee-800">{formatMoney(totals.subtotalCents / 100)}</span>
          </div>
          {/* Desktop only. The wrapper hides it: Button's own inline-flex would override a "hidden" class. */}
          <div className="mt-3 hidden md:block" data-testid="desktop-checkout">
            <Button className="w-full" disabled={lines.length === 0} onClick={() => setCheckingOut(true)}>
              Cobrar
            </Button>
          </div>
        </div>
      </aside>

      {/* Fixed bar above the mobile navigation. */}
      <div className="fixed inset-x-0 bottom-14 z-10 border-t border-cream-200 bg-cream-50 px-4 py-3 md:hidden">
        <div className="mx-auto flex max-w-5xl items-center gap-3">
          <div className="flex-1">
            <p className="text-sm text-coffee-600">
              {totals.pieces} {totals.pieces === 1 ? 'pza' : 'pzas'}
              {wholesale && <span className="ml-2 rounded bg-coffee-800 px-1.5 text-xs font-semibold text-cream-50">Mayoreo</span>}
            </p>
            <p className="text-xl font-bold text-coffee-800">{formatMoney(totals.subtotalCents / 100)}</p>
          </div>
          <Button disabled={lines.length === 0} onClick={() => setCheckingOut(true)}>Cobrar</Button>
        </div>
      </div>

      {checkingOut && (
        <CheckoutSheet lines={current} wholesale={wholesale} onWholesaleChange={setWholesale}
          onClose={() => { setCheckingOut(false); queryClient.invalidateQueries({ queryKey: productKeys.products }) }}
          onDone={done} />
      )}
    </div>
  )
}
