# Tasks

## 1. Koren repoa

- [ ] 1.1 Dodati `.gitignore` (bin/obj, node_modules, .expo, android/ios u `mobile/`, `.venv`, `__pycache__`, `.env`) i `.editorconfig`; provera: `git status` posle bildova ne prikazuje generisane fajlove
- [ ] 1.2 Dodati `.env.example` sa demo vrednostima (baza, JWT ključ, seed lozinke, ključ šaltera, adrese servisa) i komentarom da su vrednosti samo za demo; provera: `git ls-files` ne sadrži `.env`, a sadrži `.env.example`

## 2. Katalog polja

- [ ] 2.1 Napisati `catalog/field-types.json` (MVP tipovi i kasniji, sa oznakom statusa) prema spec-u `field-catalog`; provera: fajl je validan JSON i navodi svih 10 MVP tipova
- [ ] 2.2 Napisati `catalog/profile-keys.json` sa početnom listom ključeva (`personal.*`, `document.*`, `address.*`, `contact.*`, `education.*`), oznakama lat/ćir/en, sinonimima i pravilima formata; provera: sadrži `personal.first_name` i `personal.jmbg` sa pravilom 13 cifara
- [ ] 2.3 Napisati `catalog/catalog.schema.json` i `catalog/README.md` (kako se dodaje ključ); provera: oba JSON fajla prolaze validaciju prema šemi (test iz 5.4)

## 3. Ugovori

- [ ] 3.1 Napisati JSON šeme u `contracts/schemas/` (`field-descriptor`, `session-info`, `submission-payload`, `submission-envelope`, `analysis-result`, `qr-payload`) sa po jednim primerom u `contracts/examples/`; provera: skripta `tools/validate-contracts` potvrđuje da svaki primer prolazi svoju šemu
- [ ] 3.2 Napisati `contracts/terminal-api.md` i `contracts/realtime-events.md` (rute, zaglavlje `X-Desk-Key`, hubovi, događaji `Ping` i `TerminalStatusChanged`); provera: imena ruta i događaja se poklapaju sa kodom iz grupe 4 (test iz 4.9)
- [ ] 3.3 Napisati `contracts/crypto.md` (ECDH P-256, HKDF-SHA256, AES-256-GCM, kodiranje omotača) i skriptu `tools/crypto-vector` koja generiše test vektor; provera: skripta dešifruje sopstveni vektor i ispisuje isti otvoreni tekst
- [ ] 3.4 Napisati `contracts/nfc-apdu.md` sa oznakom `PREDLOG` i listom tačaka koje treba uskladiti sa kodom terminala; provera: dokument navodi svih pet koraka iz `TAPNI_SPEC.md` 4.6

## 4. Backend API

