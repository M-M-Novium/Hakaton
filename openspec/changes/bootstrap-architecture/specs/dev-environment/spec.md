# Spec Delta

## Purpose

Omogućava da svaki član tima i demo računar podignu ceo TapNi sistem na isti način, sa pripremljenom bazom,
demo podacima i jasnim izveštajem o tome da li su delovi sistema međusobno povezani.

## ADDED Requirements

### Requirement: Pokretanje sistema jednom komandom
Sistem SHALL omogućiti da se baza, API i analizator podignu jednom komandom iz korena repoa, bez ručnog
podešavanja osim kopiranja primera fajla sa podešavanjima.

#### Scenario: Čist start na novom računaru
- **GIVEN** svež klon repoa i `.env` napravljen od `.env.example`
- **WHEN** se pokrene komanda za podizanje sistema
- **THEN** baza, API i analizator rade i svaki se prijavljuje kao zdrav

#### Scenario: Ponovno pokretanje čuva podatke
- **GIVEN** sistem koji je ranije bio pokrenut
- **WHEN** se zaustavi i ponovo pokrene
- **THEN** podaci u bazi su sačuvani i sistem se podiže bez greške

### Requirement: Priprema baze pri pokretanju
API SHALL pri pokretanju dovesti šemu baze na aktuelnu verziju i obezbediti demo podatke: jednu izmišljenu
ustanovu, jedan šalter i po jedan nalog službenika i admina.

#### Scenario: Prazna baza
- **WHEN** se API pokrene nad praznom bazom
- **THEN** šema je napravljena i demo ustanova, šalter i nalozi postoje

#### Scenario: Već pripremljena baza
- **WHEN** se API pokrene nad bazom koja već ima demo podatke
- **THEN** demo podaci nisu duplirani

### Requirement: Izveštaj o zdravlju
API SHALL na javnoj adresi za proveru zdravlja prijaviti sopstveno stanje i odvojeno stanje baze i analizatora.

#### Scenario: Sve radi
- **WHEN** se zatraži provera zdravlja dok baza i analizator rade
- **THEN** odgovor je uspešan i navodi da su API, baza i analizator dostupni

#### Scenario: Analizator nije dostupan
- **WHEN** se zatraži provera zdravlja dok analizator ne radi
- **THEN** odgovor označava analizator kao nedostupan, a ostale delove prijavljuje nezavisno

### Requirement: Podesive adrese i tajne
Sistem SHALL čitati adrese servisa i sve tajne iz okruženja. Repo MUST NOT sadržati stvarne tajne ni API ključeve;
primer podešavanja sadrži samo demo vrednosti.

#### Scenario: Pristup sa drugog uređaja u lokalnoj mreži
- **GIVEN** adresa servera postavljena na adresu računara u lokalnoj mreži
- **WHEN** WebApp, simulator terminala ili mobilna aplikacija sa drugog uređaja pozovu API
- **THEN** zahtev uspeva bez izmene koda

#### Scenario: Fajl sa tajnama nije u repou
- **WHEN** se pregleda sadržaj repoa
- **THEN** fajl sa stvarnim podešavanjima nije praćen, a postoji primer sa demo vrednostima

### Requirement: Neimplementirane mogućnosti se jasno javljaju
API SHALL na svakoj ruti koja je rezervisana za mogućnost koja još nije isporučena odgovoriti statusom
„nije implementirano“ u standardnom obliku greške, umesto praznog ili lažno uspešnog odgovora.

#### Scenario: Poziv rezervisane rute
- **GIVEN** prijavljen korisnik sa ulogom kojoj ruta pripada
- **WHEN** pozove rutu mogućnosti koja još nije isporučena
- **THEN** dobija odgovor „nije implementirano“ sa čitljivim opisom
