# Spec Delta

## Purpose

Podnesak je odgovor korisnika koji je terminal predao serveru. Ova mogućnost određuje kako server prima,
verifikuje, privremeno čuva i briše podneske, tako da ustanova dobije samo ono što je tražila i samo dok joj treba.

## ADDED Requirements

### Requirement: Prijem odgovora od terminala
Sistem SHALL prihvatiti odgovor korisnika samo od terminala koji se predstavio ispravnim ključem šaltera, i
vezati podnesak za šalter tog terminala.

#### Scenario: Terminal sa ispravnim ključem
- **WHEN** terminal šaltera preda ispravan odgovor
- **THEN** odgovor je prihvaćen, podnesak pripada tom šalteru, a terminal dobija potvrdu prijema

#### Scenario: Bez ključa šaltera
- **WHEN** odgovor stigne bez ključa šaltera ili sa nepoznatim ključem
- **THEN** zahtev se odbija kao neprijavljen i ništa nije sačuvano

#### Scenario: Proces druge ustanove
- **WHEN** terminal preda odgovor za proces koji ne pripada ustanovi njegovog šaltera
- **THEN** zahtev se odbija kao da proces ne postoji

#### Scenario: Telo nije odgovor
- **WHEN** terminal pošalje sadržaj koji nije u obliku odgovora korisnika
- **THEN** zahtev se odbija kao neispravan i ništa nije sačuvano

### Requirement: Verifikacija odgovora
Sistem SHALL svaki primljen odgovor verifikovati prema trenutnim poljima procesa: samo tražena polja, sva
obavezna polja prisutna, vrednost u obliku tipa polja, poštovana pravila formata iz kataloga i ponuđene opcije.

#### Scenario: Ispravan odgovor
- **WHEN** stigne odgovor koji sadrži sva obavezna polja procesa u ispravnom obliku
- **THEN** verifikacija prolazi i podnesak je u stanju „primljen“

#### Scenario: Nedostaje obavezno polje
- **WHEN** odgovor nema vrednost za obavezno polje
- **THEN** verifikacija ne prolazi i sporno polje je navedeno sa razlogom „obavezno“

#### Scenario: Neispravan format
- **WHEN** odgovor sadrži JMBG od 12 cifara
- **THEN** verifikacija ne prolazi i navodi `personal.jmbg` sa razlogom „format“

#### Scenario: Višak polja
- **GIVEN** proces koji traži ime i prezime
- **WHEN** stigne odgovor koji sadrži i JMBG
- **THEN** verifikacija ne prolazi i navodi to polje sa razlogom „nije traženo“

#### Scenario: Vrednost van opcija
- **WHEN** polje izbora ima vrednost koja nije među ponuđenim opcijama
- **THEN** verifikacija ne prolazi i navodi to polje sa razlogom „opcija“

### Requirement: Odbijen odgovor ne ostavlja lične podatke
Kad verifikacija ne prođe, sistem MUST NOT sačuvati nijednu vrednost iz odgovora. Sistem SHALL zabeležiti samo
da je odgovor odbijen, za koji proces i koja polja su sporna, i to javiti terminalu i radniku.

#### Scenario: Odbijanje
- **WHEN** verifikacija ne prođe
- **THEN** terminal dobija odbijanje sa spiskom spornih polja bez vrednosti, a u listi šaltera se pojavljuje odbijen podnesak

#### Scenario: Radnik otvara odbijen podnesak
- **WHEN** radnik otvori odbijen podnesak
- **THEN** vidi oznake spornih polja i razlog za svako, bez ijedne vrednosti

### Requirement: Idempotentan prijem
Odgovor nosi identifikator koji je dodelio telefon. Sistem MUST za isti identifikator napraviti najviše jedan
podnesak; ponovljen isti odgovor SHALL dobiti istu potvrdu bez novog podneska.

#### Scenario: Ponovljeno slanje
- **GIVEN** odgovor koji je već primljen
- **WHEN** terminal pošalje isti odgovor ponovo jer nije dobio potvrdu
- **THEN** dobija potvrdu sa oznakom da je duplikat, a podnesak ostaje jedan

#### Scenario: Dva ista odgovora istovremeno
- **WHEN** isti odgovor stigne dva puta u istom trenutku
- **THEN** nastaje tačno jedan podnesak

