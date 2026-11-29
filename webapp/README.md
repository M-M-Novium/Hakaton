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

U Compose-u WebApp je servis `webapp` na portu `WEBAPP_PORT` (8081); pokreće se tek kad je `api` zdrav. Iz korena
repoa:

```bash
cp .env.example .env            # samo prvi put
docker compose up -d --build    # db, api i webapp
docker compose ps               # sva tri servisa: healthy
# http://localhost:8081 (i sa drugih uređaja u mreži: http://<adresa-računara>:8081)
```

## API za razvoj

Za `npm run dev` bez .NET SDK-a dovoljno je podići bazu i API u kontejnerima, iz korena repoa:

```bash
docker compose up -d --build db api   # API na http://localhost:8080
```

Provera: `http://localhost:8080/health`.

## Stranice i tok radnika

| Putanja | Stranica |
| --- | --- |
| `/prijava` | prijava radnika |
| `/` | **Šalter**: podnesci na čekanju uživo (levo), otvoren podnesak (desno), probni signal |
| `/podnesci/:id` | podaci stranke, dokumenti (pregled i štampa PDF-a), „Odštampano“ ili odbacivanje |
| `/obrasci` | lista obrazaca (nacrt/potvrđen, broj procesa), otpremanje PDF-a, brisanje |
| `/obrasci/:id` | mapiranje: PDF levo, polja desno (izvor, ključ iz kataloga, tip, obaveznost, opcije), potvrda, ponovna analiza |
| `/procesi` | lista procesa |
| `/procesi/novi`, `/procesi/:id/izmena` | naziv i izbor potvrđenih obrazaca sa redosledom |
| `/procesi/:id` | obrasci, polja koja se traže od korisnika, QR kod procesa |
| `/procesi/:id/stampa` | stranica za štampu QR koda sa nazivom procesa |
| `/stanje` | stanje API-ja, baze i analizatora i veze uživo |

**Priprema (tok C):** Obrasci → otpremi PDF → proveri i ispravi predlog → „Potvrdi mapiranje“ → Procesi → Nov
proces → dodaj potvrđene obrasce redom → sačuvaj → odštampaj QR kod procesa.

**Na šalteru (tok A):** stranka prisloni telefon → podnesak se pojavi u listi sa oznakom „Novo“ → otvori ga →
proveri podatke → „Štampaj dokument“ za svaki dokument → stranka potpiše → „Odštampano“ (podaci se trajno brišu).
Odbijen podnesak pokazuje koja polja stranka treba da ispravi; posle ispravke ona ponovo prisloni telefon.

Podaci podneska žive samo u memoriji kartice i brišu se pri „Odštampano“, odbacivanju i odjavi. U
`sessionStorage` čuva sesiju, a `localStorage` čuva samo izbor teme.

### Obaveštenja

Kratka obaveštenja (toast) u donjem desnom uglu daje `toast.success|error|info(naslov, {description, action})` iz
`src/toast`; poziva se iz bilo kog dela koda, i iz `onSuccess` mutacije. Greška ostaje duže od uspeha, a pokazivač
ili fokus na obaveštenju zaustavlja odbrojavanje. Posle potvrde mapiranja stranica se vraća na vrh; ako server odbije
polja (`invalid_mapping`), obaveštenje i lista grešaka iznad dugmeta vode do spornog polja (`focusElement`).

### Nov kod greške

Poruke za kodove grešaka (`code` iz problem+json) su u jednoj tabeli, `src/api/error-messages.ts`. Kad se u
`contracts/staff-api.md` doda nov kod, dodaj red u tu tabelu: poruka kaže šta se desilo i šta radnik može da
uradi. Test `src/api/error-messages.test.ts` čita kodove iz ugovora i pada ako nekom kodu nedostaje poruka.
Razlozi odbijanja polja su u `src/submissions/submission-messages.ts`.

## Struktura

```
src/
  app/        App, router, QueryClient
  api/        HTTP klijent (problem+json → ApiError), poruke o greškama
  auth/       prijava, sesija u sessionStorage, zaštita ruta
  realtime/   SignalR veza sa /hubs/desk, stanje veze, useDeskEvent
  desk/       probni signal
  submissions/ podnesci šaltera: lista uživo, pregled, dokumenti, završetak
  catalog/    katalog polja (GET /api/catalog)
  templates/  obrasci i mapiranje
  processes/  procesi i QR kod procesa
  system/     stanje sistema (/health)
  foundation/ UI bez znanja o domenu (PdfFrame)
  format/     formatiranje datuma i vremena (sr-Latn)
  pages/      stranice i okvir aplikacije
  test/       pomoćnici za testove (lažna mreža i lažna veza uživo)
```

Boje i ostali stilovi su tokeni u `src/index.css` (`bg-background`, `text-primary`, `text-destructive`…); komponente
ne koriste sirove boje. Tekst interfejsa je na srpskom (latinica), kod na engleskom.
