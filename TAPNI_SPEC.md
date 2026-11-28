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
| Verzija | 1.1 (finalna specifikacija za MVP; .NET 11 i kontejnerizacija) |
| Poslednja izmena | 28.11.2026. |

**Oznake statusa u ovom dokumentu:**

- `ODLUČENO` – ne menjati bez dogovora tima.
- `PREDLOG` – razumna početna tačka, može da se promeni.
- `U IZRADI` – neko iz tima već radi na tome; uskladi se sa postojećim kodom.
- `OTVORENO` – nije odlučeno; ne pretpostavljaj, pitaj ili predloži opcije.

---

## 1. Proizvod u jednom pasusu

TapNi omogućava da se obrazac na šalteru popuni prislanjanjem telefona. Korisnik u mobilnoj aplikaciji
čuva svoje podatke (lokalno, na telefonu). Na šalteru prisloni telefon na NFC terminal, aplikacija popuni
sve što već zna, korisnik dopuni ono što nedostaje i potvrdi slanje. Službenik u web aplikaciji odmah
dobija čitko popunjen dokument (PDF), štampa ga, a korisnik potpisuje.

### Problem

- Isti podaci (ime, prezime, JMBG, datum i mesto rođenja, adresa, telefon, mejl) se ručno pišu na svaki obrazac.
- Službenik čita rukopis, ispravlja greške i prekucava podatke u svoj sistem.
- Greška (npr. pogrešna cifra u JMBG-u) vraća predmet na početak, a korisnik mora da uzme novi papir.

### Ciljni korisnici

| Uloga | Ko je to | Šta dobija |
| --- | --- | --- |
| Korisnik (građanin) | student, pacijent, klijent banke… | jednom unosi podatke, popunjava za nekoliko sekundi, može da pripremi kod kuće; besplatno |
| Službenik | radnik na šalteru | čitak, ispravan dokument bez prekucavanja |
| Admin ustanove | osoba koja održava obrasce | otprema postojeće PDF obrasce i potvrđuje mapiranje polja |
| Ustanova (platilac) | studentske službe, domovi zdravlja, ordinacije, banke, osiguranja, opštine | kraće vreme po stranci, manje grešaka |

### Razlika u odnosu na postojeća rešenja

- **eZUP / eUprava:** država sama pribavlja podatke iz registara, ali obrazac na šalteru i dalje neko popunjava; privatni sektor nije pokriven.
- **Tablet kiosci za prijavu:** korisnik svaki put kuca sve iznova.
- **Autofill u pretraživaču:** radi samo za web forme.
- **TapNi:** podaci žive na telefonu korisnika; ustanova dobija samo polja koja obrazac traži i samo uz potvrdu; radi sa postojećim obrascima ustanove.

### Model zarade (`OTVORENO`)

Mesečna pretplata po šalteru ILI jednokratna prodaja rešenja. Aplikacija za građane je besplatna.
Ne utiče na kod MVP-a.

### Demo scenario (`ODLUČENO`)

Izmišljena studentska služba („Fakultet primenjenih nauka – simulacija“), jedan šalter, paket
„Upis na master“ (prijava + izjava) i obrazac „Zahtev za potvrdu o studiranju“. Svi korisnici, JMBG-ovi i
ustanova su izmišljeni i jasno označeni kao simulacija.

---

## 2. Rečnik pojmova

