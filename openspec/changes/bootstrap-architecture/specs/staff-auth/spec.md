# Spec Delta

## Purpose

Određuje ko sme da koristi službeni deo TapNi sistema: kako se šalterski radnik prijavljuje i kako se NFC
terminal šaltera predstavlja serveru.

## ADDED Requirements

### Requirement: Prijava šalterskog radnika
Sistem SHALL omogućiti šalterskom radniku da se prijavi korisničkim imenom i lozinkom i dobije vremenski
ograničen token pristupa koji nosi njegov identitet, ustanovu i šalter.

#### Scenario: Ispravni podaci
- **WHEN** radnik pošalje ispravno korisničko ime i lozinku
- **THEN** dobija token pristupa i podatke o svom nalogu: ime, ustanovu i šalter

#### Scenario: Pogrešna lozinka
- **WHEN** se pošalje postojeće korisničko ime sa pogrešnom lozinkom
- **THEN** prijava se odbija porukom koja ne otkriva da li nalog postoji

#### Scenario: Istekao token
- **WHEN** se pozove zaštićena ruta sa tokenom kojem je istekao rok
- **THEN** zahtev se odbija kao neprijavljen

### Requirement: Zaštićene rute zahtevaju prijavu
API SHALL odbiti kao neprijavljen svaki zahtev ka službenim rutama koji nema važeći token. Bez prijave su
dostupni samo provera zdravlja, katalog polja, sama prijava i javni podaci namenjeni aplikaciji korisnika.

#### Scenario: Poziv bez tokena
- **WHEN** se službena ruta pozove bez tokena
- **THEN** odgovor je „neprijavljen“

#### Scenario: Javna ruta
- **WHEN** se katalog polja zatraži bez tokena
- **THEN** zahtev uspeva

### Requirement: Jedna uloga osoblja
Sistem SHALL imati jednu ulogu osoblja, šalterskog radnika, koja sme i da obrađuje podneske svog šaltera i da
održava obrasce i procese svoje ustanove. Svaki radnik MUST biti vezan za jedan šalter.

#### Scenario: Radnik na ruti obrazaca
- **WHEN** prijavljen radnik pozove rutu za obrasce
- **THEN** zahtev prolazi proveru pristupa

#### Scenario: Radnik na ruti podnesaka
- **WHEN** prijavljen radnik pozove rutu za podneske
- **THEN** zahtev prolazi proveru pristupa i odnosi se na njegov šalter

### Requirement: WebApp prati stanje prijave
WebApp SHALL neprijavljenog posetioca uputiti na stranicu za prijavu, a prijavljenom radniku prikazati sve
delove aplikacije i omogućiti odjavu.

#### Scenario: Neprijavljen posetilac
- **WHEN** neprijavljen posetilac otvori stranicu šaltera
- **THEN** preusmeren je na prijavu

#### Scenario: Radnik posle prijave
- **WHEN** se radnik uspešno prijavi
- **THEN** vidi radni prostor šaltera i može da pređe na obrasce, procese i stanje sistema

#### Scenario: Odjava
- **WHEN** se prijavljeni radnik odjavi
- **THEN** token se uklanja iz pregledača i zaštićene stranice više nisu dostupne

### Requirement: Identitet terminala
NFC terminal SHALL se serveru predstavljati tajnim ključem svog šaltera. Server MUST iz ključa odrediti šalter
i ustanovu, dozvoliti terminalu samo rute namenjene terminalu i odbiti nepoznat ili izostavljen ključ.

#### Scenario: Ispravan ključ šaltera
- **WHEN** terminal pošalje zahtev sa ispravnim ključem šaltera
- **THEN** server ga prepoznaje kao terminal tog šaltera i vraća naziv šaltera i ustanove

#### Scenario: Nepoznat ključ
- **WHEN** terminal pošalje zahtev sa nepoznatim ključem
- **THEN** zahtev se odbija kao neprijavljen

#### Scenario: Ključ šaltera na ruti radnika
- **WHEN** se ruta za radnika pozove sa ključem šaltera umesto tokena
- **THEN** zahtev se odbija kao neprijavljen

### Requirement: Čuvanje tajni osoblja i šaltera
Sistem MUST čuvati lozinke radnika i ključeve šaltera isključivo kao heš. Početne vrednosti za demo nalog i
demo šalter dolaze iz podešavanja okruženja, ne iz koda.

#### Scenario: Pregled baze
- **WHEN** se pregledaju zapisi naloga i šaltera u bazi
- **THEN** nijedna lozinka ni ključ šaltera nisu sačuvani u čitljivom obliku