#### Scenario: Već obrađen podnesak
- **GIVEN** podnesak koji je odštampan ili odbačen
- **WHEN** terminal ponovo pošalje odgovor sa istim identifikatorom
- **THEN** zahtev se odbija sa razlogom „već obrađeno“ i podaci se ne čuvaju ponovo

#### Scenario: Ispravljen odgovor
- **GIVEN** odgovor koji je odbijen
- **WHEN** korisnik ispravi podatke i terminal preda odgovor sa novim identifikatorom
- **THEN** nastaje nov podnesak, nezavisan od odbijenog

### Requirement: Lista podnesaka šaltera
Sistem SHALL za svaki šalter voditi listu podnesaka koji čekaju radnika, po redosledu prijema. Novi podnesak
MUST NOT biti odbijen zato što prethodni još nije obrađen.

#### Scenario: Dva podneska zaredom
- **WHEN** dva korisnika jedan za drugim predaju odgovore na istom šalteru
- **THEN** oba podneska su u listi tog šaltera, stariji prvi

#### Scenario: Lista bez ličnih podataka
- **WHEN** radnik zatraži listu podnesaka
- **THEN** stavke nose naziv procesa, vreme prijema i stanje, bez vrednosti polja

### Requirement: Obaveštenje radnika
Sistem SHALL čim je odgovor obrađen (prihvaćen ili odbijen) obavestiti WebApp tog šaltera preko kanala uživo.
Obaveštenje MUST NOT nositi vrednosti polja.

#### Scenario: Podnesak stigao
- **GIVEN** WebApp radnika sa uspostavljenom vezom
- **WHEN** terminal njegovog šaltera preda odgovor
- **THEN** WebApp u roku od tri sekunde prikazuje novu stavku u listi

#### Scenario: Drugi šalter
- **WHEN** terminal šaltera A preda odgovor
- **THEN** WebApp šaltera B ne dobija obaveštenje

### Requirement: Pristup podnesku
Sistem SHALL podatke i dokumente podneska dati samo radniku šaltera kojem podnesak pripada.

#### Scenario: Radnik svog šaltera
- **WHEN** radnik zatraži primljen podnesak svog šaltera
- **THEN** dobija podatke po poljima sa oznakama i listu dokumenata

#### Scenario: Radnik drugog šaltera
- **WHEN** radnik drugog šaltera zatraži isti podnesak
- **THEN** sistem odgovara kao da podnesak ne postoji

### Requirement: Brisanje posle štampe
Sistem SHALL kad radnik označi podnesak kao odštampan trajno obrisati podatke podneska, primljeni JSON i
popunjene dokumente.

#### Scenario: Označavanje kao odštampano
- **WHEN** radnik označi podnesak kao odštampan
- **THEN** podaci i dokumenti više ne postoje na serveru i podnesak nije u listi

#### Scenario: Pristup posle brisanja
- **WHEN** se podnesak zatraži posle označavanja kao odštampan
- **THEN** sistem odgovara da podnesak ne postoji

### Requirement: Odbacivanje podneska
Sistem SHALL omogućiti radniku da odbaci podnesak bez štampe (odbijen odgovor ili stranka je odustala), uz isto
trajno brisanje.

#### Scenario: Odbacivanje odbijenog
- **WHEN** radnik odbaci odbijen podnesak
- **THEN** podnesak više nije u listi šaltera

#### Scenario: Odbacivanje primljenog
- **WHEN** radnik odbaci primljen podnesak
- **THEN** podaci i dokumenti su trajno obrisani

### Requirement: Brisanje najkasnije posle 24 sata
Sistem MUST trajno obrisati svaki podnesak i njegove dokumente najkasnije 24 sata posle prijema, i ako nikad
nije označen kao odštampan.

#### Scenario: Zaboravljen podnesak
- **GIVEN** podnesak primljen pre više od 24 sata
- **WHEN** prođe redovno čišćenje
- **THEN** podnesak i dokumenti su obrisani, a WebApp šaltera ga uklanja iz liste

### Requirement: Lični podaci nisu u logovima
Sistem MUST NOT upisati vrednosti polja iz odgovora u logove, poruke o greškama ni obaveštenja kanala uživo.

#### Scenario: Odbijen odgovor
- **WHEN** odgovor bude odbijen zbog neispravne vrednosti
- **THEN** log sadrži identifikator podneska i ključ polja, ali ne i vrednost
