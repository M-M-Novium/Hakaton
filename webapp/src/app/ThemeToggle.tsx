import { useEffect, useState } from 'react'
import { darkPreference, saveTheme } from './theme-preference'

function isDarkTheme() {
  const theme = document.documentElement.dataset.theme
  return theme ? theme === 'dark' : (window.matchMedia?.(darkPreference).matches ?? false)
}

export function ThemeToggle() {
  const [isDark, setIsDark] = useState(isDarkTheme)

  useEffect(() => {
    const preference = window.matchMedia?.(darkPreference)
    const sync = () => setIsDark(isDarkTheme())
    preference?.addEventListener('change', sync)
    return () => preference?.removeEventListener('change', sync)
  }, [])

  function toggleTheme() {
    const theme = isDark ? 'light' : 'dark'
    saveTheme(theme)
    setIsDark(theme === 'dark')
  }

  return (
    <button type="button" className="theme-toggle" aria-pressed={isDark} onClick={toggleTheme}>
      <span aria-hidden="true">☾</span>
      Tamna tema
    </button>
  )
}
