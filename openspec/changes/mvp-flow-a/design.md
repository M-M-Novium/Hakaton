# Design

## Context

Polazi se od stanja posle `bootstrap-architecture`: projekti, baza sa modelom iz `TAPNI_SPEC.md` 5.2, prijava
(jedna uloga), kanal uživo, katalog, ugovori i simulator terminala postoje; slice-ovi `Templates`, `Processes` i
`Submissions`, ruta terminala za predaju i javna ruta vraćaju 501. Motivacija je u `proposal.md`.

Ograničenja: rok je 29.11.2026. u 11:30; nema rezervnog puta bez NFC-a; NFC kod treba uskladiti sa čitanjem bez
prethodnog zahteva (`contracts/nfc-apdu.md`); važe tvrda pravila iz `TAPNI_SPEC.md` 4.3 i 8.

## Goals / Non-Goals

**Goals:**

- Ceo tok A radi sa dva telefona: QR kod → odgovor → terminal → server → WebApp → štampa → brisanje.
- Isti tok radi i bez telefona, uz simulator terminala, da backend i WebApp ne zavise od NFC-a u razvoju.
- Radnik može da doda nov obrazac i proces bez programera.
- Pet uloga radi paralelno prema `contracts/`, sa po dve grupe taskova.

**Non-Goals:**

- Šifrovanje u prenosu, HTTPS, slanje bez NFC-a, ishod verifikacije na telefonu.
- Obični i skenirani PDF-ovi, DOCX, AI mapiranje, složeni tipovi polja, iOS.
- Više uloga osoblja i upravljanje nalozima.

## Decisions

### 1. Ugovori su već zaključani

Oblik svih poruka je u `contracts/` (napisano u `bootstrap-architecture`, grupa 3):

| Poruka | Šema / dokument |
| --- | --- |
| tekst QR koda `tapni://process?v=1&u=<server>&p=<process_id>` | `schemas/qr-payload`, `phone-api.md` |
| polja procesa | `schemas/process-fields`, `schemas/field-descriptor` |
| odgovor korisnika `{v, submission_id, process_id, values}` | `schemas/submission` |
| potvrda i odbijanje | `schemas/submission-receipt`, `schemas/problem` |
| mapiranje obrasca | `schemas/analysis-result` |
| rute za radnika, telefon i terminal; događaji | `staff-api.md`, `phone-api.md`, `terminal-api.md`, `realtime-events.md` |
| NFC | `nfc-apdu.md` (`PREDLOG`) |

Ko naiđe na nešto što ugovor ne pokriva, prvo menja ugovor (PR ka ulozi 5), pa kod.

### 2. Polja procesa se računaju iz mapiranja, ne čuvaju

Lista polja procesa je unija potvrđenih mapiranja njegovih obrazaca, po ključu: `required` = logičko ILI;
`label`, `type` i `options` iz prvog obrasca (po redosledu u procesu) u kojem se polje javlja; polja sa izvorom
`ignored` se preskaču. Polje ručnog unosa dobija ključ `custom.<institution_slug>.<field_slug>`.

Računa se pri svakom čitanju (javna ruta, `GET /api/processes/{id}`, verifikacija). *Zašto:* procesi i obrasci
su mali, a tako izmena obrasca odmah važi u svim procesima i nema kopije koja može da zastari. *Alternativa:*
čuvati izračunatu listu uz proces – brže čitanje, ali traži osvežavanje pri svakoj izmeni obrasca.

Jedna funkcija (`ProcessFields.Compute`) je u slice-u `Processes` (uloga 2), a koristi je i slice `Submissions`
(uloga 1) za verifikaciju. Sukob tipova za isti ključ se otkriva pri čuvanju procesa (`field_conflict`) i pri
potvrdi obrasca koji je već u procesu.

### 3. Verifikacija je jedna funkcija nad poljima procesa

`SubmissionValidator.Validate(fields, values)` vraća listu `{key, reason}` prema tabeli pravila u
`contracts/phone-api.md`. Pravila formata za standardne ključeve dolaze iz kataloga, a za prilagođena polja iz
opisa polja. Ista pravila implementira aplikacija korisnika (Kotlin), pa obe strane imaju test nad istim
primerima iz `contracts/examples/`.

