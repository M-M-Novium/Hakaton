# Podešavanje i testiranje NFC JSON komunikacije

Ovaj vodič koristi **dva fizička Android telefona**. Telefon A je NFC čitač i Wi-Fi/WebSocket prolaz; telefon B je HCE klijent i može biti potpuno bez interneta. Koristite isključivo izmišljene podatke. Automatski i simulirani testovi nisu dokaz da NFC radi na vašem paru telefona.

## A. Potrebna oprema

- Windows laptop/PC, dva fizička Android telefona (Android 7.0 / API 24 ili noviji).
- NFC na oba telefona; **Host Card Emulation (HCE)** na telefonu B.
- USB kablovi za početnu instalaciju, po potrebi.
- Ista lokalna Wi-Fi mreža za laptop i telefon A, ili hotspot na kome mogu međusobno da komuniciraju.
- Node.js sa npm, Android Studio, Android SDK Platform 34, SDK Build-Tools i JDK 17 ili noviji koji podržava Android Gradle Plugin 8.7.3. Android Studio obično sadrži odgovarajući JDK.

U podešavanjima telefona potražite „NFC” i uključite ga. Ako stavka ne postoji, proverite specifikaciju uređaja. Aplikacija prikazuje `NFC_NOT_SUPPORTED`, `NFC_DISABLED` ili „NFC enabled”. U Client režimu prikazuje i „HCE supported: Yes/No”. HCE se ne može dodati običnom softverskom instalacijom na uređaj koji ga ne podržava.

## B. Pokretanje servera na laptopu

1. Instalirajte Node.js sa zvaničnog sajta i zatvorite/ponovo otvorite terminal. U Windows Start meniju otvorite **PowerShell**.
2. Pređite u direktorijum projekta, zatim u `server`. Primer, prilagodite stvarnu putanju:

```powershell
cd "C:\putanja\do\nfc komunikacija\server"
node --version
npm.cmd install
npm.cmd start
```

Na sistemu koji dozvoljava npm PowerShell skripte možete koristiti i `npm install` / `npm start`. Ako npm prijavi `EPERM` za globalni cache, pokrenite `npm.cmd install --cache .npm-cache` iz `server` direktorijuma. Očekivana poruka je `NFC gateway server: http://localhost:8080 (listening on 0.0.0.0)`. Otvorite `http://localhost:8080` u pregledaču na laptopu. Kartica „Server WebSocket” treba da pokaže „Connected”. Terminal ostavite otvoren tokom testa. Port se menja komandom `$env:PORT=8081; npm.cmd start`; tada koristite 8081 u obe URL adrese.

## C. Pronalaženje IP adrese laptopa

U drugom PowerShell prozoru pokrenite:

```powershell
ipconfig
```

Pronađite `IPv4 Address` aktivnog Wi-Fi ili hotspot adaptera, na primer `192.168.1.105`. Vaša adresa će verovatno biti drugačija. Na telefonu A unesite `ws://192.168.1.105:8080`, sa **vašom** adresom. `localhost` na telefonu znači sam telefon, a ne laptop, pa se ne može koristiti za povezivanje sa laptopom.

## D. Windows Firewall i lokalna mreža

Laptop i telefon A moraju biti na istoj mreži i međusobno dostupni. Server sluša na `0.0.0.0`, pa prihvata veze preko mrežnog interfejsa. Ako Windows Firewall zatraži dozvolu za Node.js, dozvolite pristup samo na pouzdanoj **Private** mreži. Ako nema upita, u Windows Defender Firewall podešavanjima napravite ulazno pravilo za TCP port 8080 samo za Private profil, ili dozvolite Node.js aplikaciji pristup na tom profilu. Nemojte isključivati ceo firewall.

Sa telefona A prvo otvorite `http://LAPTOP_IP:8080` u mobilnom pregledaču. Ako se stranica ne učita, WebSocket se neće povezati: proverite IP, port, firewall, Wi-Fi mrežu i da li je server pokrenut. „Connection refused” obično znači pogrešan port ili ugašen server; „timeout” često znači firewall, pogrešan IP ili izolaciju klijenata na guest mreži/hotspotu. Neki ruteri onemogućavaju komunikaciju između Wi-Fi klijenata; koristite običnu privatnu mrežu ili hotspot bez takve izolacije.

