# Tasks

## Stanje i paralelni rad (28.11.2026. u 20:50)

**Urađeno:** 1.1, 1.2, 2.1–2.3 i 4.1.

**Kod napisan, testovi nedostaju (4.2–4.8):** kod se bilda bez upozorenja i ručno je proveren nad praznom bazom
(`dotnet run` + `curl`). Provereno je:

- pokretanje sa migracijom i seed-om, i ponovno pokretanje bez dupliranja;
- prijava i odgovori 401/403/501;
- katalog, `/health`, probni signal i oba huba;
- lozinke se čuvaju samo kao heš.

Ti taskovi ostaju nečekirani dok ne postoje automatski testovi iz njihovih provera. Zajednička test infrastruktura je
`WebApplicationFactory` + Testcontainers, uz režim `TAPNI_TEST_POSTGRES` za 6.1.

**Ugovori 3.2:** `contracts/realtime-events.md` i `contracts/terminal-api.md` su napisani. Nedostaje test koji ih
poredi sa kodom.

Interfejs API-ja na koji se ostali tokovi oslanjaju opisan je u `design.md`, odluka 12.

Rad se deli na pet tokova po komponenti. Kad tok završi svoje taskove ovde, nastavlja svojim grupama u `mvp-flow-a`
(vidi tamošnji `tasks.md`), bez čekanja da se ova promena arhivira.

| Tok | Folderi | Preduslovi na računaru | Taskovi ovde | Čeka | Nastavak u `mvp-flow-a` |
| --- | --- | --- | --- | --- | --- |
| A – backend i baza | `backend/`, `global.json`, `docker-compose.yml` (osnova) | .NET 11 SDK 11.0.100, Docker | testovi za 4.2–4.8, test ugovora za 3.2, 4.9, 6.1, pa 6.3 sa tokom B | – | 2–6, posle grupe 1 |
| B – analizator | `analyzer/` | Python 3.12+ (ili samo Docker) | 5.1–5.5, 6.2 | šema `analysis-result` iz 3.1 (za 5.4); 6.1 (za 6.2) | – (tok C obrazaca je `mvp-flow-c`) |
| C – WebApp | `webapp/` | Node 22 + npm | 7.1–7.6 | pokrenut API (vidi ispod); 6.1 (za 7.5) | 8 |
| D – mobilna | `mobile/` | Node 22 + npm, Android SDK 36, JDK 17/21, Android telefon | 9.1–9.7 | – (katalog i `/health` već postoje) | 9–11; 10.1 čeka 3.3 |
| E – ugovori i alati | `contracts/`, `tools/`, `samples/`, `terminal/` | Python 3.12+, Node 22 + npm | 3.1 (prvo `analysis-result`), 3.3, 3.4, 8.1–8.4 | pokrenut API (za 8.1–8.2) | 1 (zaključava ugovore za sve tokove), pa 7 |

Raspodela računara:

- Tok A ide na računar koji već ima .NET 11 SDK i Docker Desktop.
- Tok D ide na računar sa Android SDK-om i JDK 21.
- Tok E može da se podeli na dvoje (ugovori / alati).
- Grupa 10 se radi zajedno na kraju, kad su svi tokovi spojeni u `main`.

**API za tokove C, D i E dok 6.1 ne postoji.** Ovo je provereno na računaru toka A:

```bash
cp .env.example .env
docker run -d --name tapni-db -e POSTGRES_DB=tapni -e POSTGRES_USER=tapni \
  -e POSTGRES_PASSWORD=tapni-demo-lozinka -p 127.0.0.1:5432:5432 postgres:17
set -a; . ./.env; set +a
dotnet run --project backend/src/TapNi.Api        # http://0.0.0.0:8080, demo nalozi iz .env
```

Bez .NET 11 SDK-a koristi se API sa računara toka A preko lokalne mreže (`http://<adresa-računara>:8080`; port 8080
mora biti otvoren u firewall-u). Kad 6.1 postoji, dovoljno je `docker compose up -d --build db api` na bilo kom
računaru sa Docker-om.

**Pravila da se tokovi ne sudaraju:**

