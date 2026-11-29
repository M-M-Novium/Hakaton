import '@testing-library/jest-dom/vitest'
import { cleanup } from '@testing-library/react'
import { afterEach } from 'vitest'
import { clearToasts } from '@/toast'

// jsdom has no layout: scrolling is a no-op here (the app calls it after saving and when jumping to a field).
window.scrollTo = () => {}

afterEach(() => {
  cleanup()
  clearToasts()
  sessionStorage.clear()
})
