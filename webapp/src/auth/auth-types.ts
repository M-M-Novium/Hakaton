// Shapes from contracts/staff-api.md (POST /api/auth/login, GET /api/auth/me).

export type StaffAccount = {
  id: string
  username: string
  display_name: string
  role: string
  institution: { id: string; slug: string; name: string }
  desk: { id: string; name: string } | null
}

export type LoginResponse = {
  access_token: string
  token_type: string
  expires_at: string
  user: StaffAccount
}

export type Credentials = {
  username: string
  password: string
}

export type Session = {
  accessToken: string
  expiresAt: string
  user: StaffAccount
}
