# Tasks

## Stanje (28.11.2026. uveče)

Promena je usklađena sa `TAPNI_SPEC.md` 2.0 (stalan QR kod procesa, Kotlin aplikacije, bez sesija i šifrovanja u
prenosu, jedna uloga). Taskovi koji su zbog toga izmenjeni ili dodati nose oznaku **(2.0)**.

**Urađeno:** 1.1–1.3, 2.1–2.3, 3.1–3.3 i 4.1–4.12.

**Testovi backend-a (4.2–4.12):** svaki task ima automatske testove iz svoje provere (`backend/tests`). Zajednička test infrastruktura je `WebApplicationFactory` + Testcontainers, uz režim `TAPNI_TEST_POSTGRES` za Compose (`docker compose --profile test run --build --rm backend-tests`).

**Postojeći kod koji 2.0 menja:** urađeno u 4.10–4.12 (jedna uloga, bez huba terminala, druga migracija `ProcessModel` po modelu iz `TAPNI_SPEC.md` 5.2).

**NFC kod** postoji na grani `feat/nfc-komunikacija-20261128` (folder `nfc komunikacija/`) i još nije u `main`-u;
uloga 5 ga premešta u `android/` (9.1–9.2).

## Uloge

Posao je podeljen na pet uloga. Svaka ima svoje foldere, svoje taskove ovde i svoje grupe u `mvp-flow-a`; kad završi
taskove ovde, nastavlja tamo bez čekanja da se ova promena arhivira. Imena upisuje tim.

| Uloga | Folderi | Preduslovi na računaru | Taskovi ovde | Nastavak u `mvp-flow-a` |
| --- | --- | --- | --- | --- |
| **1 – Backend: jezgro i podnesci** | `backend/` (infrastruktura; slice-ovi `Auth`, `Health`, `Realtime`, `Terminal`, `Submissions`, `Catalog`), `global.json`, `docker-compose.yml`, EF migracije | .NET 11 SDK ili samo Docker | 4.2–4.12, 6.1, 6.3 | grupe 1 i 2 |
| **2 – Backend: obrasci, procesi i analizator** | `backend/` (slice-ovi `Templates`, `Processes`, `FormAnalysis`), `analyzer/`, `samples/`, `tools/sample-forms` | Python 3.12+, .NET 11 SDK ili Docker | 5.1–5.5, 6.2, 8.3 | grupe 3 i 4 |
| **3 – WebApp** | `webapp/` | Node 22 + npm | 7.1–7.6 | grupe 5 i 6 |
| **4 – Android: aplikacija korisnika** | `android/user-app/` | Android Studio, JDK 17/21, Android telefon sa NFC-om | 9.3–9.5 | grupe 7 i 8 |
| **5 – Android: NFC modul i terminal; ugovori i alati** | `android/nfc-core/`, `android/terminal-app/`, koren `android/`, `contracts/`, `tools/` | Android Studio, JDK 17/21, dva Android telefona sa NFC-om, Node 22 | 9.1, 9.2, 9.6–9.8, 8.1, 8.2, 8.4 | grupe 9 i 10 |

Grupa 10 ovde i grupa 11 u `mvp-flow-a` su zajedničke završne provere.

**Ko koga čeka:**

- Uloga 1 prvo radi 4.10–4.12 (jedna uloga, bez huba terminala, druga migracija) i 6.1 (Compose), jer tek tada ostali imaju API u kontejneru.
- Uloga 4 čeka 9.1 (Gradle projekat) od uloge 5; do tada može da radi ekrane u praznom Compose projektu na svojoj grani.
- Uloga 2 za 5.4 koristi `contracts/schemas/analysis-result.schema.json`, koja već postoji.
- Uloge 3, 4 i 5 ne čekaju backend: rade prema `contracts/` i primerima u `contracts/examples/`.

**API dok 6.1 ne postoji** (provereno na računaru na kom je backend nastao):

```bash
cp .env.example .env
docker run -d --name tapni-db -e POSTGRES_DB=tapni -e POSTGRES_USER=tapni \
  -e POSTGRES_PASSWORD=tapni-demo-lozinka -p 127.0.0.1:5432:5432 postgres:17
set -a; . ./.env; set +a
dotnet run --project backend/src/TapNi.Api        # http://0.0.0.0:8080, demo nalog iz .env
```