| Pojam | Značenje |
| --- | --- |
| Obrazac (template) | Prazan PDF sa poljima (AcroForm) koji ustanova koristi na šalteru |
| Paket obrazaca | Skup obrazaca za jednu uslugu (npr. „Upis na master“ = prijava + izjava) |
| Profil | Podaci korisnika sačuvani lokalno na telefonu, po standardnim ključevima |
| Standardni ključ (`profile_key`) | Ime polja iz kataloga, npr. `personal.first_name` |
| Katalog polja | Lista dozvoljenih ključeva i tipova kontrola; mašinski čitljiv, u `catalog/` (vidi 6.1) |
| Sesija | Jedan zahtev na jednom šalteru: otvara je službenik, zatvara se posle slanja ili isteka |
| Podnesak (submission) | Podaci koje je korisnik potvrdio za jednu sesiju + popunjen dokument |
| Omotač (envelope) | Šifrovani podnesak u obliku u kom putuje od telefona do servera (vidi 4.5) |
| NFC terminal | Android telefon na šalteru (Kotlin aplikacija) koji preko NFC-a razmenjuje podatke sa telefonom korisnika i prosleđuje ih serveru |
| Ključ šaltera | Tajna kojom se terminal jednog šaltera predstavlja serveru |
| Analizator obrazaca | Servis koji iz praznog obrasca izvlači polja i predlaže mapiranje na standardne ključeve |

---

## 3. Glavni tokovi

### 3.1 Tok A – popunjavanje na šalteru (`ODLUČENO`, glavni demo)

1. Službenik u WebApp-u izabere paket obrazaca. Server otvara sesiju i šalje je NFC terminalu tog šaltera.
2. Korisnik otvori TapNi aplikaciju i prisloni telefon na NFC terminal.
3. Terminal preko NFC-a pošalje telefonu podatke o sesiji: ustanovu, naziv usluge, listu potrebnih polja (`profile_key` + tip + oznaka) i javni ključ sesije.
4. Aplikacija popuni polja iz lokalnog profila i istakne ona koja nedostaju.
5. Korisnik dopuni polja koja nedostaju; nova polja se čuvaju u profil.
6. Korisnik vidi ekran saglasnosti (koja polja idu kojoj ustanovi) i potvrdi.
7. Korisnik ponovo prisloni telefon (ili drži prislonjen); aplikacija preko NFC-a šalje šifrovan omotač terminalu.
8. Terminal prosleđuje omotač serveru bez čitanja; server dešifruje, popunjava dokument i preko SignalR-a ga šalje u WebApp.
9. Službenik pregleda, štampa; korisnik potpisuje. Podnesak se briše sa servera.

### 3.2 Tok B – pripremljeno kod kuće (`PREDLOG`, posle MVP-a)

1. Korisnik unapred izabere ustanovu i uslugu (u fazi 2 preko Katalog API-ja; u MVP-u nije implementirano).
2. Popuni i sačuva zahtev kao „pripremljen“ na telefonu; ništa se ne šalje.
3. Na šalteru: tap → aplikacija prepozna da za tu uslugu ima pripremljen zahtev → potvrda → slanje (koraci 6–9 iz toka A).

### 3.3 Tok C – ustanova dodaje obrazac (`ODLUČENO`)

1. Admin otpremi PDF (AcroForm) u WebApp.
2. Analizator obrazaca izvuče polja i predloži `profile_key` za svako (vidi poglavlje 7).
3. Admin pregleda i ispravi mapiranje, označi obavezna polja, doda obrazac u paket.
4. Sačuvaju se originalni šablon, mapiranje i verzija analizatora.

### 3.4 Rezerva bez NFC-a (`ODLUČENO`, ulazi u MVP)

WebApp prikazuje QR kod sesije. Korisnik ga skenira u aplikaciji; aplikacija sa servera preuzme podatke o
sesiji (ista struktura kao u koraku 3 toka A) i isti šifrovani omotač pošalje direktno serveru preko HTTP(S)-a.
Od koraka 4 nadalje tok je isti kao tok A. U ovom putu telefon mora da ima vezu sa serverom.

Mobilna aplikacija zato ima **apstrakciju transporta** sa dve implementacije: NFC i HTTP. Sve iznad transporta
(profil, popunjavanje, saglasnost, šifrovanje) je zajedničko.

---

## 4. Arhitektura

### 4.1 Komponente (`ODLUČENO`)

