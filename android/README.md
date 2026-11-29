# Android moduli

`nfc-core` sadrži APDU protokol i oba kraja toka sa jednim prislanjanjem; `terminal-app` je NFC čitač koji pročitan odgovor šalje serveru, a `user-app` emulira karticu. Aplikacija korisnika ima četiri dela u Jetpack Compose-u: Profil, Skeniraj, Pripremljeno i Istorija. NFC proba je u delu Pripremljeno.

## Preduslovi

- JDK 17 ili 21, Android SDK Platform 34 i prihvaćene SDK licence. Android Studio može da obezbedi JDK i SDK; za komandnu liniju podesiti `JAVA_HOME` i `ANDROID_HOME` na njihove stvarne lokacije. Gradle wrapper je u ovom folderu, pa zasebna instalacija Gradle-a nije potrebna.
- Dva Android telefona sa NFC-om: terminalski telefon kao čitač, korisnički telefon sa HCE podrškom (Android 7.0 ili noviji za ovaj projekat, `minSdk 24`). Na oba uključiti NFC; korisnički telefon otključati pre prislanjanja.
- Za proveru veze terminala sa probnim serverom potreban je i Node.js. Sama NFC proba i otvaranje korisničke aplikacije rade bez servera i interneta.

## Build i testovi

Iz foldera `android/` pokrenuti:

```sh
./gradlew :nfc-core:test :user-app:testDebugUnitTest :terminal-app:testDebugUnitTest assembleDebug
```

Na Windows-u koristiti `gradlew.bat` umesto `gradlew`. Ako putanja repozitorijuma sadrži ćirilicu, Gradle test worker može da ne nađe test klasu. Tada u istom PowerShell prozoru privremeno mapirati koren repozitorijuma na slobodno ASCII slovo diska. Primer iz korena repozitorijuma (ako je `M:` slobodno):

```powershell
$repoPath = (Get-Location).Path
subst M: $repoPath
Set-Location M:\android
$env:JAVA_HOME = 'C:\Program Files\Android\Android Studio1\jbr' # prilagoditi računaru
$env:ANDROID_HOME = Join-Path $env:LOCALAPPDATA 'Android\Sdk' # prilagoditi računaru
.\gradlew.bat :nfc-core:test :user-app:testDebugUnitTest :terminal-app:testDebugUnitTest assembleDebug
Set-Location $repoPath
subst M: /D
```

Posle uspešnog build-a izlazni fajlovi su `android/terminal-app/build/outputs/apk/debug/terminal-app-debug.apk` i `android/user-app/build/outputs/apk/debug/user-app-debug.apk`, računato od korena repozitorijuma. `assembleDebug` sastavlja oba APK-a; gornja tri test zadatka proveravaju protokol i obe aplikacije.

## Instalacija APK-ova bez USB-a

1. Pošaljite `terminal-app-debug.apk` na terminalski telefon, a `user-app-debug.apk` na korisnički telefon. Može prenos datoteke ili privatna poruka; za ovu probu nije potreban USB debugging.
2. Na svakom telefonu otvorite primljeni APK i dozvolite instalaciju iz te aplikacije ako Android to zatraži. Instalirajte odgovarajući APK i otvorite aplikaciju.
3. Pri sledećem build-u pošaljite novi APK na isti telefon i instalirajte ga preko postojeće debug aplikacije. Ako Android odbije ažuriranje zbog različitog potpisa, prvo proverite da li je u pitanju isti debug build; deinstaliranje briše lokalne podatke te aplikacije.
4. Na korisničkom telefonu proverite delove **Profil**, **Skeniraj**, **Pripremljeno** i **Istorija**. Na terminalskom telefonu proverite da se vide podešavanja i veliko stanje **Prislonite telefon**.

## AID i NFC uloge

AID TapNi HCE aplikacije je `F0010203040506` (sedam bajtova `F0 01 02 03 04 05 06`, kategorija `other`). Čitač u `terminal-app` bira taj AID komandom SELECT, a `user-app` ga registruje u `res/xml/apduservice.xml`. Ista vrednost je u `nfc-core` (`ApduProtocol.AID`); pri promeni AID-a moraju se uskladiti sva tri mesta. Detalji APDU komandi su u `contracts/nfc-apdu.md`.

