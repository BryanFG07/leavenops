import { useState, type FormEvent } from 'react'
import { Link, useParams } from 'react-router'
import { Button } from '../components/Button'
import { NumberField, SelectField, TextField } from '../components/Field'
import { useIngredients, useUnits } from '../catalog/api'
import type { Ingredient, Unit } from '../catalog/types'
import { decimalInput, formatMoney, formatQuantity, unitLabel } from '../lib/format'
import { fieldError, generalError } from '../lib/messages'
import { useProducts } from '../sales/productsApi'
import type { Product } from '../sales/types'
import {
  formatMargin,
  useRecipe,
  useRecipeVersion,
  useRecipeVersions,
  useRemoveRecipe,
  useSaveRecipe,
  type Recipe,
} from './recipesApi'

const dateTime = new Intl.DateTimeFormat('es-MX', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'America/Monterrey' })

// Recipe of one product (admin only): its ingredients, cost per batch and piece, and margins.
export function RecipePage() {
  const { id = '' } = useParams()
  const products = useProducts()
  const recipe = useRecipe(id)
  const [editing, setEditing] = useState(false)
  const product = products.data?.find((p) => p.id === id)

  return (
    <div className="mx-auto max-w-3xl">
      <Link to="/ventas/productos" className="text-sm text-coffee-600 underline-offset-4 hover:underline">← Productos</Link>
      <h1 className="mt-2 text-2xl font-semibold text-coffee-800">Receta{product ? ` · ${product.name}` : ''}</h1>
      {product && (
        <p className="text-sm text-coffee-600">
          Precio {formatMoney(product.price)}{product.wholesalePrice && ` · Mayoreo ${formatMoney(product.wholesalePrice)}`}
        </p>
      )}

      {(recipe.isPending || products.isPending) && <p className="mt-4 text-coffee-600">Cargando…</p>}
      {(recipe.isError || products.isError) && (
        <p role="alert" className="mt-4 rounded-lg bg-red-50 px-3 py-2 text-sm text-red-800">No se pudo cargar la receta. Intenta de nuevo.</p>
      )}
      {products.isSuccess && !product && <p className="mt-4 text-coffee-600">Ese producto no existe.</p>}

      {product && recipe.isSuccess && (
        editing || recipe.data === null
          ? editing
            ? <RecipeForm product={product} recipe={recipe.data} onDone={() => setEditing(false)} />
            : <EmptyRecipe onAdd={() => setEditing(true)} />
          : <RecipeView recipe={recipe.data} onEdit={() => setEditing(true)} />
      )}

      {product && <Versions productId={product.id} />}
    </div>
  )
}

function EmptyRecipe({ onAdd }: { onAdd: () => void }) {
  return (
    <section className="mt-4 rounded-2xl border border-cream-200 bg-white p-5">
      <p className="text-coffee-700">Este producto no tiene receta. Es opcional: sin receta se vende y se produce igual.</p>
      <Button className="mt-3" onClick={onAdd}>Agregar receta</Button>
    </section>
  )
}

function CostSummary({ recipe }: { recipe: Recipe }) {
  return (
    <>
      {!recipe.isComplete && (
        <p role="status" className="mt-3 rounded-xl bg-amber-50 px-3 py-2 text-sm text-amber-900">
          Costo incompleto: hay ingredientes sin costo (todavía sin compras ni conteo). El margen no se calcula.
        </p>
      )}
      <dl className="mt-3 grid grid-cols-2 gap-3 sm:grid-cols-4">
        <Stat label={recipe.yieldPieces === 1 ? 'Costo por pieza' : `Costo por tanda (${recipe.yieldPieces} pzas)`} value={formatMoney(recipe.batchCost)} />
        {recipe.yieldPieces !== 1 && <Stat label="Costo por pieza" value={formatMoney(recipe.pieceCost)} />}
        <Stat label="Margen" value={formatMargin(recipe.margin)} />
        {recipe.wholesalePrice && <Stat label="Margen mayoreo" value={formatMargin(recipe.wholesaleMargin)} />}
      </dl>
      <p className="mt-2 text-xs text-coffee-500">
        Solo ingredientes, al costo promedio de hoy. No incluye gas, luz, mano de obra ni empaques fuera de la receta.
      </p>
    </>
  )
}

