# Proposal

## Why

Posle promene `bootstrap-architecture` postoje svi projekti i spojevi, ali nijedan korak proizvoda ne radi. Ova
promena isporučuje ceo MVP iz `TAPNI_SPEC.md` 2.0: korisnik skenira stalan QR kod procesa, pripremi odgovor,
prisloni telefon na terminal, a radnik dobije popunjene dokumente; i radnik sam održava obrasce i procese.

Ime promene je zadržano iz ranijeg plana; sada pokriva tokove A, B i C.

**Preduslov:** za svaku ulogu su gotovi njeni taskovi iz `bootstrap-architecture` (tamošnji `tasks.md`, „Uloge“).
Ne čeka se arhiviranje te promene. Ugovori u `contracts/` su već zaključani, pa uloge rade paralelno.

## What Changes

- **Obrasci:** radnik otprema PDF sa poljima; analizator izvuče polja i po pravilima predloži standardne ključeve; radnik ispravi i potvrdi mapiranje, koje se čuva uz PDF. Puni CRUD.
- **Procesi:** radnik pravi procese od potvrđenih obrazaca (više-prema-više, bar jedan obrazac). Proces ima listu polja, javno dostupnu, i stalan QR kod koji WebApp prikazuje za štampu. Puni CRUD.
- **Demo podaci:** procesi „Prijava teme završnog rada“, „Odbrana završnog rada“ i „Upis u školsku 2026/2027. godinu“ (po jedan obrazac iz `samples/`) postoje posle pokretanja, sa potvrđenim mapiranjima.
- **Aplikacija korisnika:** profil po ključevima iz kataloga u šifrovanoj bazi, otključavanje biometrijom, skeniranje QR koda procesa, preuzimanje polja, popunjavanje iz profila i dopuna, potvrda, lista pripremljenih odgovora (priprema unapred), predaja terminalu, istorija.
- **Predaja:** terminal jednim prislanjanjem pročita odgovor sa telefona (NFC) i pošalje ga serveru jednim HTTP zahtevom uz ključ šaltera; čuva ga samo dok server ne odgovori.
- **Server:** verifikuje odgovor prema poljima procesa; ispravan popuni u PDF-ove procesa (latinica sa dijakriticima i ćirilica) i javi WebApp-u šaltera; od odbijenog čuva samo spisak spornih polja. Prijem je idempotentan po identifikatoru sa telefona.
- **Radni prostor radnika:** lista podnesaka šaltera uživo, pregled podataka i dokumenata, štampa, „Odštampano“ ili odbacivanje; tada se podaci, JSON i dokumenti brišu, a najkasnije posle 24h.
- **Alati:** simulator terminala predaje odgovor bez telefona; skripta proverava ceo tok od kraja do kraja.
- Rute `Templates`, `Processes`, `Submissions`, ruta terminala za predaju i javna ruta polja procesa prestaju da vraćaju „nije implementirano“.

Van obima (`TAPNI_SPEC.md` 10): šifrovanje u prenosu i HTTPS, slanje bez NFC-a, ishod verifikacije na telefonu,
stalan NFC tag procesa (osim ako ostane vremena), DOCX i obični PDF-ovi, AI predlog mapiranja, složeni tipovi polja, iOS.

## Capabilities

### New Capabilities

- `form-templates`: otpremanje obrasca, pregled i potvrda mapiranja, održavanje obrazaca.
- `field-extraction`: izvlačenje polja iz PDF obrasca i predlog standardnih ključeva po pravilima.
- `processes`: održavanje procesa, polja procesa, javni pristup poljima i stalan QR kod.
- `submissions`: prijem od terminala, verifikacija, lista šaltera, pristup, brisanje.
- `document-filling`: pravljenje popunjenih dokumenata iz podneska i mapiranja.
- `mobile-profile`: profil korisnika na telefonu, učenje novih polja, otključavanje, istorija predaja.
- `fill-and-consent`: skeniranje procesa, popunjavanje, izričita potvrda i pripremljeni odgovori.
- `data-transfer`: predaja odgovora terminalu preko NFC-a i prosleđivanje serveru.
- `clerk-workspace`: radni prostor radnika u WebApp-u: lista uživo, pregled, štampa, završetak.

### Modified Capabilities

Nema. Mogućnosti iz `bootstrap-architecture` se ne menjaju na nivou zahteva; novi događaji kanala uživo su
propisani u `submissions`.

## Impact

- **Backend:** slice-ovi `Templates`, `Processes`, `Submissions`, `Terminal` i javna ruta; pravljenje dokumenata (API šalje podatke analizatoru i čuva vraćen PDF); pozadinsko čišćenje; seed demo obrazaca i procesa. Šema baze je već pripremljena u `bootstrap-architecture` (task 4.12).
- **Analizator:** stvarno izvlačenje AcroForm polja i pravila mapiranja prema sinonimima iz kataloga; popunjavanje PDF-a (`POST /fill`, odluka tima 29.11.2026.).
- **WebApp:** stranica Šalter postaje radni prostor; stranice Obrasci i Procesi dobijaju otpremanje, ekran mapiranja, CRUD i QR kod.
- **Android:** aplikacija korisnika dobija ceo tok; NFC modul dobija čitanje bez prethodnog zahteva; terminal dobija prosleđivanje serveru.
- **Ugovori:** već napisani u `contracts/`; izmene idu po pravilu „prvo ugovor“.
- **Alati:** simulator terminala šalje odgovore; skripta za proveru celog toka.
- **Privatnost:** prvi put lični podaci (izmišljeni) prolaze kroz terminal i server, nešifrovani (`TAPNI_SPEC.md` 4.5); važe pravila iz poglavlja 8, uključujući zabranu upisa vrednosti u logove.
- **Tim:** taskovi su grupisani po ulogama; svaka uloga ima dve grupe.