- [ ] 4.1 Napraviti `backend/TapNi.sln`, `src/TapNi.Api` (net9.0, Minimal API) i `tests/TapNi.Api.Tests` (xUnit); provera: `dotnet build backend` prolazi bez upozorenja tretiranih kao greške
- [ ] 4.2 Dodati `Infrastructure/Persistence`: `AppDbContext`, entitete iz `TAPNI_SPEC.md` 5.2, početnu migraciju i `DbSeeder` (ustanova, šalter, službenik, admin iz podešavanja); provera: test pokreće API nad praznom Postgres bazom (Testcontainers) i nalazi tačno jednu ustanovu, jedan šalter i dva naloga, i posle drugog pokretanja isto
- [ ] 4.3 Dodati `Infrastructure/Catalog` (učitavanje, validacija, provera ključa uključujući prefiks `custom.`) i slice `Catalog` sa `GET /api/catalog`; provera: testovi za ispravan katalog, dupliran ključ, nepoznat tip, `personal.shoe_size` (nevažeći) i `custom.fpn.broj_dosijea` (važeći)
- [ ] 4.4 Dodati `Infrastructure/Security` (JWT, shema `DeskKey`, heširanje) i slice `Auth` sa `POST /api/auth/login` i `GET /api/auth/me`; provera: testovi za ispravnu prijavu, pogrešnu lozinku (ista poruka kao za nepostojeći nalog), poziv bez tokena (401) i ispravan/nepoznat ključ šaltera
- [ ] 4.5 Dodati slice-ove `Sessions`, `Submissions` (uloga `clerk`), `Templates`, `Packages` (uloga `admin`) sa rutama koje vraćaju 501 ProblemDetails; provera: testovi da službenik na ruti obrazaca dobija 403, admin 501, a službenik na ruti sesija 501
- [ ] 4.6 Dodati `Infrastructure/Analyzer` (tipizovan klijent) i slice-ove `Health` (`GET /health`: API, baza, analizator odvojeno) i `FormAnalysis` (`GET /api/form-analysis/status`); provera: testovi sa lažnim analizatorom koji radi i koji ne radi
- [ ] 4.7 Dodati `Infrastructure/Realtime`: `DeskHub`, `TerminalHub`, praćenje povezanih terminala, i slice `Realtime` sa `POST /api/realtime/ping`; provera: test sa dva SignalR klijenta (službenik i terminal istog šaltera) prima `Ping`, klijent drugog šaltera ne prima, a odgovor navodi da li je terminal povezan
- [ ] 4.8 Dodati `Infrastructure/Pdf` sa `IPdfFormFiller` i registrovanom iText implementacijom koja još ne popunjava; provera: projekat se bilda sa iText paketom i servis se razrešava iz kontejnera u testu
- [ ] 4.9 Dodati `backend/Dockerfile` (build kontekst koren repoa, kopira `catalog/`) i `backend/README.md` (pokretanje, testovi, kako se dodaje slice); provera: `docker build -f backend/Dockerfile .` prolazi i `dotnet test backend` je zelen

## 5. Analizator

- [ ] 5.1 Napraviti `analyzer/` (FastAPI, `pyproject.toml`, struktura `app/`) sa učitavanjem kataloga iz `TAPNI_CATALOG_DIR`; provera: `python -m pytest` pokreće bar jedan test i prolazi
- [ ] 5.2 Dodati Pydantic modele rezultata analize i `GET /health` (verzija, broj ključeva); provera: test da zdravlje vraća broj ključeva jednak broju u katalogu
- [ ] 5.3 Dodati `POST /analyze` (provera tipa, veličine i čitljivosti PDF-a; rezultat sa praznom listom polja); provera: testovi za ispravan PDF, fajl koji nije PDF, prevelik fajl i oštećen PDF
- [ ] 5.4 Dodati testove kataloga (validacija prema `catalog.schema.json`, jedinstvenost ključeva, tipovi postoje) i test da model rezultata odgovara `contracts/schemas/analysis-result.schema.json`; provera: `python -m pytest` zelen
- [ ] 5.5 Dodati `analyzer/Dockerfile` i `analyzer/README.md`; provera: `docker build -f analyzer/Dockerfile .` prolazi i kontejner odgovara na `/health`

## 6. Docker Compose

- [ ] 6.1 Napisati `docker-compose.yml` (db, analyzer, api sa healthcheck-ovima i redosledom pokretanja); provera: `docker compose up -d --build` dovodi sva tri servisa u stanje `healthy`
- [ ] 6.2 Proveriti spoj na živom sistemu: `GET /health` navodi bazu i analizator kao dostupne, `GET /api/catalog` vraća ključeve, prijava demo službenika vraća token; provera: tri `curl` poziva sa očekivanim odgovorima, zabeležena u `README.md` kao brza provera

## 7. WebApp

- [ ] 7.1 Napraviti `webapp/` (Vite + React + TS + Tailwind, React Router, TanStack Query) sa proxy-jem ka API-ju; provera: `npm run build` prolazi
- [ ] 7.2 Dodati prijavu, čuvanje tokena, zaštitu ruta po ulozi i odjavu; provera: testovi (Vitest + Testing Library) da neprijavljen posetilac završava na prijavi i da službenik ne vidi admin deo
- [ ] 7.3 Dodati vezu uživo (`/hubs/desk`) sa prikazom stanja veze i terminala i automatskim ponovnim povezivanjem; provera: test komponente stanja sa lažnom vezom (povezano / prekinuto / terminal povezan)
- [ ] 7.4 Dodati stranice Šalter (probni signal, mesto za QR), Obrasci (mesto za otpremanje) i Stanje sistema (API, baza, analizator); provera: uz pokrenut sistem, prijava demo službenika i klik na probni signal prikazuju primljeni signal
- [ ] 7.5 Napisati `webapp/README.md` (pokretanje, podešavanje adrese API-ja, demo nalozi); provera: komande iz README-ja rade kako su napisane

