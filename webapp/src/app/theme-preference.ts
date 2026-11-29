const preferenceKey = 'tapni.theme'
export const darkPreference = '(prefers-color-scheme: dark)'

type Theme = 'light' | 'dark'

export function restoreTheme() {
  try {
    const saved = localStorage.getItem(preferenceKey)
    if (saved === 'light' || saved === 'dark') document.documentElement.dataset.theme = saved
  } catch {
    // The system preference still applies when storage is unavailable.
  }
}

export function saveTheme(theme: Theme) {
  document.documentElement.dataset.theme = theme
  try {
    localStorage.setItem(preferenceKey, theme)
  } catch {
    // The choice still applies until the page is reloaded.
  }
}
