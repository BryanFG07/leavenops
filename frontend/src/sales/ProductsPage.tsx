import { useState, type FormEvent } from 'react'
import { Link } from 'react-router'
import { Button } from '../components/Button'
import { NumberField, SelectField, TextField } from '../components/Field'
import { SearchField } from '../components/SearchField'
import { searchKey } from '../lib/search'
import { decimalInput, formatMoney } from '../lib/format'
import { fieldError, generalError } from '../lib/messages'
import {
  useCreateProduct,
  usePriceHistory,
  useProductCategories,
  useProducts,
  useSaveCategory,
  useSetActive,
  useSetStockTracking,
  useSetCategoryPrice,
  useSetProductPrice,
  useUpdateProduct,
} from './productsApi'
import { formatMargin, useRecipeCosts, type RecipeCost } from '../recipes/recipesApi'
import { SalesTabs } from './SalesTabs'
import type { PriceType, Product, ProductCategory } from './types'

const dateTime = new Intl.DateTimeFormat('es-MX', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'America/Monterrey' })

export function ProductsPage() {
  const categories = useProductCategories()
  const products = useProducts()
  const costs = useRecipeCosts()
  const costByProduct = new Map((costs.data ?? []).map((c) => [c.productId, c]))
  const [adding, setAdding] = useState<'product' | 'category' | null>(null)
  const [query, setQuery] = useState('')
  const key = searchKey(query)
  const shown = (products.data ?? []).filter((p) => !key || searchKey(p.name).includes(key))

  return (
    <div>
      <SalesTabs />
      <p className="mb-3 text-sm text-coffee-600">
        Precio normal para mostrador. El precio de mayoreo es opcional y se usa solo en ventas marcadas como Mayoreo.
      </p>

      <div className="flex flex-wrap gap-2">
        <Button onClick={() => setAdding(adding === 'product' ? null : 'product')} disabled={!categories.data?.some((c) => c.isActive)}>
          + Producto
        </Button>
        <Button variant="ghost" onClick={() => setAdding(adding === 'category' ? null : 'category')}>+ Categoría</Button>
      </div>
      {categories.data?.length === 0 && (
        <p className="mt-3 text-sm text-coffee-600">Primero crea una categoría (por ejemplo, Pan dulce).</p>
      )}

      {adding === 'category' && (
        <section className="mt-4 rounded-2xl border border-cream-200 bg-white p-5">
          <CategoryForm onDone={() => setAdding(null)} />
        </section>
      )}
      {adding === 'product' && categories.data && (
        <section className="mt-4 rounded-2xl border border-cream-200 bg-white p-5">
          <NewProductForm categories={categories.data.filter((c) => c.isActive)} onDone={() => setAdding(null)} />
        </section>
      )}

      {categories.isPending && <p className="mt-4 text-coffee-600">Cargando…</p>}
      {(products.data?.length ?? 0) > 0 && <SearchField label="Buscar producto" value={query} onChange={setQuery} className="mt-4" />}
      {key && shown.length === 0 && <p className="mt-4 text-coffee-600">Sin resultados</p>}
      <div className="mt-4 space-y-4">
        {categories.data
          ?.filter((category) => !key || shown.some((p) => p.categoryId === category.id))
          .map((category) => (
            <CategorySection key={category.id} category={category} categories={categories.data} costs={costByProduct}
              products={shown.filter((p) => p.categoryId === category.id)} />
          ))}
      </div>
    </div>
  )
}

