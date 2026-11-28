import type { StaffAccount } from '@/auth'

export const demoClerk: StaffAccount = {
  id: '0193f2a4-0000-7000-8000-000000000001',
  username: 'radnik',
  display_name: 'Demo Radnik',
  role: 'clerk',
  institution: { id: '0193f2a4-0000-7000-8000-000000000002', slug: 'fpn', name: 'Fakultet – simulacija' },
  desk: { id: '0193f2a4-0000-7000-8000-000000000003', name: 'Šalter 1' },
}

/** Starts a test as if the clerk had already signed in (same storage the app uses). */
export function storeSignedInClerk() {
  sessionStorage.setItem(
    'tapni.session',
    JSON.stringify({ accessToken: 'desk-token', expiresAt: '2999-01-01T00:00:00Z', user: demoClerk }),
  )
}
