import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, expect, it } from 'vitest'
import { ThemeToggle } from './ThemeToggle'
import { restoreTheme } from './theme-preference'

afterEach(() => {
  delete document.documentElement.dataset.theme
  localStorage.removeItem('tapni.theme')
})

it('switches between themes and restores the saved choice', async () => {
  localStorage.setItem('tapni.theme', 'light')
  restoreTheme()
  render(<ThemeToggle />)
  const toggle = screen.getByRole('button', { name: 'Tamna tema' })
  expect(toggle).toHaveAttribute('aria-pressed', 'false')

  await userEvent.click(toggle)
  expect(toggle).toHaveAttribute('aria-pressed', 'true')
  expect(document.documentElement).toHaveAttribute('data-theme', 'dark')

  delete document.documentElement.dataset.theme
  restoreTheme()
  expect(document.documentElement).toHaveAttribute('data-theme', 'dark')

  await userEvent.click(toggle)
  expect(localStorage.getItem('tapni.theme')).toBe('light')
  expect(document.documentElement).toHaveAttribute('data-theme', 'light')
})
