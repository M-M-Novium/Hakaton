import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { App } from '@/app/App'
import { restoreTheme } from '@/app/theme-preference'
import '@fontsource-variable/instrument-sans'
import './index.css'

const rootElement = document.getElementById('root')
if (!rootElement) throw new Error('Missing #root element in index.html')
restoreTheme()

createRoot(rootElement).render(
  <StrictMode>
    <App />
  </StrictMode>,
)
