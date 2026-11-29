# Spec Delta

## Purpose

Omogućava da svaki član tima i demo računar podignu ceo serverski deo TapNi sistema na isti način, u
kontejnerima, sa pripremljenom bazom, demo podacima i jasnim izveštajem o tome da li su delovi sistema
međusobno povezani.

## ADDED Requirements

### Requirement: Pokretanje sistema jednom komandom
Sistem SHALL omogućiti da se ceo serverski deo – baza, API, analizator i WebApp službe – izgradi i podigne u
kontejnerima jednom komandom iz korena repoa, bez ručnog podešavanja osim kopiranja primera fajla sa
podešavanjima. Za to MUST biti dovoljan Docker, bez lokalno instaliranog .NET SDK-a, Node-a ili Python-a.

#### Scenario: Čist start na novom računaru
- **GIVEN** svež klon repoa i `.env` napravljen od `.env.example`
- **WHEN** se pokrene komanda za podizanje sistema
- **THEN** baza, API, analizator i WebApp rade i svaki se prijavljuje kao zdrav

#### Scenario: Računar samo sa Docker-om
- **GIVEN** računar na kojem su od razvojnih alata instalirani samo git i Docker
- **WHEN** se pokrene komanda za podizanje sistema
- **THEN** sve komponente se izgrade u kontejnerima i sistem radi

#### Scenario: Ponovno pokretanje čuva podatke
- **GIVEN** sistem koji je ranije bio pokrenut
- **WHEN** se zaustavi i ponovo pokrene
- **THEN** podaci u bazi su sačuvani i sistem se podiže bez greške

### Requirement: Testovi backenda u kontejneru
Sistem SHALL omogućiti da se testovi backenda pokrenu u kontejneru jednom komandom, nad bazama koje ne diraju
podatke pokrenutog sistema.

#### Scenario: Testovi bez lokalnog SDK-a
- **GIVEN** računar samo sa Docker-om
- **WHEN** se pokrene komanda za testove backenda
- **THEN** testovi se izvrše i prijave ishod

#### Scenario: Testovi ne diraju podatke sistema
- **GIVEN** pokrenut sistem sa demo podacima
- **WHEN** se testovi backenda izvrše u kontejneru
- **THEN** podaci u bazi sistema su isti kao pre testova

### Requirement: Priprema baze pri pokretanju
API SHALL pri pokretanju dovesti šemu baze na aktuelnu verziju i obezbediti demo podatke: jednu izmišljenu
ustanovu, jedan šalter i jedan nalog šalterskog radnika.

#### Scenario: Prazna baza
- **WHEN** se API pokrene nad praznom bazom
- **THEN** šema je napravljena i demo ustanova, šalter i nalog radnika postoje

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
- **WHEN** WebApp, terminal ili aplikacija korisnika sa drugog uređaja pozovu API
- **THEN** zahtev uspeva bez izmene koda

#### Scenario: Fajl sa tajnama nije u repou
- **WHEN** se pregleda sadržaj repoa
- **THEN** fajl sa stvarnim podešavanjima nije praćen, a postoji primer sa demo vrednostima

### Requirement: Izloženost servisa u mreži
Sistem SHALL drugim uređajima u lokalnoj mreži učiniti dostupnim samo API i WebApp. Baza i analizator MUST NOT
biti dostupni van računara na kojem sistem radi.

#### Scenario: Baza i analizator sa drugog uređaja
- **WHEN** se drugi uređaj u mreži pokuša povezati na bazu ili analizator
- **THEN** veza ne uspeva

#### Scenario: WebApp sa drugog uređaja
- **WHEN** se WebApp otvori sa drugog uređaja u mreži na adresi računara
- **THEN** stranica za prijavu se učitava i prijava radi

### Requirement: Neimplementirane mogućnosti se jasno javljaju
API SHALL na svakoj ruti koja je rezervisana za mogućnost koja još nije isporučena odgovoriti statusom
„nije implementirano“ u standardnom obliku greške, umesto praznog ili lažno uspešnog odgovora.

#### Scenario: Poziv rezervisane rute
- **GIVEN** prijavljen šalterski radnik
- **WHEN** pozove rutu mogućnosti koja još nije isporučena
- **THEN** dobija odgovor „nije implementirano“ sa čitljivim opisom

### Requirement: Simulator terminala
Sistem SHALL imati razvojni simulator terminala koji se serveru predstavlja ključem šaltera na isti način kao
terminal, kako bi se server i WebApp mogli razvijati i proveravati bez telefona i NFC-a.

#### Scenario: Simulator sa ispravnim ključem
- **GIVEN** pokrenut sistem i simulator sa ključem demo šaltera
- **WHEN** simulator proveri svoj ključ
- **THEN** ispisuje naziv šaltera i ustanove

#### Scenario: Simulator sa pogrešnim ključem
- **WHEN** se simulator pokrene sa nepoznatim ključem šaltera
- **THEN** ispisuje da je ključ odbijen i završava sa greškom

### Requirement: Dokumentacija i spisak licenci trećih lica
Repozitorijum SHALL u korenu sadržati korisničku i tehničku dokumentaciju (`README.md`: pokretanje, uputstvo za
korisnike, podešavanja, održavanje i dalji razvoj) i spisak svih biblioteka, zavisnosti, Docker slika, fontova i
drugih materijala trećih lica sa licencama (`LICENCE-TRECIH-LICA.md`). Spisak MUST obuhvatiti i posredne
zavisnosti i za svaku navesti da li se isporučuje ili služi samo za build i testove.

#### Scenario: Brzi start iz README-ja
- **GIVEN** svež klon repoa, `.env` napravljen od `.env.example` i računar sa Docker-om
- **WHEN** se izvrše komande iz odeljka o pokretanju u `README.md`
- **THEN** sistem radi, a brza provera API-ja daje odgovore opisane u README-ju

#### Scenario: Nova zavisnost
- **WHEN** se u neku komponentu doda nova biblioteka
- **THEN** isti PR je upisuje u `LICENCE-TRECIH-LICA.md`, sa verzijom i licencom

#### Scenario: Copyleft licenca
- **GIVEN** zavisnost pod licencom GPL, AGPL, LGPL, MPL ili EPL
- **WHEN** se pročita spisak licenci
- **THEN** spisak navodi gde se ta zavisnost koristi, da li se isporučuje i šta licenca znači za upotrebu