| Komponenta | Tehnologija | Odgovornost | Putanja |
| --- | --- | --- | --- |
| Mobilna aplikacija korisnika | React Native preko Expo-a (dev build, **samo Android** u MVP-u), `expo-sqlite` sa SQLCipher-om, `expo-secure-store`, `expo-local-authentication`, `react-native-nfc-manager`, `expo-camera` (QR) | profil, popunjavanje, saglasnost, šifrovanje, transport (NFC ili HTTP) | `mobile/` |
| NFC terminal | Android, Kotlin (HCE) – `U IZRADI` (kolega) | NFC razmena sa telefonom korisnika; relej šifrovanog omotača ka serveru | `terminal/` |
| WebApp službe | React + Vite + TypeScript + Tailwind CSS, React Router, `@microsoft/signalr` | prijava; službenik: izbor paketa, QR, prijem dokumenta uživo, pregled, štampa; admin: otpremanje obrazaca i mapiranje | `webapp/` |
| Backend API | .NET 11, Minimal API, Vertical Slices, EF Core + Npgsql, SignalR, JWT | sesije, obrasci, paketi, podnesci, katalog; dešifrovanje; popunjavanje PDF-a; obaveštenja uživo | `backend/` |
| Baza | PostgreSQL 17 (Docker) | ustanove, šalteri, osoblje, obrasci, mapiranja, paketi, sesije, privremeni podnesci | `docker-compose.yml` |
| Analizator obrazaca | Python 3.12, FastAPI, pypdf, PyMuPDF, Pydantic; **bez AI-ja** | izvlačenje polja iz praznog obrasca i predlog mapiranja po pravilima | `analyzer/` |
| Katalog polja | JSON fajlovi + JSON šema | jedini izvor `profile_key` vrednosti i tipova polja | `catalog/` |
| Ugovori | JSON šeme + dokumenti protokola | oblik poruka između servera, terminala, telefona i analizatora | `contracts/` |
| Alati | Node skripta, Python skripta | simulator terminala, generator primera obrazaca | `tools/`, `samples/` |

### 4.2 Dijagram

```mermaid
flowchart LR
  subgraph PHONE["Telefon korisnika"]
    RN["Expo / React Native app"]
    DB[("SQLite, šifrovano")]
    RN --- DB
  end

  subgraph DESK["Šalter ustanove"]
    TERM["NFC terminal<br/>Android / Kotlin"]
    WEB["WebApp službe<br/>React"]
  end

  subgraph SERVER["Server (docker compose)"]
    API[".NET API<br/>Vertical Slices + SignalR"]
    PG[("PostgreSQL")]
    AN["Analizator obrazaca<br/>Python, pravila"]
    API --- PG
    API -- "HTTP" --> AN
  end

  RN <-- "NFC: sesija, polja, šifrovan omotač" --> TERM
  TERM <-- "HTTP + SignalR (ključ šaltera)" --> API
  WEB <-- "HTTP + SignalR (JWT)" --> API
  RN -. "rezerva: QR + HTTP, isti omotač" .-> API
```

### 4.3 Pravila arhitekture (`ODLUČENO`)

- **Lični podaci se trajno čuvaju samo na telefonu korisnika.** Server ih drži samo dok se dokument ne odštampa (najviše 24h).
- **Mobilna aplikacija nikad ne pristupa bazi direktno.** Sve ide preko API-ja ili terminala.
- **Šalje se samo ono što obrazac traži**, nikad ceo profil, i samo posle eksplicitne potvrde korisnika.
- **Sesija je jednokratna:** jedan podnesak po sesiji, rok važenja 5 minuta (podesivo).
- **Terminal je relej:** prosleđuje šifrovan omotač i nikad ne vidi lične podatke u čitljivom obliku.
- **Backend je organizovan po feature-ima (Vertical Slices):** `Auth`, `Sessions`, `Templates`, `Packages`, `Submissions`, `Catalog`, `FormAnalysis`, `Health`. Svaki slice sadrži svoj endpoint, validaciju, logiku i pristup podacima. Zajednička infrastruktura (baza, SignalR, PDF, klijent analizatora, bezbednost) je u `Infrastructure/`.
- **Analizator ne dobija lične podatke.** Dobija samo prazne obrasce; popunjavanje dokumenta radi isključivo .NET API.
- **Ključevi polja dolaze samo iz kataloga** (`catalog/`); nijedna komponenta ne definiše svoje.
- **JSON između komponenti koristi imena polja u `snake_case` obliku** (REST, SignalR, `contracts/`); greške su `application/problem+json`.

