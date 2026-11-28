# Spec Delta

## Purpose

Popunjavanje i potvrda su koraci u aplikaciji korisnika od skeniranja QR koda procesa do pripremljenog
odgovora: aplikacija preuzme tražena polja, popuni ono što zna, korisnik dopuni ostalo i izričito potvrdi šta
ide kojoj ustanovi.

## ADDED Requirements

### Requirement: Skeniranje QR koda procesa
Aplikacija SHALL omogućiti korisniku da skenira QR kod procesa i iz njega pročita adresu servera i
identifikator procesa. Kod koji nije TapNi kod procesa MUST biti odbijen uz objašnjenje, bez ikakvog zahteva.

#### Scenario: Ispravan QR kod
- **WHEN** korisnik skenira QR kod procesa „Upis na master“
- **THEN** aplikacija preuzima polja tog procesa i prikazuje ih

#### Scenario: Tuđ QR kod
- **WHEN** korisnik skenira QR kod koji nije TapNi kod procesa
- **THEN** aplikacija prikazuje da kod nije prepoznat i ne šalje nikakav zahtev

#### Scenario: Kamera nije dozvoljena
- **WHEN** korisnik ne dozvoli pristup kameri
- **THEN** aplikacija objašnjava zašto je kamera potrebna i nudi ponovni pokušaj

### Requirement: Preuzimanje polja procesa
Aplikacija SHALL listu polja preuzeti sa servera navedenog u QR kodu. Zahtev MUST NOT sadržati nijedan podatak
korisnika. Preuzeta polja se čuvaju uz odgovor, da ostatak toka radi bez mreže.

#### Scenario: Zahtev bez podataka korisnika
- **WHEN** aplikacija preuzima polja procesa
- **THEN** zahtev nosi samo identifikator procesa

#### Scenario: Nema mreže
- **WHEN** korisnik skenira QR kod bez veze sa serverom
- **THEN** aplikacija u roku od deset sekundi prikazuje da polja nisu preuzeta i nudi ponovni pokušaj

#### Scenario: Proces ne postoji
- **WHEN** server odgovori da proces ne postoji
- **THEN** aplikacija prikazuje da QR kod više ne važi i upućuje korisnika na šalter

#### Scenario: Nastavak bez mreže
- **GIVEN** polja procesa su preuzeta
- **WHEN** telefon ostane bez mreže
- **THEN** korisnik može da popuni, potvrdi i preda odgovor

### Requirement: Popunjavanje iz profila
Aplikacija SHALL prikazati sva tražena polja i unapred popuniti ona za koja profil ima vrednost pod istim ključem.

#### Scenario: Profil ima sve
- **GIVEN** profil sa imenom, prezimenom i JMBG-om
- **WHEN** proces traži ta tri polja
- **THEN** sva tri su popunjena i korisnik može odmah na potvrdu

#### Scenario: Profil nema deo podataka
- **GIVEN** profil bez JMBG-a
- **WHEN** proces traži ime i JMBG
- **THEN** ime je popunjeno, a JMBG je istaknut kao polje koje nedostaje

### Requirement: Naziv ustanove i procesa
Aplikacija SHALL tokom popunjavanja i na potvrdi prikazati naziv ustanove i procesa preuzet sa servera.

#### Scenario: Prikaz zaglavlja
- **WHEN** korisnik popunjava proces „Upis na master“
- **THEN** vidi naziv ustanove i „Upis na master“

### Requirement: Dopuna i izmena polja
Aplikacija SHALL omogućiti korisniku da unese polja koja nedostaju i izmeni popunjena, kontrolom primerenom
tipu polja (tekst, broj, datum, izbor, višestruki izbor, da/ne), uz istu proveru kao u profilu.

#### Scenario: Polje sa izborom
- **WHEN** proces traži polje tipa `select` sa tri opcije
- **THEN** korisnik bira jednu od te tri opcije

#### Scenario: Nepodržan tip polja
- **WHEN** proces sadrži polje čiji tip aplikacija ne podržava
- **THEN** aplikacija prikazuje da polje ne može da popuni i ne dozvoljava potvrdu ako je polje obavezno

### Requirement: Ista pravila kao na serveru
Aplikacija MUST sprečiti potvrdu dok odgovor ne zadovolji pravila po kojima ga server verifikuje: obavezna
polja popunjena, vrednosti u obliku tipa, poštovana pravila formata i opcije. Sporna polja MUST biti istaknuta.

#### Scenario: Nedostaje obavezno polje
- **WHEN** korisnik pokuša da nastavi bez obaveznog polja
- **THEN** ostaje na popunjavanju i sporno polje je istaknuto

#### Scenario: Neispravan format
- **WHEN** korisnik unese JMBG od 12 cifara i pokuša da nastavi
- **THEN** ostaje na popunjavanju uz poruku da JMBG ima 13 cifara

#### Scenario: Prazno neobavezno polje
- **WHEN** korisnik ostavi neobavezno polje prazno i nastavi
- **THEN** prelazi na potvrdu, a to polje nije u odgovoru

### Requirement: Ekran potvrde
Aplikacija SHALL pre čuvanja odgovora prikazati naziv ustanove i tačnu listu polja sa vrednostima koje će biti
predate, i tražiti izričitu potvrdu (OK).

#### Scenario: Potvrda
- **WHEN** korisnik na ekranu potvrde pritisne OK
- **THEN** odgovor sa tačno prikazanim poljima je sačuvan kao pripremljen

#### Scenario: Odustajanje
- **WHEN** korisnik na ekranu potvrde odustane
- **THEN** odgovor nije sačuvan i ništa neće biti predato

### Requirement: Predaje se samo traženo
Aplikacija MUST u odgovor staviti samo polja koja je proces tražio i za koja je korisnik dao vrednost, nikad
ostatak profila.

#### Scenario: Profil ima više od traženog
- **GIVEN** profil sa deset polja i proces koji traži tri
- **WHEN** korisnik potvrdi
- **THEN** odgovor sadrži samo ta tri polja

### Requirement: Pripremljeni odgovori
Aplikacija SHALL potvrđen odgovor čuvati u šifrovanoj lokalnoj bazi kao pripremljen dok ga terminal ne
preuzme ili ga korisnik ne obriše, i prikazati listu pripremljenih odgovora sa ustanovom, procesom i vremenom.

#### Scenario: Priprema unapred
- **GIVEN** korisnik je odgovor potvrdio dan ranije
- **WHEN** otvori aplikaciju na šalteru
- **THEN** odgovor je u listi „Pripremljeno“ i može se izabrati za predaju

#### Scenario: Izmena pripremljenog odgovora
- **WHEN** korisnik otvori pripremljen odgovor, izmeni polje i ponovo potvrdi
- **THEN** stari odgovor je zamenjen novim, sa novim identifikatorom

#### Scenario: Brisanje
- **WHEN** korisnik obriše pripremljen odgovor
- **THEN** odgovor više nije u listi i ne može biti predat

#### Scenario: Ispravka posle odbijanja
- **GIVEN** odgovor koji je predat, a radnik je rekao da nije prihvaćen
- **WHEN** korisnik iz istorije otvori taj proces ponovo
- **THEN** polja su popunjena iz profila, uključujući ono što je tada uneo, i korisnik može da ih ispravi i potvrdi nov odgovor