Predaja ide jednim prislanjanjem (`mvp-flow-a` 9.1–9.3): telefon korisnika nudi jedan spreman odgovor (`ReadyResponseSlot`, `CardResponder` u `nfc-core`), a terminal ga samo čita (`SubmissionReader`), pošalje serveru (`POST /api/terminal/submissions`) i potvrdi telefonu posle presude servera. Komande za slanje zahteva sa terminala na telefon (`BEGIN_REQUEST`, `WRITE_CHUNK`, `COMMIT_REQUEST`) telefon odbija sa `6D00`.

## Terminal: predaja i ekran (9.2, 9.3)

Terminal ništa ne čuva i ne ponavlja. Dok je telefon prislonjen, pročitan odgovor jednom šalje serveru sa `X-Desk-Key` (rok 10 s) i tek posle presude servera šalje telefonu `ACK_RESPONSE`. Presuda je prihvatanje (`200`) ili odbijanje (`400 invalid_request`, `404 process_not_found`, `409 submission_closed`, `422 invalid_submission`); tada telefon odgovor premešta u predate. Bez presude (mreža, istek roka, `5xx`, `401`, `404` bez koda iz ugovora, npr. pogrešna adresa) terminal prikaže grešku, a odgovor ostaje spreman na telefonu: radnik to saopšti korisniku, a korisnik prisloni ponovo kasnije ili posle ispravke. Ako se telefon odmakne posle presude, a pre potvrde, sledeće prislanjanje šalje isti odgovor i server ga prima kao duplikat. Sadržaj odgovora se ne prikazuje i ne upisuje u logove.

Ekran terminala ima jedno veliko stanje u boji: **Prislonite telefon**, **Čitam…**, **Šaljem šalteru…**, **Predato**, **Odgovor nije prihvaćen**, **Pogrešan šalter**, **Već obrađeno**, **Nema pripremljenog odgovora** ili greška (prekinut prenos, telefon nije prepoznat, nisu usklađeni, podaci nisu čitljivi, server nije dostupan, terminal nije podešen). Ishod ostaje 8 s, pa se ekran vraća na čekanje. Iznad stanja je ustanova i šalter iz `GET /api/terminal/me`; podešavanja su ispod, iza dugmeta **Podešavanja terminala** (otvorena sama dok terminal nije podešen). Ekran ostaje uključen.

`./gradlew :terminal-app:testDebugUnitTest` pokreće `TerminalTapTest`: celo prislanjanje na JVM-u sa pravom stranom kartice iz `nfc-core` i lažnim HTTP serverom (prihvatanje, svaki kod odbijanja, nedostupan server, `5xx`, `401`, terminal bez podešavanja, telefon bez odgovora, sadržaj koji nije JSON objekat, izgubljena potvrda pa duplikat) i mapiranje svakog ishoda čitanja na stanje ekrana.

## Proba na dva telefona

Oba telefona moraju imati uključen NFC, a telefon korisnika mora biti otključan. Instalirati `terminal-app` na jedan, `user-app` na drugi telefon. Na terminalu podesiti adresu servera i ključ šaltera u delu **Podešavanja terminala** (vidi 9.6 i 9.7).

1. Na korisničkom telefonu (debug build) otvoriti deo **Pripremljeno**, po želji upisati ID procesa iz WebApp-a (deo adrese `/procesi/<id>`) i pritisnuti **Dodaj probni odgovor**. U listi se pojavi **Probni odgovor**; pritisnuti **Prisloni telefon**.
2. Prisloniti telefone i držati ih dok terminal ne pokaže ishod. Terminal prikazuje **Čitam…**, **Šaljem šalteru…**, pa ishod servera; telefon posle presude prikazuje **Predato terminalu**, a odgovor nestaje iz liste Pripremljeno.
3. Probni odgovor je izmišljen (vrednosti iz `contracts/examples/submission.json`, nov `submission_id`). Bez ID-a procesa upućuje na proces koji ne postoji, pa server odgovara `404 process_not_found` i terminal prikazuje **Pogrešan šalter**. Sa ID-om stvarnog procesa server ga verifikuje: ako proces traži polja kojih u probi nema, nastaje odbijen podnesak (terminal: **Odgovor nije prihvaćen**), a radnik ga vidi u WebApp-u. Pravi odgovori dolaze sa skeniranjem i popunjavanjem (8.1–8.3).
4. Bez pokrenutog servera terminal prikazuje **Server nije dostupan**, a odgovor ostaje u listi i ponuđen dok je ekran otvoren; posle pokretanja servera dovoljno je prisloniti ponovo.