Bez .NET 11 SDK-a koristi se API sa tog računara preko lokalne mreže (`http://<adresa-računara>:8080`; port 8080
mora biti otvoren u firewall-u). Kad 6.1 postoji, dovoljno je `docker compose up -d --build db api`.

**Pravila da se uloge ne sudaraju:**

- Svaka uloga radi na svojoj grani i šalje male pull request-ove u `main`; spaja ih onaj koga tim odredi.
- Uloga menja samo svoje foldere. Za zajedničke fajlove važi:
  - **`backend/`:** uloge 1 i 2 su podeljene po slice-ovima. `Infrastructure/`, `Program.cs` i EF migracije menja samo uloga 1; uloga 2 javlja šta joj treba.
  - **`docker-compose.yml`:** pravi uloga 1 (6.1); uloge 2 i 3 dodaju samo blok svog servisa (6.2, 7.5).
  - **`contracts/`:** vlasnik je uloga 5. Izmenu može da predloži svako; važi pravilo „prvo `contracts/`, pa kod“ i `npm run check` u `tools/`.
  - **`catalog/` i `.env.example`:** sme svako da dopuni: nov ključ ide uz kod koji ga koristi (`catalog/README.md`), a nova promenljiva na kraj svoje sekcije.
  - **`android/`:** koren projekta (`settings.gradle.kts`, verzije) menja uloga 5; uloge 4 i 5 rade u svojim modulima.
  - **`README.md` u korenu i `TAPNI_SPEC.md`:** menja jedna osoba, po dogovoru.
- Uz svaku izmenu ponašanja ili oblika poruke, isti PR ažurira `TAPNI_SPEC.md`, `contracts/` i ovu promenu.
- U `tasks.md` svako čekira samo svoje taskove; pri konfliktu se zadržavaju sva čekiranja.

## 1. Koren repoa

- [x] 1.1 Dodati `.gitignore` (bin/obj, node_modules, `.venv`, `__pycache__`, `.env`), `.editorconfig` i `.dockerignore` (bin/obj, node_modules, `.env`, `.git`); provera: `git status` posle bildova ne prikazuje generisane fajlove
- [x] 1.2 Dodati `.env.example` sa demo vrednostima (baza, JWT ključ, seed lozinke, ključ šaltera, adrese servisa) i komentarom da su vrednosti samo za demo; provera: `git ls-files` ne sadrži `.env`, a sadrži `.env.example`
- [x] 1.3 **(2.0)** Uskladiti `.gitignore` i `.dockerignore` sa Android projektom: umesto `mobile/` ignorisati `android/.gradle/`, `android/**/build/`, `android/local.properties`, APK i keystore fajlove, a `android/` isključiti iz Docker konteksta; provera: `.gitignore` i `.dockerignore` više ne pominju `mobile`

## 2. Katalog polja

- [x] 2.1 Napisati `catalog/field-types.json` (MVP tipovi i kasniji, sa oznakom statusa) prema spec-u `field-catalog`; provera: fajl je validan JSON i navodi svih 10 MVP tipova
- [x] 2.2 Napisati `catalog/profile-keys.json` sa početnom listom ključeva (`personal.*`, `document.*`, `address.*`, `contact.*`, `education.*`), oznakama lat/ćir/en, sinonimima i pravilima formata; provera: sadrži `personal.first_name` i `personal.jmbg` sa pravilom 13 cifara
- [x] 2.3 Napisati `catalog/catalog.schema.json` i `catalog/README.md` (kako se dodaje ključ); provera: oba JSON fajla prolaze validaciju prema šemi (test iz 5.4)

## 3. Ugovori (uloga 5)

