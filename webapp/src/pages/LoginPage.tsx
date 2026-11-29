import { useMutation } from '@tanstack/react-query'
import { useState, type FormEvent } from 'react'
import { Navigate, useLocation } from 'react-router'
import { describeError } from '@/api/describe-error'
import { useAuth } from '@/auth'
import { ThemeToggle } from '@/app/ThemeToggle'
import './LoginPage.css'

export function LoginPage() {
  const { session, login } = useAuth()
  const location = useLocation()
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [showPassword, setShowPassword] = useState(false)
  const loginMutation = useMutation({ mutationFn: login })

  if (session) return <Navigate to={readReturnPath(location.state)} replace />

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    loginMutation.mutate({ username: username.trim(), password })
  }

  return (
    <main className="login-page">
      <div className="login-brand">
        <img src="/favicon.svg" alt="" className="login-brand-mark" width={36} height={36} />
        TapNi
      </div>

      <div className="login-theme"><ThemeToggle /></div>

      <div className="login-content">
        <form
          onSubmit={handleSubmit}
          aria-labelledby="login-title"
          className="login-form"
        >
          <header className="login-intro">
            <h1 id="login-title">Prijava na šalter</h1>
            <p>Prijavite se službenim nalogom za pristup radnom prostoru.</p>
          </header>

          <label className="login-field">
            Korisničko ime
            <input
              name="username"
              autoComplete="username"
              autoCapitalize="none"
              spellCheck={false}
              required
              value={username}
              onChange={(event) => setUsername(event.target.value)}
            />
          </label>

          <div className="login-field">
            <label htmlFor="login-password">Lozinka</label>
            <div className="login-password">
              <input
                id="login-password"
                name="password"
                type={showPassword ? 'text' : 'password'}
                autoComplete="current-password"
                required
                value={password}
                onChange={(event) => setPassword(event.target.value)}
              />
              <button type="button" onClick={() => setShowPassword(!showPassword)}>
                {showPassword ? 'Sakrij lozinku' : 'Prikaži lozinku'}
              </button>
            </div>
          </div>

          {loginMutation.isError && (
            <p role="alert" className="login-error">
              {describeError(loginMutation.error)}
            </p>
          )}

          <button
            type="submit"
            disabled={loginMutation.isPending}
            className="login-submit"
          >
            <span>{loginMutation.isPending ? 'Prijavljivanje…' : 'Prijavi se'}</span>
            <span className="login-submit-arrow" aria-hidden="true">→</span>
          </button>
        </form>
      </div>
    </main>
  )
}

function readReturnPath(state: unknown) {
  if (typeof state !== 'object' || state === null || !('from' in state)) return '/'
  return typeof state.from === 'string' && state.from.startsWith('/') ? state.from : '/'
}