function Stat({ label, value }: { label: string; value: string }) {
  return (
    <div className="rounded-xl bg-cream-50 px-3 py-2">
      <dt className="text-xs text-coffee-600">{label}</dt>
      <dd className="text-lg font-semibold text-coffee-800">{value}</dd>
    </div>
  )
}

function ItemsTable({ recipe }: { recipe: Recipe }) {
  return (
    <table className="mt-4 w-full text-sm">
      <thead>
        <tr className="border-b border-cream-200 text-left text-coffee-600">
          <th className="py-1.5 font-medium">Ingrediente</th>
          <th className="py-1.5 text-right font-medium">Cantidad</th>
          <th className="py-1.5 text-right font-medium">Costo</th>
        </tr>
      </thead>
      <tbody className="divide-y divide-cream-100">
        {recipe.items.map((item) => (
          <tr key={item.ingredientId}>
            <td className="py-1.5 text-ink">{item.ingredientName}</td>
            <td className="py-1.5 text-right">{formatQuantity(item.quantity, item.unitCode)}</td>
            <td className="py-1.5 text-right">{item.cost === null ? <span className="text-amber-800">Sin costo</span> : formatMoney(item.cost)}</td>
          </tr>
        ))}
      </tbody>
    </table>
  )
}

function RecipeView({ recipe, onEdit }: { recipe: Recipe; onEdit: () => void }) {
  const remove = useRemoveRecipe(recipe.productId)
  const [confirming, setConfirming] = useState(false)

  return (
    <section className="mt-4 rounded-2xl border border-cream-200 bg-white p-5">
      <p className="text-sm text-coffee-600">
        Versión {recipe.version} · {recipe.yieldPieces === 1 ? 'Por pieza' : `Por tanda: rinde ${recipe.yieldPieces} piezas`}
      </p>
      <CostSummary recipe={recipe} />
      <ItemsTable recipe={recipe} />
      {recipe.notes && <p className="mt-3 whitespace-pre-line text-sm text-coffee-700">{recipe.notes}</p>}

      <div className="mt-4 flex flex-wrap gap-2">
        <Button onClick={onEdit}>Editar receta</Button>
        {!confirming && <Button variant="ghost" onClick={() => setConfirming(true)}>Quitar receta</Button>}
      </div>
      {confirming && (
        <div className="mt-3 rounded-xl bg-cream-50 p-3 text-sm">
          <p className="text-coffee-800">¿Quitar la receta? Queda en el historial y el producto se produce sin descontar ingredientes.</p>
          <div className="mt-2 flex gap-2">
            <Button onClick={() => remove.mutate()} disabled={remove.isPending}>Sí, quitar</Button>
            <Button variant="ghost" onClick={() => setConfirming(false)}>Cancelar</Button>
          </div>
          {generalError(remove.error) && <p role="alert" className="mt-2 text-red-800">{generalError(remove.error)}</p>}
        </div>
      )}
    </section>
  )
}

interface Line {
  key: number
  ingredientId: string
  quantity: string
  unitId: string
}

let nextKey = 1
const emptyLine = (): Line => ({ key: nextKey++, ingredientId: '', quantity: '', unitId: '' })

function compatibleUnits(units: Unit[], ingredient: Ingredient | undefined): Unit[] {
  if (!ingredient) return []
  const base = units.find((u) => u.id === ingredient.baseUnitId)
  return units.filter((u) => u.dimension === base?.dimension)
}

