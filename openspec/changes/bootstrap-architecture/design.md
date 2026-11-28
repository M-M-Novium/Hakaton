# Design

## Context

Polazna tačka je bio prazan repo sa `TAPNI_SPEC.md`, katalogom u prozi i OpenSpec podešavanjem. Motivacija
je u `proposal.md`. Dizajn je 28.11.2026. usklađen sa `TAPNI_SPEC.md` 2.0 (stalan QR kod procesa, Kotlin
aplikacije, bez sesija i šifrovanja u prenosu, jedna uloga osoblja). Ograničenja koja oblikuju pristup:

- Rok je za manje od jednog dana; skelet mora brzo da postane upotrebljiv za više ljudi i agenata odjednom.
- Računari tima nemaju iste alate: zatečeni su .NET SDK 9.0.316 i 10.0.401, a .NET 11 SDK nije instaliran ni na jednom. Svi imaju Docker 29, pa se serverske komponente bildaju i pokreću u kontejnerima (odluka 11).
- Na računaru za Android build postoje Node 22 i Android SDK 36; `JAVA_HOME` pokazuje na JDK 1.8, a JDK 21 postoji u `C:\Program Files\Java\jdk-21`.
- NFC kod (Kotlin) postoji na grani `feat/nfc-komunikacija-20261128`, još nije u `main`-u; ova promena ga smešta u `android/`, a usklađivanje sa novim tokom je u `contracts/nfc-apdu.md`.
- Tvrda pravila iz `TAPNI_SPEC.md` 4.3, 8 i 9: lični podaci samo na telefonu, bez tajni u repou, bez AI-ja u proizvodu.

## Goals / Non-Goals

**Goals:**

- Svaka komponenta se bilda, pokreće i ima bar jedan test koji prolazi.
- Jedna stvarna putanja kroz svaki spoj: WebApp → API → baza, API → analizator, API → WebApp uživo, terminal → API, aplikacija korisnika → API.
- Katalog i ugovori postoje pre koda koji ih koristi, da naredna promena ne definiše oblike poruka usput.
- Mesta za buduće ponašanje su vidljiva u strukturi (prazni slice-ovi, prazne implementacije iza interfejsa).
- Docker je jedini preduslov za pokretanje celog serverskog dela i za testove backenda.

**Non-Goals:**

- Bilo koji deo toka A ili C: polja procesa, podnesci, popunjavanje PDF-a, izvlačenje polja, mapiranje, procesi, profil.
- Predaja odgovora preko NFC-a u TapNi toku (NFC modul se ovde samo smešta u projekat i bilda).
- Šifrovanje u prenosu (van MVP-a), iOS, produkcijsko hostovanje, CI.

## Decisions

### 1. Ravna struktura, bez JS workspaces-a

`backend/`, `webapp/`, `android/`, `analyzer/`, `catalog/`, `contracts/`, `tools/`, `samples/` u korenu.
Svaki JS projekat (`webapp/`, `tools/`) ima svoj `package.json` i `node_modules`. `android/` je jedan Gradle
projekat sa tri modula (odluka 8).

*Zašto:* jedan folder po ulozi znači malo sudara pri spajanju. *Alternativa:* `apps/` + `packages/` sa npm
workspaces – urednije, ali bez koristi u ovom roku.

### 2. Katalog se čita direktno, bez kopija

`catalog/profile-keys.json` i `catalog/field-types.json` su jedini fajlovi. Potrošači:

| Potrošač | Kako dolazi do kataloga |
| --- | --- |
| API | putanja iz podešavanja (`Catalog:Path`); u Docker slici kopiran u `/app/catalog` (build kontekst je koren repoa) |
| Analizator | promenljiva `TAPNI_CATALOG_DIR`; u Docker slici kopiran isto tako |
| WebApp | čita preko `GET /api/catalog` |
| Aplikacija korisnika | Gradle pri bildu uključuje `../../catalog/*.json` kao `assets` (dodatni `srcDir`), pa katalog ulazi u paket bez kopije u repou |
| Terminal | ne treba mu; prenosi odgovor bez tumačenja |

