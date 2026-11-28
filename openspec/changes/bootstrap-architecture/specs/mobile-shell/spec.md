# Spec Delta

## Purpose

Osnova Android aplikacija: aplikacija korisnika koja se pokreće, ima šifrovano lokalno skladište u kojem će
živeti profil i zna da li telefon može da preda podatke terminalu; i aplikacija terminala koja zna kom šalteru pripada.

## ADDED Requirements

### Requirement: Pokretanje i navigacija aplikacije korisnika
Aplikacija korisnika SHALL se pokrenuti na Android telefonu i ponuditi četiri dela: Profil, Skeniraj,
Pripremljeno i Istorija, sa tekstom na srpskom jeziku (latinica).

#### Scenario: Prvo pokretanje
- **WHEN** korisnik prvi put otvori aplikaciju
- **THEN** vidi početni ekran i može da pređe na svaki od četiri dela

#### Scenario: Rad bez interneta
- **GIVEN** telefon bez veze sa internetom
- **WHEN** korisnik otvori aplikaciju
- **THEN** aplikacija se pokreće i delovi Profil, Pripremljeno i Istorija su dostupni

### Requirement: Šifrovano lokalno skladište
Aplikacija korisnika SHALL sve podatke korisnika čuvati u lokalnoj bazi koja je šifrovana ključem generisanim
na uređaju. Ključ MUST biti zaštićen sigurnim skladištem uređaja i MUST NOT napustiti telefon.

#### Scenario: Prvo pokretanje pravi ključ i bazu
- **WHEN** se aplikacija prvi put pokrene
- **THEN** generiše se ključ, zaštićen sigurnim skladištem uređaja, i pravi se šifrovana baza

#### Scenario: Sledeće pokretanje koristi isti ključ
- **WHEN** se aplikacija ponovo pokrene
- **THEN** baza se otvara postojećim ključem i ranije sačuvani podaci su dostupni

#### Scenario: Fajl baze van aplikacije
- **WHEN** se fajl baze otvori bez ključa
- **THEN** sadržaj nije čitljiv

### Requirement: Katalog polja u aplikaciji
Aplikacija korisnika SHALL sadržati katalog polja u samom paketu, isti kao u repou, tako da ključeve i oznake
polja poznaje i bez veze sa serverom.

#### Scenario: Prikaz ključeva bez mreže
- **GIVEN** telefon bez veze sa internetom
- **WHEN** korisnik otvori deo Profil
- **THEN** aplikacija prikazuje polja profila sa oznakama iz kataloga, grupisana po grupama kataloga

#### Scenario: Isti ključevi kao u repou
- **WHEN** se uporede ključevi koje aplikacija poznaje sa katalogom u repou
- **THEN** skupovi su identični

### Requirement: Provera mogućnosti predaje preko NFC-a
Aplikacija korisnika SHALL utvrditi da li telefon može da preda podatke terminalu (podržava emulaciju kartice
i NFC je uključen) i jasno prikazati ishod na srpskom jeziku.

#### Scenario: Telefon spreman za predaju
- **WHEN** korisnik otvori deo Pripremljeno na telefonu koji podržava emulaciju kartice i ima uključen NFC
- **THEN** aplikacija prikazuje da je predaja terminalu moguća

#### Scenario: NFC isključen
- **WHEN** korisnik otvori deo Pripremljeno na telefonu sa isključenim NFC-om
- **THEN** aplikacija prikazuje da NFC treba uključiti i nudi prečicu do podešavanja

#### Scenario: Telefon bez podrške
- **WHEN** korisnik otvori deo Pripremljeno na telefonu koji ne podržava emulaciju kartice
- **THEN** aplikacija prikazuje da ovaj telefon ne može da preda podatke terminalu

### Requirement: Mogućnosti koje još nisu isporučene
Aplikacija korisnika SHALL za skeniranje procesa i predaju terminalu, dok nisu isporučeni, prikazati da
mogućnost još nije dostupna, bez greške i bez slanja ikakvih podataka.

#### Scenario: Skeniranje pre isporuke
- **WHEN** korisnik otvori deo Skeniraj pre nego što je tok popunjavanja isporučen
- **THEN** aplikacija prikazuje da mogućnost još nije dostupna

### Requirement: Podešavanje terminala
Aplikacija terminala SHALL omogućiti unos i čuvanje adrese servera i ključa šaltera, proveriti ih prema
serveru i prikazati kom šalteru i ustanovi terminal pripada.

#### Scenario: Ispravna podešavanja
- **GIVEN** uneta adresa servera u istoj mreži i ispravan ključ šaltera
- **WHEN** se pokrene provera
- **THEN** terminal prikazuje naziv šaltera i ustanove

#### Scenario: Pogrešan ključ
- **WHEN** se pokrene provera sa nepoznatim ključem šaltera
- **THEN** terminal prikazuje da ključ nije ispravan

#### Scenario: Server nije dostupan
- **GIVEN** uneta adresa na kojoj nema servera
- **WHEN** se pokrene provera
- **THEN** terminal u roku od deset sekundi prikazuje da server nije dostupan

#### Scenario: Podešavanja ostaju sačuvana
- **WHEN** se terminal ponovo pokrene
- **THEN** sačuvana adresa i ključ su i dalje podešeni, a ključ nije prikazan u čitljivom obliku