- [x] 3.1 **(2.0)** Napisati JSON šeme u `contracts/schemas/` (`qr-payload`, `field-descriptor`, `process-fields`, `submission`, `submission-receipt`, `problem`, `analysis-result`) sa primerima u `contracts/examples/` i alat `tools/validate-contracts`; provera: `npm run check` u `tools/` prolazi, a namerno pokvaren primer ga obara
- [x] 3.2 **(2.0)** Napisati `contracts/staff-api.md`, `phone-api.md`, `terminal-api.md`, `realtime-events.md` i `contracts/README.md` prema `TAPNI_SPEC.md` 2.0, uključujući rute koje isporučuje `mvp-flow-a`; provera: svaka šema i svaki primer na koje se dokumenti pozivaju postoje u `contracts/`
- [x] 3.3 **(2.0)** Napisati `contracts/nfc-apdu.md` sa oznakom `PREDLOG`: uloge, jedno prislanjanje, komande iz postojećeg koda i tačke za usklađivanje; provera: dokument navodi redosled komandi jednog prislanjanja iz `TAPNI_SPEC.md` 4.6 i listu tačaka za usklađivanje sa postojećim NFC kodom

## 4. Backend API (uloga 1)

- [x] 4.1 Napraviti `global.json` u korenu (SDK 11.0.100, Microsoft Testing Platform), `backend/TapNi.slnx`, `Directory.Build.props` (`net11.0`, nullable, upozorenja kao greške), `Directory.Packages.props` (verzije iz `design.md` odluke 3), `src/TapNi.Api` (Minimal API), `tests/TapNi.Api.Tests` (xUnit v3) i lokalni alat `dotnet-ef` 11.0.0; provera: `dotnet build backend` prolazi bez upozorenja tretiranih kao greške
- [x] 4.2 Dodati `Infrastructure/Persistence`: `AppDbContext`, entitete, početnu migraciju i `DbSeeder` (ustanova, šalter, radnik iz podešavanja); provera: test pokreće API nad praznom Postgres bazom (Testcontainers) i nalazi tačno jednu ustanovu, jedan šalter i jedan nalog, i posle drugog pokretanja isto (seed nalog `admin` i `Seed__AdminPassword` su uklonjeni već ovde, da bi seed pravio tačno jedan nalog)
- [x] 4.3 Dodati `Infrastructure/Catalog` (učitavanje, validacija, provera ključa uključujući prefiks `custom.`) i slice `Catalog` sa `GET /api/catalog`; provera: testovi za ispravan katalog, dupliran ključ, nepoznat tip, `personal.shoe_size` (nevažeći) i `custom.fpn.broj_dosijea` (važeći)
- [x] 4.4 Dodati `Infrastructure/Security` (JWT, shema `DeskKey`, heširanje) i slice `Auth` sa `POST /api/auth/login` i `GET /api/auth/me`; provera: testovi za ispravnu prijavu, pogrešnu lozinku (ista poruka kao za nepostojeći nalog), poziv bez tokena (401) i ispravan/nepoznat ključ šaltera
- [x] 4.5 **(2.0)** Dodati slice-ove `Submissions`, `Templates` i `Processes` i rute `POST /api/terminal/submissions` i `GET /api/public/processes/{id}` koje vraćaju 501 ProblemDetails; provera: testovi da radnik na svakoj od ruta za radnika dobija 501, da ruta terminala bez ključa daje 401, a sa ključem 501
- [x] 4.6 Dodati `Infrastructure/Analyzer` (tipizovan klijent) i slice-ove `Health` (`GET /health`: API, baza, analizator odvojeno) i `FormAnalysis` (`GET /api/form-analysis/status`); provera: testovi sa lažnim analizatorom koji radi i koji ne radi
- [x] 4.7 **(2.0)** Dodati `Infrastructure/Realtime` (`DeskHub`, grupa po šalteru) i slice `Realtime` sa `POST /api/realtime/ping`; provera: test sa SignalR klijentima dva šaltera: klijent istog šaltera prima `Ping`, klijent drugog ne, a veza bez tokena se odbija
- [x] 4.8 Dodati `Infrastructure/Pdf` sa `IPdfFormFiller` i registrovanom iText implementacijom koja još ne popunjava; provera: projekat se bilda sa iText paketom i servis se razrešava iz kontejnera u testu
  - **Rešeno 29.11.2026.:** tim je odlučio da PDF popunjava analizator (`POST /fill`, `contracts/analyzer-api.md`). `TAPNI_SPEC.md` 4.1, 4.3 i 7.5, spec `form-analysis` i `mvp-flow-a` (odluka 6, grupa 2) su usklađeni. `IPdfFormFiller` ostaje, a implementacija je `AnalyzerPdfFormFiller`; iText paket ostaje u API-ju za čitanje PDF-a (npr. provera `pdf_field_name` u 3.3).
