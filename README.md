# TapNi

TapNi omogućava da se obrazac na šalteru popuni prislanjanjem telefona. Korisnik svoje podatke čuva samo na
svom telefonu. Skenira QR kod procesa (npr. „Prijava teme završnog rada“), aplikacija popuni ono što već zna,
korisnik dopuni ostalo i potvrdi. Na šalteru prisloni telefon na NFC terminal. Šalterski radnik u web aplikaciji
odmah dobija čitko popunjene PDF dokumente, štampa ih, a korisnik potpisuje.

Ovo je rešenje sa hakatona „Hack the Future“ (tema „Novi proizvod“). Svi podaci u repozitorijumu su izmišljeni i
označeni kao simulacija: korisnici, JMBG-ovi i ustanova „Fakultet primenjenih nauka – simulacija“.

Ovaj dokument je korisnička i tehnička dokumentacija celog sistema. Detalji po komponentama su u README
fajlovima foldera (spisak je u [Dokumentacija](#dokumentacija)).

## Sadržaj

1. [Kako sistem radi](#kako-sistem-radi)
2. [Arhitektura](#arhitektura)
3. [Struktura repozitorijuma](#struktura-repozitorijuma)
4. [Instalacija i pokretanje servera](#instalacija-i-pokretanje-servera)
5. [Rad u lokalnoj mreži](#rad-u-lokalnoj-mreži)
6. [Android aplikacije](#android-aplikacije)
7. [Korisničko uputstvo](#korisničko-uputstvo)
8. [Podešavanja](#podešavanja)
9. [Testovi i provere](#testovi-i-provere)
10. [Održavanje](#održavanje)
11. [Dalji razvoj](#dalji-razvoj)
12. [Bezbednost i privatnost](#bezbednost-i-privatnost)
13. [Licence trećih lica](#licence-trećih-lica)
14. [Predati materijali](#predati-materijali)
15. [Dokumentacija](#dokumentacija)

## Kako sistem radi

| Tok | Ko | Koraci |
| --- | --- | --- |
| **A – predaja na šalteru** | korisnik, terminal, radnik | korisnik skenira QR kod procesa → aplikacija preuzme polja procesa sa servera i popuni ih iz profila → korisnik dopuni i potvrdi → prisloni telefon na terminal → terminal pošalje odgovor serveru → server proveri odgovor, popuni PDF obrasce i javi WebApp-u šaltera → radnik štampa, korisnik potpisuje → „Odštampano“ briše podatke sa servera |
| **B – priprema unapred** | korisnik | isto kao A, samo što se koraci do potvrde rade kod kuće. Pripremljen odgovor čeka u aplikaciji dok se telefon ne prisloni. |
| **C – obrasci i procesi** | radnik | radnik otpremi prazan PDF obrazac → analizator predloži koja polja obrazac traži → radnik ispravi i potvrdi mapiranje → od potvrđenih obrazaca napravi proces → odštampa QR kod procesa |

Server proverava svaki odgovor. Ako je neispravan, radnik vidi sporna polja (bez vrednosti) i kaže korisniku šta
da ispravi. Detaljan opis tokova je u [`TAPNI_SPEC.md`](TAPNI_SPEC.md), poglavlje 3.

## Arhitektura

```mermaid
flowchart LR
  QR["QR kod procesa"] -. skeniranje .-> APP
  subgraph PHONE["Telefon korisnika"]
    APP["Aplikacija korisnika<br/>Kotlin"]
  end
  subgraph DESK["Šalter"]
    TERM["Aplikacija terminala<br/>Kotlin, NFC čitač"]
    WEB["WebApp šaltera<br/>React"]
  end
  subgraph SERVER["Server (docker compose)"]
    API[".NET API"]
    PG[("PostgreSQL")]
    AN["Analizator<br/>Python"]
    API --- PG
    API -- HTTP --> AN
  end
  APP -- "1. HTTP: polja procesa" --> API
  APP -- "2. NFC: odgovor" --> TERM
  TERM -- "3. HTTP POST + ključ šaltera" --> API
  API -- "4. SignalR: nov podnesak" --> WEB
  WEB <-- "HTTP (JWT)" --> API
```

| Komponenta | Tehnologija | Odgovornost | Folder |
| --- | --- | --- | --- |
| Aplikacija korisnika | Android, Kotlin, Jetpack Compose, Room + SQLCipher, biometrija, ZXing, HCE | profil na telefonu, skeniranje QR koda, popunjavanje i potvrda, pripremljeni odgovori, predaja preko NFC-a | `android/user-app/` |
| Aplikacija terminala | Android, Kotlin, NFC Reader Mode, OkHttp | čita odgovor sa telefona i šalje ga serveru | `android/terminal-app/` |
| NFC modul | Kotlin biblioteka | APDU protokol, deljenje na delove, SHA-256 provera | `android/nfc-core/` |
| WebApp šaltera | React 19, Vite, TypeScript, Tailwind CSS, TanStack Query, SignalR, pdf.js | prijava radnika, podnesci uživo, pregled i štampa, obrasci, mapiranje, procesi, QR kodovi | `webapp/` |
| Backend API | .NET 11 Minimal API (Vertical Slices), EF Core 11 + Npgsql, SignalR, JWT | obrasci, procesi, podnesci, katalog, provera odgovora, čuvanje dokumenata, obaveštenja uživo | `backend/` |
| Baza | PostgreSQL 17 | ustanove, šalteri, radnici, obrasci, mapiranja, procesi, privremeni podnesci | `docker-compose.yml` |
| Analizator obrazaca | Python 3.12, FastAPI, pypdf, PyMuPDF | izvlačenje polja iz praznog obrasca po pravilima (bez AI-ja) i popunjavanje PDF-a | `analyzer/` |
| Katalog polja | JSON + JSON šema | jedini izvor ključeva polja (`personal.first_name` …) i tipova | `catalog/` |
| Ugovori | JSON šeme + opisi protokola | oblik svih poruka između komponenti | `contracts/` |

## Struktura repozitorijuma

| Putanja | Sadržaj |
| --- | --- |
| `analyzer/` | Python analizator obrazaca (FastAPI), testovi, `Dockerfile` |
| `android/` | Gradle projekat: `user-app/`, `terminal-app/`, `nfc-core/` |
| `backend/` | .NET rešenje `TapNi.slnx`: `src/TapNi.Api` (`Features/`, `Infrastructure/`), `tests/TapNi.Api.Tests`, `Dockerfile` |
| `catalog/` | `profile-keys.json`, `field-types.json`, `catalog.schema.json` |
| `contracts/` | JSON šeme, primeri poruka i opisi API-ja (radnik, telefon, terminal, analizator, događaji uživo, NFC) |
| `samples/` | prazni demo obrasci (PDF), njihova potvrđena mapiranja i spisak demo procesa |
| `tools/` | provera ugovora, simulator terminala, generator primera obrazaca |
| `webapp/` | WebApp šaltera, `Dockerfile` i nginx podešavanje |
| `openspec/` | specifikacije po mogućnostima (`changes/`: zahtevi, scenariji, dizajn, zadaci) |
| `TAPNI_SPEC.md` | specifikacija proizvoda i arhitekture (glavni izvor istine) |
| `katalog-tipova-polja-i-kontrola-u-obrascima.md` | obrazloženje kataloga polja |
| `LICENCE-TRECIH-LICA.md` | spisak biblioteka, zavisnosti i licenci trećih lica |
| `docker-compose.yml`, `.env.example`, `global.json` | serverski deo u kontejnerima, primer podešavanja, verzija .NET SDK-a |

## Instalacija i pokretanje servera

Ceo serverski deo (baza, API, analizator i WebApp) bilda se i radi u kontejnerima. **Jedini preduslov je Docker
sa Compose dodatkom** (Docker Desktop ili Docker Engine 24+). Potrebno je oko 4 GB slobodne memorije za Docker.

```sh
cp .env.example .env              # samo prvi put; .env se nikad ne commit-uje
docker compose up -d --build --wait
docker compose ps                 # db, analyzer, api i webapp treba da budu healthy
```

Prvi bild traje nekoliko minuta. API pri pokretanju primenjuje migracije baze i dodaje demo podatke: ustanovu,
„Šalter 1“, nalog radnika i tri demo procesa sa obrascima iz `samples/`.

| Servis | Adresa | Dostupan |
| --- | --- | --- |
| WebApp šaltera | http://localhost:8081 | i iz lokalne mreže |
| API | http://localhost:8080 (`/health`, `/api/...`) | i iz lokalne mreže |
| Analizator | http://127.0.0.1:8000 | samo sa računara servera |
| PostgreSQL | 127.0.0.1:5432 | samo sa računara servera |

**Demo nalog radnika:** korisničko ime `sluzbenik`, lozinka `Sluzbenik-Demo-2026` (vrednost `Seed__ClerkPassword`
iz `.env.example`).

### Brza provera API-ja

Primeri koriste podrazumevani port `8080` i izmišljenu lozinku iz `.env.example`. Ako si ih promenio, koristi
vrednosti iz svog `.env` fajla. Komande su za POSIX shell.

```sh
curl -fsS http://localhost:8080/health
curl -fsS http://localhost:8080/api/catalog
curl -fsS http://localhost:8080/api/auth/login \
  -H 'Content-Type: application/json' \
  --data '{"username":"sluzbenik","password":"Sluzbenik-Demo-2026"}'
```

- `/health` vraća HTTP 200 i stanje `healthy`, uz `components.api`, `components.database` i
  `components.analyzer` sa vrednošću `up`. Kad analizator nije dostupan, ukupno stanje je `degraded`.
- `/api/catalog` vraća HTTP 200 i katalog sa nizom `profile_keys`.
- `/api/auth/login` vraća HTTP 200, `access_token`, `token_type: Bearer` i podatke demo korisnika `sluzbenik`.

### Zaustavljanje

```sh
docker compose down               # zaustavi kontejnere; podaci baze ostaju u volumenu
docker compose down -v            # zaustavi i obriši bazu (sledeće pokretanje ponovo dodaje demo podatke)
```

## Rad u lokalnoj mreži

Telefon korisnika i terminal pristupaju API-ju preko lokalne mreže ili hotspota.

1. Saznaj adresu računara u mreži (npr. `192.168.1.20`).
2. U `.env` upiši `PUBLIC_API_URL=http://192.168.1.20:8080` i pokreni `docker compose up -d`. Ta adresa ulazi u
   QR kod procesa; posle promene QR kodove treba ponovo odštampati.
3. U firewall-u računara dozvoli dolazne veze na portove `8080` (API) i `8081` (WebApp).
4. Na terminalu, u **Podešavanja terminala**, upiši adresu servera `http://192.168.1.20:8080` i ključ šaltera
   (`Seed__DeskKey` iz `.env`).

U MVP-u veza nije šifrovana (HTTP), pa sistem treba koristiti samo u zatvorenoj demo mreži (vidi
[Bezbednost i privatnost](#bezbednost-i-privatnost)).

## Android aplikacije

Potrebni su JDK 17 ili 21, Android SDK Platform 34 i dva Android telefona sa NFC-om (Android 7.0 ili noviji).
Telefon korisnika mora da podržava HCE. Gradle wrapper je u repozitorijumu.

```sh
cd android
./gradlew :nfc-core:test :user-app:testDebugUnitTest :terminal-app:testDebugUnitTest assembleDebug
```

APK-ovi su u `android/user-app/build/outputs/apk/debug/user-app-debug.apk` (telefon korisnika) i
`android/terminal-app/build/outputs/apk/debug/terminal-app-debug.apk` (terminal). Instalacija bez USB-a, AID i
proba na dva telefona su opisani u [`android/README.md`](android/README.md).

## Korisničko uputstvo

### Šalterski radnik (WebApp)

Otvori `http://<server>:8081` i prijavi se nalogom radnika.

| Stranica | Šta se radi |
| --- | --- |
| **Šalter** (početna) | **Podnesci na čekanju** stižu uživo, bez osvežavanja stranice. Otvori podnesak da vidiš podatke stranke i popunjene dokumente. **Štampaj** otvara dijalog za štampu. Kad je sve odštampano i potpisano, klikni **Odštampano**: podaci i dokumenti se brišu sa servera. |
| Odbijen podnesak | Prikazuje **Odbijen – sporna polja**: koja polja nisu ispravna i zašto, bez vrednosti. Kaži stranci šta da ispravi u aplikaciji i da ponovo prisloni telefon, pa klikni **Odbaci podnesak**. |
| **Obrasci** | **Otpremi obrazac** (PDF, do 10 MB). Analizator predloži polja. Na ekranu **Mapiranje polja** za svako polje proveri oznaku, tip, obaveznost i izvor vrednosti, pa klikni **Potvrdi mapiranje**. Izvor može biti: iz profila, ručni unos korisnika, ne traži se (potpis, polja za službu) ili današnji datum. Pregled PDF-a pokazuje gde se šta upisuje. |
| **Procesi** | **Nov proces**: naziv i jedan ili više potvrđenih obrazaca, redom kojim se štampaju; zatim **Sačuvaj proces**. Stranica procesa pokazuje polja koja proces traži i QR kod procesa. Stranica za štampu QR koda pravi list za šalter. |
| **Stanje sistema** | Pokazuje da li rade API, baza i analizator. |

Analizator prepoznaje interaktivne PDF obrasce (AcroForm), obične PDF-ove sa linijama `____`, kvadratićima i
tabelama, i skenove koji su već prošli kroz OCR. Skenirani PDF bez teksta se odbija uz uputstvo da se prvo
provuče kroz OCR.

### Korisnik (aplikacija korisnika)

1. Pri otvaranju aplikacija traži otključavanje (biometrija ili zaključavanje ekrana).
2. **Profil:** upiši podatke koje želiš da koristiš na obrascima. Podaci ostaju samo na telefonu, u šifrovanoj bazi.
3. **Skeniraj:** skeniraj QR kod procesa (ili nalepi tekst koda `tapni://process…`). Aplikacija preuzme polja
   procesa (za ovaj korak treba mreža), popuni ih iz profila i označi ona koja nedostaju. Dopuni ih, pa
   **Pregledaj i potvrdi**: vidiš tačno šta se predaje i kojoj ustanovi. Nove vrednosti možeš sačuvati i u profil.
4. **Pripremljeno:** potvrđeni odgovori čekaju ovde, i posle zatvaranja aplikacije. Na šalteru izaberi odgovor,
   pritisni **Prisloni telefon** i prisloni otključan telefon na terminal (mreža tada nije potrebna).
5. **Istorija:** kome je i kada šta predato, bez vrednosti polja. Ishod provere saopštava radnik na šalteru.

### Terminal

Pri prvom pokretanju otvori **Podešavanja terminala** i upiši adresu servera i ključ šaltera. Ekran zatim
prikazuje ustanovu i šalter i jedno veliko stanje: **Prislonite telefon**, **Čitam…**, **Šaljem šalteru…**,
**Predato** ili razlog greške (npr. **Odgovor nije prihvaćen**, **Pogrešan šalter**, **Server nije dostupan**).
Terminal ne čuva odgovore i ne upisuje ih u logove.

## Podešavanja

Sva podešavanja servera su u `.env` (primer sa opisima je [`.env.example`](.env.example)). Vrednosti u primeru su
samo za demo i nisu tajne nijednog stvarnog sistema.

| Promenljiva | Značenje |
| --- | --- |
| `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD` | baza i nalog PostgreSQL-a |
| `DB_PORT`, `API_PORT`, `ANALYZER_PORT`, `WEBAPP_PORT` | portovi na računaru (baza i analizator samo na `127.0.0.1`) |
| `PUBLIC_API_URL` | adresa API-ja koju vide telefon i terminal; ulazi u QR kod procesa |
| `Jwt__SigningKey` | ključ za potpisivanje tokena radnika (najmanje 32 znaka) |
| `Seed__ClerkPassword`, `Seed__DeskKey` | lozinka demo radnika i ključ demo šaltera; koriste se samo pri prvom punjenju prazne baze |
| `ConnectionStrings__Default` | samo za pokretanje API-ja van kontejnera |
| `TAPNI_FILL_FONT` (analizator) | putanja do drugog fonta za popunjavanje (podrazumevano Times New Roman, pa Liberation Serif) |

Ostala podešavanja analizatora su u [`analyzer/README.md`](analyzer/README.md), a API-ja u
[`backend/README.md`](backend/README.md).

## Testovi i provere

| Šta | Komanda | Napomena |
| --- | --- | --- |
| Backend (260 testova) | `docker compose --profile test run --build --rm backend-tests` | bez .NET SDK-a; svaka proba pravi i briše svoju bazu |
| Backend lokalno | `dotnet test --solution backend/TapNi.slnx` | .NET SDK 11; PostgreSQL podiže Testcontainers |
| Analizator | `cd analyzer && python -m venv .venv && .venv/bin/pip install -e '.[dev]' && .venv/bin/python -m pytest` | Python 3.12+ |
| WebApp | `cd webapp && npm ci && npm test && npm run lint && npm run build` | Node 22.22+ |
| Ugovori i katalog | `cd tools && npm ci && npm run check` | proverava šeme i primere u `contracts/` prema `catalog/` |
| Simulator terminala | `node --test tools/terminal-sim/index.test.mjs` | bez dodatnih paketa |
| Android | `cd android && ./gradlew :nfc-core:test :user-app:testDebugUnitTest :terminal-app:testDebugUnitTest` | JDK 17/21, Android SDK 34 |
| Specifikacije | `openspec validate mvp-flow-a --strict` | OpenSpec CLI |

Predaju bez telefona može da zameni simulator terminala (`tools/README.md`): šalje odgovor iz JSON fajla na
`POST /api/terminal/submissions` sa ključem šaltera.

## Održavanje

- **Logovi:** `docker compose logs -f api` (isto za `analyzer`, `webapp`, `db`). Vrednosti polja se ne upisuju u
  logove ni u poruke o greškama.
- **Brisanje podnesaka:** podaci podneska se brišu kad radnik klikne „Odštampano“ ili „Odbaci podnesak“, a najkasnije
  24 sata posle prijema (pozadinski posao u API-ju). Posle toga ostaje samo prazan zapis bez vrednosti, da ponovljen
  zahtev terminala ne vrati podatke.
- **Baza:** podaci su u Docker volumenu `tapni_postgres-data`. Rezervna kopija:
  `docker compose exec db pg_dump -U tapni tapni > tapni.sql`. Migracije se primenjuju same pri pokretanju API-ja.
- **Promena lozinke radnika ili ključa šaltera:** vrednosti iz `.env` se upisuju samo u praznu bazu. Posle izmene
  `docker compose down -v && docker compose up -d --build --wait` (briše i obrasce i procese koje je radnik dodao).
- **Novi obrasci i procesi** se dodaju kroz WebApp (tok C), bez izmene koda.
- **Nov ključ polja** (npr. novo polje profila) dodaje se u `catalog/profile-keys.json`, u istom commit-u sa kodom koji
  ga koristi; postupak je u [`catalog/README.md`](catalog/README.md).
- **Ažuriranje zavisnosti:** verzije su u `analyzer/pyproject.toml`, `backend/Directory.Packages.props`,
  `webapp/package.json`, `android/*/build.gradle.kts` i Dockerfile-ovima. Posle izmene pokrenuti sve testove i
  osvežiti [`LICENCE-TRECIH-LICA.md`](LICENCE-TRECIH-LICA.md) (odeljak 10).
- **Font za popunjavanje:** analizator koristi Times New Roman ako je instaliran, a u Docker slici Liberation Serif
  (iste mere slova, ćirilica). Drugi font se zadaje kroz `TAPNI_FILL_FONT`.

## Dalji razvoj

**Način rada.** Zahtevi se vode kroz OpenSpec (`openspec/`, šema `spec-driven`). Svaka izmena ponašanja ide kroz
promenu u `openspec/changes/<ime>/`: proposal, specs (zahtevi sa scenarijima), design i tasks. Promena se zatim
primenjuje i arhivira. Aktivne promene su `bootstrap-architecture` (skelet, katalog, ugovori, prijava, kanal uživo)
i `mvp-flow-a` (tokovi A, B i C).

**Pravila koja važe za ceo kod:**

- Oblik poruke između komponenti se menja prvo u `contracts/`, pa u kodu. Proveru radi `npm run check` u `tools/`,
  a `ContractsTests` u backendu poredi rute i događaje sa ugovorima.
- Ključevi polja dolaze samo iz `catalog/`; nijedna komponenta ne definiše svoje.
- JSON između komponenti koristi `snake_case`; greške su `application/problem+json` sa poljem `code`.
- Backend je organizovan po feature-ima (`backend/src/TapNi.Api/Features/<Slice>/`). Postupak za nov slice je u
  [`backend/README.md`](backend/README.md#kako-se-dodaje-slice).
- Analizator radi po pravilima iz kataloga, bez AI-ja. Pravila i tok analize su opisani u
  [`analyzer/README.md`](analyzer/README.md).
- Uz svaku izmenu ponašanja ažurirati `TAPNI_SPEC.md`, `contracts/` i odgovarajuću OpenSpec promenu.

**Sledeći koraci** (`TAPNI_SPEC.md`, poglavlje 10, „Kasnije“):

- šifrovanje odgovora od telefona do servera i HTTPS;
- zamena AGPL biblioteka (PyMuPDF, iText) ili komercijalne licence za njih (vidi `LICENCE-TRECIH-LICA.md`);
- OCR u analizatoru za skenove bez teksta, DOCX obrasci, AI predlog mapiranja (iza istog ugovora);
- slanje bez NFC-a, iOS aplikacija, čitanje podataka sa čipa lične karte;
- složeni tipovi polja (ponavljajuće grupe, prilozi, potpis), više uloga i upravljanje nalozima, izvoz u sistem
  ustanove.

**Poznata ograničenja MVP-a:** veza nije šifrovana (HTTP u lokalnoj mreži); aplikacija korisnika radi samo na
Android-u (iPhone ne može da emulira NFC karticu); nema rezervnog puta bez NFC-a; radnici su unapred upisani (nema
registracije ni promene lozinke kroz aplikaciju). Otvorene stavke iz OpenSpec zadataka su provere na dva telefona
(`mvp-flow-a` 9.4, 11.2–11.5), demo profil i stanje posle predaje u aplikaciji korisnika (7.4, 8.5) i skripta
`tools/flow-smoke` (10.2).

## Bezbednost i privatnost

- Lični podaci se trajno čuvaju samo na telefonu korisnika, u bazi šifrovanoj SQLCipher-om (ključ u Android
  Keystore-u), uz otključavanje biometrijom ili zaključavanjem ekrana.
- Predaje se samo ono što proces traži, i samo posle potvrde korisnika. Server odbija polje koje proces nije tražio.
- Server čuva podnesak samo do štampe, najduže 24 sata. Od odbijenog odgovora ne čuva vrednosti, samo spisak
  spornih polja. Analizator dobija vrednosti samo za trajanje zahteva za popunjavanje; ne čuva ih i ne loguje.
- Lozinke radnika i ključevi šaltera se čuvaju kao heš. Tajne dolaze iz `.env`, koji nije u repozitorijumu.
- **Prenos u MVP-u nije šifrovan:** NFC i HTTP u lokalnoj mreži prenose čist JSON. To je svesno ograničenje hakatona.
- Ovo je obrada podataka o ličnosti (Zakon o zaštiti podataka o ličnosti): ustanova je rukovalac, TapNi obrađivač.

Potpun spisak pravila je u `TAPNI_SPEC.md`, poglavlje 8.

## Licence trećih lica

Potpun spisak biblioteka, zavisnosti, Docker slika, fontova i drugih materijala trećih lica, sa licencama, nalazi
se u [`LICENCE-TRECIH-LICA.md`](LICENCE-TRECIH-LICA.md). Ukratko:

- Većina zavisnosti je pod permisivnim licencama (MIT, Apache-2.0, BSD, ISC, PostgreSQL License).
- **PyMuPDF** (analizator) i **iText** (API) su pod **AGPL-3.0**. Za hakaton je to prihvatljivo, a za komercijalnu
  upotrebu zatvorenog koda treba kupiti komercijalne licence ili zameniti biblioteke.
- Fontovi Instrument Sans i Liberation Serif su pod licencom SIL OFL-1.1. SQLCipher (aplikacija korisnika) je pod
  licencom Zetetic-a u BSD stilu.
- Poreklo fotografije `webapp/public/login-counter.jpg` treba potvrditi.

## Predati materijali

Mapa materijala iz tačke 3 zapisnika o primopredaji:

| Tačka | Materijal | Gde je |
| --- | --- | --- |
| a) | izvorni i izvršni kod | ceo repozitorijum. Izvršni kod se pravi iz izvora: Docker slike (`docker compose build`) i APK-ovi (`./gradlew assembleDebug`). |
| b) | tehnička i korisnička dokumentacija | ovaj `README.md`, `TAPNI_SPEC.md`, `openspec/`, `contracts/`, `katalog-tipova-polja-i-kontrola-u-obrascima.md` i README fajlovi komponenti |
| c) | grafički elementi i elementi korisničkog interfejsa | `webapp/src/` (stranice, stilovi), `webapp/public/` (ikonica, pozadina prijave), `android/*/src/main/res/` (teme, boje, ikonice, fontovi), Compose ekrani u `android/user-app/src/main/java/` |
| d) | uputstva za instalaciju, pokretanje, održavanje i dalji razvoj | odeljci [Instalacija](#instalacija-i-pokretanje-servera), [Održavanje](#održavanje) i [Dalji razvoj](#dalji-razvoj) ovog dokumenta, uz README fajlove komponenti |
| e) | spisak biblioteka, zavisnosti i licenci trećih lica | [`LICENCE-TRECIH-LICA.md`](LICENCE-TRECIH-LICA.md) |

Identifikator predate verzije je hash commit-a sa kojim se predaje (`git rev-parse HEAD`) ili oznaka (tag)
napravljena na tom commit-u.

## Dokumentacija

| Dokument | Sadržaj |
| --- | --- |
| [`TAPNI_SPEC.md`](TAPNI_SPEC.md) | proizvod, tokovi, arhitektura, model podataka, analizator, bezbednost, obim |
| [`openspec/changes/`](openspec/changes) | zahtevi i scenariji po mogućnostima, dizajn odluke, zadaci po ulogama |
| [`contracts/README.md`](contracts/README.md) | ugovori između komponenti: API za radnika, telefon, terminal, analizator, događaji uživo, NFC |
| [`catalog/README.md`](catalog/README.md) | katalog polja i kako se dodaje ključ |
| [`backend/README.md`](backend/README.md) | API: pokretanje, testovi, struktura, slice-ovi, migracije, rute |
| [`analyzer/README.md`](analyzer/README.md) | analizator: rute, kako prepoznaje polja, kako popunjava dokument, podešavanja, testovi |
| [`webapp/README.md`](webapp/README.md) | WebApp: pokretanje lokalno i u kontejneru, adresa API-ja, komande |
| [`android/README.md`](android/README.md) | Android: build, instalacija, NFC, terminal, provere na telefonima |
| [`tools/README.md`](tools/README.md) | provera ugovora i simulator terminala |
| [`LICENCE-TRECIH-LICA.md`](LICENCE-TRECIH-LICA.md) | licence trećih lica |
