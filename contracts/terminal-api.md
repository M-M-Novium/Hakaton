# API za NFC terminal

Ugovor između servera i aplikacije terminala (`android/terminal-app/`). Terminal pročita odgovor sa telefona
korisnika preko NFC-a (`nfc-apdu.md`) i pošalje ga serveru **jednim HTTP zahtevom**. Ne drži stalnu vezu sa
serverom i ništa od njega ne prima osim odgovora na svoje zahteve. Oblik se menja prvo ovde, pa u kodu.

## Adresa i identitet

- Adresa servera je podesiva (u demou `PUBLIC_API_URL`, npr. `http://192.168.1.20:8080`); terminal je čuva u podešavanjima.
- Terminal se predstavlja **ključem šaltera** u zaglavlju `X-Desk-Key` na svakom zahtevu. U demou je to
  `Seed__DeskKey` iz `.env`; server čuva samo njegov SHA-256 heš.
- Nepoznat ili izostavljen ključ: `401` sa telom `application/problem+json`.
- Server iz ključa zna šalter i ustanovu, pa terminal ne šalje nikakav identifikator šaltera.

## Rute

| Metod | Ruta | Stanje | Svrha |
| --- | --- | --- | --- |
| `GET` | `/api/terminal/me` | radi | provera ključa i identitet šaltera (pri pokretanju i u podešavanjima) |
| `POST` | `/api/terminal/submissions` | radi | predaja odgovora korisnika |

### `GET /api/terminal/me`

```json
{
  "desk": { "id": "0193f2a4-6a00-7c55-8a10-1b2c3d4e5f60", "name": "Šalter 1" },
  "institution": { "id": "0193f2a4-69f0-7a11-8c00-aa11bb22cc33", "slug": "fpn", "name": "Fakultet primenjenih nauka – simulacija" }
}
```

### `POST /api/terminal/submissions`

Telo je JSON koji je terminal pročitao sa telefona (`schemas/submission.schema.json`, primer
`examples/submission.json`), **neizmenjen**, sa `Content-Type: application/json`. Terminal ga ne tumači dalje od
provere da je JSON objekat, ne upisuje ga u logove i briše ga čim dobije odgovor servera.

**Uspeh** je `200` sa potvrdom prijema (`schemas/submission-receipt.schema.json`):

```json
{
  "status": "accepted",
  "submission_id": "0193f2a5-2c10-7b4d-8e53-6f7081920314",
  "received_at": "2026-11-29T09:02:41.118Z",
  "duplicate": false
}
```

Server je tada već verifikovao odgovor, napravio dokumente i javio WebApp-u šaltera. Terminal prikazuje „Predato“.

**Odbijanje** je `application/problem+json` (`schemas/problem.schema.json`); terminal odlučuje po polju `code`:

| HTTP | `code` | Kada | Šta prikazuje terminal |
| --- | --- | --- | --- |
| `400` | `invalid_request` | telo nije JSON ili ne odgovara šemi | „Podaci nisu čitljivi, pokušajte ponovo“ |
| `401` | – | ključ šaltera nije ispravan | „Terminal nije podešen“ |
| `404` | `process_not_found` | proces ne postoji ili ne pripada ustanovi ovog šaltera | „Ovaj proces se ne obrađuje na ovom šalteru“ |
| `409` | `submission_closed` | podnesak sa tim identifikatorom je već odštampan ili odbačen | „Već obrađeno“ |
| `422` | `invalid_submission` | verifikacija nije prošla (lista `fields`, bez vrednosti) | „Radnik će reći šta treba ispraviti“ |

Uz `invalid_submission` server je i WebApp-u šaltera javio koja polja nisu u redu, pa radnik to saopštava
stranci (`TAPNI_SPEC.md` 3.1). Terminal ne prikazuje spisak polja.

```json
{
  "title": "Odgovor nije ispravan",
  "status": 422,
  "code": "invalid_submission",
  "submission_id": "0193f2a5-2c10-7b4d-8e53-6f7081920314",
  "fields": [
    { "key": "personal.jmbg", "reason": "format" },
    { "key": "contact.email", "reason": "required" }
  ]
}
```

### Pravila

- **Ponovljeno slanje je bezbedno.** `submission_id` dodeljuje telefon; ako isti identifikator stigne ponovo,
  server vraća `200` sa `duplicate: true` i ne pravi drugi podnesak. To se dešava kad telefon ne dobije potvrdu
  prijema i korisnik ga prisloni ponovo.
- **Terminal ne ponavlja i ne čuva.** Šalje jednom, dok je telefon prislonjen, i telefonu potvrđuje prijem tek
  posle `200` ili odbijanja iz tabele iznad. Bez presude (mreža, istek roka od 10 s, `5xx`, `401`) prikaže grešku,
  ne potvrdi telefonu i zaboravi JSON; odgovor ostaje spreman na telefonu za novo prislanjanje.
- Ispravljen odgovor ima nov `submission_id`, pa je za server nov podnesak; prethodno odbijanje radnik odbacuje u WebApp-u.
- Šta server proverava (samo tražena polja, obavezna polja, oblik vrednosti, pravila formata, opcije) opisuje
  `phone-api.md`, odeljak „Pravila verifikacije“; aplikacija korisnika proverava isto pre potvrde.

## Redosled rada terminala

1. Pri pokretanju i posle izmene podešavanja: `GET /api/terminal/me`; prikaže naziv šaltera ili grešku.
2. Čeka prislanjanje. Kad telefon ima spreman odgovor, pročita ga (`nfc-apdu.md`) i proveri kontrolni zbir prenosa.
3. Dok je telefon prislonjen: `POST /api/terminal/submissions`, jednom; posle presude servera potvrdi telefonu.
4. Prikaže ishod i vraća se na čekanje.

## Provera bez Kotlin terminala

```bash
# ključ je Seed__DeskKey iz .env
curl -s -H "X-Desk-Key: $Seed__DeskKey" http://localhost:8080/api/terminal/me

# predaja primera odgovora; process_id u primeru treba zameniti stvarnim
curl -s -X POST -H "X-Desk-Key: $Seed__DeskKey" -H "Content-Type: application/json" \
  --data @contracts/examples/submission.json http://localhost:8080/api/terminal/submissions
```

Simulator terminala (`tools/terminal-sim`) radi isto uz odgovor sastavljen prema poljima izabranog procesa.

## Razlika u odnosu na trenutni kod

- **Kod terminala** na grani `feat/nfc-komunikacija-20261128` sa serverom priča sopstvenim WebSocket protokolom prema
  probnom Node serveru. Po ovom ugovoru to se zamenjuje jednim HTTP pozivom; šta se tačno menja navodi
  `nfc-apdu.md`, odeljak „Tačke za usklađivanje“.
- **Backend** više nema hub `/hubs/terminal` ni događaj `TerminalStatusChanged` (uklonjeni u task-u 4.11), a ključ
  šaltera važi samo na rutama `/api/terminal/*`.
