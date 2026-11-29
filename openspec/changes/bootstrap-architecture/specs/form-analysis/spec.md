# Spec Delta

## Purpose

Analiza obrazaca pretvara prazan obrazac ustanove u listu polja sa predlogom standardnih ključeva, koju šalterski radnik
potvrđuje. Ova mogućnost obuhvata servis analizatora, oblik njegovog izlaza i način na koji ga API koristi.

## ADDED Requirements

### Requirement: Analizator je zaseban servis bez ličnih podataka
Analizator SHALL biti zaseban servis kojem pristupa samo API. Analiza MUST raditi isključivo nad praznim
obrascima. Podatke korisnika analizator MUST dobiti samo u zahtevu za popunjavanje dokumenta (`POST /fill`,
`contracts/analyzer-api.md`) i MUST NOT ih čuvati, logovati ni slati dalje. Analizator MUST raditi bez poziva ka
spoljnim AI servisima.

#### Scenario: Rad bez interneta
- **GIVEN** analizator pokrenut bez pristupa internetu
- **WHEN** primi zahtev za analizu
- **THEN** odgovara bez pokušaja spoljnog poziva

### Requirement: Provera dostupnosti analizatora
Analizator SHALL izložiti proveru zdravlja koja vraća njegovu verziju i broj ključeva učitanih iz kataloga.
API SHALL tu informaciju uključiti u svoj izveštaj o zdravlju i ponuditi je prijavljenom radniku.

#### Scenario: Analizator radi
- **WHEN** radnik u WebApp-u otvori pregled stanja
- **THEN** vidi da je analizator dostupan, njegovu verziju i broj učitanih ključeva

#### Scenario: Analizator ne radi
- **WHEN** radnik otvori pregled stanja dok je analizator ugašen
- **THEN** vidi da analizator nije dostupan, a ostatak pregleda i dalje radi

### Requirement: Oblik rezultata analize
Rezultat analize SHALL imati utvrđen oblik: naziv i vrstu dokumenta, verziju analizatora i listu polja, gde
svako polje ima oznaku, tip iz kataloga, izvor (`profile` ili `manual`), `profile_key` ili prazno, obaveznost
i mesto upisa u dokument. Rezultat koji ne odgovara obliku MUST biti odbijen.

#### Scenario: Ispravan rezultat
- **WHEN** se rezultat sa poljem tipa `text` i ključem `personal.first_name` proveri prema utvrđenom obliku
- **THEN** provera prolazi

#### Scenario: Nepoznat ključ u rezultatu
- **WHEN** rezultat sadrži polje sa ključem koji nije u katalogu
- **THEN** provera ne prolazi i imenuje sporno polje

#### Scenario: Obaveznost nije poznata
- **WHEN** analizator ne može da utvrdi da li je polje obavezno
- **THEN** obaveznost je prazna vrednost, a ne pretpostavka

### Requirement: Prijem obrasca na analizu
Analizator SHALL prihvatiti PDF fajl na analizu i odbiti fajl koji nije PDF ili je veći od dozvoljene veličine.
Dok logika izvlačenja polja nije isporučena, analizator MUST za ispravan PDF vratiti rezultat utvrđenog oblika
sa praznom listom polja, umesto izmišljenih polja.

#### Scenario: Ispravan PDF
- **WHEN** se pošalje ispravan PDF fajl
- **THEN** odgovor je rezultat utvrđenog oblika sa verzijom analizatora

#### Scenario: Fajl nije PDF
- **WHEN** se pošalje fajl koji nije PDF
- **THEN** zahtev se odbija porukom da tip fajla nije podržan

#### Scenario: Prevelik fajl
- **WHEN** se pošalje PDF veći od dozvoljene veličine
- **THEN** zahtev se odbija porukom o ograničenju veličine

### Requirement: Sadržaj obrasca je nepouzdan ulaz
Analizator MUST sadržaj otpremljenog obrasca tretirati isključivo kao podatke. Oštećen ili zlonameran fajl
MUST dovesti do kontrolisane greške, bez rušenja servisa.

#### Scenario: Oštećen PDF
- **WHEN** se pošalje fajl sa PDF zaglavljem i oštećenim sadržajem
- **THEN** analizator vraća grešku „fajl ne može da se pročita“ i nastavlja da prima zahteve