### 4.4 Pristup i identitet (`ODLUČENO`)

| Ko | Kako se predstavlja | Šta sme |
| --- | --- | --- |
| Službenik | korisničko ime + lozinka → JWT sa ulogom `clerk` | otvara sesije na svom šalteru, prima i štampa dokumente |
| Admin ustanove | korisničko ime + lozinka → JWT sa ulogom `admin` | otprema obrasce, uređuje mapiranja i pakete |
| NFC terminal | ključ šaltera u zaglavlju `X-Desk-Key` | prima sesije svog šaltera, prosleđuje omotače |
| Telefon korisnika (QR put) | jednokratni token sesije iz QR koda | čita podatke te sesije i šalje jedan omotač |

Korisnici (građani) nemaju nalog na serveru. Osoblje je u MVP-u seed-ovano; registracija, zaboravljena lozinka i
upravljanje korisnicima su van obima.

### 4.5 Šifrovanje podnesaka (`ODLUČENO`)

- Server za svaku sesiju generiše par ključeva **ECDH P-256**. Javni ključ putuje u podacima o sesiji (preko terminala ili QR puta); privatni ključ ne napušta server i briše se sa sesijom.
- Telefon generiše jednokratni P-256 par, izvede zajedničku tajnu (ECDH), iz nje ključ **HKDF-SHA256** (salt = `session_id`, info = `tapni/v1/submission`) i šifruje podnesak **AES-256-GCM**-om (nonce 12 bajtova, AAD = `session_id`).
- Omotač: `{ v, session_id, epk, nonce, ciphertext }`. Isti omotač važi i za NFC i za QR/HTTP put.
- Tačan format, kodiranje i test vektor: `contracts/crypto.md` i `contracts/schemas/submission-envelope.schema.json`.

### 4.6 NFC komunikacija (`U IZRADI`)

Kolega pravi Kotlin aplikaciju za NFC terminal. Terminal **i prima i šalje** podatke preko NFC-a i
posreduje između telefona korisnika i servera. Posledica: telefon korisnika u toku A **ne mora da ima internet**.

**Protokol (`PREDLOG`, uskladiti sa kodom terminala pre implementacije mobilne strane; izvor: `contracts/nfc-apdu.md`):**

| Korak | Smer | Sadržaj |
| --- | --- | --- |
| 1. SELECT AID | telefon → terminal | sopstveni AID aplikacije (npr. `F0 54 41 50 4E 49`, „TAPNI“) |
| 2. SESSION_INFO | terminal → telefon | `session_id`, naziv ustanove i usluge, lista polja (`profile_key`, `type`, `label`, `required`), javni ključ sesije |
| 3. PUT_DATA (u delovima) | telefon → terminal | šifrovan omotač (4.5), podeljen na delove koji staju u APDU |
| 4. COMMIT | telefon → terminal | kraj prenosa + kontrolni heš |
| 5. ACK | terminal → telefon | potvrda prijema ili kod greške |

Tehničke napomene za agente:

- Terminal radi kao **emulirana kartica (Android HCE)**, telefon korisnika kao **čitač** koji šalje ISO 7816 APDU komande.
- Jedan kratki APDU nosi do 255 bajtova podataka, pa se veći sadržaj deli na delove sa rednim brojem.
- U mobilnoj aplikaciji: `react-native-nfc-manager` (IsoDep na Androidu).
- Korisnik drži telefon prislonjen tokom prenosa; UI mora jasno da kaže „drži telefon uz terminal“ i da podrži ponovni pokušaj.

