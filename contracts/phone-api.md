# API za aplikaciju korisnika i pravila verifikacije

Ugovor između servera i aplikacije korisnika (`android/user-app/`). Aplikacija sa servera samo **čita javnu
listu polja procesa**; svoj odgovor ne šalje serveru, nego ga predaje terminalu preko NFC-a (`nfc-apdu.md`).

Status: oblik je zaključan, ruta radi (`mvp-flow-a` 3.1). Oblik se menja prvo ovde, pa u kodu.

## QR kod procesa

Stalan kod, isti za sve korisnike, odštampan na šalteru ili objavljen na sajtu ustanove. Tekst
(`schemas/qr-payload.schema.json`, primer `examples/qr-payload.txt`):

```text
tapni://process?v=1&u=<server_url>&p=<process_id>
```

| Parametar | Značenje |
| --- | --- |
| `v` | verzija, `1` |
| `u` | osnovna adresa API-ja kakvu vidi telefon (URL-kodirana, bez kose crte na kraju), npr. `http://192.168.1.20:8080` |
| `p` | identifikator procesa (UUID) |

- Aplikacija odbija tekst koji ne počinje sa `tapni://process`, ima drugu verziju ili mu nedostaje parametar.
- Kod ne nosi ništa tajno ni lično; može se slobodno umnožavati.
- Isti tekst može biti na NFC tagu kao NDEF URI zapis (`TAPNI_SPEC.md` 3.4, opciono).
- WebApp pravi QR iz `qr_text` koji dobija od servera (`staff-api.md`); adresa u njemu je `PUBLIC_API_URL` servera.

## Ruta

| Metod | Ruta | Ko | Svrha |
| --- | --- | --- | --- |
| `GET` | `/api/public/processes/{process_id}` | javno, bez prijave | polja procesa |

Već postoje i ne traže prijavu: `GET /health` i `GET /api/catalog`.

### `GET /api/public/processes/{process_id}`

`200` sa poljima procesa (`schemas/process-fields.schema.json`, primer `examples/process-fields.json`):
ustanova, naziv procesa i lista polja. Svako polje ima ključ, tip, oznaku, obaveznost i, za izborna polja, opcije
(`schemas/field-descriptor.schema.json`).

| HTTP | `code` | Kada |
| --- | --- | --- |
| `404` | `process_not_found` | proces ne postoji ili je obrisan |
| `429` | `rate_limited` | previše zahteva sa iste adrese (podrazumevano 60 u minutu, `PublicApi:ProcessRequestsPerMinute`); `Retry-After: 60` |

Lista polja je unija potvrđenih mapiranja svih obrazaca procesa: svaki ključ se javlja jednom, a polje je
obavezno ako je obavezno u bar jednom obrascu. Polja označena kao `ignored` ili `auto` u mapiranju se ne javljaju
(`auto` popunjava server, npr. današnjim datumom).

Aplikacija sačuva preuzeta polja uz pripremljen odgovor, da ih prikaže i bez mreže.

## Odgovor korisnika

Kad korisnik potvrdi, aplikacija sastavi odgovor (`schemas/submission.schema.json`, primer
`examples/submission.json`):

```json
{
  "v": 1,
  "submission_id": "0193f2a5-2c10-7b4d-8e53-6f7081920314",
  "process_id": "0193f2a4-8a00-7c10-9e00-112233445566",
  "values": {
    "personal.first_name": "Đorđe",
    "personal.date_of_birth": "2002-05-15",
    "custom.fpn.studijski_program": "softversko_inzenjerstvo",
    "custom.fpn.saglasnost_obrada": true
  }
}
```

- `submission_id` je nov UUID za svaki potvrđen odgovor. Ako korisnik posle odbijanja ispravi podatke, aplikacija
  pravi **nov** identifikator.
- U `values` ulaze samo polja koja proces traži i za koja postoji vrednost. Neobavezno polje bez vrednosti se
  **izostavlja**; prazan tekst i `null` nisu dozvoljeni.
- Oblik vrednosti po tipu: `text`, `textarea`, `email`, `tel`, `select`, `radio` → tekst; `date` → `YYYY-MM-DD`;
  `number` → broj; `boolean` → `true`/`false`; `multiselect` → niz tekstova (`value` opcija).
- Odgovor se predaje terminalu kao UTF-8 JSON tekst, najviše 65.536 bajtova.

## Pravila verifikacije

Server ih primenjuje kad terminal preda odgovor (`terminal-api.md`); **aplikacija primenjuje ista pravila pre
potvrde**, da odbijanje na šalteru bude izuzetak.

| Pravilo | Razlog u odbijanju (`reason`) |
| --- | --- |
| svaki ključ u `values` je među poljima procesa | `not_requested` |
| svako obavezno polje procesa ima vrednost | `required` |
| vrednost je u obliku tipa polja (tabela iznad) | `type` |
| vrednost poštuje pravilo iz kataloga za taj ključ, ili iz opisa polja (`validation`) za prilagođena polja: `pattern`, `min_length`, `max_length`, `min`, `max` | `format` |
| za `select`, `radio` i `multiselect` vrednost je među ponuđenim opcijama | `option` |
| `email` sadrži `@` i domen; `date` je postojeći datum | `format` |

Odbijanje ima kod `invalid_submission` i listu `fields` sa ključem i razlogom, **bez vrednosti**. Server od
odbijenog odgovora ne čuva vrednosti. Vrednosti polja se ne upisuju u logove ni u događaje kanala uživo.

## Provera bez telefona

```bash
curl -s http://localhost:8080/api/public/processes/$PROCESS_ID
```