### 4. Prijem: red podneska nastaje jednom

`POST /api/terminal/submissions` (uloga 1), redom:

1. Provera oblika tela prema šemi; inače `400 invalid_request`.
2. Proces postoji i pripada ustanovi šaltera; inače `404 process_not_found`.
3. `INSERT` reda sa primarnim ključem `submission_id` (iz odgovora). Ako red već postoji: stanje `received` ili
   `rejected` → isti odgovor kao prvi put (`duplicate: true` odnosno isto odbijanje); stanje `closed` →
   `409 submission_closed`. Jedinstveni ključ rešava i dva istovremena zahteva bez zaključavanja u aplikaciji.
4. Verifikacija. Neuspeh: red ostaje sa stanjem `rejected`, **bez vrednosti**, samo sa spornim poljima;
   `422 invalid_submission`.
5. Uspeh: red dobija vrednosti i stanje `received`; prave se dokumenti (odluka 6); `200` sa potvrdom.
6. U oba slučaja događaj `SubmissionReceived` ide u grupu šaltera.

Pri štampi ili odbacivanju red se ne briše ceo: brišu se vrednosti, sporna polja i dokumenti, a ostaje prazan
zapis sa stanjem `closed` do `delete_after`, da ponovljen zahtev terminala ne vrati podatke u sistem. Prazan
zapis ne sadrži ništa lično (identifikator, šalter, proces, vremena).

### 5. Čuvanje i brisanje

Vrednosti (`jsonb`) i dokumenti (`bytea`) žive u bazi do „Odštampano“, odbacivanja ili `delete_after`
(prijem + 24h). Pozadinski servis na 10 minuta briše sve čemu je rok prošao i šalje `SubmissionRemoved`.
Logovanje: na rutama podneska se ne loguje telo zahteva; poruke verifikacije nose samo ključeve polja.

### 6. Popunjavanje PDF-a

Odluka tima 29.11.2026.: dokument pravi **analizator** (uloga 2, PyMuPDF), rutom `POST /fill`
(`contracts/analyzer-api.md`). API (uloga 1) za svaki potvrđen obrazac procesa šalje prazan obrazac, potvrđeno
mapiranje i vrednosti vezane za `field_id` polja mapiranja, a vraćeni PDF čuva uz podnesak. U API-ju je to
`AnalyzerPdfFormFiller` iza `IPdfFormFiller`. *Zašto analizator:* on već čita raspored običnog PDF-a (`rect`,
`segments`, `options[].rect`) i istom bibliotekom upisuje tekst na ta mesta. *Cena:* analizator dobija lične
podatke, ali samo za trajanje zahteva, bez čuvanja i logovanja (`TAPNI_SPEC.md` 4.3).

Analizator popunjava fontom ugrađenim u dokument i poravnava formu (flatten). Font je Times New Roman ako je
instaliran, inače Liberation Serif: iste mere slova, latinica sa dijakriticima i ćirilica, slobodna licenca (Times
New Roman ima licencu Microsoft-a, pa ne ide u Docker sliku). *Zašto flatten:* izgled ne zavisi od pregledača ni od
fontova na računaru radnika. I AcroForm polja se popunjavaju iscrtavanjem teksta u pravougaonik polja, a polje se
zatim uklanja: tako nema okvira ni pozadine polja, a ćirilica ne zavisi od izgleda polja u PDF-u. Na stranicu ide
samo tekst; izbor je „X“ u praznom kvadratiću, a krug oko opcije koja je odštampana reč ili slovo („ДА“, „М“), jer
bi „X“ preko slova sakrio opciju.

Oblik vrednosti pravi API: uz `value` iz odgovora šalje i `text` za ispis – datum `dd.MM.yyyy.`, „Da“/„Ne“, oznaka
opcije, oznake višestrukog izbora razdvojene zarezom – isti kao `display_value` koji vidi radnik. Polje `auto`
(`current_date`) dobija datum izrade dokumenta. Polja bez vrednosti i polja `ignored` se ne šalju i ostaju prazna.

Popunjavanje se radi u istom zahtevu kao prijem: PDF-ovi su mali, a radnik dobija dokument odmah. Neuspeh jednog
dokumenta se beleži po dokumentu (`failed` + kod greške) i ne poništava prijem; radnik može da ga ponovi.

