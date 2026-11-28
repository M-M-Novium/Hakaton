# Design

## Context

Polazna tačka je prazan repo sa `TAPNI_SPEC.md` (v1.0), katalogom u prozi i OpenSpec podešavanjem. Motivacija
je u `proposal.md`. Ograničenja koja oblikuju pristup:

- Rok je za manje od jednog dana; skelet mora brzo da postane upotrebljiv za više ljudi i agenata odjednom.
- Računari tima nemaju iste alate: zatečeni su .NET SDK 9.0.316 i 10.0.401, a .NET 11 SDK nije instaliran ni na jednom. Svi imaju Docker 29, pa se serverske komponente bildaju i pokreću u kontejnerima (odluka 11).
- Na računaru za Android build postoje Node 22 i Android SDK 36; `JAVA_HOME` pokazuje na JDK 1.8, a JDK 21 postoji u `C:\Program Files\Java\jdk-21`.
- Kod Kotlin terminala nije u repou, pa se NFC strana ne može uskladiti sada.
- Tvrda pravila iz `TAPNI_SPEC.md` 4.3, 8 i 9: lični podaci samo na telefonu, bez tajni u repou, bez AI-ja u proizvodu.

## Goals / Non-Goals

**Goals:**

- Svaka komponenta se bilda, pokreće i ima bar jedan test koji prolazi.
- Jedna stvarna putanja kroz svaki spoj: WebApp → API → baza, API → analizator, API → WebApp i terminal uživo, mobilna → API.
- Katalog i ugovori postoje pre koda koji ih koristi, da tok A i tok C ne definišu oblike poruka usput.
- Mesta za buduće ponašanje su vidljiva u strukturi (prazni slice-ovi, prazne implementacije iza interfejsa).
- Docker je jedini preduslov za pokretanje celog serverskog dela i za testove backenda.

**Non-Goals:**

- Bilo koji deo toka A ili C: sesije, podnesci, popunjavanje PDF-a, izvlačenje polja, mapiranje, profil.
- Stvarna NFC razmena i stvarno šifrovanje podnesaka (postoji ugovor i test vektor, ne i implementacija).
- Kotlin kod terminala, iOS, produkcijsko hostovanje, CI.

## Decisions

### 1. Ravna struktura, bez JS workspaces-a

`backend/`, `webapp/`, `mobile/`, `analyzer/`, `terminal/`, `catalog/`, `contracts/`, `tools/`, `samples/` u korenu.
Svaki JS projekat ima svoj `package.json` i `node_modules`.

*Zašto:* jedan folder po članu tima znači malo sudara pri spajanju. Expo/Metro je osetljiv na podizanje zavisnosti
u workspaces-u, a za to nema vremena. *Alternativa:* `apps/` + `packages/` sa npm workspaces – urednije, ali
donosi rizik sa Metro-om bez koristi u ovom roku.

### 2. Katalog se čita direktno, bez kopija

`catalog/profile-keys.json` i `catalog/field-types.json` su jedini fajlovi. Potrošači:

| Potrošač | Kako dolazi do kataloga |
| --- | --- |
| API | putanja iz podešavanja (`Catalog:Path`); u Docker slici kopiran u `/app/catalog` (build kontekst je koren repoa) |
| Analizator | promenljiva `TAPNI_CATALOG_DIR`; u Docker slici kopiran isto tako |
| WebApp | čita preko `GET /api/catalog` |
| Mobilna | uvoz JSON-a iz `../catalog` (Metro `watchFolders`), ulazi u paket aplikacije |
| Terminal | ne treba mu; dobija gotovu listu polja u sesiji |

*Zašto:* kopije se razilaze. *Alternativa:* skripta za sinhronizaciju + provera – više pokretnih delova. Ako Metro
ne bude hteo fajl van korena projekta, rezerva je mala skripta `tools/sync-catalog` koja kopira u `mobile/src/catalog/`
uz test koji poredi sadržaj.

Validacija: `catalog/catalog.schema.json` (JSON Schema 2020-12) pokriva strukturu; pravila koja šema ne može
(jedinstvenost ključeva, tip postoji u `field-types.json`) proverava API pri pokretanju i test u `analyzer/`.

### 3. Backend: Minimal API, slice = folder sa jednim `Map...` ulazom