**Veza terminal ↔ server (`ODLUČENO`, izvor: `contracts/terminal-api.md`):** terminal se javlja ključem šaltera,
pretplaćuje se na SignalR hub `/hubs/terminal` (grupa po šalteru) i tako saznaje za novu sesiju; isti podatak je
dostupan i preko REST endpoint-a za periodično preuzimanje. Omotač prosleđuje HTTP zahtevom.

### 4.7 Mreža i okruženje za demo (`ODLUČENO`)

Ceo serverski deo radi na računaru tima u kontejnerima: `docker compose up -d --build` bilda i podiže bazu, API,
analizator i WebApp, a Docker je jedini preduslov. Baza i analizator su dostupni samo sa tog računara; API i
WebApp i sa drugih uređaja u mreži. Mobilna aplikacija i terminal rade na Android uređajima, van kontejnera.
Telefon i terminal dolaze do servera preko lokalne mreže ili hotspota. Adresa servera je podesiva: `.env` za servise i WebApp, ekran „Podešavanja“ u mobilnoj aplikaciji.
Nešifrovan HTTP je dozvoljen samo u razvojnom build-u; lični podaci su i tada zaštićeni omotačem iz 4.5.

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

- Čuva se u lokalnoj SQLite bazi šifrovanoj SQLCipher-om; ključ baze je u Android Keystore-u (preko `expo-secure-store`).
- Polja koja korisnik unese prvi put dodaju se u profil, pod ključem iz kataloga ili kao `custom.<ustanova>.<polje>`.
- Uz profil se lokalno čuvaju i pripremljeni zahtevi i istorija slanja (kome, kada, koja polja).

### 5.2 Entiteti u PostgreSQL-u (`ODLUČENO`)

| Entitet | Ključna polja |
| --- | --- |
| `institutions` | id, naziv |
| `desks` | id, institution_id, naziv šaltera, heš ključa šaltera |
| `users` | id, institution_id, korisničko ime, heš lozinke, uloga (`clerk`/`admin`), desk_id (za službenika) |
| `form_templates` | id, institution_id, naziv, tip (`pdf`), originalni fajl, rezultat analize (JSON iz 7.3), verzija analizatora |
| `form_packages` | id, institution_id, naziv usluge, lista obrazaca, obavezna polja |
| `sessions` | id, desk_id, package_id, status (`waiting`/`received`/`printed`/`expired`), expires_at, javni i privatni ključ sesije, heš jednokratnog tokena |
| `submissions` | id, session_id, podaci (JSON), popunjen dokument, delete_after |

Na serveru NE postoje tabele sa profilima korisnika (građana).

---

## 6. Katalog polja i kontrola

### 6.1 Izvor istine (`ODLUČENO`)

| Fajl | Sadržaj |
| --- | --- |
| `catalog/profile-keys.json` | dozvoljeni `profile_key`: ključ, tip, oznake (latinica, ćirilica, engleski), sinonimi za prepoznavanje, validacija |
| `catalog/field-types.json` | tipovi polja i da li su u MVP-u |
| `catalog/catalog.schema.json` | JSON šema za oba fajla |
| `katalog-tipova-polja-i-kontrola-u-obrascima.md` | obrazloženje i primeri iz stvarnih obrazaca; **nije** izvor ključeva |

**Agent koristi `catalog/*.json` kao jedini izvor ključeva i tipova.** API, analizator, WebApp i mobilna aplikacija
čitaju iste fajlove (bez kopija). Novi ključ se dodaje izmenom kataloga, u istom commit-u sa kodom koji ga koristi.
Primeri u ovom dokumentu su samo ilustracija; ako se razlikuju od kataloga, važi katalog.

### 6.2 Tipovi polja

