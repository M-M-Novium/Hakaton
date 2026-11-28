# Design

## Context

Polazi se od stanja posle `bootstrap-architecture`: projekti, baza sa svim entitetima iz `TAPNI_SPEC.md` 5.2,
prijava, kanal uživo sa dva huba, katalog, ugovori i simulator terminala postoje; slice-ovi `Sessions`,
`Packages` i `Submissions` vraćaju 501. Motivacija je u `proposal.md`.

Ograničenja: kod terminala i dalje nije usklađen, pa NFC razmena na telefonu ostaje za promenu `nfc-transport`;
tok C ne postoji, pa obrasci i mapiranja dolaze iz seed-a; važe tvrda pravila iz `TAPNI_SPEC.md` 4.3 i 8.

## Goals / Non-Goals

**Goals:**

- Ceo tok A radi sa stvarnim telefonom preko QR/HTTP puta i sa simulatorom preko puta terminala.
- Serverska strana za terminal je konačna, tako da kolega može da uskladi Kotlin kod bez izmena na serveru.
- Sve iznad transporta na telefonu (profil, popunjavanje, saglasnost, omotač) je nezavisno od načina prenosa.
- Taskovi po komponenti mogu da se rade paralelno čim su ugovori zaključani.

**Non-Goals:**

- NFC/APDU razmena u mobilnoj aplikaciji.
- Admin ekran za obrasce, analiza i mapiranje (tok C).
- Pripremljeni zahtevi (tok B), složeni tipovi polja, iOS.
- Šifrovanje podneska u bazi mimo zaštite same baze (vidi rizike).

## Decisions

### 1. Ugovori se zaključavaju prvi

Grupa 1 u taskovima dovodi `contracts/` u konačan oblik i tek onda kreću backend, WebApp i mobilna. Oblici:

```jsonc
// session-info (terminal i telefon dobijaju isto)
{ "v": 1, "session_id": "…", "institution": {"id": "fpn", "name": "…"}, "service_name": "Upis na master",
  "expires_at": "2026-11-29T09:05:00Z", "public_key": "<base64url, P-256 nekomprimovan, 65 B>",
  "fields": [ {"key": "personal.first_name", "type": "text", "label": "Ime", "required": true},
              {"key": "custom.fpn.studijski_program", "type": "select", "label": "Studijski program",
               "required": true, "options": ["…"]} ] }

// submission-payload (otvoreni tekst unutar omotača)
{ "v": 1, "session_id": "…", "values": {"personal.first_name": "Marko", "personal.date_of_birth": "2002-05-15"} }

// qr-payload (tekst QR koda)
tapni://session?u=<url servera>&s=<session_id>&t=<token>
```

Vrednosti u `values`: `text`/`textarea`/`email`/`tel`/`select`/`radio` → string; `number` → broj; `date` → `YYYY-MM-DD`;
`boolean` → true/false; `multiselect` → niz stringova.

### 2. Stanja sesije i jedna aktivna po šalteru

`waiting → received → printed`, `waiting → expired`. Prelazi se rade jednom SQL naredbom sa uslovom na
trenutno stanje (`UPDATE … WHERE status = 'waiting'`), pa dva istovremena omotača ne mogu oba da uspeju i nije
potrebno zaključavanje u aplikaciji. Jedna aktivna sesija po šalteru se obezbeđuje delimičnim jedinstvenim
indeksom (`desk_id` gde je `status = 'waiting'`); otvaranje nove prvo zatvara staru u istoj transakciji.

Istek: provera pri svakom pristupu sesiji (izvor istine je `expires_at`) plus pozadinski servis na 15 s koji
prevodi istekle u `expired`, briše im ključ i šalje obaveštenje. *Alternativa:* samo pozadinski servis – sesija bi
mogla da primi podnesak do 15 s posle roka.

### 3. Ključevi polja i lista polja paketa

Mapiranje obrasca je `analysis-result` (isti oblik koji će tok C čuvati). Lista polja paketa: unija mapiranih polja
po ključu; `required` = logičko ILI; `label`, `type` i `options` iz prvog obrasca u kojem se polje javlja. Polje bez
standardnog ključa dobija `custom.<institution_slug>.<field_slug>`, gde je `field_slug` zadat u mapiranju (ne izvodi
se iz oznake, da promena teksta oznake ne promeni ključ). Lista se računa pri otvaranju sesije i čuva u sesiji, da
kasnija izmena paketa ne promeni sesiju koja je u toku.

### 4. Seed demo obrazaca

`samples/` već sadrži dva AcroForm PDF-a; ova promena dodaje treći (izjava uz upis) i `samples/*.mapping.json`
uz svaki. `DbSeeder` ih učitava kao `form_templates` i pravi dva paketa. Seed je idempotentan po nazivu.