*Zašto:* kopije se razilaze. *Alternativa:* skripta za sinhronizaciju + provera – više pokretnih delova.

Validacija: `catalog/catalog.schema.json` (JSON Schema 2020-12) pokriva strukturu; pravila koja šema ne može
(jedinstvenost ključeva, tip postoji u `field-types.json`) proverava API pri pokretanju i test u `analyzer/`.

### 3. Backend: Minimal API, slice = folder sa jednim `Map...` ulazom

```
backend/src/TapNi.Api/
  Program.cs
  Features/
    Auth/ Catalog/ Health/ Realtime/ FormAnalysis/ Terminal/   ← rade u ovoj promeni
    Templates/ Processes/ Submissions/                          ← rute vraćaju 501 (ProblemDetails)
  Infrastructure/
    Persistence/   AppDbContext, entiteti, migracije, DbSeeder
    Realtime/      DeskHub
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

Početna migracija (već u `main`-u) uvodi entitete starog modela. Druga migracija u ovoj promeni dovodi šemu na
`TAPNI_SPEC.md` 2.0, odeljak 5.2: `form_packages` postaje `processes` uz `process_templates`, `form_templates` dobija
stanje i potvrđeno mapiranje, `submissions` dobija nov oblik uz `submission_documents`, a `sessions` se uklanja.
*Zašto jedna migracija sa svim:* uloge 1 i 2 posle toga rade na različitim slice-ovima bez nove migracije i bez
sudara u snapshot-u modela. Migracije pravi samo uloga 1.

### 4. Dve sheme autentifikacije

- `Bearer` (JWT, HS256, ključ iz `Jwt__SigningKey`): šalterski radnik. Tvrdnje: `sub`, `name`, `role` (uvek `clerk`), `institution_id`, `desk_id`.
- `DeskKey` (zaglavlje `X-Desk-Key`): terminal, samo na rutama `/api/terminal/*`. Tvrdnje: `desk_id`, `institution_id`, uloga `terminal`.

Postoji jedna uloga osoblja. Uloga `admin`, njen seed nalog i politike po ulozi se uklanjaju: sve službene rute
traže samo prijavljenog radnika, a svaki radnik ima šalter.

Lozinke: `PasswordHasher<T>` iz ASP.NET Core Identity (bez ostatka Identity-ja). Ključ šaltera: SHA-256 heš u bazi,
poređenje u konstantnom vremenu; ključ je slučajan i dug, pa spor heš nije potreban. Seed vrednosti dolaze iz
`Seed__ClerkPassword` i `Seed__DeskKey` (`Seed__AdminPassword` se uklanja iz `.env.example`).

*Alternativa:* ASP.NET Core Identity u celosti – previše tabela i podešavanja za jedan seed-ovan nalog.

Podrazumevana politika autorizacije traži prijavu osoblja, pa nova ruta bez izričite politike nije slučajno javna.
Javne su samo `/health`, `/api/catalog`, `/api/auth/login` i (od `mvp-flow-a`) `/api/public/*`. Terminal proverava
svoj ključ rutom `GET /api/terminal/me` (`contracts/terminal-api.md`).

### 5. Kanal uživo: jedan hub, grupa po šalteru

`/hubs/desk` – radnik (`Bearer`). Pri povezivanju klijent ulazi u grupu `desk:{deskId}`.

Događaj u ovoj promeni: `Ping`. Probni signal ide REST-om (`POST /api/realtime/ping`) pa kroz hub, da se proveri
ceo put, a ne samo WebSocket. Imena i oblik događaja su u `contracts/realtime-events.md`; `mvp-flow-a` dodaje
`SubmissionReceived` i `SubmissionRemoved`.

Terminal se ne povezuje na kanal uživo: po novom toku samo šalje HTTP zahtev. Postojeći `TerminalHub`, praćenje
povezanih terminala, događaj `TerminalStatusChanged` i polje `terminal_connected` se uklanjaju (task 4.11).
*Alternativa:* ostaviti ih neiskorišćene – mrtav kod sa sopstvenom autentifikacijom koji bi neko morao da održava.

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

Stranice: Prijava, Šalter (stanje veze uživo, probni signal, mesto za listu podnesaka), Obrasci i Procesi (mesta
za tok C), Stanje sistema. Sve su dostupne jednoj ulozi.

### 8. Android: jedan Gradle projekat, tri modula

```
android/
  settings.gradle.kts, build.gradle.kts, gradle/ (wrapper)
  nfc-core/        Kotlin biblioteka: ApduProtocol, ApduCodec, Transfer (deljenje na delove, SHA-256)
  terminal-app/    aplikacija terminala: Reader Mode, podešavanja (adresa servera, ključ šaltera), HTTP klijent
  user-app/        aplikacija korisnika: Jetpack Compose, Room + SQLCipher, biometrija, skener QR koda, HCE servis
```

NFC kod sa grane `feat/nfc-komunikacija-20261128` se premešta ovde: `protocol/` u `nfc-core`, čitač i koordinator u
`terminal-app`, HCE servis u `user-app`. Probni Node server i stranica se ne prenose.

Aplikacija korisnika u ovoj promeni: četiri dela (Profil, Skeniraj, Pripremljeno, Istorija), otvaranje šifrovane
baze, katalog iz `assets`, provera da telefon podržava HCE i da je NFC uključen. Zavisnosti: Room, SQLCipher za
Android (`net.zetetic:sqlcipher-android`), `androidx.biometric`, skener QR koda bez Google Play servisa
(`zxing-android-embedded`), OkHttp, `kotlinx.serialization`.

Aplikacija terminala u ovoj promeni: podešavanja i provera ključa rutom `GET /api/terminal/me`.

Obe aplikacije dozvoljavaju nešifrovan HTTP samo u debug varijanti. Za build treba JDK 17 ili 21.

*Zašto dve aplikacije:* korisnik i šalter imaju različite ekrane, dozvole i životni ciklus; zajednički je samo
protokol. *Alternativa:* jedna aplikacija sa dva režima (kako je NFC projekat nastao) – manje Gradle podešavanja,
ali dve uloge bi menjale iste fajlove.

### 9. Ugovori pre koda

`contracts/schemas/*.schema.json`: `qr-payload`, `field-descriptor`, `process-fields`, `submission`,
`submission-receipt`, `problem`, `analysis-result`, svaka sa primerom u `contracts/examples/`. Dokumenti:
`staff-api.md`, `phone-api.md`, `terminal-api.md`, `realtime-events.md`, `nfc-apdu.md` (`PREDLOG`).

`tools/validate-contracts` (Node, Ajv) proverava šeme, primere i pravila koja šema ne izražava: ključevi i tipovi
postoje u katalogu, primer odgovora odgovara primeru polja procesa, tekst QR koda odgovara raščlanjenom obliku.
Ugovori pokrivaju i rute koje isporučuje `mvp-flow-a`, da uloge mogu da rade paralelno prema zaključanom obliku.

### 10. Simulator terminala i primeri obrazaca

`tools/terminal-sim` – Node skripta bez dodatnih zavisnosti: čita adresu servera i ključ šaltera iz okruženja i
rutom `GET /api/terminal/me` proverava ključ; izlazi sa kodom greške ako je ključ odbijen. Od `mvp-flow-a` šalje i
odgovor na `POST /api/terminal/submissions`, pa zamenjuje telefon i NFC u razvoju servera i WebApp-a.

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

- Build kontekst svih slika je koren repoa (zbog `catalog/`); `.dockerignore` u korenu isključuje `bin/`, `obj/`, `node_modules/`, `.env`, `.git` i `android/` (task 1.3 menja `mobile/` u `android/`).
- Kontejneri aplikacija rade kao neprivilegovan korisnik (`app` u .NET slikama, port 8080 u kontejneru).
- Redosled: `api` čeka zdrav `db`, a `webapp` čeka zdrav `api`. API pri pokretanju sam primenjuje migracije i seed, pa nema posebnog koraka za bazu. API ne čeka analizator; njegovo stanje samo prijavljuje.
- Portovi, adrese i tajne dolaze iz `.env`. Baza i analizator su vezani za `127.0.0.1`, pa nisu dostupni sa drugih uređaja; API i WebApp jesu. Telefon i terminal koriste adresu API-ja direktno, ne preko nginx-a.
- Razvoj sa brzim osvežavanjem: `docker compose up -d db analyzer`, pa `dotnet watch` / `npm run dev` na računaru prema istim portovima.
- Testovi bez lokalnog SDK-a: `docker compose --profile test run --rm backend-tests` pokreće `dotnet test` u slici `dotnet/sdk:11.0` nad serverom baze iz Compose-a; svaki prolaz pravi i briše sopstvene baze, pa podaci sistema ostaju netaknuti. Lokalno (`dotnet test backend`) isti testovi podižu bazu preko Testcontainers-a.
- Android aplikacije (korisnik i terminal) nisu u kontejnerima: rade na telefonima i do API-ja dolaze preko lokalne mreže.

*Zašto i WebApp u Compose-u:* jedna komanda podiže sve što radnik koristi na demou, bez Node-a na računaru.
*Zašto nginx, a ne API kao server statike:* WebApp i API ostaju odvojeni projekti i slike, a nginx preuzima ulogu
Vite proxy-ja. *Alternativa:* Vite dev server u kontejneru – osvežavanje kroz bind mount je sporo i nepouzdano na
Docker Desktop-u.

### 12. Interfejsi koji su već u kodu (osnova za paralelni rad)

Backend iz grupe 4 je napisan i 28.11.2026. ručno proveren nad praznom bazom (`tasks.md`, „Stanje“). WebApp,
Android aplikacije i alati se razvijaju prema oblicima ispod i prema `contracts/`; menjaju se samo uz dogovor i
prvo u `contracts/`.

- JSON u REST-u i SignalR-u koristi imena polja u `snake_case` obliku, kao u `contracts/`.
- Enum vrednosti su mala slova (`clerk`, `received`), a vreme je ISO 8601 u UTC-u.
- Greške su `application/problem+json` (ProblemDetails) sa poljem `code` gde ga klijent koristi (`invalid_credentials`, `not_implemented`).

| Ruta | Ko | Odgovor |
| --- | --- | --- |
| `GET /health` | javno | `{status, checked_at, components: {api: {status, version, catalog_keys}, database: {status}, analyzer: {status, version, catalog_keys}}}`; `status` je `healthy`, `degraded` (analizator ne radi) ili `unhealthy` (baza ne radi, HTTP 503) |
| `GET /api/catalog` | javno | `{version, field_types, groups, profile_keys}`; stavke su iste kao u `catalog/*.json` |
| `POST /api/auth/login` | javno | telo `{username, password}` → `{access_token, token_type, expires_at, user}`; 401 `invalid_credentials` (ista poruka za pogrešnu lozinku i nepostojeći nalog), 400 ako nešto nedostaje |
| `GET /api/auth/me` | radnik | `{id, username, display_name, role, institution: {id, slug, name}, desk: {id, name}}`; isti oblik kao `user` iz prijave |
| `GET /api/form-analysis/status` | radnik | `{available, version, catalog_keys}` |
| `POST /api/realtime/ping`, `/hubs/desk` | radnik | `contracts/realtime-events.md` |
| `GET /api/terminal/me` | terminal | `contracts/terminal-api.md` |
| rute slice-ova `Submissions`, `Templates`, `Processes`, `POST /api/terminal/submissions`, `/api/public/*` | radnik / terminal / javno | 501 `not_implemented` dok ih ne isporuči `mvp-flow-a`; oblik je u `contracts/` |

Šta se u već napisanom kodu menja zbog `TAPNI_SPEC.md` 2.0 (taskovi 4.10–4.12): jedna uloga umesto dve, uklanjanje
huba terminala i druga migracija. Do tada kod i dalje ima rute `Sessions` i `/hubs/terminal`, a baza ograničenje `ck_users_role` koje dozvoljava i `admin` (uloga je iz koda uklonjena u 4.10);
klijenti ih ne koriste. Slice `Packages` je uklonjen u 4.5 (zamenio ga je `Processes`).

Demo podaci posle seed-a:

- ustanova `fpn` („Fakultet primenjenih nauka – simulacija“) i šalter „Šalter 1“;
- nalog `sluzbenik` (uloga `clerk`, vezan za šalter);
- lozinka i ključ šaltera su vrednosti `Seed__*` iz `.env`;
- token važi 8 sati.

Portovi: API `8080` i WebApp `8081` su dostupni u mreži, a analizator `8000` i baza `5432` samo na `127.0.0.1`.

## Risks / Trade-offs

- [Android build ne prođe sa SQLCipher-om, Room-om ili skenerom] → build sva tri modula se proverava u ovoj promeni (task 9.6); ako neka zavisnost ne prođe u razumnom vremenu, beleži se u `android/README.md` kao poznat problem sa zamenom.
- [`JAVA_HOME` na JDK 1.8 ruši Android build] → README navodi JDK 17/21; komanda za build postavlja `JAVA_HOME` samo za taj proces.
- [Premeštanje NFC koda u `android/` pokvari ono što je radilo između dva telefona] → premešta ga njegov autor (uloga 5), uz postojeći jedinični test protokola i ručnu probu na dva telefona pre spajanja.
- [Druga migracija menja tabele koje kod već koristi] → pravi je samo uloga 1, u jednom PR-u sa izmenom entiteta i seed-a; ostale uloge posle toga povlače `main`.
- [iText je AGPL] → zabeleženo u `TAPNI_SPEC.md` 7.5; u ovoj promeni se paket samo registruje iza interfejsa.
- [NFC kod nije usklađen sa novim tokom (čitanje bez prethodnog zahteva)] → `contracts/nfc-apdu.md` nosi oznaku `PREDLOG` i listu tačaka; server i WebApp se do tada razvijaju uz simulator terminala.
- [Nema rezervnog puta bez NFC-a] → simulator pokriva razvoj; za demo je obavezan snimak (`TAPNI_SPEC.md` 9).
- [Testovi API-ja traže Docker (Testcontainers)] → Docker je preduslov i za pokretanje sistema; bez lokalnog SDK-a testovi idu kroz profil `test` (odluka 11); README navodi oba načina.
- [Testovi lokalno i u kontejneru se ponašaju različito] → isti testovi, razlikuje se samo izvor servera baze; oba načina se pokreću pre arhiviranja.
- [Docker Desktop i bild slika troše memoriju, a razvojni računari je imaju malo] → restore paketa je poseban sloj pre kopiranja koda, pa se ponovni bild kešira; za razvoj je dovoljno podići `db` i `analyzer`, a API pokrenuti lokalno.
- [nginx ne prosledi WebSocket nadogradnju za SignalR] → konfiguracija za `/hubs` postavlja zaglavlja `Upgrade` i `Connection`; probni signal se proverava i kroz WebApp iz kontejnera (task 7.5).
- [Pet uloga radi paralelno i menja iste fajlove] → svaka uloga menja samo svoje foldere, a za zajedničke fajlove (`docker-compose.yml`, migracije, `contracts/`, `catalog/`, `.env.example`) vlasnik je naveden u `tasks.md`, „Uloge“.
- [Dve uloge rade u `backend/`] → podeljene su po slice-ovima (odluka 3); zajedničku infrastrukturu i migracije menja samo uloga 1.
- [Uloga počne rad prema API-ju koji se još menja] → oblici iz odluke 12 i `contracts/` su zaključani; izmena ide uz dogovor i prvo u `contracts/`.

## Open Questions

- Konačan AID i mesto HCE servisa (`user-app` ili `nfc-core`) dogovaraju uloge 4 i 5 (`contracts/nfc-apdu.md`). Ne utiču na ovu promenu jer se predaja odgovora ovde ne implementira.
