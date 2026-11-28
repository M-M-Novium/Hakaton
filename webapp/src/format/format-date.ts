const timeFormat = new Intl.DateTimeFormat('sr-Latn-RS', { hour: '2-digit', minute: '2-digit', second: '2-digit' })

/** "21:15:03" in the clerk's local time. */
export function formatTime(isoTimestamp: string) {
  return timeFormat.format(new Date(isoTimestamp))
}
