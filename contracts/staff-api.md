# API za šalterskog radnika (WebApp)

Ugovor između servera i WebApp-a. Postoji jedna uloga osoblja (`clerk`). Oblik se menja prvo ovde, pa u kodu.

Opšta pravila (`TAPNI_SPEC.md` 4.3, 4.4):

- JSON koristi imena polja u `snake_case` obliku; vremena su ISO 8601 u UTC-u; identifikatori su UUID.
- Greške su `application/problem+json` (`schemas/problem.schema.json`); klijent odlučuje po polju `code`.
- Zaštićene rute traže `Authorization: Bearer <access_token>`; bez tokena ili sa isteklim tokenom `401`.
- Radnik vidi podneske samo svog šaltera, a obrasce i procese samo svoje ustanove. Tuđe stavke se ponašaju kao nepostojeće (`404`).

## Rute koje već rade

| Metod | Ruta | Ko | Svrha |
| --- | --- | --- | --- |
| `GET` | `/health` | javno | stanje API-ja, baze i analizatora |
| `GET` | `/api/catalog` | javno | katalog polja: `{version, field_types, groups, profile_keys}` |
| `POST` | `/api/auth/login` | javno | `{username, password}` → `{access_token, token_type, expires_at, user}`; `401 invalid_credentials` |
| `GET` | `/api/auth/me` | radnik | `{id, username, display_name, role, institution: {id, slug, name}, desk: {id, name}}` |
| `POST` | `/api/realtime/ping` | radnik | probni signal (`realtime-events.md`) |
| `GET` | `/api/form-analysis/status` | radnik | `{available, version, catalog_keys}` |
| `POST` | `/api/form-analysis/analyze` | radnik | multipart `file`; predlog mapiranja praznog PDF obrasca |

`POST /api/form-analysis/analyze` vraća [rezultat analize](schemas/analysis-result.schema.json).
Backend opciono poredi neprepoznate oznake sa katalogom preko embedding endpointa podešenog promenljivama
`SemanticMatching__Url`, `SemanticMatching__Model` i opcionim `SemanticMatching__ApiKey`.
Predlog za polje bez ponuđenih opcija prolazi kada je sličnost iznad 0,80, razlika od drugog kandidata
najmanje 0,05 i tip polja odgovara.
Bez pouzdanog predloga ili dostupnog modela polje ostaje za ručni unos.

Rute u nastavku isporučuje `mvp-flow-a`; do tada vraćaju `501 not_implemented`. Rute podnesaka rade. Dokumente
pravi analizator (`analyzer-api.md`, `POST /fill`); dok on ne isporuči popunjavanje, svaki dokument je `failed`
(kod iz tabele ispod), a radnik ga pravi ponovo rutom `retry`.

## Podnesci (tok A)

| Metod | Ruta | Svrha |
| --- | --- | --- |
| `GET` | `/api/submissions` | lista podnesaka šaltera na čekanju |
| `GET` | `/api/submissions/{id}` | podaci i dokumenti jednog podneska |
| `GET` | `/api/submissions/{id}/documents/{template_id}` | popunjen PDF |
| `POST` | `/api/submissions/{id}/documents/{template_id}/retry` | ponovno pravljenje neuspelog dokumenta |
| `POST` | `/api/submissions/{id}/printed` | označavanje kao odštampano i trajno brisanje |
| `DELETE` | `/api/submissions/{id}` | odbacivanje (odbijen ili neželjen podnesak) i trajno brisanje |

### `GET /api/submissions`

Podnesci šaltera koji čekaju radnika, najstariji prvi. Prazna lista je `{"submissions": []}`.

```json
{
  "submissions": [
    {
      "submission_id": "0193f2a5-2c10-7b4d-8e53-6f7081920314",
      "desk_id": "0193f2a4-6a00-7c55-8a10-1b2c3d4e5f60",
      "status": "received",
      "process": { "id": "0193f2a4-8a00-7c10-9e00-112233445566", "name": "Upis na master" },
      "received_at": "2026-11-29T09:02:41.118Z",
      "document_count": 2,
      "failed_document_count": 0
    }
  ]
}
```