## E. Otvaranje Android projekta

1. Instalirajte Android Studio. Na početnom ekranu izaberite **Open** i otvorite direktorijum `android/` (ne `app/`).
2. Sačekajte **Gradle Sync**. Ako Studio zatraži SDK Platform 34 ili Build-Tools, prihvatite instalaciju u SDK Manager-u.
3. U **Settings → Build, Execution, Deployment → Build Tools → Gradle** podesite Gradle JDK na Android Studio ugrađeni JDK (JDK 17 ili noviji). Projekat koristi Gradle 8.9, Android Gradle Plugin 8.7.3 i Kotlin 2.2.21.
4. Otvorite karticu **Build** i proverite greške. Za komandnu liniju na Windows-u:

```powershell
cd "C:\putanja\do\nfc komunikacija\android"
.\gradlew.bat assembleDebug
.\gradlew.bat testDebugUnitTest
```

Na Linux/macOS: `cd android && ./gradlew assembleDebug`. Ako `gradlew` nije izvršan posle kopiranja fajlova, pokrenite `chmod +x gradlew`. Ako sistemski `JAVA_HOME` pokazuje na stariji Java 8, postavite ga na odgovarajući JDK (ili gradite iz Android Studio). Ako `ANDROID_HOME` nije podešen, Gradle obično nalazi SDK preko Android Studio; po potrebi postavite `ANDROID_HOME` na lokalni SDK direktorijum. `android/local.properties` može sadržati `sdk.dir`, ali je namerno ignorisan u Git-u jer je specifičan za računar. Za probleme sa preuzimanjem proverite mrežu/proxy i ponovite Gradle Sync.

**Ako je projekat u Windows putanji sa ćiriličnim slovima**, Kotlin kompajler na nekim računarima ne može da pročita svoju privremenu datoteku. U ovom radnom okruženju build je prošao preko privremene ASCII oznake diska. U PowerShell-u, iz korena projekta:

```powershell
$projectPath = (Get-Location).Path
subst M: $projectPath
cd M:\android
.\gradlew.bat assembleDebug testDebugUnitTest
cd C:\
subst M: /D
```

Ako je `M:` zauzet, izaberite drugo slobodno slovo. Za ovu konfiguraciju izaberite Android Studio ugrađeni JDK. Alternativno, kopirajte projekat u kraću ASCII putanju.

## F. Izrada i instaliranje APK-a

**Metod 1 — Android Studio i USB:** Na svakom telefonu otvorite Settings → About Phone i dodirnite Build Number potreban broj puta za Developer Options. Nazivi menija zavise od proizvođača. Uključite USB debugging, povežite USB kabl i potvrdite upit za autorizaciju na telefonu. U Android Studio izaberite telefon na listi uređaja i pritisnite **Run**. Ponovite za drugi telefon. Na oba instalirajte **istu** aplikaciju.

**Metod 2 — ručna instalacija:** Pokrenite `.\gradlew.bat assembleDebug` na Windows-u. APK se nalazi u `android/app/build/outputs/apk/debug/app-debug.apk` ako je build uspešan. U ovom radnom okruženju debug APK je stvarno izgrađen na toj putanji; fizički telefon nije testiran. Kopirajte APK na oba telefona, otvorite ga iz izabranog pouzdanog upravljača datotekama i dozvolite instalaciju iz tog izvora kada Android to zatraži. Pokrenite „NFC JSON Gateway”. Ako koristite ADB, primeri su:

```powershell
& "C:\putanja\do\Android\Sdk\platform-tools\adb.exe" devices
& "C:\putanja\do\Android\Sdk\platform-tools\adb.exe" -s SERIAL install -r "android\app\build\outputs\apk\debug\app-debug.apk"
```

`SERIAL` uzmite iz izlaza `adb devices`; ponovite komandu za oba telefona. Ako `adb` postoji u PATH, dovoljno je `adb -s SERIAL install -r android\app\build\outputs\apk\debug\app-debug.apk`.

## G. Podešavanje telefona A