function CategorySection({ category, categories, products, costs }: {
  category: ProductCategory; categories: ProductCategory[]; products: Product[]; costs: Map<string, RecipeCost>
}) {
  const [open, setOpen] = useState<'rename' | 'price' | null>(null)
  const setActive = useSetActive('product-categories')

  return (
    <section className={`rounded-2xl border border-cream-200 bg-white ${category.isActive ? '' : 'opacity-60'}`}>
      <header className="flex flex-wrap items-center justify-between gap-2 border-b border-cream-200 px-4 py-3">
        <h2 className="text-lg font-semibold text-coffee-800">
          {category.name}{!category.isActive && <span className="ml-2 text-sm font-normal">(inactiva)</span>}
        </h2>
        <div className="flex gap-3 text-sm">
          <button className="text-coffee-700 underline-offset-4 hover:underline" onClick={() => setOpen(open === 'price' ? null : 'price')}>
            Precio a toda la categoría
          </button>
          <button className="text-coffee-700 underline-offset-4 hover:underline" onClick={() => setOpen(open === 'rename' ? null : 'rename')}>
            Renombrar
          </button>
          <button className="text-coffee-700 underline-offset-4 hover:underline"
            onClick={() => setActive.mutate({ id: category.id, isActive: !category.isActive })}>
            {category.isActive ? 'Desactivar' : 'Activar'}
          </button>
        </div>
      </header>
      {open === 'rename' && <div className="border-b border-cream-200 p-4"><CategoryForm category={category} onDone={() => setOpen(null)} /></div>}
      {open === 'price' && <div className="border-b border-cream-200 p-4"><CategoryPriceForm category={category} onDone={() => setOpen(null)} /></div>}
      {products.length === 0 && <p className="px-4 py-3 text-sm text-coffee-600">Sin productos.</p>}
      <ul className="divide-y divide-cream-200">
        {products.map((p) => <ProductRow key={p.id} product={p} categories={categories} cost={costs.get(p.id)} />)}
      </ul>
    </section>
  )
}

function ProductRow({ product, categories, cost }: { product: Product; categories: ProductCategory[]; cost: RecipeCost | undefined }) {
  const [open, setOpen] = useState(false)

  return (
    <li className={product.isActive ? '' : 'opacity-60'}>
      <button className="flex w-full items-center justify-between gap-3 px-4 py-3 text-left hover:bg-cream-50" onClick={() => setOpen((v) => !v)}
        aria-expanded={open}>
        <span className="font-medium text-ink">
          {product.name}{!product.isActive && <span className="ml-2 text-sm font-normal text-coffee-500">(inactivo)</span>}
          {cost && (
            <span className="block text-sm font-normal text-coffee-600" data-testid="recipe-cost">
              Costo {formatMoney(cost.pieceCost)}/pza · {cost.isComplete ? `margen ${formatMargin(cost.margin)}` : 'costo incompleto'}
            </span>
          )}
        </span>
        <span className="text-right text-sm">
          <span className="block font-semibold text-coffee-800">{formatMoney(product.price)}</span>
          <span className="block text-coffee-500">
            {product.wholesalePrice ? `Mayoreo ${formatMoney(product.wholesalePrice)}` : 'Sin mayoreo'}
          </span>
        </span>
      </button>
      {open && <ProductEditor product={product} categories={categories} />}
    </li>
  )
}