- Svaki tok radi na svojoj grani i često spaja male izmene u `main`.
- Tok menja samo svoje foldere. Za zajedničke fajlove važi:
  - `docker-compose.yml` pravi tok A (6.1); tokovi B i C dodaju samo blok svog servisa (6.2, 7.5).
  - EF migracije pravi samo tok A (jedna grana u jednom trenutku, da se snapshot modela ne sudari).
  - `contracts/` menja tok E. Tok kojem treba izmena ugovora javlja je toku E; važi pravilo „prvo `contracts/`, pa kod“.
  - `catalog/` i `.env.example` sme svako da dopuni: nov ključ ide uz kod koji ga koristi (`catalog/README.md`), a nova promenljiva na kraj svoje sekcije.
  - `README.md` u korenu i `TAPNI_SPEC.md` menja jedna osoba, po dogovoru.
- U `tasks.md` svako čekira samo svoje taskove; pri konfliktu se zadržavaju sva čekiranja.

## 1. Koren repoa

- [x] 1.1 Dodati `.gitignore` (bin/obj, node_modules, .expo, android/ios u `mobile/`, `.venv`, `__pycache__`, `.env`), `.editorconfig` i `.dockerignore` (bin/obj, node_modules, `.env`, `.git`, `mobile/`); provera: `git status` posle bildova ne prikazuje generisane fajlove
- [x] 1.2 Dodati `.env.example` sa demo vrednostima (baza, JWT ključ, seed lozinke, ključ šaltera, adrese servisa) i komentarom da su vrednosti samo za demo; provera: `git ls-files` ne sadrži `.env`, a sadrži `.env.example`

## 2. Katalog polja

- [x] 2.1 Napisati `catalog/field-types.json` (MVP tipovi i kasniji, sa oznakom statusa) prema spec-u `field-catalog`; provera: fajl je validan JSON i navodi svih 10 MVP tipova
- [x] 2.2 Napisati `catalog/profile-keys.json` sa početnom listom ključeva (`personal.*`, `document.*`, `address.*`, `contact.*`, `education.*`), oznakama lat/ćir/en, sinonimima i pravilima formata; provera: sadrži `personal.first_name` i `personal.jmbg` sa pravilom 13 cifara
- [x] 2.3 Napisati `catalog/catalog.schema.json` i `catalog/README.md` (kako se dodaje ključ); provera: oba JSON fajla prolaze validaciju prema šemi (test iz 5.4)

## 3. Ugovori

- [ ] 3.1 Napisati JSON šeme u `contracts/schemas/` (`field-descriptor`, `session-info`, `submission-payload`, `submission-envelope`, `analysis-result`, `qr-payload`) sa po jednim primerom u `contracts/examples/`; provera: skripta `tools/validate-contracts` potvrđuje da svaki primer prolazi svoju šemu
- [ ] 3.2 Napisati `contracts/terminal-api.md` i `contracts/realtime-events.md` (rute, zaglavlje `X-Desk-Key`, hubovi, događaji `Ping` i `TerminalStatusChanged`); provera: imena ruta i događaja se poklapaju sa kodom iz grupe 4 (test iz 4.9)
- [ ] 3.3 Napisati `contracts/crypto.md` (ECDH P-256, HKDF-SHA256, AES-256-GCM, kodiranje omotača) i skriptu `tools/crypto-vector` koja generiše test vektor; provera: skripta dešifruje sopstveni vektor i ispisuje isti otvoreni tekst
- [ ] 3.4 Napisati `contracts/nfc-apdu.md` sa oznakom `PREDLOG` i listom tačaka koje treba uskladiti sa kodom terminala; provera: dokument navodi svih pet koraka iz `TAPNI_SPEC.md` 4.6

## 4. Backend API