### 5. Kriptografija

Tačno po `contracts/crypto.md`. Server: `ECDiffieHellman` (nistP256), `HKDF.DeriveKey` (SHA-256), `AesGcm` – sve
iz .NET-a, bez dodatnih paketa. Telefon: `@noble/curves` (p256), `@noble/hashes` (hkdf, sha256), `@noble/ciphers`
(AES-GCM), slučajni bajtovi iz `expo-crypto`. *Zašto noble:* čist JavaScript, radi u Hermes-u bez nativnog modula i
bez WebCrypto-a kojeg React Native nema. *Alternativa:* nativni kripto modul – brži, ali novi rizik za build.

Obe strane imaju test koji prolazi objavljeni test vektor; to je provera usklađenosti bez pokretanja druge strane.

Privatni ključ sesije se čuva u redu sesije (PKCS#8). Briše se **odmah posle prihvaćenog podneska** (otvoreni
podnesak se tada već čuva, a ponovljen omotač se prepoznaje po hešu, bez dešifrovanja) i pri prelasku u `expired`.
Dok je sesija u stanju `waiting` ključ ostaje, da korisnik posle odbijenog podneska može da pošalje ispravljen.

### 6. Idempotentan prijem

Uz podnesak se čuva SHA-256 heš omotača. Omotač za sesiju u stanju `received`: isti heš → ista potvrda (200),
drugačiji → 409. Tako ponovni pokušaj sa telefona ili terminala ne pravi drugi podnesak i ne zbunjuje korisnika.

### 7. Rute

| Ruta | Ko | Svrha |
| --- | --- | --- |
| `GET /api/packages` | clerk | paketi ustanove |
| `POST /api/sessions` | clerk | otvaranje (telo: `package_id`) → sesija + QR tekst |
| `GET /api/sessions/current` | clerk | sesija šaltera koja čeka ili je primljena (za povratak u radni prostor) |
| `POST /api/sessions/{id}/cancel` | clerk | otkazivanje |
| `GET /api/terminal/session` | terminal | aktivna sesija šaltera (`session-info`) ili 204 |
| `POST /api/terminal/sessions/{id}/submission` | terminal | relej omotača |
| `GET /api/public/sessions/{id}?t=` | telefon | `session-info` uz token |
| `POST /api/public/sessions/{id}/submission?t=` | telefon | omotač uz token |
| `GET /api/submissions/{id}` | clerk | podaci + lista dokumenata |
| `GET /api/submissions/{id}/documents/{templateId}` | clerk | PDF |
| `POST /api/submissions/{id}/documents/{templateId}/retry` | clerk | ponovno pravljenje |
| `POST /api/submissions/{id}/printed` | clerk | označavanje i brisanje |

Javne rute imaju ograničenje broja zahteva po adresi i po sesiji. Token sesije je 32 slučajna bajta; u bazi je heš.
Odgovor na pogrešan token i na nepostojeću sesiju je isti (404).

Kodovi odbijanja podneska (isti na oba puta; telo je ProblemDetails sa poljem `code`): `session_expired`,
`session_used`, `unreadable`, `field_not_requested`, `invalid_fields` (uz listu ključeva).

Događaji kanala uživo: `SessionOpened` (terminal: ceo `session-info`), `SessionClosed` (terminal i WebApp:
`session_id`, razlog), `SubmissionReceived` (WebApp: `session_id`, `submission_id`, stanje dokumenata). Nijedan
ne nosi vrednosti polja.

### 8. Popunjavanje PDF-a

`ITextPdfFormFiller` iza `IPdfFormFiller`: otvara šablon, za svako mapirano polje postavlja vrednost fontom
ugrađenim u dokument, pa poravnava formu (flatten). Font: Noto Sans (OFL) u `backend/src/TapNi.Api/Assets/Fonts`,
pokriva latinicu sa dijakriticima i ćirilicu. *Zašto flatten:* izgled ne zavisi od pregledača ni od fontova na
računaru službenika. *Alternativa:* ostaviti polja i `NeedAppearances` – pregledači to tumače različito.

Popunjavanje se radi u istom zahtevu kao prijem, posle potvrde transakcije prijema: PDF-ovi su mali i tako
službenik dobija dokument odmah. Neuspeh jednog dokumenta se beleži po dokumentu i ne poništava prijem.

Test izgleda: popuniti, pa pypdf-om/iText-om izdvojiti tekst i uporediti (latinica, ćirilica, datum).

### 9. Čuvanje i brisanje podneska