function ProductEditor({ product, categories }: { product: Product; categories: ProductCategory[] }) {
  const update = useUpdateProduct()
  const setPrice = useSetProductPrice()
  const setActive = useSetActive('products')
  const setTracking = useSetStockTracking()
  const history = usePriceHistory(product.id)
  const [form, setForm] = useState({ name: product.name, categoryId: product.categoryId })
  const [prices, setPrices] = useState({ retail: '', wholesale: '' })

  const savePrice = (type: PriceType, value: string | null) =>
    setPrice.mutate({ id: product.id, type, price: value }, { onSuccess: () => setPrices({ retail: '', wholesale: '' }) })

  return (
    <div className="space-y-4 bg-cream-50 px-4 py-4">
      <form className="grid gap-3 sm:grid-cols-3"
        onSubmit={(e) => { e.preventDefault(); update.mutate({ id: product.id, ...form }) }}>
        <TextField id={`name-${product.id}`} label="Nombre" required maxLength={80} value={form.name} error={fieldError(update.error, 'name')}
          onChange={(e) => setForm({ ...form, name: e.target.value })} />
        <SelectField id={`category-${product.id}`} label="Categoría" value={form.categoryId} error={fieldError(update.error, 'categoryId')}
          onChange={(e) => setForm({ ...form, categoryId: e.target.value })}>
          {categories.filter((c) => c.isActive || c.id === product.categoryId).map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
        </SelectField>
        <div className="flex items-end">
          <Button type="submit" variant="ghost" disabled={update.isPending}>Guardar datos</Button>
        </div>
        {generalError(update.error) && <p role="alert" className="text-sm text-red-800 sm:col-span-3">{generalError(update.error)}</p>}
      </form>

      <div className="grid gap-3 sm:grid-cols-2">
        <form className="flex items-end gap-2"
          onSubmit={(e) => { e.preventDefault(); savePrice('retail', decimalInput(prices.retail)) }}>
          <div className="flex-1">
            <NumberField id={`retail-${product.id}`} label={`Nuevo precio (hoy ${formatMoney(product.price)})`} required max={100000}
              value={prices.retail} onChange={(e) => setPrices({ ...prices, retail: e.target.value })} />
          </div>
          <Button type="submit" variant="ghost" disabled={setPrice.isPending || !prices.retail.trim()}>Cambiar</Button>
        </form>
        <form className="flex items-end gap-2"
          onSubmit={(e) => { e.preventDefault(); savePrice('wholesale', decimalInput(prices.wholesale)) }}>
          <div className="flex-1">
            <NumberField id={`wholesale-${product.id}`}
              label={`Precio de mayoreo (hoy ${product.wholesalePrice ? formatMoney(product.wholesalePrice) : 'ninguno'})`}
              max={100000} value={prices.wholesale} onChange={(e) => setPrices({ ...prices, wholesale: e.target.value })} />
          </div>
          <Button type="submit" variant="ghost" disabled={setPrice.isPending || !prices.wholesale.trim()}>Cambiar</Button>
        </form>
      </div>
      {fieldError(setPrice.error, 'price') && <p className="text-sm text-red-800">{fieldError(setPrice.error, 'price')}</p>}

      <label className="flex items-start gap-3 text-sm text-coffee-800">
        <input type="checkbox" className="mt-0.5 h-5 w-5 accent-coffee-800" checked={product.tracksStock}
          disabled={setTracking.isPending}
          onChange={(e) => setTracking.mutate({ id: product.id, tracksStock: e.target.checked })} />
        <span>
          <span className="block font-medium">Lleva existencia</span>
          <span className="block text-coffee-500">
            Se registra lo que se produce y la merma; cada venta descuenta piezas.
            {product.tracksStock && ` Disponibles: ${product.currentStock}.`}
          </span>
        </span>
      </label>

      <div className="flex flex-wrap gap-3 text-sm">
        <Link to={`/ventas/productos/${product.id}/receta`} className="font-medium text-coffee-800 underline underline-offset-4">
          Receta y costo
        </Link>
        {product.wholesalePrice && (
          <button className="text-coffee-700 underline-offset-4 hover:underline" onClick={() => savePrice('wholesale', null)}>
            Quitar precio de mayoreo
          </button>
        )}
        <button className="text-coffee-700 underline-offset-4 hover:underline"
          onClick={() => setActive.mutate({ id: product.id, isActive: !product.isActive })}>
          {product.isActive ? 'Desactivar producto' : 'Activar producto'}
        </button>
      </div>

      <div>
        <h3 className="text-sm font-semibold text-coffee-800">Historial de precios</h3>
        <ul className="mt-1 space-y-0.5 text-sm text-coffee-700">
          {history.data?.map((h, i) => (
            <li key={i}>
              {dateTime.format(new Date(h.effectiveFrom))} · {h.type === 'retail' ? 'Normal' : 'Mayoreo'}:{' '}
              {h.price ? formatMoney(h.price) : 'sin precio'} · {h.changedByName}
            </li>
          ))}
        </ul>
      </div>
    </div>
  )
}

function CategoryForm({ category, onDone }: { category?: ProductCategory; onDone: () => void }) {
  const save = useSaveCategory()
  const [name, setName] = useState(category?.name ?? '')

  const onSubmit = (event: FormEvent) => {
    event.preventDefault()
    save.mutate({ id: category?.id, name }, { onSuccess: onDone })
  }

  return (
    <form onSubmit={onSubmit} className="flex flex-col gap-3 sm:flex-row sm:items-end">
      <div className="flex-1">
        <TextField id={`category-name-${category?.id ?? 'new'}`} label="Nombre de la categoría" required maxLength={60} value={name}
          error={fieldError(save.error, 'name') ?? generalError(save.error)} onChange={(e) => setName(e.target.value)} />
      </div>
      <Button type="submit" disabled={save.isPending}>{category ? 'Guardar' : 'Agregar categoría'}</Button>
    </form>
  )
}

function CategoryPriceForm({ category, onDone }: { category: ProductCategory; onDone: () => void }) {
  const setPrice = useSetCategoryPrice()
  const [type, setType] = useState<PriceType>('retail')
  const [price, setPriceValue] = useState('')

  return (
    <form className="grid gap-3 sm:grid-cols-3"
      onSubmit={(e) => { e.preventDefault(); setPrice.mutate({ id: category.id, type, price: decimalInput(price) }, { onSuccess: onDone }) }}>
      <SelectField id={`category-price-type-${category.id}`} label="Precio" value={type} onChange={(e) => setType(e.target.value as PriceType)}>
        <option value="retail">Normal</option>
        <option value="wholesale">Mayoreo</option>
      </SelectField>
      <NumberField id={`category-price-${category.id}`} label="Nuevo precio para todos" required max={100000} value={price}
        error={fieldError(setPrice.error, 'price')} onChange={(e) => setPriceValue(e.target.value)} />
      <div className="flex items-end">
        <Button type="submit" disabled={setPrice.isPending}>Aplicar a {category.name}</Button>
      </div>
    </form>
  )
}

function NewProductForm({ categories, onDone }: { categories: ProductCategory[]; onDone: () => void }) {
  const create = useCreateProduct()
  const [form, setForm] = useState({ name: '', categoryId: categories[0]?.id ?? '', price: '', wholesalePrice: '' })

  const onSubmit = (event: FormEvent) => {
    event.preventDefault()
    create.mutate(
      { name: form.name, categoryId: form.categoryId, price: decimalInput(form.price), wholesalePrice: decimalInput(form.wholesalePrice) },
      { onSuccess: onDone },
    )
  }

  return (
    <form onSubmit={onSubmit} className="grid gap-3 sm:grid-cols-2">
      <TextField id="product-name" label="Nombre" required maxLength={80} value={form.name} error={fieldError(create.error, 'name')}
        onChange={(e) => setForm({ ...form, name: e.target.value })} />
      <SelectField id="product-category" label="Categoría" value={form.categoryId} error={fieldError(create.error, 'categoryId')}
        onChange={(e) => setForm({ ...form, categoryId: e.target.value })}>
        {categories.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
      </SelectField>
      <NumberField id="product-price" label="Precio" required max={100000} value={form.price} error={fieldError(create.error, 'price')}
        onChange={(e) => setForm({ ...form, price: e.target.value })} />
      <NumberField id="product-wholesale" label="Precio de mayoreo (opcional)" max={100000} value={form.wholesalePrice}
        error={fieldError(create.error, 'wholesalePrice')} onChange={(e) => setForm({ ...form, wholesalePrice: e.target.value })} />
      {generalError(create.error) && <p role="alert" className="text-sm text-red-800 sm:col-span-2">{generalError(create.error)}</p>}
      <div className="sm:col-span-2">
        <Button type="submit" disabled={create.isPending}>Agregar producto</Button>
      </div>
    </form>
  )
}
