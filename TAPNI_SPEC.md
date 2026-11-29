# TapNi – specifikacija proizvoda i arhitekture

> **Za AI agente:** ovo je glavni izvor istine o tome ŠTA pravimo i KAKO je sistem organizovan.
> Pročitaj ceo dokument pre planiranja faza ili pisanja koda. Ne izmišljaj zahteve kojih ovde nema;
> ono što nije odlučeno nalazi se u odeljku [Otvorena pitanja](#12-otvorena-pitanja). Ako odlučiš nešto
> novo ili se nešto promeni, ažuriraj ovaj dokument u istom commit-u.
>
> Detaljni zahtevi po mogućnostima (requirements + scenariji) žive u `openspec/` (vidi [poglavlje 13](#13-način-rada-openspec)).
> Ovaj dokument je pregled proizvoda i arhitekture; ako se razlikuje od `openspec/specs/`, prijavi neslaganje umesto da biraš sam.

| Ključ | Vrednost |
| --- | --- |
| Projekat | TapNi (radni naziv) |
| Kontekst | Hakaton „Hack the Future“, tema „Novi proizvod“ |
| Rok za kod | nedelja 29.11.2026. u 11:30 (posle toga nema izmena) |
| Jezik UI-ja | srpski (latinica); obrasci mogu biti na latinici i ćirilici |
| Jezik koda i dokumenata | kod (klase, promenljive, endpoint-i) na engleskom; dokumenti i OpenSpec artefakti na srpskom |
| Verzija | 2.0 (nov tok: stalan QR kod procesa, Kotlin aplikacije, bez sesija i bez šifrovanja u prenosu) |
| Poslednja izmena | 29.11.2026. |

**Oznake statusa u ovom dokumentu:**

- `ODLUČENO` – ne menjati bez dogovora tima.
- `PREDLOG` – razumna početna tačka, može da se promeni.
- `U IZRADI` – neko iz tima već radi na tome; uskladi se sa postojećim kodom.
- `OTVORENO` – nije odlučeno; ne pretpostavljaj, pitaj ili predloži opcije.

**Šta se promenilo u verziji 2.0** (da se stari pojmovi ne vraćaju u kod):

| Bilo (1.x) | Sada (2.0) |
| --- | --- |
| radnik otvara jednokratnu sesiju, QR važi 5 minuta | **stalan QR kod procesa**; nema sesija, rokova ni jednokratnih tokena |
| terminal dobija zahtev od servera i šalje ga telefonu | terminal samo **čita gotov odgovor** sa telefona i šalje ga serveru jednim HTTP zahtevom |
| podnesak šifrovan od telefona do servera | **čist JSON** u MVP-u; šifrovanje je „kasnije“ |
| mobilna aplikacija u React Native-u (Expo) | **dve Kotlin aplikacije** (korisnik, terminal) sa zajedničkim NFC modulom |
| rezerva bez NFC-a (QR + HTTP slanje) | **nema rezerve**; odgovor ide samo preko terminala |
| uloge službenik i admin | **jedna uloga**: šalterski radnik |
| „paket obrazaca“ | **„proces“** |
| tok B (priprema kod kuće) posle MVP-a | **u MVP-u**: pripremljen odgovor čeka u aplikaciji do prislanjanja |

---

## 1. Proizvod u jednom pasusu

TapNi omogućava da se obrazac na šalteru popuni prislanjanjem telefona. Korisnik u mobilnoj aplikaciji
čuva svoje podatke (lokalno, na telefonu). Skenira QR kod procesa (npr. „Upis na master“), aplikacija popuni
sve što već zna, korisnik dopuni ono što nedostaje i potvrdi. Na šalteru prisloni telefon na NFC terminal, a
radnik u web aplikaciji odmah dobija čitko popunjene dokumente (PDF), štampa ih, a korisnik potpisuje.

### Problem

- Isti podaci (ime, prezime, JMBG, datum i mesto rođenja, adresa, telefon, mejl) se ručno pišu na svaki obrazac.
- Radnik čita rukopis, ispravlja greške i prekucava podatke u svoj sistem.
- Greška (npr. pogrešna cifra u JMBG-u) vraća predmet na početak, a korisnik mora da uzme novi papir.

### Ciljni korisnici

| Uloga | Ko je to | Šta dobija |
| --- | --- | --- |
| Korisnik (građanin) | student, pacijent, klijent banke… | jednom unosi podatke, popunjava za nekoliko sekundi, može da pripremi kod kuće; besplatno |
| Šalterski radnik | radnik ustanove | čitak, ispravan dokument bez prekucavanja; sam održava obrasce i procese |
| Ustanova (platilac) | studentske službe, domovi zdravlja, ordinacije, banke, osiguranja, opštine | kraće vreme po stranci, manje grešaka |

### Razlika u odnosu na postojeća rešenja

- **eZUP / eUprava:** država sama pribavlja podatke iz registara, ali obrazac na šalteru i dalje neko popunjava; privatni sektor nije pokriven.
- **Tablet kiosci za prijavu:** korisnik svaki put kuca sve iznova.
- **Autofill u pretraživaču:** radi samo za web forme.
- **TapNi:** podaci žive na telefonu korisnika; ustanova dobija samo polja koja proces traži i samo uz potvrdu; radi sa postojećim obrascima ustanove.

### Model zarade (`OTVORENO`)

Mesečna pretplata po šalteru ILI jednokratna prodaja rešenja. Aplikacija za građane je besplatna.
Ne utiče na kod MVP-a.

### Demo scenario (`ODLUČENO`)

Izmišljena studentska služba („Fakultet primenjenih nauka – simulacija“), jedan šalter i tri procesa sa po
jednim obrascem: „Prijava teme završnog rada“, „Odbrana završnog rada“ i „Upis u školsku 2026/2027. godinu“
(statistički obrazac ŠV-20). Obrasci su stvarni prazni PDF-ovi (`samples/`, odluka tima 29.11.2026.), bez ičijih
podataka. Svi korisnici, JMBG-ovi i ustanova su izmišljeni i jasno označeni kao simulacija.

---

## 2. Rečnik pojmova

| Pojam | Značenje |
| --- | --- |
| Obrazac (template) | Prazan PDF sa poljima (AcroForm) koji ustanova koristi na šalteru |
| Mapiranje | Potvrđen JSON uz obrazac: koja polja obrazac traži i gde se u PDF-u upisuju |
| Proces | Skup obrazaca za jednu uslugu (npr. „Upis na master“ = prijava + izjava). Proces ima bar jedan obrazac; isti obrazac može biti u više procesa |
| Polja procesa | Lista svega što proces traži od korisnika: spojena polja svih njegovih obrazaca |
| QR kod procesa | Stalan kod koji nosi adresu servera i identifikator procesa; isti sadržaj može biti i na NFC tagu |
| Profil | Podaci korisnika sačuvani lokalno na telefonu, po standardnim ključevima |
| Standardni ključ (`profile_key`) | Ime polja iz kataloga, npr. `personal.first_name` |
| Katalog polja | Lista dozvoljenih ključeva i tipova kontrola; mašinski čitljiv, u `catalog/` (vidi 6.1) |
| Pripremljen odgovor | Potvrđeni podaci za jedan proces, sačuvani u aplikaciji dok se ne predaju terminalu |
| Podnesak (submission) | Odgovor koji je stigao na server: podaci + popunjeni dokumenti, do štampe |
| NFC terminal | Android telefon na šalteru (Kotlin aplikacija) koji preko NFC-a čita odgovor sa telefona korisnika i prosleđuje ga serveru |
| Ključ šaltera | Tajna kojom se terminal jednog šaltera predstavlja serveru |
| Analizator obrazaca | Servis koji iz praznog obrasca izvlači polja i predlaže mapiranje na standardne ključeve |

---

## 3. Glavni tokovi

### 3.1 Tok A – popunjavanje i predaja na šalteru (`ODLUČENO`, glavni demo)

1. Korisnik u aplikaciji skenira **stalan QR kod procesa** (odštampan na šalteru ili objavljen na sajtu ustanove).
2. Aplikacija iz koda uzme adresu servera i identifikator procesa i sa servera preuzme listu traženih polja (za ovaj korak telefonu treba mreža).
3. Aplikacija popuni polja iz lokalnog profila i istakne ona koja nedostaju.
4. Korisnik dopuni polja koja nedostaju; nova polja se čuvaju u profil.
5. Korisnik vidi šta se šalje kojoj ustanovi i potvrdi (OK). Odgovor se čuva kao **pripremljen** i čeka prislanjanje; to može biti odmah ili kasnije (priprema kod kuće).
6. Na šalteru korisnik prisloni telefon na NFC terminal; terminal pročita odgovor (jedno prislanjanje, telefonu tada ne treba mreža).
7. Terminal pošalje odgovor serveru jednim HTTP zahtevom, uz ključ svog šaltera.
8. Server **verifikuje** odgovor. Ako je ispravan, iz baze uzme PDF-ove procesa, popuni ih i SignalR-om obavesti WebApp tog šaltera. Ako nije, WebApp dobija spisak spornih polja (bez vrednosti).
9. Podnesak ulazi u **listu šaltera**. Radnik ga otvori, pregleda podatke i dokumente, štampa; korisnik potpisuje.
10. Radnik označi „Odštampano“: podaci, JSON i popunjeni dokumenti se brišu sa servera.

Kad server odbije odgovor, radnik to vidi u WebApp-u i kaže stranci šta da ispravi; korisnik ispravi u aplikaciji
i ponovo prisloni telefon. Aplikacija proverava ista pravila pre potvrde, pa je odbijanje izuzetak.

### 3.2 Tok B – pripremljeno unapred (`ODLUČENO`, deo MVP-a)

Isti tok A, samo što su koraci 1–5 urađeni pre dolaska na šalter. Pripremljen odgovor ostaje u aplikaciji
(lista „Pripremljeno“) dok ga terminal ne pročita ili ga korisnik ne obriše.

### 3.3 Tok C – obrasci i procesi (`ODLUČENO`)

1. Radnik otpremi PDF (AcroForm) u WebApp; WebApp ga pošalje serveru.
2. Server prosledi PDF analizatoru; analizator izvuče polja i za svako predloži `profile_key` (poglavlje 7).
3. Server vrati predlog WebApp-u. Radnik ga pregleda i ispravi: ključ, oznaku, tip, obaveznost, i polja koja se ne traže od korisnika.
4. Kad radnik potvrdi, mapiranje se čuva u bazi uz taj PDF, zajedno sa verzijom analizatora.
5. Radnik pravi **procese**: naziv + jedan ili više potvrđenih obrazaca. WebApp za svaki proces prikazuje QR kod za štampu.

Obrasci i procesi imaju pune CRUD operacije. Veza je više-prema-više; proces mora imati bar jedan obrazac.

### 3.4 Stalan NFC tag procesa (`PREDLOG`, opciono)

Isti sadržaj kao QR kod procesa može se upisati na običan NFC tag (NDEF) zalepljen na šalteru; aplikacija ga
očita umesto skeniranja. Tag nema veze sa terminalom. Radi se samo ako ostane vremena.

---

## 4. Arhitektura

### 4.1 Komponente (`ODLUČENO`)

| Komponenta | Tehnologija | Odgovornost | Putanja |
| --- | --- | --- | --- |
| Aplikacija korisnika | Android, Kotlin, Jetpack Compose; Room + SQLCipher; biometrija; skener QR koda; HCE servis | profil, skeniranje procesa, popunjavanje, potvrda, pripremljeni odgovori, predaja terminalu | `android/user-app/` |
| Aplikacija terminala | Android, Kotlin; NFC Reader Mode | čita odgovor sa telefona korisnika, šalje ga serveru, prikazuje ishod | `android/terminal-app/` |
| NFC modul | Kotlin biblioteka (APDU protokol, deljenje na delove, kontrolni zbir) – `U IZRADI` | zajednički kod obe Android aplikacije | `android/nfc-core/` |
| WebApp šaltera | React + Vite + TypeScript + Tailwind CSS, React Router, `@microsoft/signalr` | prijava; lista podnesaka uživo, pregled, štampa; obrasci i procesi (CRUD, mapiranje, QR procesa) | `webapp/` |
| Backend API | .NET 11, Minimal API, Vertical Slices, EF Core + Npgsql, SignalR, JWT | obrasci, procesi, podnesci, katalog; verifikacija; priprema podataka za popunjavanje i čuvanje dokumenata; obaveštenja uživo | `backend/` |
| Baza | PostgreSQL 17 (Docker) | ustanove, šalteri, radnici, obrasci, mapiranja, procesi, privremeni podnesci | `docker-compose.yml` |
| Analizator obrazaca | Python 3.12, FastAPI, pypdf, PyMuPDF, Pydantic; **bez AI-ja** | izvlačenje polja iz praznog obrasca i predlog mapiranja po pravilima; popunjavanje PDF-a za štampu (`contracts/analyzer-api.md`) | `analyzer/` |
| Katalog polja | JSON fajlovi + JSON šema | jedini izvor `profile_key` vrednosti i tipova polja | `catalog/` |
| Ugovori | JSON šeme + dokumenti protokola | oblik poruka između servera, terminala, telefona, WebApp-a i analizatora | `contracts/` |
| Alati | Node skripte, Python skripta | provera ugovora, simulator terminala, generator primera obrazaca | `tools/`, `samples/` |

### 4.2 Dijagram

```mermaid
flowchart LR
  QR["Stalan QR kod procesa<br/>(adresa + ID)"]

  subgraph PHONE["Telefon korisnika"]
    APP["Aplikacija korisnika<br/>Kotlin"]
    DB[("SQLite, šifrovano")]
    APP --- DB
  end

  subgraph DESK["Šalter ustanove"]
    TERM["Aplikacija terminala<br/>Kotlin, NFC čitač"]
    WEB["WebApp šaltera<br/>React"]
  end

  subgraph SERVER["Server (docker compose)"]
    API[".NET API<br/>Vertical Slices + SignalR"]
    PG[("PostgreSQL")]
    AN["Analizator obrazaca<br/>Python, pravila"]
    API --- PG
    API -- "HTTP" --> AN
  end

  QR -. "skeniranje" .-> APP
  APP -- "1. HTTP: polja procesa" --> API
  APP -- "2. NFC: odgovor (JSON)" --> TERM
  TERM -- "3. HTTP POST + ključ šaltera" --> API
  API -- "4. SignalR: podnesak stigao" --> WEB
  WEB <-- "HTTP (JWT)" --> API
```

### 4.3 Pravila arhitekture (`ODLUČENO`)

- **Lični podaci se trajno čuvaju samo na telefonu korisnika.** Server ih drži samo dok se dokument ne odštampa (najviše 24h).
- **Mobilna aplikacija nikad ne pristupa bazi servera.** Sa servera čita samo javnu listu polja procesa; odgovor predaje isključivo terminalu.
- **Šalje se samo ono što proces traži**, nikad ceo profil, i samo posle izričite potvrde korisnika.
- **Terminal ne čuva odgovor** duže nego što prenos traži i ne upisuje ga u logove.
- **Prijem je idempotentan:** odgovor nosi identifikator koji je dodelio telefon; isti odgovor poslat dva puta daje jedan podnesak.
- **Backend je organizovan po feature-ima (Vertical Slices):** `Auth`, `Templates`, `Processes`, `Submissions`, `Terminal`, `Catalog`, `FormAnalysis`, `Realtime`, `Health`. Svaki slice sadrži svoj endpoint, validaciju, logiku i pristup podacima. Zajednička infrastruktura (baza, SignalR, PDF, klijent analizatora, bezbednost) je u `Infrastructure/`.
- **Analizator dobija lične podatke samo da popuni dokument.** Analiza (`POST /analyze`) radi samo nad praznim obrascima. Popunjavanje (`POST /fill`, odluka tima 29.11.2026.) dobija vrednosti jednog podneska samo za trajanje zahteva: analizator ih ne čuva, ne loguje i ne šalje dalje, a poziva ga samo API (`contracts/analyzer-api.md`).
- **Ključevi polja dolaze samo iz kataloga** (`catalog/`); nijedna komponenta ne definiše svoje.
- **JSON između komponenti koristi imena polja u `snake_case` obliku** (REST, SignalR, `contracts/`); greške su `application/problem+json`.
- **Oblik poruka se menja prvo u `contracts/`**, pa u kodu.

### 4.4 Pristup i identitet (`ODLUČENO`)

| Ko | Kako se predstavlja | Šta sme |
| --- | --- | --- |
| Šalterski radnik | korisničko ime + lozinka → JWT (uloga `clerk`) | podnesci svog šaltera; obrasci i procesi svoje ustanove |
| NFC terminal | ključ šaltera u zaglavlju `X-Desk-Key` | predaje odgovore za svoj šalter |
| Telefon korisnika | bez predstavljanja | čita javnu listu polja procesa (nije lični podatak) |

Postoji **jedna uloga osoblja**. Korisnici (građani) nemaju nalog na serveru. Radnici su u MVP-u seed-ovani;
registracija, zaboravljena lozinka i upravljanje nalozima su van obima.

### 4.5 Zaštita podataka u prenosu (`ODLUČENO` za MVP)

U MVP-u odgovor putuje kao **čist JSON**: NFC-om od telefona do terminala, pa HTTP-om od terminala do servera u
lokalnoj mreži demoa. Terminal i mreža ga mogu pročitati. To je svesno prihvaćeno ograničenje hakatona.

Posle MVP-a: HTTPS između terminala i servera i šifrovanje odgovora na telefonu ključem ustanove, tako da
terminal bude samo relej. U pitchu se ovo navodi kao sledeći korak, ne kao postojeća osobina.

### 4.6 NFC komunikacija (`U IZRADI`)

Kolega je napravio Kotlin kod za NFC razmenu (grana `feat/nfc-komunikacija-20261128`). Izvor istine za APDU
protokol je taj kod; opis i mapiranje na TapNi poruke je `contracts/nfc-apdu.md`.

- **Terminal je čitač** (Android Reader Mode, `IsoDep`), a **telefon korisnika emulira karticu** (Android HCE). Telefon nikad ne započinje razmenu i pri prislanjanju mu ne treba mreža.
- **Jedno prislanjanje:** terminal izabere AID aplikacije, proveri da telefon ima spreman odgovor, pročita ga u delovima (do 200 bajtova po APDU komandi), proveri SHA-256 celog sadržaja i potvrdi prijem.
- Sadržaj je UTF-8 JSON odgovora (`contracts/schemas/submission.schema.json`), najviše 65.536 bajtova.
- Telefon mora biti otključan pri prislanjanju. UI kaže „drži telefon uz terminal“ i podržava ponovni pokušaj.
- Kontrolni zbir otkriva samo slučajno oštećenje u prenosu; nije zaštita od čitanja ni izmene (vidi 4.5).
- iPhone ne može da emulira karticu, pa je aplikacija korisnika samo za Android.

Šta još treba uskladiti sa postojećim kodom (čitanje bez prethodnog zahteva, AID, zamena WebSocket klijenta HTTP
pozivom) navodi `contracts/nfc-apdu.md`. Ne menjati kod NFC modula bez dogovora sa autorom.

**Veza terminal → server (`ODLUČENO`, izvor: `contracts/terminal-api.md`):** jedan HTTP zahtev
`POST /api/terminal/submissions` sa odgovorom u telu i ključem šaltera u zaglavlju. Terminal ne drži stalnu vezu
sa serverom i ništa od njega ne prima osim odgovora na taj zahtev. Server po šalteru iz ključa zna kojoj WebApp
da javi.

### 4.7 Mreža i okruženje za demo (`ODLUČENO`)

Ceo serverski deo radi na računaru tima u kontejnerima: `docker compose up -d --build` bilda i podiže bazu, API,
analizator i WebApp, a Docker je jedini preduslov. Baza i analizator su dostupni samo sa tog računara; API i
WebApp i sa drugih uređaja u mreži. Obe Android aplikacije rade na telefonima, van kontejnera.

Telefon korisnika (za preuzimanje polja procesa) i terminal dolaze do servera preko lokalne mreže ili hotspota.
Adresa servera za telefon korisnika dolazi iz QR koda procesa, a za terminal iz njegovih podešavanja. Nešifrovan
HTTP je dozvoljen samo u razvojnom build-u.

---

## 5. Model podataka

### 5.1 Profil korisnika na telefonu (`ODLUČENO` format, ključevi iz kataloga)

```json
{
  "user_id": "USER_001",
  "personal": {
    "first_name": "Marko",
    "last_name": "Marković",
    "jmbg": null,
    "date_of_birth": "2002-05-15"
  },
  "address": { "city": "Novi Sad", "street": "Primer ulice" },
  "contact": { "email": "marko@example.com", "phone": null }
}
```

- Čuva se u lokalnoj SQLite bazi šifrovanoj SQLCipher-om; ključ baze je u Android Keystore-u.
- Polja koja korisnik unese prvi put dodaju se u profil, pod ključem iz kataloga ili kao `custom.<ustanova>.<polje>`.
- Uz profil se lokalno čuvaju pripremljeni odgovori i istorija predaja (kome, kada, koja polja – bez vrednosti).

### 5.2 Entiteti u PostgreSQL-u (`ODLUČENO`)

| Entitet | Ključna polja |
| --- | --- |
| `institutions` | id, oznaka (`slug`), naziv |
| `desks` | id, institution_id, naziv šaltera, heš ključa šaltera |
| `users` | id, institution_id, korisničko ime, heš lozinke, uloga (`clerk`), desk_id |
| `form_templates` | id, institution_id, naziv, originalni PDF, stanje (`draft`/`confirmed`), mapiranje (JSON iz 7.3), verzija analizatora |
| `processes` | id, institution_id, naziv |
| `process_templates` | process_id, template_id, redosled (veza više-prema-više) |
| `submissions` | id (dodeljuje telefon), desk_id, process_id, stanje (`received`/`rejected`/`closed`), podaci (JSON), sporna polja, received_at, delete_after |
| `submission_documents` | submission_id, template_id, stanje (`ready`/`failed`), popunjen PDF |

Na serveru NE postoje tabele sa profilima korisnika (građana). Posle štampe ili odbacivanja od podneska ostaje
samo prazan zapis (`closed`, bez vrednosti i dokumenata) do isteka roka, da ponovljen zahtev terminala ne vrati
podatke. Tabela `sessions` iz ranijeg modela se uklanja,
a `form_packages` postaje `processes`.

---

## 6. Katalog polja i kontrola

### 6.1 Izvor istine (`ODLUČENO`)

| Fajl | Sadržaj |
| --- | --- |
| `catalog/profile-keys.json` | dozvoljeni `profile_key`: ključ, tip, oznake (latinica, ćirilica, engleski), sinonimi za prepoznavanje, validacija |
| `catalog/field-types.json` | tipovi polja i da li su u MVP-u |
| `catalog/catalog.schema.json` | JSON šema za oba fajla |
| `katalog-tipova-polja-i-kontrola-u-obrascima.md` | obrazloženje i primeri iz stvarnih obrazaca; **nije** izvor ključeva |

**Agent koristi `catalog/*.json` kao jedini izvor ključeva i tipova.** API, analizator, WebApp i aplikacija
korisnika čitaju iste fajlove (bez ručnih kopija; Android build ih uzima iz `catalog/`). Novi ključ se dodaje
izmenom kataloga, u istom commit-u sa kodom koji ga koristi. Primeri u ovom dokumentu su samo ilustracija; ako
se razlikuju od kataloga, važi katalog.

### 6.2 Tipovi polja

| Status | Tipovi |
| --- | --- |
| MVP | `text`, `textarea`, `number`, `date`, `email`, `tel`, `select`, `radio`, `multiselect`, `boolean` |
| Kasnije | `file`, `signature`, `array`/`group`, `matrix`, uslovna polja (`visibleIf`), izračunata polja (`formula`) |

### 6.3 Primeri mapiranja naziva iz obrasca na standardni ključ

| Naziv u obrascu | Standardni ključ |
| --- | --- |
| Ime / Име / First name | `personal.first_name` |
| Prezime / Презиме / Surname | `personal.last_name` |
| JMBG / ЈМБГ | `personal.jmbg` |
| Datum rođenja | `personal.date_of_birth` |
| Mesto stanovanja | `address.city` |
| E-mail | `contact.email` |

---

## 7. Analizator obrazaca

### 7.1 Ekstrakcija po tipu ulaza

| Ulaz | Metod | Status |
| --- | --- | --- |
| Interaktivni PDF (AcroForm) | pypdf / PyMuPDF: polja, njihovi nazivi i tipovi | MVP |
| Običan PDF | PyMuPDF: tekst, linije, ćelije i raspored (linije `____`, kvadratići, tabele, liste sa šiframa, „ДА / НЕ“) | MVP |
| DOCX | python-docx | kasnije |
| Skenirani PDF koji je već prošao kroz OCR (npr. Adobe „Prepoznaj tekst“) | oznake iz OCR teksta, mesta za upis iz piksela slike (linije, kvadratići, tabele) | MVP |
| Skenirani PDF bez teksta | OCR u analizatoru | kasnije; do tada se odbija uz uputstvo da se obrazac provuče kroz OCR |

### 7.2 Mapiranje i validacija (`ODLUČENO`: pravila, bez AI-ja)

- Pydantic model polja: `id`, `label`, `type`, `source`, `profile_key`, `field_slug`, `required`, `options`, `placement`.
- Predlog `profile_key` se dobija **poređenjem naziva polja sa sinonimima iz kataloga** (latinica, ćirilica, engleski; bez razlike u veličini slova, dijakriticima i interpunkciji).
- Polje bez pouzdanog poklapanja dobija `profile_key: null` i `source: "manual"`; analizator ne nagađa.
- Analizator ne pretpostavlja obaveznost (`required: null`) i ne meša podnosioca sa drugim osobama (npr. roditeljem).
- Predlog se prikazuje radniku. **Tek ono što radnik potvrdi čuva se uz obrazac** i koristi za polja procesa i popunjavanje.
- U mapiranju radnik može da izabere „Današnji datum“ samo za tip `date`. Takvo polje nema obaveznost i datum dobija od servera pri izradi dokumenta. Pregled običnog PDF-a označava delove polja i mesta opcija na odgovarajućoj stranici.
- AI model za predlog mapiranja je moguće proširenje posle hakatona (iza istog ugovora); sadržaj obrasca bi se i tada tretirao kao podaci, ne kao instrukcije.

### 7.3 Izlazni JSON i potvrđeno mapiranje

```json
{
  "document_type": "certificate_request",
  "document_name": "Zahtev za potvrdu",
  "analyzer_version": "rules-1",
  "fields": [
    {"id": "f1", "label": "Ime", "type": "text", "source": "profile", "profile_key": "personal.first_name", "required": null, "placement": {"pdf_field_name": "ime"}},
    {"id": "f2", "label": "JMBG", "type": "text", "source": "profile", "profile_key": "personal.jmbg", "required": null, "placement": {"pdf_field_name": "jmbg"}},
    {"id": "f3", "label": "Svrha zahteva", "type": "text", "source": "manual", "profile_key": null, "field_slug": "svrha_zahteva", "required": null, "placement": {"pdf_field_name": "svrha"}},
    {"id": "f4", "label": "Broj predmeta (popunjava služba)", "type": "text", "source": "ignored", "profile_key": null, "required": null, "placement": {"pdf_field_name": "broj_predmeta"}}
  ]
}
```

- `source`: `profile` = popunjava se iz profila; `manual` = korisnik unosi sam; `ignored` = ne traži se od korisnika i ostaje prazno (potpis, polja za službu); `auto` = ne traži se od korisnika, a server ga popunjava pri izradi dokumenta (`auto_value: "current_date"`: datum bez opisa, npr. „У Нишу, ____ године“, „Датум“).
- `required: null` = analizator ne zna; u potvrđenom mapiranju obaveznost mora biti određena.
- `field_slug` za `manual` polja daje ključ `custom.<ustanova>.<field_slug>`; određuje ga radnik pri potvrdi.
- Šema: `contracts/schemas/analysis-result.schema.json`.

### 7.4 `placement` – gde se vrednost upisuje u dokument

| Format | Primer `placement` | Status |
| --- | --- | --- |
| Interaktivni PDF | `{"pdf_field_name": "applicant_name"}` | MVP |
| Običan PDF | `{"page": 0, "rect": [150, 210, 350, 230]}`; izborna polja i `options[].rect` | MVP |
| DOCX šablon | `{"placeholder": "{{first_name}}"}` | kasnije |

`rect` je `[x0, y0, x1, y1]` u PDF tačkama, sa početkom u gornjem levom uglu nerotirane stranice (kao PyMuPDF i
pdf.js); iText računa od donjeg levog ugla (`y = visina stranice − y`). Za izborna polja običnog PDF-a svaka opcija
ima i svoj `rect`: mesto šifre ili ćelije koju treba zaokružiti, odnosno označiti. Mesto može imati i `segments`
(delove): za datum `__.__.____` dan, mesec i godinu, a za kvadratiće (JMBG) po jedan znak u svaki.

### 7.5 Popunjavanje dokumenta (`ODLUČENO`)

Popunjavanje radi **analizator** (PyMuPDF), rutom `POST /fill` (`contracts/analyzer-api.md`; odluka tima
29.11.2026., ranije je bio predviđen iText u .NET API-ju). API mu za svaki obrazac procesa šalje prazan obrazac,
potvrđeno mapiranje i vrednosti podneska vezane za polja mapiranja (`value` i `text` za ispis), čuva vraćeni PDF uz
podnesak i daje ga radniku. U API-ju je to iza interfejsa `IPdfFormFiller`, da implementacija može da se zameni.
Popunjen dokument mora ispravno da prikaže š, đ, č, ć, ž i ćirilicu. Font je Times New Roman ako je instaliran, a
inače Liberation Serif (iste mere slova i ćirilica, slobodna licenca SIL OFL; Times New Roman ima licencu
Microsoft-a i ne ide u Docker sliku). Na stranicu se upisuje samo tekst, bez okvira i pozadine; AcroForm polja se
uklanjaju (poravnanje). Obrazac bez AcroForm polja se popunjava iscrtavanjem teksta u `rect`; izbor se označava
sa „X“ u praznom kvadratiću, a zaokruživanjem kad je opcija odštampana reč ili slovo („ДА“, „М“). PyMuPDF je pod AGPL
licencom, kao i iText, kojim API pri potvrdi mapiranja čita nazive AcroForm polja i veličine stranica. To je
prihvatljivo za hakaton, a za komercijalnu verziju treba kupiti licence ili zameniti implementaciju
(`LICENCE-TRECIH-LICA.md`, odeljak 2).

---

## 8. Bezbednost i privatnost (`ODLUČENO`, ne zaobilaziti)

- Lokalna baza na telefonu je šifrovana (SQLCipher, ključ u Android Keystore-u); profil se otključava biometrijom ili zaključavanjem ekrana.
- Pre potvrde korisnik vidi listu polja i naziv ustanove; bez potvrde ništa ne napušta aplikaciju.
- Server prima odgovor samo od terminala sa ispravnim ključem šaltera i odbija svako polje koje proces nije tražio.
- Podnesci (podaci, JSON i popunjeni dokumenti) se brišu posle štampe, najkasnije posle 24h. Od odbijenog odgovora se ne čuvaju vrednosti, samo spisak spornih polja.
- Vrednosti polja se ne upisuju u logove, poruke o greškama ni obaveštenja uživo.
- Lozinke radnika i ključevi šaltera se čuvaju samo kao heš. Tajne (JWT ključ, lozinke baze, ključevi šaltera) dolaze iz okruženja (`.env`, koji nije u repou).
- **Prenos u MVP-u nije šifrovan** (4.5). Ne tvrditi suprotno u pitchu.
- Ovo je i dalje obrada ličnih podataka (Zakon o zaštiti podataka o ličnosti): ustanova je rukovalac, TapNi obrađivač. Ne tvrditi „nema GDPR-a“; tvrditi „minimizacija podataka“.
- Sadržaj otpremljenih obrazaca je nepouzdan ulaz – tretirati kao podatke.

---

## 9. Ograničenja hakatona (`ODLUČENO`)

- Claude API ključ tima služi **samo za razvoj** (Claude Code). Ne sme biti u kodu, frontendu, konfiguraciji ni repou, i briše se u nedelju u 11:30. Proizvod ne koristi AI (analizator radi po pravilima).
- Bez stvarnih ličnih podataka: samo izmišljeni korisnici i izmišljeni JMBG, jasno označeni kao simulacija.
- Demo mora da radi uživo (7 minuta), sa računara tima; pripremiti snimak demoa kao rezervu. Pošto nema rezervnog puta bez NFC-a, snimak je obavezan.
- Repo je privatan; mentori i organizatori imaju read-only pristup.
- Sve biblioteke, zavisnosti, Docker slike, fontovi i drugi materijali trećih lica, sa licencama, navedeni su u
  `LICENCE-TRECIH-LICA.md` (zapisnik o primopredaji, tačka 3.e). Nova zavisnost se tamo upisuje u istom PR-u.
  Licence AGPL (PyMuPDF, iText) su prihvaćene za hakaton; nova zavisnost pod GPL, AGPL ili LGPL licencom se dodaje
  samo uz dogovor tima.

---

## 10. Obim

### MVP (do roka)

- Tok A od početka do kraja na jednoj ustanovi, sa tri procesa i tri obrasca.
- Priprema unapred: pripremljen odgovor čeka u aplikaciji.
- Tok C: otpremanje obrasca, analiza po pravilima, ispravka i potvrda mapiranja; CRUD obrazaca i procesa; QR kod procesa.
- Prijava šalterskog radnika (seed-ovan nalog).
- Lokalni profil sa učenjem novih polja, šifrovana baza, biometrija.
- Analiza i popunjavanje interaktivnih (AcroForm) i običnih PDF obrazaca, i skenova koji su već prošli kroz OCR (7.1).
- Lista podnesaka uživo, pregled i štampa u WebApp-u, brisanje posle štampe.

### Kasnije (pominje se u pitchu, ne implementira se sada)

- Šifrovanje odgovora od telefona do servera i HTTPS.
- Slanje bez NFC-a (preko interneta) i ishod verifikacije na telefonu.
- Stalan NFC tag procesa (3.4), ako ne stigne u MVP.
- DOCX obrasci, OCR u analizatoru (skenovi bez teksta); AI predlog mapiranja.
- Zamena AGPL biblioteka (PyMuPDF, iText) ili komercijalne licence za njih.
- iOS aplikacija.
- Složeni tipovi polja (ponavljajuće grupe, matrice, prilozi, potpis, uslovna polja).
- Čitanje podataka sa čipa lične karte.
- Više uloga i upravljanje nalozima, statistika za ustanovu, izvoz u sistem ustanove.

---

## 11. Struktura repoa (`ODLUČENO`)

| Putanja | Sadržaj |
| --- | --- |
| `backend/` | .NET 11 API: `TapNi.slnx`, `src/TapNi.Api` (`Features/`, `Infrastructure/`), `tests/TapNi.Api.Tests`, `Dockerfile` |
| `webapp/` | React + Vite + TypeScript + Tailwind |
| `android/` | jedan Gradle projekat: `user-app/` (aplikacija korisnika), `terminal-app/` (terminal), `nfc-core/` (zajednički NFC modul) |
| `analyzer/` | Python FastAPI analizator obrazaca |
| `catalog/` | Katalog polja: `profile-keys.json`, `field-types.json`, `catalog.schema.json` |
| `contracts/` | JSON šeme poruka, primeri i dokumenti protokola (API za radnika, telefon i terminal, događaji uživo, NFC) |
| `tools/` | provera ugovora, simulator terminala, generator primera obrazaca |
| `samples/` | prazni obrasci za demo: PDF, potvrđeno mapiranje i spisak procesa (`demo-processes.json`) |
| `openspec/` | `specs/` (kako sistem radi danas) i `changes/` (planirane promene) |
| `docker-compose.yml`, `.env.example`, `global.json` | PostgreSQL + API + analizator + WebApp u kontejnerima; primer podešavanja; verzija .NET SDK-a |
| `katalog-tipova-polja-i-kontrola-u-obrascima.md` | obrazloženje kataloga (vidi 6.1) |
| `README.md` | korisnička i tehnička dokumentacija: pokretanje, uputstvo za korisnike, održavanje, dalji razvoj, predati materijali |
| `LICENCE-TRECIH-LICA.md` | spisak biblioteka, zavisnosti i licenci trećih lica (vidi 9) |

NFC kod sa grane `feat/nfc-komunikacija-20261128` (folder `nfc komunikacija/`) prelazi u `android/`; njegov
probni Node server i stranica u pregledaču se ne prenose, jer ih zamenjuju .NET API i WebApp.

---

## 12. Otvorena pitanja

### Zatvoreno 28.11.2026.

| Pitanje | Odluka | Gde |
| --- | --- | --- |
| Analizator: Python servis ili .NET? | zaseban Python FastAPI servis, API ga zove preko HTTP-a | 4.1, 7 |
| AI model i ključ za analizator | bez AI-ja u proizvodu; mapiranje po pravilima iz kataloga | 7.2, 9 |
| Ko popunjava PDF | analizator (PyMuPDF), `POST /fill` iz `contracts/analyzer-api.md`; u API-ju iza `IPdfFormFiller` (odluka 29.11.2026., ranije iText u API-ju; AGPL zabeležen kao rizik) | 7.5 |
| DOCX u MVP-u | ne; samo AcroForm PDF | 7.1, 10 |
| Gde su `profile_key` vrednosti | `catalog/*.json` | 6.1 |
| Verzija .NET-a | .NET 11 (11.0.0, SDK 11.0.100); .NET 9 je bez podrške od 10.11.2026. | 4.1, 11 |
| Kontejnerizacija | ceo serverski deo u `docker compose`; Android aplikacije na telefonima | 4.7, 11 |
| Ko pokreće postupak | korisnik, skeniranjem stalnog QR koda procesa; nema sesija | 3.1 |
| Šta nosi QR kod | adresu servera i identifikator procesa; polja se preuzimaju sa servera | 3.1, `contracts/phone-api.md` |
| Put odgovora | telefon → terminal (NFC) → .NET (HTTP POST) → WebApp (SignalR) | 3.1, 4.6 |
| Šifrovanje u prenosu | nema u MVP-u; čist JSON | 4.5, 8 |
| Mobilne aplikacije | dve Kotlin aplikacije i zajednički NFC modul u jednom Gradle projektu | 4.1, 11 |
| Rezerva bez NFC-a | nema; samo NFC, uz obavezan snimak demoa | 9, 10 |
| Zaštita na telefonu | SQLCipher + biometrija | 5.1, 8 |
| Uloge osoblja | jedna: šalterski radnik | 4.4 |
| Odbijen odgovor | radnik vidi sporna polja i kaže stranci; ponovno prislanjanje | 3.1 |
| Više podnesaka na šalteru | lista podnesaka na čekanju | 3.1 |
| Priprema unapred | u MVP-u; odgovor čeka u aplikaciji | 3.2 |

### Još otvoreno

1. **Usklađivanje NFC koda sa novim tokom** – čitanje gotovog odgovora bez prethodnog zahteva, konačan AID, HTTP poziv umesto WebSocket klijenta. Tačke su u `contracts/nfc-apdu.md`; rešava ih autor NFC koda.
2. **Model zarade:** pretplata po šalteru ili jednokratna prodaja.
3. **Početna lista ključeva u katalogu** je predlog; tim je dopunjava prema stvarnim obrascima.
4. **Stalan NFC tag procesa** (3.4) – da li ulazi u MVP zavisi od vremena.

---

## 13. Način rada (OpenSpec)

Repo koristi OpenSpec (`openspec/config.yaml`, šema `spec-driven`). Svaka izmena ponašanja ide kroz promenu u
`openspec/changes/<ime>/` (proposal → specs → design → tasks), primenjuje se, pa arhivira; arhiviranje spaja
njene specove u `openspec/specs/`.

### Promene

| Promena | Obim |
| --- | --- |
| `bootstrap-architecture` | skelet svih komponenti, povezivanje, katalog, ugovori, prijava, kanal uživo |
| `mvp-flow-a` | ceo MVP: tok A i B (polja procesa, popunjavanje, predaja, verifikacija, dokumenti, štampa) i tok C (obrasci, analiza, procesi) |

Ime `mvp-flow-a` je zadržano iz ranijeg plana, iako promena sada pokriva i tok C.

### Podela posla

Posao je podeljen na **pet uloga**, svaka sa svojim folderima i taskovima u obe promene
(`openspec/changes/bootstrap-architecture/tasks.md`, odeljak „Uloge“):

| Uloga | Folderi |
| --- | --- |
| 1 – Backend: jezgro i podnesci | `backend/` (infrastruktura, prijava, terminal, podnesci, PDF), `docker-compose.yml`, EF migracije |
| 2 – Backend: obrasci, procesi i analizator | `backend/` (slice-ovi `Templates`, `Processes`, `FormAnalysis`), `analyzer/`, `samples/` |
| 3 – WebApp | `webapp/` |
| 4 – Android: aplikacija korisnika | `android/user-app/` |
| 5 – Android: NFC modul i terminal; ugovori i alati | `android/nfc-core/`, `android/terminal-app/`, `contracts/`, `tools/` |

Svaka uloga radi na svojoj grani i šalje male pull request-ove u `main`. Spajanje radi onaj koga tim odredi
(ili agent, na izričit zahtev). Uz svaku izmenu ponašanja ili oblika poruke, isti PR ažurira ovaj dokument,
`contracts/` i odgovarajuću OpenSpec promenu.

### Uputstvo za agente

1. Počni od poglavlja 3 (tokovi) i 10 (obim).
2. Radi samo u folderima svoje uloge; zajedničke fajlove menjaj po pravilima iz `tasks.md`.
3. Pre rada na NFC strani pročitaj `contracts/nfc-apdu.md` i kod NFC modula; ne menjaj ga bez dogovora sa autorom.
4. Ključeve polja uzimaj isključivo iz kataloga (6.1).
5. Poštuj poglavlja 8 i 9 kao tvrda ograničenja.
6. Ono što nije odlučeno označi kao `OTVORENO` i ponudi 2–3 opcije umesto da pretpostaviš.
7. Oblik poruka između komponenti menjaj prvo u `contracts/`, pa tek onda u kodu.