```
backend/src/TapNi.Api/
  Program.cs
  Features/
    Auth/ Catalog/ Health/ Realtime/ FormAnalysis/      ← rade u ovoj promeni
    Sessions/ Templates/ Packages/ Submissions/         ← rute vraćaju 501 (ProblemDetails)
  Infrastructure/
    Persistence/   AppDbContext, entiteti, migracije, DbSeeder
    Realtime/      DeskHub, TerminalHub, praćenje povezanih terminala
    Security/      JWT, DeskKey shema autentifikacije, heširanje
    Analyzer/      tipizovan HttpClient
    Pdf/           IPdfFormFiller + ITextPdfFormFiller (baca NotImplemented)
    Catalog/       učitavanje i validacija kataloga
```

Svaki slice izlaže statičku metodu `MapXxxEndpoints(this IEndpointRouteBuilder)`; `Program.cs` ih samo nabraja.

*Zašto bez MediatR-a:* handler po zahtevu je ceremonija koja u skeletu ne nosi vrednost; slice-ovi ostaju
izolovani i ovako.

*Zašto `net11.0`:* .NET 11 (11.0.0, SDK 11.0.100, izašao 10.11.2026) je aktuelno izdanje, a .NET 9 je istog
dana izašao iz podrške. Podrška za .NET 11 traje do 14.11.2028, isto koliko i za .NET 10 LTS, pa novije izdanje
ne skraćuje podršku. *Alternativa:* .NET 10 LTS – isti rok podrške, starije izdanje.

Verzije su zaključane na jednom mestu po vrsti: `global.json` u korenu (SDK 11.0.100, `rollForward: latestFeature`,
pokretač testova Microsoft Testing Platform), `backend/Directory.Build.props` (`net11.0`, nullable, upozorenja kao
greške) i `backend/Directory.Packages.props` (centralno upravljanje paketima). Rešenje je `backend/TapNi.slnx`,
format koji .NET 11 SDK pravi podrazumevano. Najnovije stabilne verzije na dan 28.11.2026:

| Paket | Verzija |
| --- | --- |
| `Npgsql.EntityFrameworkCore.PostgreSQL`, `Microsoft.EntityFrameworkCore.Design`, `dotnet-ef` (lokalni alat) | 11.0.0 |
| `EFCore.NamingConventions` (tabele i kolone u `snake_case`, kao u `TAPNI_SPEC.md` 5.2) | 11.0.0 |
| `Microsoft.AspNetCore.Authentication.JwtBearer` | 11.0.0 |
| `itext`, `itext.bouncy-castle-adapter` | 9.8.1.1 |
| Testovi: `xunit.v3` (Microsoft Testing Platform v2) | 4.0.3 |
| Testovi: `Microsoft.AspNetCore.Mvc.Testing`, `Microsoft.AspNetCore.SignalR.Client` | 11.0.0 |
| Testovi: `Microsoft.Extensions.TimeProvider.Testing` | 11.0.1 |
| Testovi: `Testcontainers.PostgreSql` | 4.17.0 |

SignalR server i `PasswordHasher<T>` su deo ASP.NET Core okvira i ne traže poseban paket.

Sve entitete iz `TAPNI_SPEC.md` 5.2 uvodi početna migracija, iako ih ova promena ne koristi sve. *Zašto:* jedna
početna migracija umesto tri uporedne iz tri grane, koje bi se sudarile u snapshot-u modela.

### 4. Dve sheme autentifikacije

- `Bearer` (JWT, HS256, ključ iz `Jwt__SigningKey`): osoblje. Tvrdnje: `sub`, `name`, `role`, `institution_id`, `desk_id`.
- `DeskKey` (zaglavlje `X-Desk-Key`; za SignalR i parametar `access_token`, jer pregledač i neki klijenti ne šalju zaglavlja pri WebSocket rukovanju): terminal. Tvrdnje: `desk_id`, `institution_id`, uloga `terminal`.

Lozinke: `PasswordHasher<T>` iz ASP.NET Core Identity (bez ostatka Identity-ja). Ključ šaltera: SHA-256 heš u bazi,
poređenje u konstantnom vremenu; ključ je slučajan i dug, pa spor heš nije potreban. Seed vrednosti dolaze iz
`Seed__ClerkPassword`, `Seed__AdminPassword`, `Seed__DeskKey`.

*Alternativa:* ASP.NET Core Identity u celosti – previše tabela i podešavanja za dva seed-ovana naloga.

Podrazumevana politika autorizacije traži prijavu osoblja, pa nova ruta bez izričite politike nije slučajno javna.
Javne su samo `/health`, `/api/catalog` i `/api/auth/login`. Terminal proverava svoj ključ rutom `GET /api/terminal/me`
(`contracts/terminal-api.md`).

### 5. Kanal uživo: dva huba, grupa po šalteru