Odgovor se nudi samo dok je ekran **Prisloni telefon** otvoren i aplikacija u prvom planu; **Odustani**, nazad ili prelazak u drugu aplikaciju ga povlače, pa prislanjanje tada daje **Nema pripremljenog odgovora**. Terminal uvek vidi samo odgovor izabran na tom ekranu.

Probu sa dva prislanjanja iz izvorne NFC grane potvrdio je član tima 28.11.2026. Član tima je 29.11.2026. na dva telefona sa pokrenutim sistemom potvrdio predaju jednim prislanjanjem: probni odgovor za stvarni proces server je odbio (`422`, nedostaju obavezna polja), terminal je prikazao **Odgovor nije prihvaćen**, a službenik je odbijen podnesak video u WebApp-u i odbacio ga. Za `mvp-flow-a` 9.4 preostaju režim rada u avionu, prekid usred čitanja i izgubljena potvrda (jedan podnesak na serveru).

## Provera navigacije aplikacije korisnika

Na telefonu otvoriti redom Profil, Skeniraj, Pripremljeno i Istorija. Svaki deo treba da se otvori; Skeniraj prikazuje da mogućnost još nije dostupna. Ponoviti sa isključenim internetom (Wi-Fi i mobilni podaci). Profil, Pripremljeno i Istorija i tada treba da rade. Ova provera je deo zadatka 9.3 i mora se potvrditi na telefonu.

Član tima je 29.11.2026. potvrdio da se sva četiri dela otvaraju i da aplikacija radi bez interneta. Istorija je u ovom koraku prazna; čuvanje i prikaz predaja dolaze u narednim zadacima.

## Provera šifrovanog skladišta (9.4)

Član tima je 29.11.2026. na telefonu dvaput potvrdio uspešnu proveru skladišta i zatim uspešnu NFC razmenu sa oba prislanjanja. Privremeno dugme i prikaz NFC dijagnostike uklonjeni su iz aplikacije nakon provere. Provera skladišta može se ponoviti instrumentovanim testom na povezanom uređaju; NFC proba iz prethodnog odeljka i dalje je dostupna. Internet nije potreban.

Instrumentovani test `EncryptedDatabaseTest` proverava ponovno otvaranje baze, odsustvo probnog teksta u sirovom fajlu, odbijanje pogrešnog ključa i upis posle provere. Provera bez ključa radi nad privremenom kopijom: obični SQLite može šifrovanu bazu da prijavi kao oštećenu i ukloni fajl koji otvara. Test se pokreće na emulatoru ili povezanom telefonu komandom `./gradlew :user-app:connectedDebugAndroidTest`. Samo sastavljanje test APK-a ne znači da je taj test izvršen.

Tabele za profil, pripremljene odgovore i istoriju postoje. Korisnički ekrani za unos profila i prikaz istorije dolaze u narednim zadacima, pa je istorija za sada i dalje prazna.

## Katalog i NFC stanje (9.5)

Gradle pakuje `catalog/*.json` iz korena repozitorijuma u `assets/catalog/` aplikacije korisnika. Na telefonu otvoriti **Profil**: treba da se vide grupe Lični podaci, Lični dokument, Adresa, Kontakt i Obrazovanje sa poljima iz kataloga. Unos vrednosti još nije deo ovog zadatka. U delu **Pripremljeno** treba da piše **NFC je spreman za razmenu** kada telefon podržava HCE i NFC je uključen; sa isključenim NFC-om piše **Uključi NFC u podešavanjima telefona**. Na telefonu bez HCE podrške prikazuje se poruka da emulacija kartice nije podržana.