1. Otvorite aplikaciju i izaberite **NFC Gateway / Reader**.
2. Uključite NFC i povežite telefon A na istu lokalnu mrežu kao laptop.
3. Unesite `ws://LAPTOP_IP:8080` i pritisnite **CONNECT**.
4. Proverite „WebSocket: Connected” i „NFC enabled”. U web interfejsu treba da piše „Android gateway: Connected” i da se vidi ID uređaja.
5. Ostavite Gateway ekran aktivan i telefon otključan tokom oba NFC kontakta. Reader Mode radi dok je taj ekran aktivan.

## H. Podešavanje telefona B

1. Otvorite istu aplikaciju, izaberite **NFC Client / HCE**.
2. Uključite NFC, otključajte telefon i proverite „HCE supported: Yes” i „Waiting for incoming request”.
3. Telefon B **ne unosi** IP adresu laptopa. Za strogi offline test isključite Wi-Fi, mobilne podatke i Bluetooth na telefonu B, ali ostavite NFC uključen.

Ako je HCE „No”, upotrebite drugi telefon B. Aplikacija odbija APDU zahteve kada nije u Client režimu.

## I. Prvi kompletan test

1. Pokrenite laptop server i otvorite `http://localhost:8080`.
2. Povežite telefon A; proverite `Connected` u oba prikaza.
3. Pripremite telefon B u Client režimu, NFC uključen, ekran otključan.
4. U web editor unesite:

```json
{"message":"cao"}
```

5. Pritisnite **Validate**, zatim **Send request**. Web prikazuje UUID zahteva, Phone A „Request received ... waiting for NFC contact”.
6. Približite NFC antene dva telefona. Držite ih nepomično dok Phone A ne prikaže „Request delivered; waiting for response”. U logu se vide stvarni SELECT, fragmenti i potvrda SHA-256; web prikazuje `REQUEST_DELIVERED`.
7. Na telefonu B proverite primljeni JSON `{"message":"cao"}`. Razdvojite telefone.
8. U polju **Editable response JSON** promenite vrednost na:

```json
{"message":"zdravo"}
```

9. Pritisnite **VALIDATE JSON**, zatim **PREPARE RESPONSE**. Očekivano: „Response ready. Bring the phones together again.”
10. Ponovo približite telefone i sačekajte sve fragmente odgovora. Phone A treba da prikaže „Response SHA-256 validated”, „Verified response durably stored”, zatim serverovu potvrdu. Web treba da prikaže `{"message":"zdravo"}`, isti UUID, stanje `COMPLETED`, veličinu i trajanje. Oznaka integriteta odnosi se na NFC SHA-256 proveru na telefonu A.

Ne pomerajte telefone pre završetka transfera. Na telefonu B je odgovor dostupan tek nakon **PREPARE RESPONSE**. Ako drugi kontakt vrati status da odgovor nije spreman, proverite taj korak.

## J. Test dokument primera

U web izboru **Mock data** izaberite **Sample document**, zatim **Load** i pošaljite novi zahtev. Uradite prvi NFC kontakt. Na telefonu B pritisnite **APPLY MOCK RESPONSE**; prazna polja `firstName`, `lastName`, `address`, `purpose` postaju izmišljene vrednosti Petar, Petrovic, Nis i NFC communication test. Pritisnite **PREPARE RESPONSE** i uradite drugi NFC kontakt. Uporedite original i odgovor u web prikazu. Te promene nastaju samo u demo dugmetu na telefonu B ili ručnim uređivanjem; transport ne poznaje polja dokumenta.

## K. Veći JSON objekti

Na webu izaberite **Large generated payload**, izaberite 256 B, 512 B, 1 KiB, 5 KiB, 10 KiB, 20 KiB ili 50 KiB, pa pritisnite **Load**. Pogledajte stvarni broj UTF-8 bajtova pored editora (veličina je približna cilju). Počnite sa 256 B i povećavajte postepeno. NFC prenosi bajtove u fragmentima do 200 bajtova, a napredak je u logovima telefona A i B. Više fragmenata znači duže držanje antena u dobrom položaju. Brzina nije garantovana; izmerite je na svojim telefonima.

## L. Položaj antena i rešavanje problema

NFC antena može biti pri vrhu, u sredini ili na poleđini telefona. Pokušajte različite položaje; skinite debele futrole. Za početne testove oba telefona držite otključana. Pomeranje tokom slanja prekida vezu; sledeći kontakt bezbedno ponavlja nepotpun zahtev. HCE može biti ometen drugim NFC aplikacijama ili podešavanjem proizvođača. Android emulator ne zamenjuje test između dva fizička telefona.