| Status | Tipovi |
| --- | --- |
| MVP | `text`, `textarea`, `number`, `date`, `email`, `tel`, `select`, `radio`, `multiselect`, `boolean` |
| Kasnije | `file`, `signature`, `array`/`group`, `matrix`, uslovna polja (`visibleIf`), izračunata polja (`formula`) |

Tip `string` iz ranijih nacrta je zamenjen tipom `text`.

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
| Običan PDF | PyMuPDF: tekst, koordinate i raspored | kasnije |
| DOCX | python-docx | kasnije |
| Skenirani PDF | OCR | kasnije |

### 7.2 Mapiranje i validacija (`ODLUČENO`: pravila, bez AI-ja)

- Pydantic model polja: `id`, `label`, `type`, `source`, `profile_key`, `required`, `options`, `placement`.
- Predlog `profile_key` se dobija **poređenjem naziva polja sa sinonimima iz kataloga** (latinica, ćirilica, engleski; bez razlike u veličini slova, dijakriticima i interpunkciji).
- Polje bez pouzdanog poklapanja dobija `profile_key: null` i `source: "manual"`; analizator ne nagađa.
- Analizator ne pretpostavlja obaveznost (`required: null`) i ne meša podnosioca sa drugim osobama (npr. roditeljem).
- Izlaz se validira (postoje li ključevi u katalogu), prikazuje adminu na potvrdu i čuva uz verziju analizatora i originalni šablon.
- AI model za predlog mapiranja je moguće proširenje posle hakatona (iza istog ugovora); sadržaj obrasca bi se i tada tretirao kao podaci, ne kao instrukcije.

### 7.3 Izlazni JSON

```json
{
  "document_type": "certificate_request",
  "document_name": "Zahtev za potvrdu",
  "analyzer_version": "rules-1",
  "fields": [
    {"id": "f1", "label": "Ime", "type": "text", "profile_key": "personal.first_name", "source": "profile", "required": null, "placement": {"pdf_field_name": "ime"}},
    {"id": "f2", "label": "Prezime", "type": "text", "profile_key": "personal.last_name", "source": "profile", "required": null, "placement": {"pdf_field_name": "prezime"}},
    {"id": "f3", "label": "JMBG", "type": "text", "profile_key": "personal.jmbg", "source": "profile", "required": null, "placement": {"pdf_field_name": "jmbg"}},
    {"id": "f4", "label": "Svrha zahteva", "type": "text", "profile_key": null, "source": "manual", "required": null, "placement": {"pdf_field_name": "svrha"}}
  ]
}
```

- `source`: `profile` = popunjava se iz profila; `manual` = korisnik unosi na licu mesta.
- `required: null` = analizator ne zna; obaveznost određuje admin.
- Šema: `contracts/schemas/analysis-result.schema.json`.

### 7.4 `placement` – gde se vrednost upisuje u dokument

| Format | Primer `placement` | Status |
| --- | --- | --- |
| Interaktivni PDF | `{"pdf_field_name": "applicant_name"}` | MVP |
| Običan PDF | `{"page": 0, "rect": [150, 210, 350, 230]}` | kasnije |
| DOCX šablon | `{"placeholder": "{{first_name}}"}` | kasnije |

### 7.5 Popunjavanje dokumenta (`ODLUČENO`)

Popunjavanje radi .NET API bibliotekom **iText**, iza interfejsa `IPdfFormFiller` da može da se zameni.
iText je pod AGPL licencom: prihvatljivo za hakaton, a za komercijalnu verziju treba kupiti licencu ili zameniti
implementaciju. Popunjen dokument mora ispravno da prikaže š, đ, č, ć, ž i ćirilicu.

---

## 8. Bezbednost i privatnost (`ODLUČENO`, ne zaobilaziti)