Test izgleda: popuniti, pa izdvojiti tekst iz rezultata i uporediti (latinica, ćirilica, datum).

### 7. Analizator: izvlačenje i pravila

Uloga 2, u `analyzer/`:

- **Izvlačenje (AcroForm):** PyMuPDF čita vidžete (`/T` naziv, `/TU` opis, tip, opcije, stanja radio dugmića) i
  položaj polja, i tekst levo od polja ili iznad, kad opisa nema; pypdf samo potvrđuje da je fajl čitljiv. Tip: `Tx` → `text`
  (višeredno → `textarea`), `Btn` potvrdno → `boolean`, `Btn` radio grupa → `radio`, `Ch` → `select`
  (višestruki izbor → `multiselect`).
- **Normalizacija teksta:** mala slova, ćirilica → latinica, uklanjanje dijakritika (`đ` → `dj`), interpunkcije i
  viška razmaka. Ista normalizacija se primenjuje na sinonime iz kataloga pri učitavanju.
- **Poklapanje:** tačno poklapanje normalizovane oznake ili naziva polja sa sinonimom; zatim poklapanje po
  celim rečima uz najduži sinonim. Bez nejasnog (fuzzy) poređenja: lažan predlog je gori od praznog.
- **Druga osoba:** ako oznaka sadrži reč iz liste (otac, majka, roditelj, staratelj, supružnik, zastupnik,
  punomoćnik…), ključevi podnosioca se ne predlažu, osim onih koji su baš za tu osobu (`personal.parent_name`).
- **Ne traži se od korisnika:** oznaka sadrži potpis, pečat, „popunjava služba“, broj predmeta, datum prijema → `ignored`.
- **Dva polja za isti ključ:** ključ dobija tačno poklapanje, inače prvo po redosledu; ostala postaju ručni unos.

- **Običan PDF (bez AcroForm-a):** primeri obrazaca ustanova (`docs/`) nemaju AcroForm polja, pa analizator čita
  raspored stranice PyMuPDF-om: fraze teksta, nacrtane linije i ćelije. Mesta za upis su linije `____` i nacrtane
  linije (oznaka: natpis ispod, tekst levo, tekst iznad ili naslov pitanja), kvadratići (crtani ili `|__|__|`),
  prazne ćelije tabela (oznaka: ćelija levo ili zaglavlje), okviri (`textarea`), liste „tekst ...... šifra“
  (`radio`, uz „више одговора“ `multiselect`), ćelije i redovi „ДА / НЕ“ (`radio`) i tabele iz kojih se bira
  zaokruživanjem (`multiselect`, opcije su redovi). Mesto upisa je `{page, rect}` (PDF tačke, početak gore levo),
  a izborna polja nose i `options[].rect` (gde se opcija označava). Deo ispod naslova za službu, stranica koju
  popunjava službeno lice su `ignored`, osim polja koja dobiju ključ iz kataloga (lični podaci podnosioca dolaze
  iz profila i kad papir popunjava službenik); linije za potpis su uvek `ignored`. Ne vraćaju se: linije bez oznake, ivice okvira,
  podvučen tekst i numerisane tabele praznih redova (tip `array`). Server popunjava takav obrazac iscrtavanjem
  teksta u pravougaonik (zadatak 2.5).
- **Datum popunjavanja:** datum bez opisa („У Нишу, ____ године“, „Датум“) je `source: auto` sa
  `auto_value: current_date`: ne traži se od korisnika, a server upisuje datum izrade dokumenta. Datum u delovima
  (`__.__.____`) je jedno polje sa `placement.segments` (dan, mesec, godina); kvadratići imaju po jedan deo za
  svaki znak, da se cifre JMBG-a upisuju svaka u svoj kvadratić.
- **Padeži:** poređenje po rečima skida padežni nastavak („broj mobilnog telefona“ sadrži „mobilni telefon“);
  tačno poklapanje ostaje bez toga.

Verzija analizatora (`rules-N`) se povećava pri svakoj izmeni pravila. Pravila su podaci (liste reči u jednom
fajlu), pokriveni tabelarnim testovima iz scenarija spec-a `field-extraction`.

### 8. Obrasci: nacrt pa potvrda

