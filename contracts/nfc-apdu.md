# NFC protokol između terminala i telefona korisnika

Status: **`PREDLOG`** kako se TapNi tok oslanja na NFC protokol koji je kolega već implementirao. Sam APDU
protokol je `U IZRADI` i njegov izvor istine je kod, ne ovaj dokument.

| Šta | Gde |
| --- | --- |
| Postojeći kod (Kotlin) | grana `feat/nfc-komunikacija-20261128`, folder `nfc komunikacija/android/` |
| Opis protokola autora | isti folder: `PROTOCOL.md`, `ARCHITECTURE.md`, `INTEGRATION.md` |
| Stanje u `main` | kod još nije spojen; ovaj dokument je pisan prema commit-u `b7e5b93` |
| Ciljno mesto u repou | `android/nfc-core/` (protokol), `android/terminal-app/`, `android/user-app/` |

Ne menjati NFC kod bez dogovora sa autorom (`TAPNI_SPEC.md` 13). Ako se kod promeni, prvo se ažurira ovaj dokument.

## Uloge

- **Terminal je čitač** (Android Reader Mode, `IsoDep`).
- **Telefon korisnika emulira karticu** (Android HCE, `HostApduService`). Nikad ne započinje razmenu i pri
  prislanjanju mu ne treba mreža.
- HCE servis je podešen sa `requireDeviceUnlock="true"`: telefon mora biti otključan pri prislanjanju.
- iPhone ne može da emulira karticu, pa je aplikacija korisnika samo za Android.

## Jedno prislanjanje

Korisnik je odgovor pripremio i potvrdio pre dolaska na terminal (`TAPNI_SPEC.md` 3.1). Terminal ništa ne šalje
telefonu, samo čita:

```text
SELECT → GET_CAPABILITIES → GET_STATUS (2 = odgovor spreman) → GET_RESPONSE_INFO → READ_CHUNK × M → ACK_RESPONSE
```

| U postojećem kodu | U TapNi-ju |
| --- | --- |
| „Phone A“, Gateway | aplikacija terminala |
| „Phone B“, Client | aplikacija korisnika |
| `requestId` (UUID) | `submission_id` odgovora |
| response payload (JSON objekat, UTF-8) | odgovor korisnika (`schemas/submission.schema.json`) |
| `MAX_PAYLOAD` 65.536 bajtova | gornja granica veličine odgovora |
| request payload i komande `BEGIN_REQUEST`, `WRITE_CHUNK`, `COMMIT_REQUEST` | **ne koriste se** (polja procesa telefon dobija sa servera posle skeniranja QR koda) |

Terminal prenosi tačne UTF-8 bajtove JSON teksta i ne tumači ih. Sadržaj nije šifrovan (`TAPNI_SPEC.md` 4.5).

## APDU komande (iz koda, verzija protokola 1)

AID: `F0 01 02 03 04 05 06`, HCE kategorija `other`. Čitač šalje `00 A4 04 00 07 F0 01 02 03 04 05 06 00`;
uspeh vraća bajt verzije i `90 00`.

Sve ostale komande su kratki APDU: `CLA=80 | INS | P1=00 | P2=00 | Lc | podaci`, bez `Le`. Celi brojevi su
big-endian. Odgovor je `podaci | SW1 | SW2`.

| INS | Komanda | Podaci | Odgovor | U TapNi toku |
| --- | --- | --- | --- | --- |
| `10` | `GET_CAPABILITIES` | – | verzija U8, najveći deo U16, najveći sadržaj U32 | da |
| `11` | `GET_STATUS` | – | stanje U8 (`0` ništa, `1` zahtev sačuvan, `2` odgovor spreman), `requestId` (16 bajtova) | da; očekuje se `2` |
| `20` | `BEGIN_REQUEST` | metapodaci, 73 bajta | – | ne |
| `21` | `WRITE_CHUNK` | `transferId`, indeks U16, dužina U16, deo sadržaja | – | ne |
| `22` | `COMMIT_REQUEST` | `transferId` | – | ne |
| `30` | `GET_RESPONSE_INFO` | – | metapodaci, 73 bajta | da |
| `31` | `READ_CHUNK` | `transferId` (16), indeks U16 | deo sadržaja (do 200 bajtova) | da |
| `32` | `ACK_RESPONSE` | `requestId` (16), `transferId` (16) | –; telefon zna da je odgovor preuzet | da |
| `40` | `ABORT_TRANSFER` | – | – | po potrebi |

Metapodaci (73 bajta): verzija U8, `transferId` (16), `requestId` (16), ukupno bajtova U32 (1–65.536), veličina
dela U16 (1–200), broj delova U16, SHA-256 celog sadržaja (32).