- [x] 4.9 Dodati `backend/Dockerfile` (višefazni: `dotnet/sdk:11.0` → `dotnet/aspnet:11.0`, neprivilegovan korisnik, build kontekst koren repoa, kopira `catalog/`), `backend/README.md` (pokretanje u kontejneru i lokalno, testovi na oba načina, kako se dodaje slice, podela slice-ova između uloga 1 i 2) i test `ContractsTests` koji poredi imena ruta i događaja u kodu sa `contracts/`; provera: `docker build -f backend/Dockerfile .` prolazi i `dotnet test backend` je zelen
- [x] 4.10 **(2.0)** Svesti osoblje na jednu ulogu: ukloniti ulogu `admin`, njen seed nalog i `Seed__AdminPassword` iz `.env.example`, i politike po ulozi; sve službene rute traže prijavljenog radnika sa šalterom; provera: testovi da radnik prolazi proveru pristupa na rutama obrazaca, procesa i podnesaka, i da ključ šaltera ne važi na rutama radnika (seed nalog i `Seed__AdminPassword` uklonjeni u 4.2, rute prebačene na radnika u 4.5; u 4.10 uklonjeni uloga `admin` iz koda i politike `Staff`/`Admin`, a jedina politika `Clerk` traži ulogu `clerk` i šalter i važi i kao podrazumevana)
- [x] 4.11 **(2.0)** Ukloniti `TerminalHub`, praćenje povezanih terminala, događaj `TerminalStatusChanged` i polje `terminal_connected`; `DeskKey` važi samo na `/api/terminal/*`; provera: `/hubs/terminal` vraća 404, a odgovor na probni signal ima oblik iz `contracts/realtime-events.md`
- [x] 4.12 **(2.0)** Napraviti drugu migraciju prema `TAPNI_SPEC.md` 5.2: `form_packages` → `processes` i `process_templates`; stanje i potvrđeno mapiranje na `form_templates`; nov oblik `submissions` (identifikator sa telefona, `desk_id`, `process_id`, stanje, sporna polja) i `submission_documents`; ukloniti `sessions` i slice `Sessions`; suziti `ck_users_role` na `clerk` i učiniti `users.desk_id` obaveznim (ostalo iz 4.10); provera: test primenjuje obe migracije nad praznom bazom i nad bazom sa početnom migracijom, a seed i dalje radi

## 5. Analizator (uloga 2)

- [x] 5.1 Napraviti `analyzer/` (FastAPI, `pyproject.toml`, struktura `app/`) sa učitavanjem kataloga iz `TAPNI_CATALOG_DIR`; provera: `python -m pytest` pokreće bar jedan test i prolazi
- [x] 5.2 Dodati Pydantic modele rezultata analize (uključujući izvor `ignored` i `field_slug`) i `GET /health` (verzija, broj ključeva); provera: test da zdravlje vraća broj ključeva jednak broju u katalogu
- [x] 5.3 Dodati `POST /analyze` (provera tipa, veličine i čitljivosti PDF-a; rezultat sa praznom listom polja); provera: testovi za ispravan PDF, fajl koji nije PDF, prevelik fajl i oštećen PDF
- [x] 5.4 Dodati testove kataloga (validacija prema `catalog.schema.json`, jedinstvenost ključeva, tipovi postoje) i test da model rezultata prihvata `contracts/examples/analysis-result.json` i odgovara `contracts/schemas/analysis-result.schema.json`; provera: `python -m pytest` zelen
- [x] 5.5 Dodati `analyzer/Dockerfile` (`python:3.12-slim`, neprivilegovan korisnik) i `analyzer/README.md`; provera: `docker build -f analyzer/Dockerfile .` prolazi i kontejner odgovara na `/health`

## 6. Docker Compose