Test `ProfileCatalogTest` poredi ključeve i grupe koje aplikacija učitava sa izvornim `catalog/profile-keys.json`, a `NfcAvailabilityTest` proverava spremno, isključeno i nepodržano stanje. `./gradlew :user-app:testDebugUnitTest :user-app:assembleDebug` pokreće testove i pravi APK.

## Profil: JMBG, izbor i izgled

Kad korisnik sačuva ispravan JMBG (13 cifara, kontrolna cifra i datum se slažu), prazni **Datum rođenja** i **Pol**
se popunjavaju iz njega (dan, mesec, godina iz prvih sedam cifara; redni broj 000–499 muški, 500–999 ženski); već
upisane vrednosti se ne menjaju. Isto važi u obrascu procesa dok korisnik kuca JMBG. Region iz JMBG-a je mesto
dodele broja, a ne sigurno mesto rođenja, pa se ne koristi. Provera: `JmbgTest`.

Izbor sa jednim odgovorom (`select`, i `radio` sa više od četiri opcije) i izbor više odgovora sa više od šest
opcija su padajući meni; kraći izbori ostaju lista. Aplikacija ima svoju ikonicu (adaptivna od Android-a 8) i
početni ekran (`core-splashscreen`), pa brendiran ekran dok se otvara šifrovano skladište.

## Podešavanje terminala (9.6)

U terminal aplikaciji uneti osnovnu adresu API-ja, na primer `https://server.example.com`, i ključ šaltera. Pritisnuti **Sačuvaj i proveri podešavanja**. Aplikacija čuva oba podatka šifrovano, a polje ključa odmah prazni i ne prikazuje sačuvani ključ. Ako je ključ već sačuvan, prazno polje pri sledećem čuvanju znači da se postojeći ključ zadržava. **Proveri vezu sa serverom** šalje `GET /api/terminal/me` sa zaglavljem `X-Desk-Key`; rok za ceo poziv je 10 sekundi. Uspeh prikazuje ustanovu i šalter, `401` prikazuje neispravan ključ, a mrežna ili serverska greška prikazuje da server nije dostupan.

`./gradlew :terminal-app:testDebugUnitTest :terminal-app:assembleDebug :terminal-app:assembleDebugAndroidTest` pokreće testove sa lažnim HTTP serverom i sastavlja test APK. `TerminalSettingsStoreTest` se izvršava tek komandom `./gradlew :terminal-app:connectedDebugAndroidTest` na povezanom uređaju/emulatoru i proverava da fajl ne sadrži čitljiv ključ.

## Lokalni HTTP u debug verziji (9.7)

Obe aplikacije u debug varijanti dozvoljavaju HTTP adresu servera u lokalnoj mreži. Release varijanta izričito zabranjuje nešifrovan saobraćaj. Za proveru terminala na telefonu uneti `http://IP_RACUNARA:8080` kao adresu servera (ne `localhost`, koji bi označavao sam telefon), zatim ključ `Seed__DeskKey` iz lokalnog `.env` fajla. Telefon i računar moraju biti u istoj mreži; API mora slušati na adresi dostupnoj telefonu. Ključ se ne prepisuje u poruke ili logove.

Ako stvarni API još nije podignut, iz korena repozitorijuma pokrenuti `node tools/terminal-settings-test-server.mjs`. Na terminalu uneti `http://IP_RACUNARA:8080` i probni ključ `tapni-test-only-key`. Uspešan odgovor je **Test ustanova – simulacija — Test šalter**; promena jednog znaka ključa treba da pokaže **Neispravan ključ šaltera**. Ovaj server služi samo za proveru podešavanja terminala i ne prima podneske.

Član tima je 29.11.2026. potvrdio da provera terminalskih podešavanja i lokalnog HTTP-a radi na telefonu. JVM testovi API klijenta su prošli; spojeni manifesti pokazuju `usesCleartextTraffic=true` u debug i `false` u release varijanti obe aplikacije. Instrumentovani test šifrovanog fajla je sastavljen, ali nije izvršen na povezanom uređaju.
