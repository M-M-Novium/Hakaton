# Spec Delta

## Purpose

Određuje ko sme da koristi službeni deo TapNi sistema: kako se osoblje ustanove prijavljuje, šta koja uloga
sme, i kako se NFC terminal šaltera predstavlja serveru.

## ADDED Requirements

### Requirement: Prijava osoblja
Sistem SHALL omogućiti osoblju ustanove da se prijavi korisničkim imenom i lozinkom i dobije vremenski
ograničen token pristupa koji nosi identitet, ulogu, ustanovu i (za službenika) šalter.

#### Scenario: Ispravni podaci
- **WHEN** službenik pošalje ispravno korisničko ime i lozinku
- **THEN** dobija token pristupa i podatke o svom nalogu: ime, ulogu, ustanovu i šalter

#### Scenario: Pogrešna lozinka
- **WHEN** se pošalje postojeće korisničko ime sa pogrešnom lozinkom
- **THEN** prijava se odbija porukom koja ne otkriva da li nalog postoji

#### Scenario: Istekao token
- **WHEN** se pozove zaštićena ruta sa tokenom kojem je istekao rok
- **THEN** zahtev se odbija kao neprijavljen

### Requirement: Zaštićene rute zahtevaju prijavu
API SHALL odbiti kao neprijavljen svaki zahtev ka službenim rutama koji nema važeći token. Javne su samo
provera zdravlja, katalog polja i sama prijava.

#### Scenario: Poziv bez tokena
- **WHEN** se službena ruta pozove bez tokena
- **THEN** odgovor je „neprijavljen“

#### Scenario: Javna ruta
- **WHEN** se katalog polja zatraži bez tokena
- **THEN** zahtev uspeva

### Requirement: Uloge službenik i admin
Sistem SHALL razlikovati uloge `clerk` (službenik) i `admin` (admin ustanove). Rad sa sesijama i podnescima
pripada službeniku, a rad sa obrascima, mapiranjima i paketima adminu; pristup ruti druge uloge MUST biti odbijen.

#### Scenario: Službenik na admin ruti
- **WHEN** prijavljen službenik pozove rutu za obrasce
- **THEN** odgovor je „zabranjeno“

#### Scenario: Admin na svojoj ruti
- **WHEN** prijavljen admin pozove rutu za obrasce
- **THEN** zahtev prolazi proveru pristupa

### Requirement: WebApp prati stanje prijave
WebApp SHALL neprijavljenog posetioca uputiti na stranicu za prijavu, a prijavljenom prikazati samo delove
namenjene njegovoj ulozi i omogućiti odjavu.

#### Scenario: Neprijavljen posetilac
- **WHEN** neprijavljen posetilac otvori stranicu šaltera
- **THEN** preusmeren je na prijavu

#### Scenario: Službenik posle prijave
- **WHEN** se službenik uspešno prijavi
- **THEN** vidi radni prostor šaltera, a admin deo mu nije ponuđen

#### Scenario: Odjava
- **WHEN** se prijavljeni korisnik odjavi
- **THEN** token se uklanja iz pregledača i zaštićene stranice više nisu dostupne

### Requirement: Identitet terminala
NFC terminal SHALL se serveru predstavljati tajnim ključem svog šaltera. Server MUST terminalu dozvoliti
pristup samo podacima tog šaltera i odbiti nepoznat ili izostavljen ključ.

#### Scenario: Ispravan ključ šaltera
- **WHEN** terminal pošalje zahtev sa ispravnim ključem šaltera
- **THEN** server ga prepoznaje kao terminal tog šaltera

#### Scenario: Nepoznat ključ
- **WHEN** terminal pošalje zahtev sa nepoznatim ključem
- **THEN** zahtev se odbija kao neprijavljen

### Requirement: Čuvanje tajni osoblja i šaltera
Sistem MUST čuvati lozinke osoblja i ključeve šaltera isključivo kao heš. Početne vrednosti za demo naloge i
demo šalter dolaze iz podešavanja okruženja, ne iz koda.

#### Scenario: Pregled baze
- **WHEN** se pregledaju zapisi naloga i šaltera u bazi
- **THEN** nijedna lozinka ni ključ šaltera nisu sačuvani u čitljivom obliku