Stavka ima isti oblik kao događaj `SubmissionReceived`. Lista ne nosi vrednosti polja.

### `GET /api/submissions/{id}`

Prihvaćen podnesak (`status: "received"`):

```json
{
  "submission_id": "0193f2a5-2c10-7b4d-8e53-6f7081920314",
  "status": "received",
  "process": { "id": "0193f2a4-8a00-7c10-9e00-112233445566", "name": "Upis na master" },
  "received_at": "2026-11-29T09:02:41.118Z",
  "delete_after": "2026-11-30T09:02:41.118Z",
  "values": [
    { "key": "personal.first_name", "label": "Ime", "type": "text", "value": "Đorđe" },
    { "key": "custom.fpn.studijski_program", "label": "Studijski program", "type": "select", "value": "softversko_inzenjerstvo", "display_value": "Softversko inženjerstvo" },
    { "key": "custom.fpn.saglasnost_obrada", "label": "Saglasan/saglasna sam sa obradom podataka u svrhu upisa", "type": "boolean", "value": true, "display_value": "Da" }
  ],
  "problems": [],
  "documents": [
    { "template_id": "0193f2a4-8b00-7d20-8f00-aabbccddeeff", "name": "Prijava za upis na master akademske studije", "status": "ready" },
    { "template_id": "0193f2a4-8b10-7d30-8f10-bbccddeeff00", "name": "Izjava uz upis", "status": "failed", "error_code": "field_missing_in_template" }
  ]
}
```

Odbijen podnesak (`status: "rejected"`) nema vrednosti ni dokumente, samo spisak spornih polja:

```json
{
  "submission_id": "0193f2a5-2c10-7b4d-8e53-6f7081920314",
  "status": "rejected",
  "process": { "id": "0193f2a4-8a00-7c10-9e00-112233445566", "name": "Upis na master" },
  "received_at": "2026-11-29T09:02:41.118Z",
  "delete_after": "2026-11-30T09:02:41.118Z",
  "values": [],
  "problems": [
    { "key": "personal.jmbg", "label": "JMBG", "reason": "format" },
    { "key": "contact.email", "label": "E-pošta", "reason": "required" }
  ],
  "documents": []
}
```

- `values` su u redosledu polja procesa i sadrže samo polja za koja je korisnik dao vrednost.
- `value` je u obliku iz odgovora; `display_value` postoji kad se prikaz razlikuje (opcije, da/ne, datum `dd.MM.yyyy.`).
- `problems[].reason` je `not_requested`, `required`, `type`, `format` ili `option` (`phone-api.md`).
- `documents[].status` je `ready` ili `failed`; `error_code` postoji samo uz `failed`.
- Ovo je jedini odgovor API-ja koji nosi vrednosti polja. WebApp ga drži samo u memoriji i briše pri završetku stranke i odjavi.

`404 submission_not_found` za tuđi, nepostojeći ili već obrisan podnesak.

### Dokumenti

- `GET /api/submissions/{id}/documents/{template_id}` → `200`, `Content-Type: application/pdf`,
  `Content-Disposition: inline; filename="<naziv>.pdf"`, `Cache-Control: no-store`. `404 document_not_found`;
  `409 document_failed` ako dokument nije napravljen.
- `POST .../retry` ponovo pravi dokument iz sačuvanog podneska; `200` sa stavkom `{template_id, name, status, error_code?}`.
  `404 document_not_found` ako podnesak nema taj dokument (odbijen podnesak nema dokumente).
- Dokument se pravi pri prijemu, po jedan za svaki potvrđen obrazac procesa, redom kao u procesu. Neuspeh jednog
  dokumenta ne poništava prijem.