- `/hubs/desk` – osoblje (`Bearer`). Pri povezivanju klijent ulazi u grupu `desk:{deskId}`.
- `/hubs/terminal` – terminal (`DeskKey`). Ulazi u grupu `terminal:{deskId}`; server pamti povezane terminale u memoriji i o promeni obaveštava `desk:{deskId}`.

Događaji u ovoj promeni: `Ping` (ka oba), `TerminalStatusChanged` (ka WebApp-u). Probni signal ide REST-om
(`POST /api/realtime/ping`) pa kroz hubove, da se proveri ceo put, a ne samo WebSocket. Imena i oblik događaja
su u `contracts/realtime-events.md`; tok A će dodati `SessionOpened` i `SubmissionReceived`.

*Zašto dva huba:* različite sheme autentifikacije i različiti skupovi događaja; jedan hub bi tražio proveru uloge
u svakoj metodi. Stanje u memoriji je dovoljno jer postoji jedna instanca API-ja.

### 6. Analizator: FastAPI sa ugovorom, bez logike

`GET /health` → `{status, version, catalog_keys}`. `POST /analyze` (multipart PDF) proverava tip (zaglavlje `%PDF-`)
i veličinu (10 MB), otvara fajl pypdf-om da potvrdi da je čitljiv, i vraća `AnalysisResult` sa `fields: []`.
Pydantic modeli prate `contracts/schemas/analysis-result.schema.json`; test poredi model sa šemom.

API ga zove preko tipizovanog `HttpClient`-a sa kratkim rokom (3 s za zdravlje). Analizator nije izložen van
računara: port za lokalni razvoj je vezan samo za `127.0.0.1`.

### 7. WebApp

Vite + React + TypeScript + Tailwind v4, React Router, TanStack Query, `@microsoft/signalr`. Token u
`sessionStorage` (nestaje zatvaranjem kartice; dovoljno za šalter). U razvoju Vite proxy prosleđuje `/api`, `/health`
i `/hubs` ka API-ju, pa nema CORS-a; API ipak ima CORS listu iz podešavanja za slučaj odvojenog hostovanja.
U kontejneru (odluka 11) WebApp je statički bild koji servira nginx; nginx za nepoznate putanje vraća `index.html`
i prosleđuje `/api`, `/health` i `/hubs` (uključujući WebSocket nadogradnju) API-ju, isto kao Vite proxy, pa ni tu
nema CORS-a.

Stranice: Prijava, Šalter (službenik: stanje veze i terminala, probni signal, mesto za QR), Obrasci (admin: mesto
za otpremanje), Stanje sistema (oba).

### 8. Mobilna: Expo dev build

`create-expo-app` (TypeScript, expo-router, tabovi). Moduli: `expo-dev-client`, `expo-sqlite` sa uključenim
SQLCipher-om (config plugin), `expo-secure-store` (ključ baze), `expo-crypto` (slučajni bajtovi),
`expo-local-authentication`, `expo-camera`, `react-native-nfc-manager` (config plugin; samo provera dostupnosti).

```
mobile/src/
  db/         otvaranje šifrovane baze, migracije šeme (profile_values, prepared_requests, history, settings)
  transport/  Transport.ts (interfejs), HttpTransport.ts, NfcTransport.ts (isSupported/isEnabled; ostalo nije isporučeno)
  catalog/    tipizovan pristup katalogu
  api/        klijent za proveru veze
```

`android/` se generiše (`expo prebuild`) i nije u repou. Android dozvoljava nešifrovan HTTP samo u debug varijanti.

*Alternativa:* bare React Native – puna kontrola nad nativnim kodom, ali sporiji početak; tim je izabrao Expo.

Tabovi su Profil, Tap, Istorija i Podešavanja. Saglasnost je korak unutar toka Tap, ne zaseban tab.

### 9. Ugovori pre koda

`contracts/schemas/*.schema.json`: `field-descriptor`, `session-info`, `submission-payload`, `submission-envelope`,
`analysis-result`, `qr-payload`. Dokumenti: `terminal-api.md`, `realtime-events.md`, `crypto.md`, `nfc-apdu.md`
(`PREDLOG`). `crypto.md` sadrži test vektor (ulazi i očekivani šifrat) generisan skriptom u `tools/`, da .NET i
mobilna strana u toku A mogu da se provere jedna prema drugoj bez međusobnog pokretanja.

### 10. Simulator terminala i primeri obrazaca

`tools/terminal-sim` – Node skripta sa `@microsoft/signalr`: čita adresu servera i ključ šaltera iz okruženja,
povezuje se na `/hubs/terminal`, ispisuje događaje; izlazi sa kodom greške ako je veza odbijena.

