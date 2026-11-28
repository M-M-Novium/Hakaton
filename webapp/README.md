# TapNi – WebApp šaltera

Web aplikacija šalterskog radnika: prijava, podnesci uživo, pregled i štampa dokumenata, obrasci i procesi
(`TAPNI_SPEC.md`, tok A i tok C). Uloga 3 u `openspec/changes/bootstrap-architecture/tasks.md`.

React 19 + Vite 8 + TypeScript (strict) + Tailwind CSS v4, React Router, TanStack Query, `@microsoft/signalr`.
API je .NET servis iz `backend/`; oblik poruka je u `contracts/` (`staff-api.md`, `realtime-events.md`).

## Demo nalog

| Korisničko ime | Lozinka |
| --- | --- |
| `sluzbenik` | `Sluzbenik-Demo-2026` |

Vrednosti dolaze iz `.env.example` (`Seed__ClerkPassword`) i važe samo za demo; API ih upisuje pri prvom
pokretanju nad praznom bazom.

## Lokalno (razvoj)

Potreban je **Node 22.22 ili noviji** (`node -v`) i API koji radi (vidi [API za razvoj](#api-za-razvoj)).

```bash
cd webapp
npm install
npm run dev        # http://localhost:5173 (i sa drugih uređaja u mreži: http://<adresa-računara>:5173)
```

Dev server prosleđuje `/api`, `/health` i `/hubs` (WebSocket za SignalR) na API, pa pregledač vidi jednu
adresu i nema CORS-a. Podrazumevana adresa API-ja je `http://localhost:8080`.

### Adresa API-ja

API na drugom računaru u mreži (npr. kolega koji pokreće backend) podešava se u fajlu `webapp/.env.local`
(nije u repou):

```bash
VITE_API_PROXY_TARGET=http://192.168.1.20:8080
```

Vite se sam restartuje kad se fajl promeni. Na računaru sa API-jem port 8080 mora biti otvoren u firewall-u.

### Ostale komande

```bash
npm run build      # provera tipova + produkcijski bild u dist/
npm test           # Vitest + Testing Library (jednom); npm run test:watch za rad
npm run lint       # oxlint
```

## U kontejneru

Slika je statički bild koji servira nginx (`webapp/Dockerfile`, `webapp/nginx/default.conf.template`). nginx za
nepoznate putanje vraća `index.html` i prosleđuje `/api`, `/health` i `/hubs` (sa WebSocket nadogradnjom)
API-ju, isto kao Vite. Build kontekst je koren repoa:

```bash
docker build -f webapp/Dockerfile -t tapni-webapp .
docker run --rm -p 8081:80 -e API_UPSTREAM=http://host.docker.internal:8080 tapni-webapp
# http://localhost:8081
```

`API_UPSTREAM` je adresa API-ja kako je vidi kontejner (podrazumevano `http://api:8080`, ime servisa u Compose-u).
`host.docker.internal` je računar na kom radi Docker Desktop.

### Docker Compose

U Compose-u WebApp je servis `webapp` na portu `WEBAPP_PORT` (8081) i čeka da `api` bude zdrav. Servis se dodaje
u `docker-compose.yml` kad on stigne u `main` (task 7.5); tada je dovoljno `docker compose up -d --build` iz korena
repoa.

## API za razvoj

Bez .NET SDK-a API i baza se podižu u kontejnerima iz korena repoa, po uputstvu u
`openspec/changes/bootstrap-architecture/tasks.md` („API dok 6.1 ne postoji“), ili `docker compose up -d --build db api`
kad je `docker-compose.yml` u `main`-u. Provera: `http://localhost:8080/health`.

## Struktura

```
src/
  app/        App, router, QueryClient
  api/        HTTP klijent (problem+json → ApiError), poruke o greškama
  auth/       prijava, sesija u sessionStorage, zaštita ruta
  realtime/   SignalR veza sa /hubs/desk, stanje veze, useDeskEvent
  desk/       probni signal (kasnije: podnesci šaltera)
  system/     stanje sistema (/health)
  format/     formatiranje datuma i vremena (sr-Latn)
  pages/      stranice i okvir aplikacije
  test/       pomoćnici za testove (lažna mreža i lažna veza uživo)
```

Boje i ostali stilovi su tokeni u `src/index.css` (`bg-background`, `text-primary`, `text-destructive`…); komponente
ne koriste sirove boje. Tekst interfejsa je na srpskom (latinica), kod na engleskom.