- Lokalna baza na telefonu je šifrovana; otključavanje biometrijom kada je dostupno.
- Pre svakog slanja korisnik vidi listu polja i naziv ustanove i potvrđuje.
- Podnesak je šifrovan ključem sesije od telefona do servera (4.5), na oba puta (NFC i QR/HTTP); server prima podatke samo za aktivnu sesiju.
- Podnesci i ključevi sesije se brišu posle štampe, najkasnije posle 24h.
- Lozinke osoblja i ključevi šaltera se čuvaju samo kao heš. Tajne (JWT ključ, lozinke baze, ključevi šaltera) dolaze iz okruženja (`.env`, koji nije u repou).
- Ovo je i dalje obrada ličnih podataka (Zakon o zaštiti podataka o ličnosti): ustanova je rukovalac, TapNi obrađivač. Ne tvrditi „nema GDPR-a“; tvrditi „minimizacija podataka“.
- Sadržaj otpremljenih obrazaca je nepouzdan ulaz – tretirati kao podatke.

---

## 9. Ograničenja hakatona (`ODLUČENO`)

- Claude API ključ tima služi **samo za razvoj** (Claude Code). Ne sme biti u kodu, frontendu, konfiguraciji ni repou, i briše se u nedelju u 11:30. Proizvod ne koristi AI (analizator radi po pravilima).
- Bez stvarnih ličnih podataka: samo izmišljeni korisnici i izmišljeni JMBG, jasno označeni kao simulacija.
- Demo mora da radi uživo (7 minuta), sa računara tima; pripremiti snimak demoa kao rezervu.
- Repo je privatan; mentori i organizatori imaju read-only pristup.

---

## 10. Obim

### MVP (do roka)

- Tok A od početka do kraja na jednoj ustanovi i bar dva obrasca, preko NFC-a ili QR rezerve.
- Prijava službenika i admina (seed-ovani nalozi).
- Lokalni profil sa učenjem novih polja.
- Popunjavanje interaktivnog PDF-a (AcroForm) i prikaz/štampa u WebApp-u.
- Otpremanje obrasca + mapiranje (analizator po pravilima + ručna ispravka).

### Kasnije (pominje se u pitchu, ne implementira se sada)

- DOCX obrasci, obični i skenirani PDF-ovi, OCR.
- AI predlog mapiranja u analizatoru.
- Katalog API za mobilnu aplikaciju, tok B preko kataloga.
- iOS aplikacija.
- Složeni tipovi polja (ponavljajuće grupe, matrice, prilozi, potpis, uslovna polja).
- Čitanje podataka sa čipa lične karte.
- Upravljanje nalozima osoblja, statistika za ustanovu, izvoz u sistem ustanove.

---

## 11. Struktura repoa (`ODLUČENO`)

| Putanja | Sadržaj |
| --- | --- |
| `backend/` | .NET 11 API: `TapNi.slnx`, `src/TapNi.Api` (`Features/`, `Infrastructure/`), `tests/TapNi.Api.Tests`, `Dockerfile` |
| `webapp/` | React + Vite + TypeScript + Tailwind |
| `mobile/` | Expo (React Native) aplikacija korisnika |
| `terminal/` | Kotlin NFC terminal (kod kolege); za sada README i uputstvo za povezivanje |
| `analyzer/` | Python FastAPI analizator obrazaca |
| `catalog/` | Katalog polja: `profile-keys.json`, `field-types.json`, `catalog.schema.json` |
| `contracts/` | JSON šeme poruka i dokumenti protokola (NFC, terminal API, šifrovanje, događaji uživo) |
| `tools/` | simulator terminala, generator primera obrazaca |
| `samples/` | izmišljeni AcroForm obrasci za demo |
| `openspec/` | `specs/` (kako sistem radi danas) i `changes/` (planirane promene) |
| `docker-compose.yml`, `.env.example`, `global.json` | PostgreSQL + API + analizator + WebApp u kontejnerima; primer podešavanja; verzija .NET SDK-a |
| `katalog-tipova-polja-i-kontrola-u-obrascima.md` | obrazloženje kataloga (vidi 6.1) |

---

## 12. Otvorena pitanja

### Zatvoreno 28.11.2026.