| Problem | Mogući uzrok | Rešenje |
|---|---|---|
| Web kaže „Disconnected” | Server nije pokrenut ili port je pogrešan | Pokrenite `npm.cmd start`, proverite `http://localhost:8080`. |
| Phone A ne može da se poveže | IP, firewall, guest izolacija | Otvorite `http://LAPTOP_IP:8080` na telefonu A, proverite Private firewall pravilo. |
| Gradle Sync/Build ne uspe | JDK, SDK 34, mreža ili putanja | Izaberite Studio JDK, instalirajte SDK 34, ponovite Sync; pogledajte konkretnu grešku. |
| Nema NFC očitavanja | NFC isključen, pogrešna antena, ekran u pozadini | Uključite NFC, držite Gateway ekran aktivan, približite antene. |
| HCE „No” ili SELECT ne uspe | Telefon B nema HCE, pogrešan režim, drugi NFC servis | Koristite HCE telefon, izaberite Client režim, otključajte ga. |
| APDU `6985` | Pogrešno stanje/uloga ili odgovor nije pripremljen | Proverite Client režim i dugme PREPARE RESPONSE; po potrebi resetujte stari zahtev. |
| APDU `6A86` / checksum | Pogrešan fragment, ID ili oštećen transfer | Razdvojite pa ponovo spojite telefone; nepotpun transfer kreće iz početka. |
| `REQUEST_ID_MISMATCH` | Telefon B čuva drugi zahtev | Resetujte zahtev na telefonu B, zatim ponovite trenutni test. |
| Veliki transfer se prekida | Antene su se razdvojile, previše fragmenata | Krenite od manjeg JSON-a, držite telefone nepomično duže. |
| `TRANSFER_INTERRUPTED` ili APDU timeout | Telefon B nije odgovorio na pojedinačnu NFC komandu na vreme, ili je NFC polje izgubljeno | Pogledajte tačan red u Phone A logu. Timeout za svaki `IsoDep.transceive()` je 30 sekundi; ako piše `TagLostException` ili `IOException`, proverite položaj antena i ponovite kontakt. Ovaj timeout ne produžava čekanje na prvi NFC kontakt niti trajanje veze posle razdvajanja telefona. |
| Posle gubitka Wi-Fi nema odgovora na webu | Phone A čuva verifikovan odgovor | Ponovo povežite Phone A; odgovor se šalje nakon reconnect-a. |

## M. Završna kontrolna lista

**Automatski:**

- [ ] `npm.cmd test` prolazi; provereni su WebSocket rutiranje, korelacija, limit, duplikat, prekid veze.
- [ ] `./gradlew.bat testDebugUnitTest` prolazi; provereni su APDU codec, fragmentacija, Unicode i checksum.

**Simulirani APDU test:**

- [ ] Android unit test `simulatedTwoContactApduExchange` prolazi. To je simulacija protokola, bez RF veze.

**Fizički NFC:**

- [ ] Dva stvarna telefona detektuju se preko NFC; Phone B podržava HCE.
- [ ] Prvi kontakt prenosi JSON, svi fragmenti i SHA-256 prolaze.
- [ ] Razdvajanje tokom prenosa ne ruši aplikaciju; novi kontakt omogućava ponavljanje.
- [ ] Unicode primer prolazi, uključujući duže poruke i granice fragmenata.
- [ ] Telefon B radi sa isključenim Wi-Fi, mobilnim podacima i Bluetooth-om.

**Kompletan fizički povratni put:**

- [ ] Odgovor je pripremljen posle razdvajanja; drugi kontakt ga vraća preko NFC.
- [ ] Laptop prikazuje uređeni JSON sa istim UUID i stanjem `COMPLETED`.
- [ ] WebSocket prekid i reconnect čuvaju verifikovan odgovor na telefonu A.
- [ ] Ponovljen kontakt/odgovor ne pravi drugi završeni zahtev.

Dok ove fizičke stavke nisu ručno proverene na vašim uređajima, ostaju **nepotvrđene**, čak i ako svi automatski testovi prolaze.