function RecipeForm({ product, recipe, onDone }: { product: Product; recipe: Recipe | null; onDone: () => void }) {
  const ingredients = useIngredients()
  const units = useUnits()
  const save = useSaveRecipe(product.id)
  const [mode, setMode] = useState<'batch' | 'piece'>(recipe && recipe.yieldPieces === 1 ? 'piece' : 'batch')
  const [yieldPieces, setYieldPieces] = useState(recipe && recipe.yieldPieces > 1 ? String(recipe.yieldPieces) : '')
  const [notes, setNotes] = useState(recipe?.notes ?? '')
  const [lines, setLines] = useState<Line[]>(() =>
    recipe ? recipe.items.map((i) => ({ key: nextKey++, ingredientId: i.ingredientId, quantity: i.quantity, unitId: i.unitId })) : [emptyLine()])

  const active = (ingredients.data ?? []).filter((i) => i.isActive || lines.some((l) => l.ingredientId === i.id))
  const byId = new Map((ingredients.data ?? []).map((i) => [i.id, i]))

  const update = (key: number, change: Partial<Line>) =>
    setLines((current) => current.map((l) => {
      if (l.key !== key) return l
      const next = { ...l, ...change }
      // A new ingredient starts in its own base unit.
      if (change.ingredientId !== undefined) next.unitId = byId.get(change.ingredientId)?.baseUnitId ?? ''
      return next
    }))

  function submit(e: FormEvent) {
    e.preventDefault()
    save.mutate({
      yieldPieces: mode === 'piece' ? 1 : Number(yieldPieces),
      notes: notes.trim() || null,
      items: lines.map((l) => ({ ingredientId: l.ingredientId || null, quantity: decimalInput(l.quantity), unitId: l.unitId || null })),
    }, { onSuccess: onDone })
  }

  return (
    <form className="mt-4 space-y-4 rounded-2xl border border-cream-200 bg-white p-5" onSubmit={submit}>
      <fieldset>
        <legend className="mb-1.5 text-sm font-medium text-coffee-800">¿Cómo la capturas?</legend>
        <div className="flex flex-wrap gap-2">
          <Button type="button" pressed={mode === 'batch'} onClick={() => setMode('batch')}>Por tanda</Button>
          <Button type="button" pressed={mode === 'piece'} onClick={() => setMode('piece')}>Por pieza</Button>
        </div>
        <p className="mt-1.5 text-sm text-coffee-600">
          {mode === 'batch'
            ? 'Los ingredientes de una tanda completa y cuántas piezas salen.'
            : 'Lo que lleva una sola pieza.'}
        </p>
      </fieldset>

      {mode === 'batch' && (
        <div className="max-w-48">
          <NumberField id="yield" label="Piezas que rinde la tanda" decimals={0} max={10000} required value={yieldPieces}
            error={fieldError(save.error, 'yieldPieces')} onChange={(e) => setYieldPieces(e.target.value)} />
        </div>
      )}

      <div className="space-y-3">
        <h2 className="text-sm font-semibold text-coffee-800">
          Ingredientes {mode === 'batch' ? 'de la tanda' : 'de una pieza'}
        </h2>
        {lines.map((line, index) => {
          const ingredient = byId.get(line.ingredientId)
          return (
            <div key={line.key} className="grid grid-cols-[1fr_6rem_5.5rem] items-end gap-2 sm:grid-cols-[1fr_8rem_6rem_auto]"
              data-testid="recipe-line">
              <SelectField id={`ingredient-${line.key}`} label="Ingrediente" required value={line.ingredientId}
                error={fieldError(save.error, `items[${index}].ingredientId`)}
                onChange={(e) => update(line.key, { ingredientId: e.target.value })}>
                <option value="">Elige…</option>
                {active.map((i) => <option key={i.id} value={i.id}>{i.name}</option>)}
              </SelectField>
              <NumberField id={`quantity-${line.key}`} label="Cantidad" decimals={3} max={100000} required value={line.quantity}
                error={fieldError(save.error, `items[${index}].quantity`)}
                onChange={(e) => update(line.key, { quantity: e.target.value })} />
              <SelectField id={`unit-${line.key}`} label="Unidad" required value={line.unitId}
                error={fieldError(save.error, `items[${index}].unitId`)}
                onChange={(e) => update(line.key, { unitId: e.target.value })}>
                {!ingredient && <option value="">—</option>}
                {compatibleUnits(units.data ?? [], ingredient).map((u) => <option key={u.id} value={u.id}>{unitLabel(u.code)}</option>)}
              </SelectField>
              <button type="button" className="col-span-3 justify-self-start pb-2 text-sm text-coffee-700 underline-offset-4 hover:underline sm:col-span-1"
                disabled={lines.length === 1} onClick={() => setLines((current) => current.filter((l) => l.key !== line.key))}>
                Quitar
              </button>
            </div>
          )
        })}
        <Button type="button" variant="ghost" onClick={() => setLines((current) => [...current, emptyLine()])}>+ Ingrediente</Button>
        {fieldError(save.error, 'items') && <p className="text-sm text-red-800">{fieldError(save.error, 'items')}</p>}
      </div>

      <TextField id="recipe-notes" label="Notas (opcional)" maxLength={500} value={notes} error={fieldError(save.error, 'notes')}
        onChange={(e) => setNotes(e.target.value)} />

      {recipe?.isUsed && (
        <p className="rounded-xl bg-cream-50 px-3 py-2 text-sm text-coffee-700">
          Esta receta ya se usó en producción: al guardar se crea la versión {recipe.version + 1} y la actual queda en el historial.
        </p>
      )}
      {(ingredients.isError || units.isError) && (
        <p role="alert" className="text-sm text-red-800">No se pudieron cargar los ingredientes. Intenta de nuevo.</p>
      )}
      {generalError(save.error) && <p role="alert" className="text-sm text-red-800">{generalError(save.error)}</p>}
      <div className="flex gap-2">
        <Button type="submit" disabled={save.isPending}>Guardar receta</Button>
        <Button type="button" variant="ghost" onClick={onDone}>Cancelar</Button>
      </div>
    </form>
  )
}