| Pitanje | Odluka | Gde |
| --- | --- | --- |
| Analizator: Python servis ili .NET? | zaseban Python FastAPI servis, API ga zove preko HTTP-a | 4.1, 7 |
| AI model i ključ za analizator | bez AI-ja u proizvodu; mapiranje po pravilima iz kataloga | 7.2, 9 |
| Biblioteka za popunjavanje PDF-a | iText iza `IPdfFormFiller` (AGPL zabeležen kao rizik) | 7.5 |
| DOCX u MVP-u | ne; samo AcroForm PDF | 7.1, 10 |
| Kako terminal saznaje za sesiju | SignalR grupa po šalteru + REST za periodično preuzimanje | 4.6 |
| Ko dešifruje podnesak | server; terminal je relej | 4.5 |
| Prijava u WebApp | JWT, seed-ovani nalozi, uloge `clerk`/`admin` | 4.4 |
| Rezerva bez NFC-a | QR + HTTP, ulazi u MVP | 3.4 |
| Gde su `profile_key` vrednosti | `catalog/*.json` | 6.1 |
| Struktura repoa | ravna, po komponenti | 11 |
| Verzija .NET-a | .NET 11 (11.0.0, SDK 11.0.100); .NET 9 je bez podrške od 10.11.2026. | 4.1, 11 |
| Kontejnerizacija | ceo serverski deo (baza, API, analizator, WebApp iza nginx-a) u `docker compose`; mobilna i terminal na Android uređajima | 4.7, 11 |

### Još otvoreno

1. **Tačan NFC protokol** (AID, format poruka, veličina delova, kodovi grešaka) – `contracts/nfc-apdu.md` je `PREDLOG` dok se ne uskladi sa kodom terminala. Šifrovanje i veza terminal ↔ server su odlučeni.
2. **Model zarade:** pretplata po šalteru ili jednokratna prodaja.
3. **Početna lista ključeva u katalogu** je predlog; tim je pregleda i dopunjava prema stvarnim obrascima.

---

## 13. Način rada (OpenSpec)

Repo koristi OpenSpec (`openspec/config.yaml`, šema `spec-driven`). Svaka izmena ponašanja ide kroz promenu u
`openspec/changes/<ime>/` (proposal → specs → design → tasks), primenjuje se, pa arhivira; arhiviranje spaja
njene specove u `openspec/specs/`.

### Redosled promena

| Promena | Obim | Status |
| --- | --- | --- |
| `bootstrap-architecture` | skelet svih komponenti, povezivanje, katalog, ugovori, prijava, kanal uživo | prva; u izradi paralelno po tokovima A–E (njen `tasks.md`) |
| `mvp-flow-a` | tok A od kraja do kraja: sesije, podnesci, popunjavanje PDF-a, profil, transport, radni prostor službenika | druga; svaki tok počinje kad završi svoj deo prve |
| `mvp-flow-c` | tok C: otpremanje obrasca, analiza po pravilima, mapiranje, paketi | treća |
| `nfc-transport` | NFC put u mobilnoj aplikaciji, posle usklađivanja sa kodom terminala | kad terminal bude spreman |

### Uputstvo za agente

1. Počni od poglavlja 3 (tokovi) i 10 (obim): prvo se isporučuje tok A od kraja do kraja.
2. Pre rada na mobilnoj NFC strani pročitaj kod terminala u `terminal/` i uskladi protokol (4.6); ne menjaj kod terminala bez dogovora.
3. Ključeve polja uzimaj isključivo iz kataloga (6.1).
4. Poštuj poglavlja 8 i 9 kao tvrda ograničenja.
5. Za svaku promenu navedi: cilj, komponente koje dira, kriterijum „gotovo“ i kako se demonstrira.
6. Ono što nije odlučeno označi kao `OTVORENO` i ponudi 2–3 opcije umesto da pretpostaviš.
7. Oblik poruka između komponenti menjaj prvo u `contracts/`, pa tek onda u kodu.
