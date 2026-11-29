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

Rute u nastavku isporučuje `mvp-flow-a` i sve rade. Dokumente pravi analizator (`analyzer-api.md`, `POST /fill`);
dok on ne isporuči popunjavanje, svaki dokument je `failed` (kod iz tabele ispod), a radnik ga pravi ponovo rutom
`retry`.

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
(`GET /api/templates`) vraća `{"templates": [...]}` bez polja `mapping`, najnoviji prvi. `process_count` broji
procese u kojima je obrazac.

- `GET /api/templates/{id}` → `200` sa obrascem; `404 template_not_found` za tuđ, nepostojeći ili obrisan obrazac
  (isto važi za sve rute sa `{id}`).
- `GET /api/templates/{id}/file` → `200`, `Content-Type: application/pdf`, `Content-Disposition: inline`; prazan
  obrazac, bez ličnih podataka.

### `POST /api/templates`

`multipart/form-data`: `file` (PDF, najviše 10 MB) i opciono `name` (inače naziv fajla bez `.pdf`). Server
prosleđuje PDF analizatoru (`analyzer-api.md`, `POST /analyze`), čuva ga i vraća `201` (`Location` je adresa
obrasca) sa obrascem u stanju `draft` i predlogom u `mapping`. Ako analiza ne uspe, ništa se ne čuva.

| HTTP | `code` | Kada |
| --- | --- | --- |
| `400` | `invalid_request` | telo nije `multipart/form-data` ili nema deo `file` |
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

Server nazive polja i veličine stranica čita iz sačuvanog PDF-a, ne od klijenta. `analyzer_version` u
sačuvanom mapiranju je verzija analizatora koja je dala predlog. Izmena potvrđenog obrasca odmah menja polja svih
procesa u kojima je.

Ekran mapiranja prikazuje izvor `auto` kao „Današnji datum“ za tip `date`. Oznake u PDF pregledu koriste
postojeće koordinate `placement.segments` i `options[].rect` na stranici `placement.page`.

| HTTP | `code` | Kada |
| --- | --- | --- |
| `200` | – | obrazac je `confirmed`; telo je obrazac |
| `400` | `invalid_request` | telo nije `{name, mapping}`, naziv je prazan ili duži od 200 znakova, ili koren mapiranja nije u obliku šeme |
| `422` | `invalid_mapping` | neko polje ne ispunjava pravila; `errors: [{field_id, reason, message}]`, po jedan razlog za sporno polje |
| `422` | `unreadable_file` | sačuvan PDF ne može da se pročita |
| `409` | `field_conflict` | posle izmene bi isti ključ u nekom procesu imao dva tipa; `keys` i `processes: [{id, name}]` |

`field_id` je `id` polja (ili `#<redni broj>` kad polje nema `id`); `message` je isti razlog rečima za radnika.

| `reason` | Kada |
| --- | --- |
| `invalid_field` | polje nema `id` (do 50 znakova) ili ima svojstvo kog nema u šemi |
| `duplicate_id` | dva polja imaju isti `id` |
| `label_missing` | nema oznake ili je duža od 200 znakova |
| `invalid_source` | `source` nije `profile`, `manual`, `ignored` ili `auto` |
| `unsupported_type` | tip nije MVP tip iz kataloga (za `profile` i `manual`) |
| `invalid_auto` | `auto` polje nije `date` sa `auto_value: "current_date"`, ili drugo polje ima `auto_value` |
| `unknown_profile_key` | `profile_key` ne postoji u katalogu |
| `type_mismatch` | tip `profile` polja nije tip njegovog ključa u katalogu |
| `profile_key_not_allowed` | polje koje nije `profile` ima `profile_key` |
| `field_slug_missing` | `manual` polje nema ispravan `field_slug` (`^[a-z][a-z0-9_]*$`) |
| `duplicate_field_slug` | dva `manual` polja imaju isti `field_slug` |
| `required_undetermined` | `profile` ili `manual` polje nema `required` `true`/`false` |
| `options_missing` | `manual` polje izbora nema opcije, ili opcija nema `value`/`label`, ili se `value` ponavlja |
| `options_not_allowed` | polje koje nije izbor ima opcije |
| `invalid_placement` | `placement` nije `{pdf_field_name}` ni `{page, rect, segments?}`, ili pravougaonik nije `[x0, y0, x1, y1]` sa x0 < x1, y0 < y1 |
| `pdf_field_missing` | u PDF-u nema AcroForm polja sa tim nazivom |
| `duplicate_pdf_field` | dva polja mapiranja upisuju u isto polje PDF-a |
| `placement_outside_page` | stranica ne postoji ili je `rect`, deo ili mesto opcije van nje |

### `POST /api/templates/{id}/reanalyze`

Analizira sačuvan PDF ponovo; predlog zamenjuje mapiranje i obrazac je ponovo `draft` (`200` sa obrascem). Greške
su iste kao kod otpremanja, a pri grešci se ništa ne menja. `409 template_in_use` (sa `processes`) ako je obrazac
u nekom procesu: nacrt ne sme da ostane u procesu, pa ga radnik prvo uklanja odande.

### `DELETE /api/templates/{id}`

`204`. `409 template_in_use` (sa listom `processes: [{id, name}]`) ako bi brisanjem neki proces ostao bez obrazaca;
iz procesa koji imaju i druge obrasce se uklanja (ostali obrasci zadržavaju redosled). Dokumenti podnesaka koji već
čekaju na šalteru ostaju.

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
- Lista vraća `{"processes": [...]}`, po nazivu.
- `404 process_not_found` za tuđ, nepostojeći ili obrisan proces.

### `POST /api/processes` i `PUT /api/processes/{id}`

Telo: `{"name": "Upis na master", "template_ids": ["…", "…"]}`; redosled u nizu je redosled obrazaca. `POST` vraća
`201` (`Location` je adresa procesa), `PUT` `200`; telo je proces sa `fields`. Izmena ne menja `qr_text`.

Provere idu redom iz tabele; vraća se prva koja ne prođe.

| HTTP | `code` | Kada |
| --- | --- | --- |
| `400` | `invalid_request` | naziv je prazan ili duži od 200 znakova, ili `template_ids` nije niz različitih UUID-ova (najviše 50) |
| `422` | `process_needs_template` | `template_ids` je prazan |
| `404` | `template_not_found` | neki obrazac ne postoji, obrisan je ili pripada drugoj ustanovi (`template_ids`) |
| `422` | `template_not_confirmed` | neki obrazac je u stanju `draft` (`template_ids`) |
| `409` | `field_conflict` | isti ključ je u dva obrasca različitog tipa (lista `keys`) |
| `409` | `process_name_taken` | ustanova već ima proces sa tim nazivom |

### `DELETE /api/processes/{id}`

`204`. Obrasci ostaju. Podnesci tog procesa koji čekaju na šalteru ostaju dok se ne odštampaju ili odbace; QR kod
obrisanog procesa posle toga daje `404 process_not_found`.

## Kodovi grešaka zajednički za sve rute

| HTTP | `code` | Kada |
| --- | --- | --- |
| `401` | `invalid_credentials` | pogrešno korisničko ime ili lozinka (ista poruka za oba slučaja) |
| `401` | – | nema tokena ili je istekao |
| `404` | `…_not_found` | stavka ne postoji ili pripada drugoj ustanovi ili šalteru |