`POST /api/templates` čuva PDF i predlog u stanju `draft`; `PUT` sa potvrđenim mapiranjem prelazi u `confirmed`.
*Zašto se nacrt čuva odmah:* radnik može da prekine i nastavi, a PDF se ne otprema dvaput. Server pri potvrdi
proverava pravila iz `contracts/staff-api.md` i da svako `pdf_field_name` postoji u sačuvanom PDF-u (nazive
polja čita iText-om, ne veruje klijentu).

Demo obrasci: `DbSeeder` (`DemoFormsSeeder`) čita `samples/demo-processes.json` i za svaki obrazac
`samples/<ime>.pdf` i `samples/<ime>.mapping.json` (predlog analizatora koji je tim potvrdio), pa pravi tri procesa sa
po jednim obrascem. Obrasci su stvarni prazni PDF-ovi (odluka tima 29.11.2026., umesto izmišljenih). Seed je
idempotentan po nazivu i ne vraća obrazac ili proces koji je radnik obrisao.

### 9. WebApp

- **Šalter:** lista se učitava sa `GET /api/submissions` pri otvaranju i posle svakog povratka veze; događaji
  `SubmissionReceived`/`SubmissionRemoved` je samo osvežavaju. Tako propušten događaj ne ostavlja listu zastarelom.
- **Dokument:** preuzima se uz token kao `Blob` i prikazuje u `<iframe>` preko `URL.createObjectURL`; štampa poziva
  `print()` tog okvira. Podaci podneska žive samo u memoriji (TanStack Query bez perzistencije);
  `URL.revokeObjectURL` i čišćenje keša pri završetku stranke i odjavi.
- **Mapiranje:** levo PDF (`GET /api/templates/{id}/file` u okviru), desno tabela polja sa izborom ključa iz
  kataloga (`GET /api/catalog`), tipa, obaveznosti i izvora. Greške potvrde se prikazuju uz polje.
- **Procesi:** izbor potvrđenih obrazaca uz redosled; QR kod crta `qrcode.react` iz `qr_text`; stranica za
  štampu QR koda sa nazivom procesa i ustanove.
- Poruke za kodove grešaka su u jednoj tabeli (kod → tekst na srpskom).

### 10. Aplikacija korisnika

```
user-app/src/main/java/.../
  profile/     čitanje i pisanje profila po ključu, provera prema katalogu, demo profil
  process/     parsiranje QR teksta, preuzimanje polja (OkHttp), čuvanje polja uz odgovor
  fill/        stanje popunjavanja, FieldInput po tipu, provera (ista pravila kao server), ekran potvrde
  prepared/    pripremljeni odgovori (Room), izbor za predaju, istorija
  nfc/         veza sa HCE servisom: postavi spreman odgovor, povuci, reaguj na potvrdu terminala
  security/    ključ baze (Keystore), BiometricPrompt
```

- Kontrole po tipu su jedna komponenta `FieldInput`, koju koriste i Profil i popunjavanje.
- Nova polja se upisuju u profil kad korisnik potvrdi odgovor: nova bez pitanja, izmenjena postojeća uz pitanje.
- `submission_id` je `UUID.randomUUID()` pri svakoj potvrdi; izmena pripremljenog odgovora daje nov.
- Odgovor je terminalu dostupan samo dok je otvoren ekran „Prisloni telefon“: pri ulasku se upisuje u skladište
  HCE servisa, pri izlasku povlači. Na potvrdu terminala (`ACK_RESPONSE`) prelazi u istoriju.
- Otključavanje: `BiometricPrompt` sa dozvoljenim zaključavanjem ekrana pri otvaranju aplikacije; ako uređaj nema
  nikakvo zaključavanje, upozorenje i nastavak.
- Demo profil (samo debug varijanta) puni profil izmišljenim podacima uz oznaku „simulacija“.

### 11. NFC modul i terminal

Uloga 5, prema tačkama iz `contracts/nfc-apdu.md`:

- `nfc-core`: režim čitača „samo čitaj“ koji prihvata `requestId` iz `GET_STATUS` kad je stanje `2`; skladište HCE
  strane dobija operacije „postavi spreman odgovor“ i „povuci“.