`tools/sample-forms` – Python skripta koja pravi dva izmišljena AcroForm PDF-a u `samples/` (prijava za upis na
master, zahtev za potvrdu o studiranju), sa oznakom „SIMULACIJA“ i nazivima polja na srpskom. Generisani PDF-ovi
se čuvaju u repou da demo ne zavisi od skripte.

### 11. Kontejneri i Docker Compose

Ceo serverski deo radi u kontejnerima; za pokretanje i za testove backenda Docker je jedini preduslov.

| Servis | Slika / bild | Port na računaru | Healthcheck |
| --- | --- | --- | --- |
| `db` | `postgres:17`, imenovan volumen | `127.0.0.1:5432` (samo lokalni alati) | `pg_isready` |
| `analyzer` | `analyzer/Dockerfile`: `python:3.12-slim` | `127.0.0.1:8000` | `GET /health` |
| `api` | `backend/Dockerfile`: `dotnet/sdk:11.0` (restore, publish) → `dotnet/aspnet:11.0` | `8080` (mreža: terminal, telefon, alati) | `GET /health` |
| `webapp` | `webapp/Dockerfile`: `node:22-alpine` (bild) → `nginx:1.30-alpine` | `8081` (mreža) | `GET /` |

- Build kontekst svih slika je koren repoa (zbog `catalog/`); `.dockerignore` u korenu isključuje `bin/`, `obj/`, `node_modules/`, `.env`, `.git` i `mobile/`.
- Kontejneri aplikacija rade kao neprivilegovan korisnik (`app` u .NET slikama, port 8080 u kontejneru).
- Redosled: `api` čeka zdrav `db`, a `webapp` čeka zdrav `api`. API pri pokretanju sam primenjuje migracije i seed, pa nema posebnog koraka za bazu. API ne čeka analizator; njegovo stanje samo prijavljuje.
- Portovi, adrese i tajne dolaze iz `.env`. Baza i analizator su vezani za `127.0.0.1`, pa nisu dostupni sa drugih uređaja; API i WebApp jesu. Telefon i terminal koriste adresu API-ja direktno, ne preko nginx-a.
- Razvoj sa brzim osvežavanjem: `docker compose up -d db analyzer`, pa `dotnet watch` / `npm run dev` na računaru prema istim portovima.
- Testovi bez lokalnog SDK-a: `docker compose --profile test run --rm backend-tests` pokreće `dotnet test` u slici `dotnet/sdk:11.0` nad serverom baze iz Compose-a; svaki prolaz pravi i briše sopstvene baze, pa podaci sistema ostaju netaknuti. Lokalno (`dotnet test backend`) isti testovi podižu bazu preko Testcontainers-a.
- Mobilna aplikacija i NFC terminal nisu u kontejnerima: rade na Android uređajima i do API-ja dolaze preko lokalne mreže (`expo start` za razvoj mobilne).

*Zašto i WebApp u Compose-u:* jedna komanda podiže sve što službenik koristi na demou, bez Node-a na računaru.
*Zašto nginx, a ne API kao server statike:* WebApp i API ostaju odvojeni projekti i slike, a nginx preuzima ulogu
Vite proxy-ja. *Alternativa:* Vite dev server u kontejneru – osvežavanje kroz bind mount je sporo i nepouzdano na
Docker Desktop-u.

### 12. Interfejsi koji su već u kodu (osnova za paralelni rad)

Backend iz grupe 4 je napisan i 28.11.2026. ručno proveren nad praznom bazom (`tasks.md`, „Stanje i paralelni rad“).
WebApp, mobilna i alati se razvijaju prema oblicima ispod; menjaju se samo uz dogovor, a poruke prema terminalu i
događaji uživo prvo u `contracts/`.

- JSON u REST-u i SignalR-u koristi imena polja u `snake_case` obliku, kao u `contracts/`.
- Enum vrednosti su mala slova (`clerk`, `waiting`), a vreme je ISO 8601 u UTC-u.
- Greške su `application/problem+json` (ProblemDetails) sa poljem `code` gde ga klijent koristi (`invalid_credentials`, `not_implemented`).