Statusne reči: `9000` uspeh, `6700` pogrešna dužina, `6A82` pogrešan AID, `6A86` neispravni parametri ili deo,
`6985` pogrešno stanje (npr. odgovor nije spreman), `6D00` nepoznat INS, `6E00` nepoznat CLA, `6F00` interna greška.

SHA-256 u metapodacima otkriva samo slučajno oštećenje u prenosu.

## Šta radi koja aplikacija

**Aplikacija korisnika (HCE):**

1. Kad korisnik potvrdi odgovor, upiše ga u skladište HCE servisa kao spreman: `requestId` = `submission_id`,
   sadržaj = JSON odgovora. Od tada `GET_STATUS` vraća `2`.
2. U jednom trenutku je spreman **jedan** odgovor: onaj koji je korisnik izabrao za predaju (ekran „Prisloni telefon“).
3. Na `ACK_RESPONSE` označi odgovor kao predat i upiše ga u istoriju; `GET_STATUS` se vraća na `0`.
4. Bez izabranog odgovora `GET_STATUS` vraća `0`, a terminal prikazuje „Nema pripremljenog odgovora“.

**Aplikacija terminala (čitač):**

1. Na svaki dodir: `SELECT`, `GET_CAPABILITIES`, `GET_STATUS`.
2. Stanje `0`: prikaže da telefon nema spreman odgovor. Stanje `2`: pročita metapodatke i sve delove, proveri
   dužinu i SHA-256, proveri da je sadržaj JSON objekat.
3. Dok je telefon još prislonjen, pošalje JSON serveru (`terminal-api.md`) jednom.
4. Kad server prihvati ili odbije odgovor, pošalje `ACK_RESPONSE`. Bez presude servera ne potvrđuje ništa. JSON ne
   čuva ni na disku ni posle prislanjanja.

## Ponovni pokušaj

Terminal ništa ne ponavlja sam; ponovni pokušaj je novo prislanjanje.

- Prekid tokom čitanja: sledeći dodir kreće od `GET_STATUS`; telefon i dalje ima spreman odgovor.
- Server ne radi ili ne odgovori na vreme: terminal ne šalje `ACK_RESPONSE`, pa odgovor ostaje spreman na telefonu;
  korisnik prisloni ponovo kasnije.
- Izgubljen `ACK_RESPONSE` (telefon odmaknut posle presude servera): telefon i dalje nudi odgovor, pa ga sledeće
  prislanjanje šalje ponovo. Server to podnosi jer je prijem idempotentan po `submission_id`.
- Server odbije odgovor: telefon dobija potvrdu, a korisnik ispravi podatke (nov `submission_id`) i ponovo prisloni.

## Tačke za usklađivanje sa postojećim kodom

Rešava ih autor NFC koda (uloga 5), u dogovoru sa ulogom 4 (aplikacija korisnika) i ulogom 1 (ruta servera).

1. **Čitanje bez prethodnog zahteva.** `NfcReaderTransport.exchange` sada traži poznat `requestId` i javlja
   `REQUEST_ID_MISMATCH` za tuđ. U novom toku terminal ne zna identifikator unapred: treba mu režim „samo čitaj“ koji
   prihvata `requestId` iz `GET_STATUS` kad je stanje `2`.
2. **Odgovor spreman bez sačuvanog zahteva.** `HceProtocolHandler` i `ClientRepository` sada očekuju da je zahtev
   prvo stigao sa terminala. Aplikacija korisnika treba da može sama da postavi spreman odgovor (`requestId` +
   tekst) i da ga povuče ako korisnik odustane.
3. **HTTP umesto WebSocket-a.** `GatewayWebSocketClient` i poruke `HELLO`/`REQUEST`/`RESPONSE` se zamenjuju jednim
   pozivom `POST /api/terminal/submissions` uz `X-Desk-Key`, dok je telefon prislonjen. Trajno čuvanje i ponavljanje
   slanja iz `GatewayCoordinator`-a se ne prenose; `ACK_RESPONSE` ide posle presude servera.
4. **AID.** Kod koristi probni `F0010203040506`. Mora biti isti u `nfc-core` i u `apduservice.xml` aplikacije
   korisnika; ako se menja (npr. `F0 54 41 50 4E 49`, „TAPNI“), menja se na oba mesta odjednom.
5. **Podela koda.** `protocol/` (`ApduProtocol`, `ApduCodec`, `Transfer`) ide u `android/nfc-core/`; čitač u
   `terminal-app`; HCE servis i skladište u `user-app` ili u `nfc-core`, po dogovoru uloga 4 i 5.
6. **Ishod na telefonu.** Protokol ne vraća telefonu šta je server odgovorio. U MVP-u aplikacija posle
   `ACK_RESPONSE` prikazuje „Predato terminalu“, a ishod verifikacije saopštava radnik.
7. **Probni Node server i stranica** iz postojećeg projekta se ne prenose u `android/`; zamenjuju ih .NET API i WebApp.