`submissions.data` (JSON) i dokumenti (`bytea`) žive u bazi do `printed` ili `delete_after` (prijem + 24h).
Brisanje je stvarno brisanje reda, ne oznaka. Pozadinski servis čisti na 10 minuta. Logovanje: zabranjeno je
logovati telo zahteva na rutama podneska; poruke o proveri nose samo ključeve polja.

### 10. WebApp

Radni prostor je jedna stranica sa stanjima `idle → waiting → received`. Stanje dolazi sa servera
(`GET /api/sessions/current`) pri učitavanju i posle svakog povratka veze, a događaji kanala uživo ga samo
osvežavaju – tako propušten događaj ne ostavlja ekran u pogrešnom stanju. QR: biblioteka `qrcode.react`.
Dokument se preuzima uz token kao `Blob` i prikazuje u `<iframe>` preko `URL.createObjectURL`; štampa poziva
`print()` tog okvira. Podaci podneska žive samo u memoriji (TanStack Query bez perzistencije); `URL.revokeObjectURL`
i čišćenje keša pri završetku stranke i odjavi.

### 11. Mobilna aplikacija

```
src/profile/     čitanje/pisanje profila, provera prema katalogu, demo profil
src/session/     stanje jedne sesije u memoriji: polja, vrednosti, istek
src/crypto/      omotač (noble), test vektor
src/transport/   Transport.fetchSession(), Transport.submit(); HttpTransport stvaran, NfcTransport i dalje neisporučen
app/(tabs)/tap/  skeniranje → popunjavanje → saglasnost → slanje → ishod
```

Kontrole po tipu su jedna komponenta `FieldInput` koju koriste i Profil i popunjavanje. Vrednosti sesije žive u
memoriji; u profil se upisuju kad korisnik potvrdi obrazac (prelazak na saglasnost): nova polja bez pitanja,
izmenjena postojeća uz pitanje. Tako se nedovršen unos ne čuva, a potvrđen se ne gubi ako slanje ne uspe.

Otključavanje: `expo-local-authentication` pri otvaranju i pre slanja; ako uređaj nema nikakvo zaključavanje,
upozorenje i nastavak. Ponovni pokušaj slanja koristi isti omotač (isti heš), pa se oslanja na odluku 6.

### 12. Simulator i provera bez telefona

`tools/terminal-sim` dobija režim releja: na `SessionOpened` ispisuje sesiju; komandom `submit-demo` pravi omotač
od demo vrednosti (iste kripto funkcije kao u test vektoru) i prosleđuje ga rutom terminala. `tools/flow-a-smoke`
vodi ceo tok preko API-ja: prijava → otvaranje sesije → omotač → preuzimanje PDF-a → provera teksta → `printed` →
provera da je podnesak obrisan. To je provera spoja koju svako može da pokrene bez telefona.

## Risks / Trade-offs

- [Otvoren podnesak i dokumenti u bazi do 24h] → kratak rok, brisanje posle štampe, baza nije izložena van Docker mreže; šifrovanje na nivou kolone je zabeleženo kao poboljšanje posle hakatona.
- [iText ne prikaže dijakritike ili ćirilicu u poravnatom polju] → test izdvajanja teksta je prvi task popunjavanja; rezerva je iscrtavanje teksta preko pravougaonika polja istim fontom.
- [noble kriptografija spora na slabijem telefonu] → jedna ECDH operacija i mali podnesak; meri se u tasku, prag 500 ms.
- [QR kod sa adresom i tokenom može da se fotografiše] → token važi koliko i sesija, sesija prima jedan podnesak, a korisnik vidi naziv ustanove pre potvrde; podatke može da pročita samo server.
- [Telefon i server nisu u istoj mreži na demou] → adresa u QR kodu dolazi iz podešavanja servera; README navodi proveru veze pre demoa.
- [NFC ne stigne do roka] → QR put je potpun tok A; ruta terminala je proverena simulatorom i spremna.
- [Seed-ovana mapiranja se razlikuju od onoga što će tok C proizvesti] → koriste isti `analysis-result` oblik i istu šemu.

## Migration Plan

1. Zaključati ugovore (grupa 1) i objaviti timu.
2. Backend grupe redom 2 → 6; WebApp i mobilna paralelno prema ugovorima i simulatoru.
3. Nova EF migracija samo ako entiteti traže izmenu (heš omotača, lista polja u sesiji, stanje dokumenata).
4. Povratak: promena ne dira postojeće rute osim što `Sessions`/`Submissions`/`Packages` prestaju da vraćaju 501; vraćanje je `git revert` i brisanje nove migracije.

## Open Questions

- Da li terminal telefonu prosleđuje ceo `session-info` ili skraćen oblik zbog veličine preko NFC-a – rešava se u `nfc-transport`; server u oba slučaja daje ceo.
