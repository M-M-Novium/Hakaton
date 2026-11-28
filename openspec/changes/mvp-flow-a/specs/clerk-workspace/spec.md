# Spec Delta

## Purpose

Radni prostor službenika je deo WebApp-a u kojem službenik vodi jednu stranku od izbora usluge do odštampanog
dokumenta, bez prekucavanja i bez osvežavanja stranice.

## ADDED Requirements

### Requirement: Izbor paketa i otvaranje sesije
WebApp SHALL prijavljenom službeniku prikazati pakete njegove ustanove i omogućiti da jednim izborom otvori
sesiju za svoj šalter.

#### Scenario: Otvaranje sesije
- **WHEN** službenik izabere paket „Upis na master“
- **THEN** WebApp prikazuje da sesija čeka stranku

#### Scenario: Nema paketa
- **WHEN** ustanova nema nijedan paket
- **THEN** WebApp prikazuje objašnjenje umesto prazne liste

### Requirement: Prikaz sesije koja čeka
WebApp SHALL za sesiju koja čeka prikazati naziv usluge, QR kod sesije, preostalo vreme i stanje terminala
šaltera, i omogućiti otkazivanje.

#### Scenario: QR kod i odbrojavanje
- **WHEN** je sesija otvorena
- **THEN** prikazani su QR kod koji mobilna aplikacija može da skenira i vreme do isteka

#### Scenario: Terminal nije povezan
- **GIVEN** terminal šaltera nije povezan
- **WHEN** je sesija otvorena
- **THEN** WebApp prikazuje da je dostupan samo QR način

#### Scenario: Otkazivanje
- **WHEN** službenik otkaže sesiju
- **THEN** QR kod nestaje i ponovo je ponuđen izbor paketa

### Requirement: Istek sesije
WebApp SHALL kad sesiji istekne rok prestati da prikazuje QR kod i ponuditi otvaranje nove sesije za isti paket.

#### Scenario: Istek
- **WHEN** preostalo vreme dođe do nule
- **THEN** QR kod nije prikazan i ponuđeno je „Otvori ponovo“

### Requirement: Prijem podneska uživo
WebApp SHALL bez osvežavanja stranice prikazati podnesak čim ga server prihvati: podatke po poljima sa
oznakama i listu dokumenata.

#### Scenario: Podnesak stiže
- **GIVEN** sesija koja čeka
- **WHEN** korisnik pošalje podatke
- **THEN** WebApp u roku od tri sekunde prikazuje primljene podatke i dokumente

#### Scenario: WebApp otvoren posle prijema
- **GIVEN** podnesak koji je stigao dok je WebApp bio zatvoren
- **WHEN** službenik otvori radni prostor
- **THEN** vidi taj podnesak

### Requirement: Pregled i štampa dokumenta
WebApp SHALL omogućiti službeniku da pregleda svaki popunjen dokument i pošalje ga na štampu iz pregledača.

#### Scenario: Pregled
- **WHEN** službenik otvori dokument iz liste
- **THEN** popunjen PDF je prikazan u pregledaču

#### Scenario: Štampa
- **WHEN** službenik izabere štampu dokumenta
- **THEN** otvara se dijalog za štampu sa tim dokumentom

#### Scenario: Dokument nije napravljen
- **GIVEN** dokument čije pravljenje nije uspelo
- **WHEN** službenik otvori podnesak
- **THEN** taj dokument je označen kao neuspeo i ponuđen je ponovni pokušaj

### Requirement: Završetak stranke
WebApp SHALL omogućiti službeniku da podnesak označi kao odštampan uz potvrdu, posle čega podaci stranke nestaju
sa ekrana i radni prostor je spreman za sledeću stranku.

#### Scenario: Označavanje kao odštampano
- **WHEN** službenik potvrdi da je dokument odštampan
- **THEN** podaci i dokumenti nisu više prikazani i ponuđen je izbor paketa

#### Scenario: Upozorenje pre brisanja
- **WHEN** službenik izabere „Odštampano“
- **THEN** WebApp upozorava da se podaci trajno brišu i traži potvrdu

### Requirement: Podaci stranke ne ostaju u pregledaču
WebApp MUST NOT čuvati podatke podneska ni dokumente u trajnom skladištu pregledača. Posle odjave ili
završetka stranke podaci MUST NOT biti dostupni iz pregledača.

#### Scenario: Odjava sa otvorenim podneskom
- **GIVEN** prikazan podnesak
- **WHEN** se službenik odjavi
- **THEN** podaci podneska nisu više u memoriji ni u skladištu pregledača

### Requirement: Jasne poruke o greškama
WebApp SHALL greške servera i prekid veze prikazati porukom na srpskom jeziku koja kaže šta službenik može da uradi.

#### Scenario: Prekid veze dok sesija čeka
- **WHEN** veza uživo pukne dok sesija čeka
- **THEN** WebApp prikazuje da veze nema i po povratku veze sam proverava da li je podnesak stigao
