# Spec Delta

## Purpose

Radni prostor šalterskog radnika je deo WebApp-a u kojem radnik prima podneske uživo, pregleda ih, štampa
dokumente i završava stranku, bez prekucavanja i bez osvežavanja stranice.

## ADDED Requirements

### Requirement: Lista podnesaka uživo
WebApp SHALL prijavljenom radniku prikazati listu podnesaka njegovog šaltera koji čekaju, sa nazivom procesa,
vremenom prijema i stanjem, i dodati novi podnesak u listu čim stigne, bez osvežavanja stranice.

#### Scenario: Podnesak stiže
- **GIVEN** otvoren radni prostor
- **WHEN** korisnik prisloni telefon na terminal šaltera
- **THEN** nova stavka se pojavljuje u listi u roku od tri sekunde, uz zvučni ili vizuelni znak

#### Scenario: Prazna lista
- **WHEN** nijedan podnesak ne čeka
- **THEN** WebApp prikazuje da se čeka stranka, umesto prazne tabele

#### Scenario: WebApp otvoren posle prijema
- **GIVEN** podnesak koji je stigao dok je WebApp bio zatvoren
- **WHEN** radnik otvori radni prostor
- **THEN** vidi taj podnesak u listi

### Requirement: Pregled primljenog podneska
WebApp SHALL za primljen podnesak prikazati podatke po poljima sa oznakama i listu dokumenata procesa.

#### Scenario: Otvaranje podneska
- **WHEN** radnik otvori primljen podnesak
- **THEN** vidi vrednosti u čitljivom obliku (datum, izabrane opcije, da/ne) i dokumente spremne za pregled

#### Scenario: Dokument nije napravljen
- **GIVEN** dokument čije pravljenje nije uspelo
- **WHEN** radnik otvori podnesak
- **THEN** taj dokument je označen kao neuspeo i ponuđen je ponovni pokušaj

### Requirement: Odbijen podnesak
WebApp SHALL za odbijen podnesak prikazati koja polja nisu u redu i zašto, rečima koje radnik može da
prenese stranci, i ponuditi odbacivanje.

#### Scenario: Prikaz spornih polja
- **WHEN** radnik otvori odbijen podnesak
- **THEN** vidi oznake spornih polja sa razlogom na srpskom (npr. „JMBG: neispravan oblik“), bez vrednosti

#### Scenario: Odbacivanje
- **WHEN** radnik odbaci odbijen podnesak
- **THEN** stavka nestaje iz liste

### Requirement: Pregled i štampa dokumenta
WebApp SHALL omogućiti radniku da pregleda svaki popunjen dokument i pošalje ga na štampu iz pregledača.

#### Scenario: Pregled
- **WHEN** radnik otvori dokument iz liste
- **THEN** popunjen PDF je prikazan u pregledaču

#### Scenario: Štampa
- **WHEN** radnik izabere štampu dokumenta
- **THEN** otvara se dijalog za štampu sa tim dokumentom

### Requirement: Završetak stranke
WebApp SHALL omogućiti radniku da podnesak označi kao odštampan uz potvrdu, posle čega podaci stranke nestaju
sa ekrana i iz liste.

#### Scenario: Upozorenje pre brisanja
- **WHEN** radnik izabere „Odštampano“
- **THEN** WebApp upozorava da se podaci trajno brišu i traži potvrdu

#### Scenario: Označavanje kao odštampano
- **WHEN** radnik potvrdi da je dokument odštampan
- **THEN** podaci i dokumenti nisu više prikazani, a stavka nije u listi

#### Scenario: Isti šalter u dve kartice
- **GIVEN** radni prostor otvoren u dve kartice
- **WHEN** radnik u jednoj označi podnesak kao odštampan
- **THEN** stavka nestaje iz liste i u drugoj kartici

### Requirement: Podaci stranke ne ostaju u pregledaču
WebApp MUST NOT čuvati podatke podneska ni dokumente u trajnom skladištu pregledača. Posle odjave ili
završetka stranke podaci MUST NOT biti dostupni iz pregledača.

#### Scenario: Odjava sa otvorenim podneskom
- **GIVEN** prikazan podnesak
- **WHEN** se radnik odjavi
- **THEN** podaci podneska nisu više u memoriji ni u skladištu pregledača

### Requirement: Stanje veze i povratak
WebApp SHALL prikazati kad veza uživo ne radi i po povratku veze sam ponovo učitati listu podnesaka, da
propušteno obaveštenje ne ostavi listu zastarelom.

#### Scenario: Podnesak stigao tokom prekida
- **GIVEN** veza uživo je prekinuta
- **WHEN** podnesak stigne, a veza se zatim vrati
- **THEN** WebApp bez osvežavanja stranice prikazuje taj podnesak

### Requirement: Jasne poruke o greškama
WebApp SHALL greške servera prikazati porukom na srpskom jeziku koja kaže šta radnik može da uradi.

#### Scenario: Podnesak više ne postoji
- **WHEN** radnik otvori podnesak koji je u međuvremenu obrisan
- **THEN** WebApp prikazuje da podnesak više ne postoji i vraća radnika na listu
