import { useMutation } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Navigate, useLocation } from 'react-router'
import { ApiError, NetworkError } from '@/api/api-client'
import { useAuth } from '@/auth'

export function LoginPage() {
  const { session, login } = useAuth()
  const location = useLocation()
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const loginMutation = useMutation({ mutationFn: login })

  if (session) return <Navigate to={readReturnPath(location.state)} replace />

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    loginMutation.mutate({ username: username.trim(), password })
  }

  return (
    <main className="flex min-h-screen items-center justify-center p-6">
      <form
        onSubmit={handleSubmit}
        aria-labelledby="login-title"
        className="flex w-full max-w-sm flex-col gap-4 rounded-xl border border-border bg-card p-8 text-card-foreground shadow-sm"
      >
        <header className="flex flex-col gap-1">
          <h1 id="login-title" className="text-2xl font-semibold">Prijava na šalter</h1>
          <p className="text-sm text-muted-foreground">TapNi – WebApp šaltera</p>
        </header>

        <label className="flex flex-col gap-1 text-sm font-medium">
          Korisničko ime
          <input
            name="username"
            autoComplete="username"
            required
            value={username}
            onChange={(event) => setUsername(event.target.value)}
            className="rounded-md border border-border bg-background px-3 py-2 font-normal focus:outline-2 focus:outline-primary"
          />
        </label>

        <label className="flex flex-col gap-1 text-sm font-medium">
          Lozinka
          <input
            name="password"
            type="password"
            autoComplete="current-password"
            required
            value={password}
            onChange={(event) => setPassword(event.target.value)}
            className="rounded-md border border-border bg-background px-3 py-2 font-normal focus:outline-2 focus:outline-primary"
          />
        </label>

        {loginMutation.isError && (
          <p role="alert" className="rounded-md bg-destructive/10 px-3 py-2 text-sm text-destructive">
            {describeLoginError(loginMutation.error)}
          </p>
        )}

        <button
          type="submit"
          disabled={loginMutation.isPending}
          className="rounded-md bg-primary px-4 py-2 font-medium text-primary-foreground hover:bg-primary/90 disabled:opacity-60"
        >
          {loginMutation.isPending ? 'Prijavljivanje…' : 'Prijavi se'}
        </button>
      </form>
    </main>
  )
}

function describeLoginError(error: Error) {
  if (error instanceof NetworkError) return 'Server nije dostupan. Proveri vezu i pokušaj ponovo.'
  if (error instanceof ApiError && error.code === 'invalid_credentials') {
    return 'Pogrešno korisničko ime ili lozinka.'
  }
  if (error instanceof ApiError && error.detail) return error.detail
  return 'Prijava nije uspela. Pokušaj ponovo.'
}

function readReturnPath(state: unknown) {
  if (typeof state !== 'object' || state === null || !('from' in state)) return '/'
  return typeof state.from === 'string' && state.from.startsWith('/') ? state.from : '/'
}
