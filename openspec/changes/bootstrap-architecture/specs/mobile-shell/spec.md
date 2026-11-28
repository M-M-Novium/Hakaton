# Spec Delta

## Purpose

Osnova mobilne aplikacije korisnika: pokretanje i navigacija, šifrovano lokalno skladište u kojem će živeti
profil, podešavanje adrese servera i izbor načina prenosa (NFC ili HTTP) na koji se oslanjaju tokovi popunjavanja.

## ADDED Requirements

### Requirement: Pokretanje i navigacija
Mobilna aplikacija SHALL se pokrenuti na Android telefonu i ponuditi četiri dela: Profil, Tap, Istorija i
Podešavanja, sa tekstom na srpskom jeziku (latinica).

#### Scenario: Prvo pokretanje
- **WHEN** korisnik prvi put otvori aplikaciju
- **THEN** vidi početni ekran i može da pređe na svaki od četiri dela

#### Scenario: Rad bez interneta
- **GIVEN** telefon bez veze sa internetom
- **WHEN** korisnik otvori aplikaciju
- **THEN** aplikacija se pokreće i delovi Profil, Istorija i Podešavanja su dostupni

### Requirement: Šifrovano lokalno skladište
Aplikacija SHALL sve podatke korisnika čuvati u lokalnoj bazi koja je šifrovana ključem generisanim na
uređaju. Ključ MUST biti sačuvan u sigurnom skladištu uređaja i MUST NOT napustiti telefon.

#### Scenario: Prvo pokretanje pravi ključ i bazu
- **WHEN** se aplikacija prvi put pokrene
- **THEN** generiše se ključ, čuva u sigurnom skladištu uređaja i pravi se šifrovana baza

#### Scenario: Sledeće pokretanje koristi isti ključ
- **WHEN** se aplikacija ponovo pokrene
- **THEN** baza se otvara postojećim ključem i ranije sačuvani podaci su dostupni

#### Scenario: Fajl baze van aplikacije
- **WHEN** se fajl baze otvori bez ključa
- **THEN** sadržaj nije čitljiv

### Requirement: Lokalni podaci ne idu na server bez potvrde
Aplikacija MUST NOT poslati nijedan podatak iz lokalne baze na server ili terminal bez izričite potvrde
korisnika. Provera veze sa serverom MUST NOT sadržati podatke korisnika.

#### Scenario: Provera veze
- **WHEN** korisnik u Podešavanjima pokrene proveru veze
- **THEN** zahtev ka serveru ne sadrži nijedan podatak iz profila

### Requirement: Podešavanje adrese servera
Aplikacija SHALL omogućiti korisniku da unese i sačuva adresu servera i da proveri da li je server dostupan,
sa jasnim ishodom na srpskom jeziku.

#### Scenario: Server je dostupan
- **GIVEN** uneta ispravna adresa servera u istoj mreži
- **WHEN** korisnik pokrene proveru veze
- **THEN** aplikacija prikazuje da je server dostupan

#### Scenario: Server nije dostupan
- **GIVEN** uneta adresa na kojoj nema servera
- **WHEN** korisnik pokrene proveru veze
- **THEN** aplikacija u roku od deset sekundi prikazuje da server nije dostupan

#### Scenario: Adresa ostaje sačuvana
- **WHEN** korisnik sačuva adresu i ponovo pokrene aplikaciju
- **THEN** sačuvana adresa je i dalje podešena

### Requirement: Izbor načina prenosa
Aplikacija SHALL podržati dva načina prenosa ka šalteru, NFC i HTTP, iza istog ponašanja prema ostatku
aplikacije, i prikazati korisniku koji su načini trenutno dostupni na uređaju.

#### Scenario: Telefon sa uključenim NFC-om
- **WHEN** korisnik otvori deo Tap na telefonu sa uključenim NFC-om
- **THEN** aplikacija prikazuje da su dostupni NFC i QR način

#### Scenario: Telefon bez NFC-a ili sa isključenim NFC-om
- **WHEN** korisnik otvori deo Tap na telefonu koji nema NFC ili mu je NFC isključen
- **THEN** aplikacija prikazuje da je dostupan samo QR način i objašnjava zašto

#### Scenario: Prenos još nije isporučen
- **WHEN** korisnik pokuša da započne prenos pre nego što je tok popunjavanja isporučen
- **THEN** aplikacija prikazuje da ta mogućnost još nije dostupna, bez greške i bez slanja podataka

### Requirement: Katalog polja u aplikaciji
Aplikacija SHALL sadržati katalog polja u samom paketu, tako da ključeve i oznake polja poznaje i bez veze sa serverom.

#### Scenario: Prikaz ključeva bez mreže
- **GIVEN** telefon bez veze sa internetom
- **WHEN** korisnik otvori deo Profil
- **THEN** aplikacija prikazuje polja profila sa oznakama iz kataloga