- [x] 6.1 (uloga 1) Napisati `docker-compose.yml` sa servisima `db` i `api` (healthcheck-ovi, redosled pokretanja, imenovan volumen, baza vezana samo za `127.0.0.1`) i servisom `backend-tests` u profilu `test`; provera: `docker compose up -d --build db api` dovodi oba servisa u stanje `healthy`, a `docker compose --profile test run --rm backend-tests` je zelen bez lokalnog SDK-a i ne menja podatke u bazi sistema
- [x] 6.2 (uloga 2; uradila uloga 1 po dogovoru 29.11.2026.) Dodati servis `analyzer` u Compose (port vezan samo za `127.0.0.1`); provera: `docker compose up -d --build` dovodi `db`, `analyzer` i `api` u stanje `healthy`, a `GET /health` navodi analizator kao dostupan
- [x] 6.3 (uloga 1) Proveriti spoj na živom sistemu: `GET /health` navodi bazu i analizator kao dostupne, `GET /api/catalog` vraća ključeve, prijava demo radnika vraća token; provera: tri `curl` poziva sa očekivanim odgovorima, zabeležena u `README.md` kao brza provera (29.11.2026.: `/health` `healthy`, baza i analizator `up`; katalog i prijava vraćaju očekivano)

## 7. WebApp (uloga 3)

- [x] 7.1 Napraviti `webapp/` (Vite + React + TS + Tailwind, React Router, TanStack Query) sa proxy-jem ka API-ju; provera: `npm run build` prolazi
- [x] 7.2 **(2.0)** Dodati prijavu, čuvanje tokena, zaštitu ruta i odjavu (jedna uloga); provera: testovi (Vitest + Testing Library) da neprijavljen posetilac završava na prijavi i da posle odjave zaštićene stranice nisu dostupne
- [x] 7.3 **(2.0)** Dodati vezu uživo (`/hubs/desk`) sa prikazom stanja veze i automatskim ponovnim povezivanjem; provera: test komponente stanja sa lažnom vezom (povezano / prekinuto / ponovo povezano)
- [x] 7.4 **(2.0)** Dodati stranice Šalter (probni signal, mesto za listu podnesaka), Obrasci, Procesi (mesta za tok C) i Stanje sistema (API, baza, analizator); provera: uz pokrenut sistem, prijava demo radnika i klik na probni signal prikazuju primljeni signal
- [x] 7.5 Dodati `webapp/Dockerfile` (bild `node:22-alpine` → `nginx:1.30-alpine`; nginx servira statiku, za nepoznate putanje vraća `index.html` i prosleđuje `/api`, `/health` i `/hubs` sa WebSocket nadogradnjom) i servis `webapp` u Compose-u (čeka zdrav `api`); provera: posle `docker compose up -d --build` sva četiri servisa su `healthy`, a na adresi WebApp-a iz kontejnera prijava demo radnika radi i probni signal stiže
- [x] 7.6 Napisati `webapp/README.md` (pokretanje lokalno i u kontejneru, podešavanje adrese API-ja, demo nalog); provera: komande iz README-ja rade kako su napisane

## 8. Simulator terminala i primeri obrazaca

- [x] 8.1 **(2.0)** (uloga 5) Napisati `tools/terminal-sim` (Node, bez dodatnih zavisnosti; adresa servera i ključ šaltera iz okruženja; komanda `me`); provera: uz pokrenut sistem ispisuje naziv šaltera i ustanove, a sa pogrešnim ključem izlazi sa kodom greške
- [x] 8.2 **(2.0)** (uloga 5) Dodati u simulator komandu `submit <fajl>` koja šalje JSON na `POST /api/terminal/submissions` i ispisuje odgovor; provera: test sa lažnim serverom potvrđuje neizmenjen JSON, `200` i `422`; uz pokrenut sistem `contracts/examples/submission.json` sa važećim ključem vraća `404 process_not_found` dok demo proces ne postoji, a sa pogrešnim ključem `401`
- [ ] 8.3 (uloga 2) Napisati `tools/sample-forms` i generisati tri izmišljena AcroForm PDF-a u `samples/` (prijava za upis na master, izjava uz upis, zahtev za potvrdu o studiranju) sa oznakom „SIMULACIJA“; provera: pypdf u svakom fajlu nalazi polja sa očekivanim nazivima
- [ ] 8.4 (uloga 5) Dopuniti `tools/README.md` (simulator, redosled poziva terminala); provera: svaka komanda i putanja navedena u README-ju postoji

## 9. Android