## 8. Simulator terminala i primeri obrazaca

- [ ] 8.1 Napisati `tools/terminal-sim` (Node, `@microsoft/signalr`, ključ šaltera iz okruženja); provera: uz pokrenut sistem ispisuje „povezan“, a sa pogrešnim ključem izlazi sa kodom greške
- [ ] 8.2 Proveriti probni signal od kraja do kraja: prijava preko API-ja, `POST /api/realtime/ping`, simulator ispisuje signal; provera: izlaz simulatora sadrži primljeni `Ping`
- [ ] 8.3 Napisati `tools/sample-forms` i generisati dva izmišljena AcroForm PDF-a u `samples/` sa oznakom „SIMULACIJA“; provera: pypdf u oba fajla nalazi polja sa očekivanim nazivima
- [ ] 8.4 Napisati `terminal/README.md` (šta ide u folder, veze ka `contracts/`, kako se dobija ključ šaltera, kako se proverava prema simulatoru) i `tools/README.md`; provera: svaka putanja navedena u README-ju postoji

## 9. Mobilna aplikacija

- [ ] 9.1 Napraviti `mobile/` (Expo, TypeScript, expo-router, četiri taba na srpskom) i podesiti module iz `design.md` odluke 8 u `app.json`; provera: `npx tsc --noEmit` i `npx expo-doctor` prolaze
- [ ] 9.2 Dodati `src/db` (ključ u sigurnom skladištu, šifrovana baza, šema tabela); provera: jedinični test logike ključa (generiše se jednom, zatim se ponovo koristi) sa lažnim skladištem
- [ ] 9.3 Dodati `src/catalog` (uvoz iz `../catalog`) i prikaz polja profila sa oznakama iz kataloga na ekranu Profil; provera: test da modul vraća iste ključeve kao `catalog/profile-keys.json`
- [ ] 9.4 Dodati ekran Podešavanja (adresa servera, čuvanje, provera veze sa rokom od 10 s) i `src/api`; provera: testovi za dostupan server, nedostupan server i istek roka, i da zahtev ne nosi podatke profila
- [ ] 9.5 Dodati `src/transport` (interfejs, `HttpTransport`, `NfcTransport` sa proverom dostupnosti) i ekran Tap koji prikazuje dostupne načine i poruku da prenos još nije isporučen; provera: testovi za uređaj sa NFC-om, bez NFC-a i sa isključenim NFC-om
- [ ] 9.6 Proveriti Android build: `npx expo prebuild -p android` i `gradlew assembleDebug` sa JDK 21; provera: nastaje debug APK, ili je tačna greška zabeležena u `mobile/README.md` kao poznat problem
- [ ] 9.7 Napisati `mobile/README.md` (preduslovi, JDK, dev build, podešavanje adrese servera na telefonu); provera: komande iz README-ja rade kako su napisane

## 10. Dokumentacija korena i završna provera

- [ ] 10.1 Napisati `README.md` u korenu (šta je TapNi, brzi start, pregled foldera, demo nalozi, rad u lokalnoj mreži, OpenSpec način rada); provera: prolazak brzog starta na čisto podignutom sistemu
- [ ] 10.2 Proći scenarije svih šest specova ove promene na živom sistemu i zabeležiti šta nije moglo da se proveri bez fizičkog telefona; provera: lista u izveštaju sa ishodom po scenariju
- [ ] 10.3 Pokrenuti `openspec validate bootstrap-architecture --strict`; provera: bez grešaka

## Workflow follow-up

- Ručno proveriti na Android telefonu: pokretanje aplikacije, šifrovanu bazu, proveru veze sa serverom u lokalnoj mreži.
- Arhivirati promenu kad tim potvrdi skelet (`openspec archive bootstrap-architecture`), pa primeniti `mvp-flow-a`.
