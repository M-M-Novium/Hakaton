# Proposal

## Why

Tok A (`TAPNI_SPEC.md` 3.1) je glavni demo i srž proizvoda: službenik otvori sesiju, korisnik potvrdi podatke na
telefonu, službenik dobije popunjen dokument. Posle promene `bootstrap-architecture` postoje svi projekti i
spojevi, ali nijedan korak toka ne radi. Ova promena isporučuje ceo tok od kraja do kraja preko QR/HTTP puta, uz
serversku stranu spremnu za NFC terminal.

**Preduslov:** za svaku komponentu su gotovi njeni taskovi iz `bootstrap-architecture` (tok iz tamošnjeg `tasks.md`,
„Stanje i paralelni rad“), a grupa 1 ove promene (ugovori) je gotova pre ostalih grupa. Ne čeka se arhiviranje
cele promene `bootstrap-architecture`.

## What Changes

- Službenik bira paket obrazaca i otvara jednokratnu sesiju za svoj šalter; sesija ističe posle 5 minuta.
- Demo paket „Upis na master“ i obrazac „Zahtev za potvrdu o studiranju“ postoje posle pokretanja sistema, sa potvrđenim mapiranjem polja (tok C još ne postoji, pa su obrasci i mapiranja seed-ovani).
- Sesija se dostavlja terminalu šaltera (uživo i na zahtev) i dostupna je telefonu preko QR koda.
- Mobilna aplikacija: profil korisnika po ključevima iz kataloga, popunjavanje polja sesije iz profila, dopuna onoga što nedostaje, ekran saglasnosti, slanje, ishod i ponovni pokušaj.
- Podnesak putuje kao šifrovan omotač (`contracts/crypto.md`) od telefona do servera; server ga dešifruje, proverava i odbija sve što sesija nije tražila.
- Server popunjava AcroForm PDF-ove paketa (latinica sa dijakriticima i ćirilica) i uživo ih dostavlja WebApp-u.
- Službenik pregleda podatke i dokumente, štampa, i označava kao odštampano; podnesak i ključevi sesije se tada brišu, a najkasnije posle 24h.
- Rute za terminal (preuzimanje sesije, prosleđivanje omotača) rade i proveravaju se simulatorom terminala.
- Rute `Sessions` i `Submissions` prestaju da vraćaju „nije implementirano“.

Van obima: NFC razmena u mobilnoj aplikaciji (promena `nfc-transport`, posle usklađivanja sa kodom terminala);
otpremanje i mapiranje obrazaca (promena `mvp-flow-c`); tok B (pripremljeni zahtevi); složeni tipovi polja.

## Capabilities

### New Capabilities

- `form-packages`: paketi obrazaca jedne ustanove kako ih vidi službenik, i demo paketi dostupni posle pokretanja.
- `sessions`: životni ciklus sesije na šalteru, podaci o sesiji i njihova dostava terminalu i telefonu.
- `submissions`: prijem, provera, čuvanje i brisanje podnesaka na serveru.
- `document-filling`: pravljenje popunjenih dokumenata iz podnesaka i mapiranja.
- `mobile-profile`: profil korisnika na telefonu, učenje novih polja i istorija slanja.
- `fill-and-consent`: popunjavanje polja sesije na telefonu i izričita saglasnost pre slanja.
- `data-transfer`: šifrovan omotač i putevi kojima stiže do servera (QR/HTTP, relej preko terminala), ishod i ponovni pokušaj.
- `clerk-workspace`: radni prostor službenika u WebApp-u: otvaranje sesije, prijem uživo, pregled, štampa.

### Modified Capabilities

Nema. Mogućnosti iz `bootstrap-architecture` se ne menjaju na nivou zahteva; nove poruke kanala uživo su
propisane u `sessions` i `submissions`.

## Impact

- **Backend:** slice-ovi `Packages` (čitanje), `Sessions`, `Submissions`; nova infrastruktura za šifrovanje, popunjavanje PDF-a (iText + ugrađen font) i pozadinsko čišćenje; nova migracija ako oblik entiteta zatreba izmenu; seed demo obrazaca i paketa.
- **WebApp:** stranica Šalter postaje pun radni prostor (izbor paketa, QR, odbrojavanje, pregled, štampa).
- **Mobilna:** ekrani Profil, Tap (skeniranje, popunjavanje, saglasnost, ishod), Istorija; kriptografija na uređaju.
- **Ugovori:** `session-info`, `submission-payload`, `submission-envelope`, `qr-payload`, `terminal-api.md` i `realtime-events.md` dobijaju konačan oblik; menjaju se pre koda.
- **Alati:** simulator terminala prosleđuje omotače; skripta za proveru celog toka bez telefona.
- **Privatnost:** prvi put lični podaci (izmišljeni) prolaze kroz server; važe pravila iz `TAPNI_SPEC.md` 4.3 i 8, uključujući zabranu upisa ličnih podataka u logove.
- **Tim:** taskovi su grupisani po komponenti (backend, WebApp, mobilna, alati) da mogu da se rade paralelno posle zajedničke grupe o ugovorima.