- [x] 9.1 **(2.0)** (uloga 5) Napraviti Gradle projekat `android/` sa modulima `nfc-core` (Kotlin biblioteka), `terminal-app` i `user-app` (prazne aplikacije), verzijama na jednom mestu i Gradle wrapper-om; provera: `./gradlew assembleDebug` pravi dva debug APK-a sa JDK 17 ili 21
- [x] 9.2 **(2.0)** (uloga 5) Premestiti NFC kod sa grane `feat/nfc-komunikacija-20261128`: `protocol/` u `nfc-core` sa postojećim testom protokola, čitač i koordinator u `terminal-app`, HCE servis u `user-app`; probni Node server i stranica se ne prenose; provera: `./gradlew :nfc-core:test` prolazi, a razmena između dva telefona radi kao pre premeštanja
- [x] 9.3 **(2.0)** (uloga 4) U `user-app` dodati navigaciju sa četiri dela na srpskom (Profil, Skeniraj, Pripremljeno, Istorija; Jetpack Compose) i poruku „još nije dostupno“ na delu Skeniraj; provera: aplikacija se pokreće na telefonu i svaki deo se otvara, i bez mreže
- [x] 9.4 **(2.0)** (uloga 4) Dodati šifrovanu bazu (Room + SQLCipher, ključ zaštićen Android Keystore-om) sa tabelama za vrednosti profila, pripremljene odgovore i istoriju; provera: test da se ključ generiše jednom i ponovo koristi, i instrumentovan ili ručni test da se fajl baze ne otvara bez ključa
- [x] 9.5 **(2.0)** (uloga 4) Uključiti `catalog/*.json` u paket preko Gradle-a (bez kopije u repou) i prikazati polja profila po grupama kataloga; dodati proveru HCE podrške i stanja NFC-a na delu Pripremljeno; provera: jedinični test da aplikacija čita iste ključeve kao `catalog/profile-keys.json`, i testovi tri stanja NFC-a (spreman, isključen, nepodržan)
- [x] 9.6 **(2.0)** (uloga 5) U `terminal-app` dodati podešavanja (adresa servera, ključ šaltera u zaštićenom skladištu) i proveru rutom `GET /api/terminal/me` sa rokom od 10 s; provera: testovi sa lažnim serverom za ispravan ključ, pogrešan ključ i nedostupan server, i da se ključ ne prikazuje u čitljivom obliku
- [x] 9.7 **(2.0)** (uloga 5) Podesiti da obe aplikacije dozvoljavaju nešifrovan HTTP samo u debug varijanti; provera: debug build dolazi do API-ja u lokalnoj mreži, a release konfiguracija nema dozvolu za nešifrovan saobraćaj
- [x] 9.8 **(2.0)** (uloga 5) Napisati `android/README.md` (preduslovi, JDK, build i instalacija obe aplikacije, podešavanje terminala, AID); provera: komande iz README-ja rade kako su napisane

## 10. Dokumentacija korena i završna provera

- [x] 10.1 Napisati `README.md` u korenu (šta je TapNi, brzi start sa Docker-om kao jedinim preduslovom, pregled foldera, uloge, demo nalog, rad u lokalnoj mreži, OpenSpec način rada); provera: prolazak brzog starta na čisto podignutom sistemu (29.11.2026.: svež klon, `.env` iz primera, sva četiri servisa `healthy`, tri provere iz README-ja prolaze)
- [ ] 10.2 Proći scenarije svih šest specova ove promene na živom sistemu i na telefonima; provera: lista u izveštaju sa ishodom po scenariju
- [x] 10.3 Pokrenuti `openspec validate bootstrap-architecture --strict` i `npm run check` u `tools/`; provera: bez grešaka (29.11.2026.: oba prolaze; `npm run check`: 8 šema, 8 primera, 73 provere)
- [x] 10.4 Napisati `LICENCE-TRECIH-LICA.md` (zapisnik o primopredaji, tačka 3.e): sve direktne i posredne zavisnosti svih komponenti, Docker slike, fontovi, grafika i obrasci trećih lica, sa licencom i oznakom da li se isporučuju; provera: spisak se poklapa sa lock fajlovima, restore podacima i sadržajem Docker slika, a svaka copyleft licenca ima objašnjenje

## Workflow follow-up

- Arhivirati promenu kad su svi taskovi čekirani (`openspec archive bootstrap-architecture`). Uloge ne čekaju arhiviranje: svaka nastavlja u `mvp-flow-a` čim završi svoje taskove ovde.
