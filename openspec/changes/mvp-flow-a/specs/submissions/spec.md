# Spec Delta

## Purpose

Podnesak su podaci koje je korisnik potvrdio za jednu sesiju. Ova mogućnost određuje kako server prima,
proverava, privremeno čuva i briše podneske, tako da ustanova dobije samo ono što je tražila i samo dok joj treba.

## ADDED Requirements

### Requirement: Prijem podneska za aktivnu sesiju
Sistem SHALL prihvatiti šifrovan omotač samo za sesiju u stanju `waiting` kojoj nije istekao rok, dešifrovati
ga privatnim ključem te sesije i, ako je podnesak ispravan, prevesti sesiju u stanje `received`.

#### Scenario: Ispravan podnesak
- **GIVEN** sesija koja čeka
- **WHEN** stigne ispravno šifrovan i ispravan podnesak
- **THEN** podnesak je prihvaćen, sesija je u stanju `received`, a pošiljalac dobija potvrdu prijema

#### Scenario: Istekla sesija
- **WHEN** omotač stigne za sesiju kojoj je istekao rok
- **THEN** odbija se sa razlogom „sesija je istekla“

#### Scenario: Omotač ne može da se dešifruje
- **WHEN** stigne omotač koji je izmenjen ili šifrovan drugim ključem
- **THEN** odbija se sa razlogom „podaci nisu čitljivi“, a sesija ostaje u stanju `waiting`

### Requirement: Jedan podnesak po sesiji
Sesija MUST primiti najviše jedan podnesak. Drugačiji omotač za istu sesiju SHALL biti odbijen bez izmene
prvog podneska, a ponovljen isti omotač SHALL dobiti istu potvrdu prijema bez novog podneska.

#### Scenario: Drugi podnesak
- **GIVEN** sesija u stanju `received`
- **WHEN** stigne drugačiji omotač za tu sesiju
- **THEN** odbija se sa razlogom „sesija je već iskorišćena“

#### Scenario: Ponovljen isti omotač
- **GIVEN** sesija u stanju `received`
- **WHEN** isti omotač stigne ponovo jer pošiljalac nije dobio odgovor
- **THEN** pošiljalac dobija potvrdu prijema, a podnesak ostaje jedan

#### Scenario: Dva omotača istovremeno
- **WHEN** dva omotača za istu sesiju stignu u istom trenutku
- **THEN** tačno jedan je prihvaćen

### Requirement: Samo tražena polja
Sistem MUST odbiti podnesak koji sadrži ključ koji sesija nije tražila, i MUST NOT sačuvati nijedan deo takvog podneska.

#### Scenario: Višak polja
- **GIVEN** sesija koja traži ime i prezime
- **WHEN** stigne podnesak koji sadrži i JMBG
- **THEN** podnesak se odbija sa razlogom „polje nije traženo“ i ništa nije sačuvano

### Requirement: Provera vrednosti
Sistem SHALL proveriti da podnesak sadrži sva obavezna polja sesije i da svaka vrednost odgovara tipu polja i
pravilu formata iz kataloga. Odbijanje MUST navesti ključeve spornih polja, bez njihovih vrednosti.

#### Scenario: Nedostaje obavezno polje
- **WHEN** podnesak nema vrednost za obavezno polje
- **THEN** odbija se i odgovor navodi ključ tog polja

#### Scenario: Neispravan format
- **WHEN** podnesak sadrži JMBG od 12 cifara
- **THEN** odbija se i odgovor navodi `personal.jmbg`, bez vrednosti

#### Scenario: Sesija ostaje otvorena posle odbijanja
- **GIVEN** podnesak odbijen zbog neispravne vrednosti
- **WHEN** korisnik ispravi podatak i pošalje ponovo pre isteka roka
- **THEN** novi podnesak je prihvaćen

### Requirement: Dva puta prijema
Sistem SHALL primati omotače na dva puta: od terminala šaltera kojem sesija pripada (uz ključ šaltera) i
direktno od telefona (uz jednokratni token sesije). Pravila prijema i provere MUST biti ista na oba puta.

#### Scenario: Relej preko terminala
- **WHEN** terminal šaltera prosledi omotač za sesiju svog šaltera
- **THEN** omotač se obrađuje kao i svaki drugi

#### Scenario: Terminal drugog šaltera
- **WHEN** terminal šaltera B prosledi omotač za sesiju šaltera A
- **THEN** zahtev se odbija

#### Scenario: Direktno sa telefona
- **WHEN** telefon pošalje omotač sa ispravnim tokenom sesije
- **THEN** omotač se obrađuje kao i svaki drugi

### Requirement: Obaveštenje službenika
Sistem SHALL čim je podnesak prihvaćen obavestiti WebApp službenika tog šaltera preko kanala uživo da je
podnesak stigao i da su dokumenti spremni ili da njihovo pravljenje nije uspelo.

#### Scenario: Podnesak stigao
- **GIVEN** WebApp službenika sa sesijom koja čeka
- **WHEN** podnesak bude prihvaćen
- **THEN** WebApp u roku od tri sekunde prikazuje da je podnesak stigao

### Requirement: Pristup podnesku
Sistem SHALL podatke i dokumente podneska dati samo službeniku šaltera kojem sesija pripada.

#### Scenario: Službenik svog šaltera
- **WHEN** službenik zatraži podnesak sesije svog šaltera
- **THEN** dobija podatke po poljima i listu dokumenata

#### Scenario: Službenik drugog šaltera
- **WHEN** službenik drugog šaltera zatraži isti podnesak
- **THEN** zahtev se odbija

### Requirement: Brisanje posle štampe
Sistem SHALL kad službenik označi podnesak kao odštampan prevesti sesiju u stanje `printed` i trajno obrisati
podatke podneska, popunjene dokumente i privatni ključ sesije.

#### Scenario: Označavanje kao odštampano
- **WHEN** službenik označi podnesak kao odštampan
- **THEN** sesija je u stanju `printed`, a podaci i dokumenti više ne postoje na serveru

#### Scenario: Pristup posle brisanja
- **WHEN** se podnesak zatraži posle označavanja kao odštampan
- **THEN** sistem odgovara da podnesak više ne postoji

### Requirement: Brisanje najkasnije posle 24 sata
Sistem MUST trajno obrisati svaki podnesak, njegove dokumente i ključeve sesije najkasnije 24 sata posle
prijema, i ako nikad nije označen kao odštampan.

#### Scenario: Zaboravljen podnesak
- **GIVEN** podnesak primljen pre više od 24 sata koji nije označen kao odštampan
- **WHEN** prođe redovno čišćenje
- **THEN** podnesak, dokumenti i ključevi sesije su obrisani

### Requirement: Lični podaci nisu u logovima
Sistem MUST NOT upisati vrednosti polja iz podneska u logove, poruke o greškama ni obaveštenja kanala uživo.
Obaveštenja nose samo identifikatore i stanje.

#### Scenario: Odbijen podnesak
- **WHEN** podnesak bude odbijen zbog neispravne vrednosti
- **THEN** log sadrži identifikator sesije i ključ polja, ali ne i vrednost
