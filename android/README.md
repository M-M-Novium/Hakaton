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
