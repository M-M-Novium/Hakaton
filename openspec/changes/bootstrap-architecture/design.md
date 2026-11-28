# Design

## Context

Polazna tačka je prazan repo sa `TAPNI_SPEC.md` (v1.0), katalogom u prozi i OpenSpec podešavanjem. Motivacija
je u `proposal.md`. Ograničenja koja oblikuju pristup:

- Rok je za manje od jednog dana; skelet mora brzo da postane upotrebljiv za više ljudi i agenata odjednom.
- Na razvojnom računaru postoje .NET SDK 9.0.316, Node 22, Python 3.12, Docker 29 i Android SDK 36. `JAVA_HOME` pokazuje na JDK 1.8; JDK 21 postoji u `C:\Program Files\Java\jdk-21`.
- Kod Kotlin terminala nije u repou, pa se NFC strana ne može uskladiti sada.
- Tvrda pravila iz `TAPNI_SPEC.md` 4.3, 8 i 9: lični podaci samo na telefonu, bez tajni u repou, bez AI-ja u proizvodu.

## Goals / Non-Goals

**Goals:**

- Svaka komponenta se bilda, pokreće i ima bar jedan test koji prolazi.
- Jedna stvarna putanja kroz svaki spoj: WebApp → API → baza, API → analizator, API → WebApp i terminal uživo, mobilna → API.
- Katalog i ugovori postoje pre koda koji ih koristi, da tok A i tok C ne definišu oblike poruka usput.
- Mesta za buduće ponašanje su vidljiva u strukturi (prazni slice-ovi, prazne implementacije iza interfejsa).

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
izolovani i ovako. *Zašto `net9.0`:* to je instalirani SDK; instalacija drugog troši vreme bez dobiti.

Sve entitete iz `TAPNI_SPEC.md` 5.2 uvodi početna migracija, iako ih ova promena ne koristi sve. *Zašto:* jedna
početna migracija umesto tri uporedne iz tri grane, koje bi se sudarile u snapshot-u modela.

### 4. Dve sheme autentifikacije

- `Bearer` (JWT, HS256, ključ iz `Jwt__SigningKey`): osoblje. Tvrdnje: `sub`, `name`, `role`, `institution_id`, `desk_id`.
- `DeskKey` (zaglavlje `X-Desk-Key`; za SignalR i parametar `access_token`, jer pregledač i neki klijenti ne šalju zaglavlja pri WebSocket rukovanju): terminal. Tvrdnje: `desk_id`, `institution_id`, uloga `terminal`.

Lozinke: `PasswordHasher<T>` iz ASP.NET Core Identity (bez ostatka Identity-ja). Ključ šaltera: SHA-256 heš u bazi,
poređenje u konstantnom vremenu; ključ je slučajan i dug, pa spor heš nije potreban. Seed vrednosti dolaze iz
`Seed__ClerkPassword`, `Seed__AdminPassword`, `Seed__DeskKey`.

*Alternativa:* ASP.NET Core Identity u celosti – previše tabela i podešavanja za dva seed-ovana naloga.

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
Docker mreže osim porta za lokalni razvoj.

### 7. WebApp

Vite + React + TypeScript + Tailwind v4, React Router, TanStack Query, `@microsoft/signalr`. Token u
`sessionStorage` (nestaje zatvaranjem kartice; dovoljno za šalter). U razvoju Vite proxy prosleđuje `/api`, `/health`
i `/hubs` ka API-ju, pa nema CORS-a; API ipak ima CORS listu iz podešavanja za slučaj odvojenog hostovanja.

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

### 11. Docker Compose

Servisi `db` (postgres:17, volumen, healthcheck `pg_isready`), `analyzer`, `api` (čeka zdravu bazu). WebApp i
mobilna se pokreću van Compose-a (`npm run dev`, `expo start`) jer im treba brzo osvežavanje. Portovi i tajne iz `.env`.

## Risks / Trade-offs

- [Metro ne prihvati uvoz iz `../catalog`] → rezervna skripta za kopiranje sa testom jednakosti (odluka 2).
- [Expo/SQLCipher/NFC config plugin ne prođe `prebuild` ili Gradle build] → build se proverava u ovoj promeni; ako ne prođe u razumnom vremenu, NFC modul se izdvaja iza provere dostupnosti i beleži kao poznat problem, a QR put ostaje.
- [`JAVA_HOME` na JDK 1.8 ruši Android build] → README navodi JDK 17/21; komanda za build postavlja `JAVA_HOME` samo za taj proces.
- [Početna migracija sa svim entitetima pogreši oblik koji tok A treba] → entiteti prate `TAPNI_SPEC.md` 5.2; izmene idu novom migracijom, ne prepravkom početne.
- [Stanje povezanih terminala u memoriji se gubi pri restartu API-ja] → terminal i simulator se sami ponovo povezuju; prihvatljivo za jednu instancu.
- [iText je AGPL] → zabeleženo u `TAPNI_SPEC.md` 7.5; u ovoj promeni se paket samo registruje iza interfejsa.
- [NFC protokol nije usklađen sa kodom terminala] → `contracts/nfc-apdu.md` nosi oznaku `PREDLOG`; mobilna NFC strana se ne implementira dok se ne uskladi.
- [Testovi API-ja traže Docker (Testcontainers)] → Docker je preduslov i za pokretanje sistema; README to navodi.

## Open Questions

- Tačan AID i veličina delova u NFC protokolu zavise od koda terminala. Ne utiču na ovu promenu jer se NFC razmena ovde ne implementira.
