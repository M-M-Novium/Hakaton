# Android moduli

`nfc-core` sadrži preneti APDU protokol; `terminal-app` je NFC čitač, a `user-app` emulira karticu. Aplikacija korisnika ima četiri dela u Jetpack Compose-u: Profil, Skeniraj, Pripremljeno i Istorija. NFC proba je u delu Pripremljeno. Tok sa jednim prislanjanjem iz `TAPNI_SPEC.md` dolazi u `mvp-flow-a`.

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
4. Na korisničkom telefonu proverite delove **Profil**, **Skeniraj**, **Pripremljeno** i **Istorija**. Na terminalskom telefonu proverite da se vide podešavanja i dugme **Započni NFC probu**.

## AID i NFC uloge

AID TapNi HCE aplikacije je `F0010203040506` (sedam bajtova `F0 01 02 03 04 05 06`, kategorija `other`). Čitač u `terminal-app` bira taj AID komandom SELECT, a `user-app` ga registruje u `res/xml/apduservice.xml`. Ista vrednost je u `nfc-core` (`ApduProtocol.AID`); pri promeni AID-a moraju se uskladiti sva tri mesta. Detalji APDU komandi su u `contracts/nfc-apdu.md`.

Trenutna proba koristi dva prislanjanja: prvo prenosi probni zahtev, drugo pripremljeni odgovor. Tok predaje jednim prislanjanjem je zadatak `mvp-flow-a` 9.1–9.5.

## Proba na dva telefona

Oba telefona moraju imati uključen NFC, a telefon korisnika mora biti otključan. Instalirati `terminal-app` na jedan, `user-app` na drugi telefon.

1. Otvoriti obe aplikacije, na korisničkom telefonu deo **Pripremljeno**, a na terminalu pritisnuti **Započni NFC probu**.
2. Prisloniti telefone. Terminal prikazuje da je zahtev predat; telefon korisnika prikazuje da je zahtev primljen.
3. Na telefonu korisnika pritisnuti **Pripremi probni odgovor**.
4. Ponovo prisloniti telefone. Terminal treba da prikaže **NFC proba je uspela**.

Ova proba koristi izmišljeni JSON i ne zahteva server. Dva prislanjanja potvrđuju da preneti protokol radi kao u izvornoj NFC grani; produkcijski TapNi tok će koristiti jedno prislanjanje.

Fizičku probu na dva telefona potvrdio je član tima 28.11.2026; automatski testovi protokola i HCE servisa i build oba APK-a prošli su na razvojnom računaru.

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

## Podešavanje terminala (9.6)

U terminal aplikaciji uneti osnovnu adresu API-ja, na primer `https://server.example.com`, i ključ šaltera. Pritisnuti **Sačuvaj i proveri podešavanja**. Aplikacija čuva oba podatka šifrovano, a polje ključa odmah prazni i ne prikazuje sačuvani ključ. Ako je ključ već sačuvan, prazno polje pri sledećem čuvanju znači da se postojeći ključ zadržava. **Proveri vezu sa serverom** šalje `GET /api/terminal/me` sa zaglavljem `X-Desk-Key`; rok za ceo poziv je 10 sekundi. Uspeh prikazuje ustanovu i šalter, `401` prikazuje neispravan ključ, a mrežna ili serverska greška prikazuje da server nije dostupan.

`./gradlew :terminal-app:testDebugUnitTest :terminal-app:assembleDebug :terminal-app:assembleDebugAndroidTest` pokreće testove sa lažnim HTTP serverom i sastavlja test APK. `TerminalSettingsStoreTest` se izvršava tek komandom `./gradlew :terminal-app:connectedDebugAndroidTest` na povezanom uređaju/emulatoru i proverava da fajl ne sadrži čitljiv ključ.

## Lokalni HTTP u debug verziji (9.7)

Obe aplikacije u debug varijanti dozvoljavaju HTTP adresu servera u lokalnoj mreži. Release varijanta izričito zabranjuje nešifrovan saobraćaj. Za proveru terminala na telefonu uneti `http://IP_RACUNARA:8080` kao adresu servera (ne `localhost`, koji bi označavao sam telefon), zatim ključ `Seed__DeskKey` iz lokalnog `.env` fajla. Telefon i računar moraju biti u istoj mreži; API mora slušati na adresi dostupnoj telefonu. Ključ se ne prepisuje u poruke ili logove.

Ako stvarni API još nije podignut, iz korena repozitorijuma pokrenuti `node tools/terminal-settings-test-server.mjs`. Na terminalu uneti `http://IP_RACUNARA:8080` i probni ključ `tapni-test-only-key`. Uspešan odgovor je **Test ustanova – simulacija — Test šalter**; promena jednog znaka ključa treba da pokaže **Neispravan ključ šaltera**. Ovaj server služi samo za proveru podešavanja terminala i ne prima podneske.

Član tima je 29.11.2026. potvrdio da provera terminalskih podešavanja i lokalnog HTTP-a radi na telefonu. JVM testovi API klijenta su prošli; spojeni manifesti pokazuju `usesCleartextTraffic=true` u debug i `false` u release varijanti obe aplikacije. Instrumentovani test šifrovanog fajla je sastavljen, ali nije izvršen na povezanom uređaju.