| `error_code` | Kada |
| --- | --- |
| `analyzer_unavailable` | analizator ne radi ili nije odgovorio na vreme |
| `field_missing_in_template` | mapiranje upućuje na polje kog nema u PDF-u (ili `rect` van stranice) |
| `unreadable_file` | sačuvan obrazac analizator ne može da otvori |
| `fill_failed` | svaka druga greška pri popunjavanju |

### Završetak

- `POST /api/submissions/{id}/printed` → `204`. Podaci, JSON i popunjeni dokumenti se trajno brišu. `409 not_printable`
  ako je podnesak odbijen.
- `DELETE /api/submissions/{id}` → `204`. Isto brisanje, bez štampe (odbijen podnesak ili stranka je odustala).
- Posle oba poziva sve rute tog podneska vraćaju `404 submission_not_found`, a WebApp šaltera dobija `SubmissionRemoved`.

## Obrasci (tok C)

Obrazac je PDF sa AcroForm poljima i njegovo mapiranje. Stanje je `draft` (otpremljen, mapiranje nije potvrđeno)
ili `confirmed`.

| Metod | Ruta | Svrha |
| --- | --- | --- |
| `GET` | `/api/templates` | lista obrazaca ustanove |
| `POST` | `/api/templates` | otpremanje PDF-a; server ga analizira i vraća predlog mapiranja |
| `GET` | `/api/templates/{id}` | obrazac sa mapiranjem |
| `GET` | `/api/templates/{id}/file` | originalni PDF (pregled pored mapiranja) |
| `PUT` | `/api/templates/{id}` | čuvanje naziva i **potvrđenog** mapiranja |
| `POST` | `/api/templates/{id}/reanalyze` | ponovna analiza (odbacuje nepotvrđene izmene) |
| `DELETE` | `/api/templates/{id}` | brisanje obrasca |

### Obrazac (oblik)

```json
{
  "id": "0193f2a4-8b00-7d20-8f00-aabbccddeeff",
  "name": "Prijava za upis na master akademske studije",
  "status": "draft",
  "analyzer_version": "rules-1",
  "created_at": "2026-11-28T21:00:00Z",
  "updated_at": "2026-11-28T21:00:00Z",
  "process_count": 0,
  "mapping": { "document_type": "…", "document_name": "…", "analyzer_version": "rules-1", "fields": [] }
}
```

`mapping` ima oblik `schemas/analysis-result.schema.json` (primer `examples/analysis-result.json`). Lista
(`GET /api/templates`) vraća `{"templates": [...]}` bez polja `mapping`.

### `POST /api/templates`

`multipart/form-data`: `file` (PDF, najviše 10 MB) i opciono `name` (inače naziv fajla). Server čuva PDF,
prosleđuje ga analizatoru i vraća `201` sa obrascem u stanju `draft` i predlogom u `mapping`.

| HTTP | `code` | Kada |
| --- | --- | --- |
| `400` | `unsupported_file` | fajl nije PDF |
| `400` | `file_too_large` | veći od 10 MB |
| `422` | `unreadable_file` | PDF je oštećen, zaštićen lozinkom ili u njemu nisu pronađena polja za popunjavanje |
| `503` | `analyzer_unavailable` | analizator ne radi; obrazac nije sačuvan |

### `PUT /api/templates/{id}`

Telo: `{"name": "…", "mapping": { … }}`. Server proverava potvrđeno mapiranje i postavlja stanje `confirmed`:

- svako polje ima `source` `profile`, `manual`, `ignored` ili `auto`;
- `auto` polje je tipa `date` i ima `auto_value` `current_date` (server upisuje datum izrade dokumenta); ostala
  polja nemaju `auto_value`;
- `profile` polje ima `profile_key` koji postoji u katalogu i tip jednak tipu tog ključa;
- `manual` polje ima `field_slug` (jedinstven u obrascu) i tip podržan u MVP-u; za izborne tipove ima `options`;
- `required` je `true` ili `false` za sva polja osim `ignored` i `auto`;
- svaki `placement.pdf_field_name` postoji u PDF-u i ne ponavlja se; svaki `placement` `{page, rect}` (običan PDF)
  je unutar postojeće stranice, a `options[].rect` i `placement.segments` su unutar iste stranice.

