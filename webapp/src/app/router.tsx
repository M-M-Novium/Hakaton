import { createBrowserRouter } from 'react-router'
import { HomePage } from '@/pages/HomePage'

// Routes for login, desk, templates, processes and system status arrive in tasks 7.2–7.4.
export const router = createBrowserRouter([
  { path: '/', element: <HomePage /> },
])
