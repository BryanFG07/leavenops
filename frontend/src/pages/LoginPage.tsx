import { useState, type FormEvent } from 'react'
import { Navigate, useLocation, useNavigate } from 'react-router'
import { useCurrentUser, useLogin } from '../auth/useAuth'
import { Button } from '../components/Button'
import { TextField } from '../components/Field'
import { Logo } from '../components/Logo'
import { ApiError } from '../lib/api'
import { errorMessage } from '../lib/messages'

export function LoginPage() {
  const { data: user } = useCurrentUser()
  const login = useLogin()
  const navigate = useNavigate()
  const location = useLocation()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')

  const from = (location.state as { from?: string } | null)?.from ?? '/'

  if (user) return <Navigate to={from} replace />

  const onSubmit = (event: FormEvent) => {
    event.preventDefault()
    login.mutate({ email, password }, { onSuccess: () => navigate(from, { replace: true }) })
  }

  const error = login.error
    ? login.error instanceof ApiError && login.error.status === 429
      ? 'Demasiados intentos. Espera un minuto e intenta de nuevo.'
      : errorMessage(login.error instanceof ApiError ? login.error.code : undefined)
    : undefined

  return (
    <main className="flex min-h-dvh flex-col items-center justify-center bg-coffee-800 px-4 py-10">
      <div className="mb-8 text-center">
        <Logo className="text-5xl text-cream-50" />
        <p className="mt-2 text-cream-200">Panadería tradicional</p>
      </div>

      <form
        onSubmit={onSubmit}
        className="w-full max-w-sm space-y-5 rounded-2xl bg-cream-50 p-6 shadow-xl shadow-black/20"
        noValidate
      >
        <h1 className="text-xl font-semibold text-coffee-800">Iniciar sesión</h1>

        <TextField
          id="email"
          label="Correo"
          type="email"
          autoComplete="username"
          inputMode="email"
          value={email}
          onChange={(e) => setEmail(e.target.value)}
          required
        />
        <TextField
          id="password"
          label="Contraseña"
          type="password"
          autoComplete="current-password"
          value={password}
          onChange={(e) => setPassword(e.target.value)}
          required
        />

        {error && (
          <p role="alert" className="rounded-lg bg-red-50 px-3 py-2 text-sm text-red-800">
            {error}
          </p>
        )}

        <Button type="submit" className="w-full" disabled={login.isPending || !email || !password}>
          {login.isPending ? 'Entrando…' : 'Entrar'}
        </Button>
      </form>
    </main>
  )
}