function Versions({ productId }: { productId: string }) {
  const versions = useRecipeVersions(productId)
  const [shown, setShown] = useState<string | null>(null)
  const old = (versions.data ?? []).filter((v) => !v.isCurrent)
  if (old.length === 0) return null

  return (
    <section className="mt-6">
      <h2 className="text-sm font-semibold text-coffee-800">Versiones anteriores</h2>
      <ul className="mt-2 divide-y divide-cream-200 rounded-2xl border border-cream-200 bg-white">
        {old.map((v) => (
          <li key={v.id} className="px-4 py-2 text-sm">
            <button className="w-full text-left text-coffee-800" aria-expanded={shown === v.id}
              onClick={() => setShown(shown === v.id ? null : v.id)}>
              Versión {v.version} · {v.yieldPieces === 1 ? 'por pieza' : `rinde ${v.yieldPieces}`} · {v.itemCount} ingredientes
              <span className="block text-coffee-500">
                {dateTime.format(new Date(v.createdAt))} · {v.createdByName}
                {v.retiredAt && ` · reemplazada ${dateTime.format(new Date(v.retiredAt))}`}
              </span>
            </button>
            {shown === v.id && <OldVersion id={v.id} />}
          </li>
        ))}
      </ul>
    </section>
  )
}

function OldVersion({ id }: { id: string }) {
  const recipe = useRecipeVersion(id)
  if (recipe.isError) return <p role="alert" className="mt-2 text-red-800">No se pudo cargar esta versión.</p>
  if (!recipe.data) return <p className="mt-2 text-coffee-600">Cargando…</p>
  return (
    <div className="mt-2">
      <p className="text-xs text-coffee-500">Costo calculado con los precios de hoy.</p>
      <ItemsTable recipe={recipe.data} />
    </div>
  )
}
