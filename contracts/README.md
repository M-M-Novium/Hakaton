# Ugovori između komponenti

Ovde je zapisan oblik svake poruke koja prelazi granicu između dve komponente. Pravilo: **oblik se menja prvo
ovde, pa u kodu**, u istom PR-u ili u PR-u koji prethodi kodu.

## Put podataka

```text
QR kod procesa ──skeniranje──► aplikacija korisnika ──HTTP GET──► API        (polja procesa)
aplikacija korisnika ──NFC──► terminal ──HTTP POST──► API ──SignalR──► WebApp (odgovor korisnika)
WebApp ◄──HTTP──► API ──HTTP──► analizator                                    (obrasci i procesi)
API ──HTTP POST /fill──► analizator ──PDF──► API ──HTTP──► WebApp              (popunjen dokument)
```

## Šta je čije

| Fajl | Između koga | Ko ga koristi |
| --- | --- | --- |
| `staff-api.md` | WebApp ↔ API (podnesci, obrasci, procesi) | WebApp, backend |
| `phone-api.md` | aplikacija korisnika ↔ API (polja procesa); QR kod; oblik odgovora i pravila verifikacije | aplikacija korisnika, backend, WebApp |
| `terminal-api.md` | terminal → API (predaja odgovora) | terminal, simulator, backend |
| `realtime-events.md` | API → WebApp (SignalR) | WebApp, backend |
| `nfc-apdu.md` | terminal ↔ telefon (NFC) | terminal, aplikacija korisnika |
| `analyzer-api.md` | API → analizator (zdravlje, analiza, popunjavanje PDF-a) | backend, analizator |
| `schemas/*.schema.json` | oblik JSON poruka (JSON Schema 2020-12) | svi |
| `examples/` | po jedan ili više primera za svaku šemu | testovi svih komponenti |

## Šeme

| Šema | Poruka | Gde putuje |
| --- | --- | --- |
| `qr-payload` | sadržaj QR koda procesa, raščlanjen | WebApp (štampa) → telefon |
| `field-descriptor` | jedno polje koje proces traži | unutar `process-fields` |
| `process-fields` | ustanova, naziv procesa i lista polja | API → aplikacija korisnika |
| `submission` | odgovor korisnika: potvrđene vrednosti | aplikacija korisnika → terminal → API |
| `submission-receipt` | potvrda prijema | API → terminal |
| `problem` | greška (`application/problem+json`) | API → svi klijenti |
| `analysis-result` | rezultat analize i potvrđeno mapiranje obrasca | analizator → API → WebApp; čuva se uz obrazac |
| `fill-request` | mapiranje i vrednosti jednog podneska za popunjavanje obrasca | API → analizator (`POST /fill`) |

Opšta pravila za sve poruke: imena polja u `snake_case` obliku, vreme ISO 8601 u UTC-u, identifikatori UUID.
Ključevi polja dolaze iz `catalog/` ili imaju prefiks `custom.<ustanova>.`. Vrednosti polja korisnika nose samo
`submission`, odgovor `GET /api/submissions/{id}` i `fill-request` (API → analizator); nikad logovi, greške ni
događaji uživo.

U MVP-u odgovor korisnika putuje nešifrovan (`TAPNI_SPEC.md` 4.5).

Svaka šema ima `$id` oblika `urn:tapni:contracts:<ime>:v1`. Izmena koja nije unazad usklađena dobija novu verziju
(`v2`) i novu vrednost polja `v` u poruci.

## Provera

```bash
cd tools
npm install
npm run check
```

Proverava da je svaka šema ispravna, da svaki primer prolazi svoju šemu i pravila koja šema ne može da izrazi:
ključevi i tipovi postoje u katalogu, primer odgovora sadrži samo polja koja primer procesa traži i sva obavezna,
a tekst QR koda odgovara raščlanjenom obliku.

Primer se dodaje kao `examples/<ime-šeme>.json` ili `examples/<ime-šeme>.<varijanta>.json`.

## Kako se ugovor menja

1. Izmeni šemu ili dokument i primer; pokreni `npm run check`.
2. U istom PR-u ažuriraj `TAPNI_SPEC.md` ako se menja nešto što on opisuje, i OpenSpec promenu u kojoj se radi.
3. U opisu PR-a navedi koje uloge izmena pogađa, da ih njihovi vlasnici pregledaju.
4. Kod koji zavisi od izmene se spaja tek posle PR-a sa ugovorom.

Vlasnik foldera `contracts/` je uloga 5 (`openspec/changes/bootstrap-architecture/tasks.md`, „Uloge“); izmenu
može da predloži svako.

## Status

| Deo | Status |
| --- | --- |
| Šeme, `staff-api.md`, `phone-api.md`, `terminal-api.md`, `realtime-events.md` | oblik zaključan; rute i događaje isporučuje `mvp-flow-a` |
| `nfc-apdu.md` | `PREDLOG` dok se ne uskladi sa NFC kodom (otvorene tačke su u tom dokumentu) |
