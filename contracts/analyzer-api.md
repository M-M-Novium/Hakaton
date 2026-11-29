# API analizatora obrazaca (API → analizator)

Ugovor između .NET API-ja i Python servisa `analyzer/`. Analizator poziva **samo API**, preko interne mreže
Compose-a (`http://analyzer:8000`); port na računaru je vezan za `127.0.0.1`. Oblik se menja prvo ovde, pa u
kodu obe strane.

Analizator radi dve stvari:

- **analiza:** iz praznog obrasca predlaže mapiranje polja (`POST /analyze`);
- **popunjavanje:** od praznog obrasca, potvrđenog mapiranja i vrednosti jednog podneska pravi PDF za štampu
  (`POST /fill`). Tim je 29.11.2026. odlučio da popunjavanje radi analizator (PyMuPDF), a ne .NET API.

## Rute

| Metod | Ruta | Ko zove | Svrha | Stanje |
| --- | --- | --- | --- | --- |
| `GET` | `/health` | API (`GET /health`, `GET /api/form-analysis/status`) | verzija pravila i broj ključeva kataloga | radi |
| `POST` | `/analyze` | API (`POST /api/templates`, `reanalyze`) | predlog mapiranja praznog obrasca | radi |
| `POST` | `/fill` | API (prijem podneska, `retry` dokumenta) | popunjen PDF jednog obrasca za jedan podnesak | radi |

### `GET /health`

`200` sa `{"status": "healthy", "version": "rules-5", "catalog_keys": 29}`. Svaki drugi odgovor ili prekid veze
API tumači kao „analizator nije dostupan“.

### `POST /analyze`

`multipart/form-data` sa poljem `file` (PDF, najviše 10 MB). `200` sa rezultatom prema
`schemas/analysis-result.schema.json`. Greške i pravila izvlačenja opisuje `analyzer/README.md`.

API čeka najviše `Analyzer:AnalyzeTimeoutSeconds` (podrazumevano 30 s). Kodove `unsupported_file`,
`file_too_large` i `unreadable_file` (4xx) prenosi radniku istim kodom; sve ostalo (nema odgovora, istekao rok,
greška servera, telo koje nije rezultat sa `fields`) radnik vidi kao `503 analyzer_unavailable`, a obrazac se ne čuva.

### `POST /fill`

`multipart/form-data` sa dva dela:

| Deo | `Content-Type` | Sadržaj |
| --- | --- | --- |
| `file` | `application/pdf` | originalni prazan obrazac, tačno onaj koji je analiziran i potvrđen |
| `request` | `application/json` | zahtev prema `schemas/fill-request.schema.json` (primer `examples/fill-request.json`) |

```json
{
  "v": 1,
  "document_name": "Prijava za upis na master akademske studije",
  "mapping": { "…": "potvrđeno mapiranje obrasca, schemas/analysis-result.schema.json" },
  "values": [
    { "field_id": "f1", "value": "Đorđe", "text": "Đorđe" },
    { "field_id": "f4", "value": "2002-05-15", "text": "15.05.2002." },
    { "field_id": "f5", "value": "softversko_inzenjerstvo", "text": "Softversko inženjerstvo" },
    { "field_id": "f8", "value": "2026-11-29", "text": "29.11.2026." }
  ]
}
```

- `values` vezuje vrednost za **polje mapiranja** (`field_id` = `fields[].id`), pa analizatoru ne trebaju ključevi
  profila, katalog ni oznaka ustanove.
- `value` je vrednost u obliku iz odgovora korisnika (`phone-api.md`): tekst, broj, `true`/`false`, datum
  `YYYY-MM-DD`, `value` opcije ili niz `value`-a za višestruki izbor. Koristi se za potvrdna i izborna AcroForm
  polja, za oznaku izabrane opcije u `options[].rect` i za podelu datuma po `placement.segments` (dan, mesec, godina).
- `text` je ono što se piše kao tekst: datum `dd.MM.yyyy.`, „Da“/„Ne“, oznaka opcije, oznake višestrukog izbora
  razdvojene zarezom, broj sa decimalnim zarezom. Pravi ga API, isto kao `display_value` koji vidi radnik.
- Polje `auto` (`auto_value: current_date`) API šalje kao i ostala: `value` je datum izrade dokumenta
  (`YYYY-MM-DD`, vreme Srbije), a `text` isti datum u obliku `dd.MM.yyyy.`.
- Polja `ignored` i polja bez vrednosti (neobavezno polje koje korisnik nije popunio) **nisu** u `values` i
  ostaju prazna u dokumentu.

**Uspeh** je `200`, `Content-Type: application/pdf`, telo je popunjen PDF:

- poravnat (flatten): vrednosti su deo stranice i ne menjaju se klikom;
- font ugrađen u dokument (samo upotrebljena slova), ispravno prikazuje š, đ, č, ć, ž i ćirilicu (`TAPNI_SPEC.md`
  7.5): Times New Roman ako je instaliran, inače Liberation Serif (iste mere slova, slobodna licenca);
- upisuje se samo tekst i oznake izbora, bez okvira i pozadine; AcroForm polja se uklanjaju zajedno sa svojim
  okvirom;
- AcroForm polje: tekst u pravougaonik polja iz `placement.pdf_field_name`, a potvrdno i radio polje dobija „X“;
  običan PDF: tekst u `placement.rect` (smanjen da stane, `textarea` i predugačak tekst u više redova), deo po
  deo u `placement.segments` (datum: dan, mesec, godina; kvadratići: po jedan znak, a ako znakova ima više nego
  kvadratića, ceo tekst u `rect`);
- izbor: prazan kvadratić izabrane opcije dobija „X“, a opcija koja je odštampana reč ili slovo („ДА“/„НЕ“,
  „М“/„Ж“, šifra sa liste) se zaokružuje; potvrdno polje bez opcija dobija „X“ samo za „da“.

**Greške** su `application/problem+json` sa poljem `code`. API ga upisuje uz dokument kao `error_code`
(`staff-api.md`, „Dokumenti“), pa ga WebApp prikazuje radniku:

| HTTP | `code` | Kada |
| --- | --- | --- |
| `400` | `invalid_request` | nema dela `file` ili `request`, ili `request` ne prolazi šemu |
| `422` | `unreadable_file` | obrazac je oštećen ili zaštićen lozinkom |
| `422` | `field_missing_in_template` | `placement.pdf_field_name` ne postoji u PDF-u ili je `rect` van stranice; telo nosi i `field_id` |
| `500` | `fill_failed` | bilo koja druga greška pri popunjavanju |

API sam dodaje `analyzer_unavailable` kad analizator ne odgovori (ugašen, prekid veze, istekao rok od
`Analyzer:FillTimeoutSeconds`, podrazumevano 20 s) ili još nema rutu `/fill` (`404`, `405`, `501`), a
`fill_failed` za odgovor koji nije ni PDF ni problem sa poznatim kodom.

### Pravila za `/fill` (lični podaci)

`/fill` je jedina ruta na kojoj analizator dobija podatke korisnika (`TAPNI_SPEC.md` 4.3, 8):

- vrednosti i popunjen PDF postoje samo u memoriji dok traje zahtev; ništa se ne upisuje na disk ni u bazu;
- telo zahteva, vrednosti i tekst iz dokumenta se ne upisuju u logove; log sme da nosi samo `document_name`,
  broj polja, trajanje i kod greške (i `field_id`);
- analizator i dalje ne zove spoljne servise.
