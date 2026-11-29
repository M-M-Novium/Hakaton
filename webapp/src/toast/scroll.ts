function smooth(): ScrollBehavior {
  return window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth'
}

/** Back to the top of the page (after a save the result is shown in the page header). */
export function scrollToTop() {
  if (typeof window.scrollTo === 'function') {
    try {
      window.scrollTo({ top: 0, behavior: smooth() })
    } catch {
      // Older engines only take (x, y).
      window.scrollTo(0, 0)
    }
  }
}

/**
 * Brings the element with this id into view and puts the keyboard on its first input, so the clerk can fix it
 * right away. Returns false when the element is not on the page.
 */
export function focusElement(id: string): boolean {
  const element = document.getElementById(id)
  if (!element) return false
  element.scrollIntoView?.({ behavior: smooth(), block: 'center' })
  const input = element.querySelector<HTMLElement>('input, select, textarea, button')
  ;(input ?? element).focus({ preventScroll: true })
  return true
}
