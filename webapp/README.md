# TapNi WebApp šaltera

React + Vite + TypeScript + Tailwind CSS v4, React Router, TanStack Query, `@microsoft/signalr`. Potreban je Node 22.

```bash
npm install
npm run dev     # http://localhost:5173; /api, /health i /hubs idu na API (VITE_API_PROXY_TARGET, podrazumevano http://localhost:8080)
npm run build
npm test        # Vitest + Testing Library
npm run lint
```

Demo nalog (iz `.env.example`, samo za demo): korisničko ime `sluzbenik`, lozinka `Sluzbenik-Demo-2026`.

API na drugom računaru u mreži: `VITE_API_PROXY_TARGET=http://192.168.x.y:8080 npm run dev`.

Potpuno uputstvo (kontejner) dolazi u zadatku 7.6.