| Ruta | Ko | Odgovor |
| --- | --- | --- |
| `GET /health` | javno | `{status, checked_at, components: {api: {status, version, catalog_keys}, database: {status}, analyzer: {status, version, catalog_keys}}}`; `status` je `healthy`, `degraded` (analizator ne radi) ili `unhealthy` (baza ne radi, HTTP 503) |
| `GET /api/catalog` | javno | `{version, field_types, groups, profile_keys}`; stavke su iste kao u `catalog/*.json` |
| `POST /api/auth/login` | javno | telo `{username, password}` → `{access_token, token_type, expires_at, user}`; 401 `invalid_credentials` (ista poruka za pogrešnu lozinku i nepostojeći nalog), 400 ako nešto nedostaje |
| `GET /api/auth/me` | osoblje | `{id, username, display_name, role, institution: {id, slug, name}, desk: {id, name} ili null}`; isti oblik kao `user` iz prijave |
| `GET /api/form-analysis/status` | admin | `{available, version, catalog_keys}` |
| `POST /api/realtime/ping`, `/hubs/desk`, `/hubs/terminal` | službenik / osoblje / terminal | `contracts/realtime-events.md` |
| `GET /api/terminal/me` i ostale rute terminala | terminal | `contracts/terminal-api.md` |
| rute slice-ova `Sessions`, `Submissions`, `Templates`, `Packages` | službenik / admin | 501 `not_implemented` dok ih ne isporuče `mvp-flow-a` i `mvp-flow-c` |

Demo podaci posle seed-a:

- ustanova `fpn` („Fakultet primenjenih nauka – simulacija“) i šalter „Šalter 1“;
- nalog `sluzbenik` (uloga `clerk`, vezan za šalter) i nalog `admin`;
- lozinke i ključ šaltera su vrednosti `Seed__*` iz `.env`;
- token važi 8 sati.

Portovi: API `8080` i WebApp `8081` su dostupni u mreži, a analizator `8000` i baza `5432` samo na `127.0.0.1`.

## Risks / Trade-offs

- [Metro ne prihvati uvoz iz `../catalog`] → rezervna skripta za kopiranje sa testom jednakosti (odluka 2).
- [Expo/SQLCipher/NFC config plugin ne prođe `prebuild` ili Gradle build] → build se proverava u ovoj promeni; ako ne prođe u razumnom vremenu, NFC modul se izdvaja iza provere dostupnosti i beleži kao poznat problem, a QR put ostaje.
- [`JAVA_HOME` na JDK 1.8 ruši Android build] → README navodi JDK 17/21; komanda za build postavlja `JAVA_HOME` samo za taj proces.
- [Početna migracija sa svim entitetima pogreši oblik koji tok A treba] → entiteti prate `TAPNI_SPEC.md` 5.2; izmene idu novom migracijom, ne prepravkom početne.
- [Stanje povezanih terminala u memoriji se gubi pri restartu API-ja] → terminal i simulator se sami ponovo povezuju; prihvatljivo za jednu instancu.
- [iText je AGPL] → zabeleženo u `TAPNI_SPEC.md` 7.5; u ovoj promeni se paket samo registruje iza interfejsa.
- [NFC protokol nije usklađen sa kodom terminala] → `contracts/nfc-apdu.md` nosi oznaku `PREDLOG`; mobilna NFC strana se ne implementira dok se ne uskladi.
- [Testovi API-ja traže Docker (Testcontainers)] → Docker je preduslov i za pokretanje sistema; bez lokalnog SDK-a testovi idu kroz profil `test` (odluka 11); README navodi oba načina.
- [Testovi lokalno i u kontejneru se ponašaju različito] → isti testovi, razlikuje se samo izvor servera baze; oba načina se pokreću pre arhiviranja.
- [Docker Desktop i bild slika troše memoriju, a razvojni računari je imaju malo] → restore paketa je poseban sloj pre kopiranja koda, pa se ponovni bild kešira; za razvoj je dovoljno podići `db` i `analyzer`, a API pokrenuti lokalno.
- [nginx ne prosledi WebSocket nadogradnju za SignalR] → konfiguracija za `/hubs` postavlja zaglavlja `Upgrade` i `Connection`; probni signal se proverava i kroz WebApp iz kontejnera (task 7.5).
- [Tokovi rade paralelno na više računara i menjaju iste fajlove] → svaki tok menja samo svoje foldere, a za zajedničke fajlove (`docker-compose.yml`, migracije, `contracts/`, `catalog/`, `.env.example`) vlasnik i redosled su u `tasks.md`, „Stanje i paralelni rad“.
- [Tok počne rad prema API-ju koji se još menja] → oblici iz odluke 12 su zaključani; izmena ide uz dogovor i, za terminal i događaje uživo, prvo u `contracts/`.

## Open Questions

- Tačan AID i veličina delova u NFC protokolu zavise od koda terminala. Ne utiču na ovu promenu jer se NFC razmena ovde ne implementira.