- [x] 4.1 Napraviti `global.json` u korenu (SDK 11.0.100, Microsoft Testing Platform), `backend/TapNi.slnx`, `Directory.Build.props` (`net11.0`, nullable, upozorenja kao greške), `Directory.Packages.props` (verzije iz `design.md` odluke 3), `src/TapNi.Api` (Minimal API), `tests/TapNi.Api.Tests` (xUnit v3) i lokalni alat `dotnet-ef` 11.0.0; provera: `dotnet build backend` prolazi bez upozorenja tretiranih kao greške
- [ ] 4.2 Dodati `Infrastructure/Persistence`: `AppDbContext`, entitete iz `TAPNI_SPEC.md` 5.2, početnu migraciju i `DbSeeder` (ustanova, šalter, službenik, admin iz podešavanja); provera: test pokreće API nad praznom Postgres bazom (Testcontainers) i nalazi tačno jednu ustanovu, jedan šalter i dva naloga, i posle drugog pokretanja isto
- [ ] 4.3 Dodati `Infrastructure/Catalog` (učitavanje, validacija, provera ključa uključujući prefiks `custom.`) i slice `Catalog` sa `GET /api/catalog`; provera: testovi za ispravan katalog, dupliran ključ, nepoznat tip, `personal.shoe_size` (nevažeći) i `custom.fpn.broj_dosijea` (važeći)
- [ ] 4.4 Dodati `Infrastructure/Security` (JWT, shema `DeskKey`, heširanje) i slice `Auth` sa `POST /api/auth/login` i `GET /api/auth/me`; provera: testovi za ispravnu prijavu, pogrešnu lozinku (ista poruka kao za nepostojeći nalog), poziv bez tokena (401) i ispravan/nepoznat ključ šaltera
- [ ] 4.5 Dodati slice-ove `Sessions`, `Submissions` (uloga `clerk`), `Templates`, `Packages` (uloga `admin`) sa rutama koje vraćaju 501 ProblemDetails; provera: testovi da službenik na ruti obrazaca dobija 403, admin 501, a službenik na ruti sesija 501
- [ ] 4.6 Dodati `Infrastructure/Analyzer` (tipizovan klijent) i slice-ove `Health` (`GET /health`: API, baza, analizator odvojeno) i `FormAnalysis` (`GET /api/form-analysis/status`); provera: testovi sa lažnim analizatorom koji radi i koji ne radi
- [ ] 4.7 Dodati `Infrastructure/Realtime`: `DeskHub`, `TerminalHub`, praćenje povezanih terminala, i slice `Realtime` sa `POST /api/realtime/ping`; provera: test sa dva SignalR klijenta (službenik i terminal istog šaltera) prima `Ping`, klijent drugog šaltera ne prima, a odgovor navodi da li je terminal povezan
- [ ] 4.8 Dodati `Infrastructure/Pdf` sa `IPdfFormFiller` i registrovanom iText implementacijom koja još ne popunjava; provera: projekat se bilda sa iText paketom i servis se razrešava iz kontejnera u testu
- [ ] 4.9 Dodati `backend/Dockerfile` (višefazni: `dotnet/sdk:11.0` → `dotnet/aspnet:11.0`, neprivilegovan korisnik, build kontekst koren repoa, kopira `catalog/`) i `backend/README.md` (pokretanje u kontejneru i lokalno, testovi na oba načina, kako se dodaje slice); provera: `docker build -f backend/Dockerfile .` prolazi i `dotnet test backend` je zelen

## 5. Analizator

- [ ] 5.1 Napraviti `analyzer/` (FastAPI, `pyproject.toml`, struktura `app/`) sa učitavanjem kataloga iz `TAPNI_CATALOG_DIR`; provera: `python -m pytest` pokreće bar jedan test i prolazi
- [ ] 5.2 Dodati Pydantic modele rezultata analize i `GET /health` (verzija, broj ključeva); provera: test da zdravlje vraća broj ključeva jednak broju u katalogu
- [ ] 5.3 Dodati `POST /analyze` (provera tipa, veličine i čitljivosti PDF-a; rezultat sa praznom listom polja); provera: testovi za ispravan PDF, fajl koji nije PDF, prevelik fajl i oštećen PDF
- [ ] 5.4 Dodati testove kataloga (validacija prema `catalog.schema.json`, jedinstvenost ključeva, tipovi postoje) i test da model rezultata odgovara `contracts/schemas/analysis-result.schema.json`; provera: `python -m pytest` zelen
- [ ] 5.5 Dodati `analyzer/Dockerfile` (`python:3.12-slim`, neprivilegovan korisnik) i `analyzer/README.md`; provera: `docker build -f analyzer/Dockerfile .` prolazi i kontejner odgovara na `/health`