`422 invalid_mapping` sa listom `errors: [{field_id, reason}]` ako nešto ne važi. Izmena potvrđenog obrasca
odmah menja polja svih procesa u kojima je.

### `DELETE /api/templates/{id}`

`204`. `409 template_in_use` (sa listom `processes: [{id, name}]`) ako bi brisanjem neki proces ostao bez obrazaca;
iz procesa koji imaju i druge obrasce se uklanja.

## Procesi (tok C)

Proces je naziv usluge i uređen skup potvrđenih obrazaca. Veza je više-prema-više; proces ima bar jedan obrazac.

| Metod | Ruta | Svrha |
| --- | --- | --- |
| `GET` | `/api/processes` | lista procesa ustanove |
| `POST` | `/api/processes` | nov proces |
| `GET` | `/api/processes/{id}` | proces sa obrascima, poljima i tekstom QR koda |
| `PUT` | `/api/processes/{id}` | izmena naziva i obrazaca |
| `DELETE` | `/api/processes/{id}` | brisanje procesa |

### Proces (oblik)

```json
{
  "id": "0193f2a4-8a00-7c10-9e00-112233445566",
  "name": "Upis na master",
  "templates": [
    { "id": "0193f2a4-8b00-7d20-8f00-aabbccddeeff", "name": "Prijava za upis na master akademske studije" },
    { "id": "0193f2a4-8b10-7d30-8f10-bbccddeeff00", "name": "Izjava uz upis" }
  ],
  "field_count": 10,
  "qr_text": "tapni://process?v=1&u=http%3A%2F%2F192.168.1.20%3A8080&p=0193f2a4-8a00-7c10-9e00-112233445566",
  "created_at": "2026-11-28T21:10:00Z",
  "updated_at": "2026-11-28T21:10:00Z"
}
```

- `templates` su u redosledu u kom se dokumenti prikazuju i štampaju.
- `qr_text` je tekst stalnog QR koda (`phone-api.md`); WebApp od njega crta kod za prikaz i štampu.
- `GET /api/processes/{id}` dodatno vraća `fields` u obliku `schemas/field-descriptor.schema.json`, iste kao javna ruta.
- Lista vraća `{"processes": [...]}`.

### `POST /api/processes` i `PUT /api/processes/{id}`

Telo: `{"name": "Upis na master", "template_ids": ["…", "…"]}`; redosled u nizu je redosled obrazaca.

| HTTP | `code` | Kada |
| --- | --- | --- |
| `400` | `invalid_request` | naziv je prazan ili `template_ids` nije niz UUID-ova |
| `422` | `process_needs_template` | `template_ids` je prazan |
| `422` | `template_not_confirmed` | neki obrazac je u stanju `draft` |
| `404` | `template_not_found` | neki obrazac ne postoji ili pripada drugoj ustanovi |
| `409` | `field_conflict` | isti ključ je u dva obrasca različitog tipa (lista `keys`) |

### `DELETE /api/processes/{id}`

`204`. Obrasci ostaju. Podnesci tog procesa koji čekaju na šalteru ostaju dok se ne odštampaju ili odbace; QR kod
obrisanog procesa posle toga daje `404 process_not_found`.

## Kodovi grešaka zajednički za sve rute

| HTTP | `code` | Kada |
| --- | --- | --- |
| `401` | `invalid_credentials` | pogrešno korisničko ime ili lozinka (ista poruka za oba slučaja) |
| `401` | – | nema tokena ili je istekao |
| `404` | `…_not_found` | stavka ne postoji ili pripada drugoj ustanovi ili šalteru |
| `501` | `not_implemented` | mogućnost još nije isporučena |