- `terminal-app`: `GatewayWebSocketClient` se zamenjuje HTTP pozivom (OkHttp) `POST /api/terminal/submissions`;
  odgovor se šalje jednom dok je telefon prislonjen, a `ACK_RESPONSE` ide tek posle presude servera (prihvaćen ili
  odbijen); terminal ništa ne čuva i ne ponavlja, pa bez presude odgovor ostaje spreman na telefonu i korisnik
  prisloni ponovo; ekran prikazuje stanje (čeka, čita, šalje, predato, odbijeno, greška) bez sadržaja odgovora.

### 12. Simulator i provera bez telefona

`tools/terminal-sim`: komanda `submit-demo <process_id>` preuzme polja procesa javnom rutom, sastavi odgovor od
demo vrednosti (fajl sa izmišljenim profilom) i preda ga rutom terminala; opcija za namerno neispravan odgovor.
`tools/flow-smoke` vodi ceo tok preko API-ja: prijava → lista procesa → predaja → lista podnesaka → preuzimanje
PDF-a → provera teksta → „Odštampano“ → provera da je podnesak nestao.

## Risks / Trade-offs

- [NFC čitanje bez prethodnog zahteva ne proradi do roka] → server i WebApp su provereni simulatorom; demo se snima čim tok prvi put prođe na telefonima (`TAPNI_SPEC.md` 9).
- [Odgovor putuje nešifrovan] → svesna odluka za MVP (`TAPNI_SPEC.md` 4.5); terminal ga ne čuva posle odgovora servera, a mreža demoa je lokalna.
- [Otvoren podnesak i dokumenti u bazi do 24h] → kratak rok, brisanje posle štampe, baza nije izložena van računara.
- [Analizator ne prikaže dijakritike ili ćirilicu u poravnatom polju] → test izdvajanja teksta je prvi task popunjavanja (2.1); rezerva je iscrtavanje teksta preko pravougaonika polja istim fontom.
- [Analizator ne radi ili ne odgovori na `/fill`] → podnesak je ipak prihvaćen, dokument je `failed` sa `analyzer_unavailable`, a radnik ga pravi ponovo (`retry`) kad analizator proradi.
- [Analizator dobija lične podatke za popunjavanje] → samo u memoriji tokom zahteva, bez logovanja i čuvanja; poziva ga samo API kroz internu mrežu Compose-a (`contracts/analyzer-api.md`).
- [Pravila analizatora promaše na stvarnim obrascima] → radnik uvek ispravlja i potvrđuje; pravila su podaci i lako se dopunjuju; demo obrasci imaju seed-ovana mapiranja; testovi analizatora prolaze kroz sve primere iz `docs/`.
- [Običan PDF se popunjava iscrtavanjem preko pravougaonika] → tekst se smanjuje da stane u `rect`; izbor se označava znakom „X“ u praznom kvadratiću ili krugom oko odštampane opcije; radnik vidi dokument pre štampe.
- [Izmena obrasca posle pripreme odgovora] → server verifikuje prema trenutnim poljima; odgovor sa viškom ili manjkom polja se odbija, a korisnik ponovo skenira QR kod.
- [Uloge 1 i 2 rade u istom projektu] → podeljene su po slice-ovima; zajednička je samo funkcija polja procesa (odluka 2), sa dogovorenim potpisom pre početka.
- [Telefon i server nisu u istoj mreži na demou] → adresa u QR kodu je `PUBLIC_API_URL`; README navodi proveru veze pre demoa.
- [Javna ruta polja procesa bez prijave] → vraća samo javne podatke; ima ograničenje broja zahteva.

## Migration Plan

1. Svaka uloga završi svoje taskove u `bootstrap-architecture` (uloga 1 prvo 4.10–4.12).
2. Uloge 1 i 2 pre početka dogovore potpis `ProcessFields.Compute` (grupa 3, task 3.1 zavisi od toga).
3. Grupe 1–10 paralelno; grupa 11 zajedno.
4. Povratak: promena dodaje ponašanje na rute koje su vraćale 501; vraćanje je `git revert` odgovarajućeg PR-a.

## Open Questions

- Da li stalan NFC tag procesa (`TAPNI_SPEC.md` 3.4) ulazi u MVP – odlučuje se kad tok A prođe na telefonima; ne menja ništa u ovoj promeni osim jednog dodatnog načina čitanja istog teksta.