## 6. Docker Compose

- [ ] 6.1 Napisati `docker-compose.yml` sa servisima `db` i `api` (healthcheck-ovi, redosled pokretanja, imenovan volumen, baza vezana samo za `127.0.0.1`) i servisom `backend-tests` u profilu `test`; provera: `docker compose up -d --build db api` dovodi oba servisa u stanje `healthy`, a `docker compose --profile test run --rm backend-tests` je zelen bez lokalnog SDK-a i ne menja podatke u bazi sistema
- [ ] 6.2 Dodati servis `analyzer` u Compose (port vezan samo za `127.0.0.1`); provera: `docker compose up -d --build` dovodi `db`, `analyzer` i `api` u stanje `healthy`, a `GET /health` navodi analizator kao dostupan
- [ ] 6.3 Proveriti spoj na živom sistemu: `GET /health` navodi bazu i analizator kao dostupne, `GET /api/catalog` vraća ključeve, prijava demo službenika vraća token; provera: tri `curl` poziva sa očekivanim odgovorima, zabeležena u `README.md` kao brza provera

## 7. WebApp

- [ ] 7.1 Napraviti `webapp/` (Vite + React + TS + Tailwind, React Router, TanStack Query) sa proxy-jem ka API-ju; provera: `npm run build` prolazi
- [ ] 7.2 Dodati prijavu, čuvanje tokena, zaštitu ruta po ulozi i odjavu; provera: testovi (Vitest + Testing Library) da neprijavljen posetilac završava na prijavi i da službenik ne vidi admin deo
- [ ] 7.3 Dodati vezu uživo (`/hubs/desk`) sa prikazom stanja veze i terminala i automatskim ponovnim povezivanjem; provera: test komponente stanja sa lažnom vezom (povezano / prekinuto / terminal povezan)
- [ ] 7.4 Dodati stranice Šalter (probni signal, mesto za QR), Obrasci (mesto za otpremanje) i Stanje sistema (API, baza, analizator); provera: uz pokrenut sistem, prijava demo službenika i klik na probni signal prikazuju primljeni signal
- [ ] 7.5 Dodati `webapp/Dockerfile` (bild `node:22-alpine` → `nginx:1.30-alpine`; nginx servira statiku, za nepoznate putanje vraća `index.html` i prosleđuje `/api`, `/health` i `/hubs` sa WebSocket nadogradnjom) i servis `webapp` u Compose-u (čeka zdrav `api`); provera: posle `docker compose up -d --build` sva četiri servisa su `healthy`, a na adresi WebApp-a iz kontejnera prijava demo službenika radi i probni signal stiže
- [ ] 7.6 Napisati `webapp/README.md` (pokretanje lokalno i u kontejneru, podešavanje adrese API-ja, demo nalozi); provera: komande iz README-ja rade kako su napisane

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

- [ ] 10.1 Napisati `README.md` u korenu (šta je TapNi, brzi start sa Docker-om kao jedinim preduslovom, pregled foldera, demo nalozi, rad u lokalnoj mreži, OpenSpec način rada); provera: prolazak brzog starta na čisto podignutom sistemu
- [ ] 10.2 Proći scenarije svih šest specova ove promene na živom sistemu i zabeležiti šta nije moglo da se proveri bez fizičkog telefona; provera: lista u izveštaju sa ishodom po scenariju
- [ ] 10.3 Pokrenuti `openspec validate bootstrap-architecture --strict`; provera: bez grešaka

## Workflow follow-up

- Ručno proveriti na Android telefonu: pokretanje aplikacije, šifrovanu bazu, proveru veze sa serverom u lokalnoj mreži.
- Arhivirati promenu kad su svi taskovi čekirani (`openspec archive bootstrap-architecture`). Tokovi ne čekaju arhiviranje: svaki nastavlja u `mvp-flow-a` čim završi svoje taskove ovde i čim je tamošnja grupa 1 (ugovori) gotova.
