# Android moduli

`nfc-core` sadrži preneti APDU protokol; `terminal-app` je NFC čitač, a `user-app` emulira karticu. Aplikacija korisnika ima četiri dela u Jetpack Compose-u: Profil, Skeniraj, Pripremljeno i Istorija. NFC proba je u delu Pripremljeno. Tok sa jednim prislanjanjem iz `TAPNI_SPEC.md` dolazi u `mvp-flow-a`.

## Build i testovi

Potrebni su JDK 17 ili 21 i Android SDK 34. Iz foldera `android/` pokrenuti:

```text
./gradlew :nfc-core:test :user-app:testDebugUnitTest assembleDebug
```

Na Windows računaru na kome putanja repozitorijuma sadrži ćirilicu, Gradle test worker ne nalazi test klasu. Tada u istom PowerShell prozoru privremeno mapirati koren repozitorijuma na ASCII slovo diska, pa pokrenuti istu komandu iz `M:\android`. Na primer, iz korena repozitorijuma:

```powershell
$repoPath = (Get-Location).Path
subst M: $repoPath
Set-Location M:\android
$env:JAVA_HOME = 'C:\Program Files\Android\Android Studio1\jbr'
$env:ANDROID_HOME = 'C:\Users\omiti\AppData\Local\Android\Sdk'
.\gradlew.bat :nfc-core:test :user-app:testDebugUnitTest assembleDebug
Set-Location $repoPath
subst M: /D
```

Putanje za JDK i SDK treba prilagoditi računaru. APK fajlovi su u `terminal-app/build/outputs/apk/debug/` i `user-app/build/outputs/apk/debug/`.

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
