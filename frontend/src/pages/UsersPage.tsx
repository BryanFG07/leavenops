import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import type { Role, User } from '../auth/types'
import { Button } from '../components/Button'
import { SelectField, TextField } from '../components/Field'
import { api, ApiError } from '../lib/api'
import { errorMessage, roleLabels } from '../lib/messages'

const USERS_KEY = ['users']
const emptyForm = { name: '', email: '', password: '', role: 'cashier' as Role }

export function UsersPage() {
  const queryClient = useQueryClient()
  const users = useQuery({ queryKey: USERS_KEY, queryFn: () => api<User[]>('/api/users') })
  const [form, setForm] = useState(emptyForm)

  const create = useMutation({
    mutationFn: (body: typeof emptyForm) => api<User>('/api/users', { method: 'POST', body }),
    onSuccess: () => {
      setForm(emptyForm)
      queryClient.invalidateQueries({ queryKey: USERS_KEY })
    },
  })

  const apiError = create.error instanceof ApiError ? create.error : undefined
  const fieldError = (field: string) => {
    const code = apiError?.fieldErrors[field]?.[0]
    return code ? errorMessage(code) : undefined
  }

  const onSubmit = (event: FormEvent) => {
    event.preventDefault()
    create.mutate(form)
  }

  return (
    <div className="space-y-8">
      <h1 className="font-display text-3xl font-bold text-coffee-800">Usuarios</h1>

      <section className="overflow-hidden rounded-2xl border border-cream-200 bg-white">
        {users.isPending && <p className="p-4 text-coffee-600">Cargando…</p>}
        {users.isError && <p className="p-4 text-red-800">No se pudo cargar la lista.</p>}
        <ul className="divide-y divide-cream-200">
          {users.data?.map((user) => (
            <li key={user.id} className="flex items-center justify-between gap-4 px-4 py-3">
              <div className="min-w-0">
                <p className="truncate font-medium text-ink">{user.name}</p>
                <p className="truncate text-sm text-coffee-600">{user.email}</p>
              </div>
              <span className="shrink-0 rounded-full bg-cream-100 px-3 py-1 text-sm text-coffee-700">
                {roleLabels[user.role]}
              </span>
            </li>
          ))}
        </ul>
      </section>

      <section className="rounded-2xl border border-cream-200 bg-white p-5">
        <h2 className="mb-4 text-lg font-semibold text-coffee-800">Agregar usuario</h2>
        <form onSubmit={onSubmit} className="grid gap-4 sm:grid-cols-2">
          <TextField id="name" label="Nombre" value={form.name} required maxLength={100} error={fieldError('name')}
            onChange={(e) => setForm({ ...form, name: e.target.value })} />
          <TextField id="new-email" label="Correo" type="email" required maxLength={254} value={form.email} error={fieldError('email')}
            onChange={(e) => setForm({ ...form, email: e.target.value })} />
          <TextField id="new-password" label="Contraseña" type="password" autoComplete="new-password" required minLength={8}
            value={form.password} error={fieldError('password')}
            onChange={(e) => setForm({ ...form, password: e.target.value })} />
          <SelectField id="role" label="Rol" value={form.role} error={fieldError('role')}
            onChange={(e) => setForm({ ...form, role: e.target.value as Role })}>
            <option value="cashier">{roleLabels.cashier}</option>
            <option value="admin">{roleLabels.admin}</option>
          </SelectField>

          {apiError?.code && (
            <p role="alert" className="rounded-lg bg-red-50 px-3 py-2 text-sm text-red-800 sm:col-span-2">
              {errorMessage(apiError.code)}
            </p>
          )}
          {create.isSuccess && (
            <p className="rounded-lg bg-cream-100 px-3 py-2 text-sm text-coffee-800 sm:col-span-2">Usuario creado.</p>
          )}

          <div className="sm:col-span-2">
            <Button type="submit" disabled={create.isPending}>
              {create.isPending ? 'Guardando…' : 'Agregar usuario'}
            </Button>
          </div>
        </form>
      </section>
    </div>
  )
}
