# Spec Delta

## Purpose

Prenos podataka pokriva put potvrđenog odgovora od telefona korisnika do servera: predaju terminalu preko
NFC-a jednim prislanjanjem i prosleđivanje serveru, uz povratnu informaciju korisniku i radniku na terminalu.

## ADDED Requirements

### Requirement: Predaja terminalu jednim prislanjanjem
Aplikacija korisnika SHALL izabrani pripremljen odgovor učiniti dostupnim terminalu preko NFC-a, tako da ga
terminal pročita jednim prislanjanjem. Telefonu pri prislanjanju MUST NOT biti potrebna mreža.

#### Scenario: Uspešna predaja
- **GIVEN** korisnik je izabrao pripremljen odgovor za predaju
- **WHEN** prisloni telefon na terminal
- **THEN** terminal pročita ceo odgovor, a aplikacija prikazuje da je odgovor predat terminalu

#### Scenario: Telefon bez mreže
- **GIVEN** telefon u režimu rada u avionu sa uključenim NFC-om
- **WHEN** korisnik prisloni telefon sa izabranim odgovorom
- **THEN** predaja uspeva

#### Scenario: Nema izabranog odgovora
- **WHEN** korisnik prisloni telefon, a nijedan odgovor nije izabran za predaju
- **THEN** terminal prikazuje da telefon nema pripremljen odgovor i ništa se ne prenosi

### Requirement: Predaje se samo izabrani odgovor
Aplikacija korisnika MUST terminalu učiniti dostupnim najviše jedan odgovor, onaj koji je korisnik izričito
izabrao, i samo dok je ekran za predaju otvoren.

#### Scenario: Više pripremljenih odgovora
- **GIVEN** dva pripremljena odgovora za različite procese
- **WHEN** korisnik izabere jedan i prisloni telefon
- **THEN** terminal dobija samo izabrani odgovor

#### Scenario: Korisnik odustane
- **WHEN** korisnik zatvori ekran za predaju pre prislanjanja
- **THEN** terminal pri prislanjanju ne dobija nikakav odgovor

### Requirement: Uputstvo i prekid tokom prenosa
Aplikacija korisnika SHALL tokom predaje prikazati da telefon treba držati uz terminal. Prekinut prenos MUST
ostaviti odgovor spremnim za sledeće prislanjanje.

#### Scenario: Telefon sklonjen prerano
- **WHEN** korisnik skloni telefon pre kraja prenosa
- **THEN** odgovor ostaje izabran i sledeće prislanjanje ga predaje u celosti

#### Scenario: Oštećen prenos
- **WHEN** terminal utvrdi da pročitan sadržaj nije potpun ili se ne slaže sa kontrolnim zbirom
- **THEN** terminal ga odbacuje, ne potvrđuje prijem i traži ponovno prislanjanje

### Requirement: Terminal prosleđuje odgovor serveru
Terminal SHALL pročitan odgovor poslati serveru neizmenjen, uz ključ svog šaltera, i prikazati ishod: predato,
odbijeno ili greška. Terminal MUST NOT prikazati sadržaj odgovora.

#### Scenario: Server prihvati
- **WHEN** server potvrdi prijem
- **THEN** terminal prikazuje da je odgovor predat šalteru

#### Scenario: Server odbije
- **WHEN** server odbije odgovor jer verifikacija nije prošla
- **THEN** terminal prikazuje da odgovor nije prihvaćen i da će radnik reći šta treba ispraviti, bez spiska polja

#### Scenario: Proces se ne obrađuje na ovom šalteru
- **WHEN** server odgovori da proces ne postoji za ovaj šalter
- **THEN** terminal prikazuje da se taj proces ne obrađuje na ovom šalteru

### Requirement: Terminal ne zadržava odgovor
Terminal SHALL pročitan odgovor poslati serveru jednom, dok je telefon još prislonjen, i telefonu potvrditi
prijem tek kad server prihvati ili odbije odgovor. Terminal MUST NOT čuvati odgovor posle prislanjanja, ponavljati
slanje ni upisivati sadržaj u logove. Ako server ne da presudu, odgovor ostaje spreman na telefonu, a korisnik
ponovo prisloni telefon kasnije.

#### Scenario: Server nedostupan
- **GIVEN** server ne radi
- **WHEN** korisnik prisloni telefon sa spremnim odgovorom
- **THEN** terminal prikazuje da server nije dostupan, telefon ne dobija potvrdu i odgovor na njemu ostaje spreman

#### Scenario: Posle odgovora servera
- **WHEN** terminal dobije potvrdu ili odbijanje od servera
- **THEN** telefon dobija potvrdu prijema, a odgovor korisnika ne postoji na terminalu

#### Scenario: Telefon odmaknut pre odgovora servera
- **GIVEN** terminal je poslao odgovor, a telefon je odmaknut pre potvrde
- **WHEN** korisnik ponovo prisloni telefon
- **THEN** terminal šalje isti odgovor, a server ga prima kao duplikat i podnesak ostaje jedan

### Requirement: Stanje odgovora posle predaje
Aplikacija korisnika SHALL kad terminal potvrdi prijem označiti odgovor kao predat, ukloniti ga iz
pripremljenih i zabeležiti u istoriji. Aplikacija MUST jasno reći da ishod provere saopštava radnik.

#### Scenario: Potvrđen prijem
- **WHEN** terminal potvrdi da je pročitao odgovor
- **THEN** odgovor je u istoriji kao predat, a korisnik vidi poruku da radnik priprema dokument

#### Scenario: Potvrda se izgubi
- **GIVEN** terminal je pročitao odgovor, ali potvrda nije stigla do telefona
- **WHEN** korisnik ponovo prisloni telefon
- **THEN** odgovor se predaje ponovo, a na serveru i dalje postoji jedan podnesak

### Requirement: Simulator zamenjuje telefon i terminal
Razvojni simulator terminala SHALL moći da preda odgovor serveru na isti način kao terminal, sa odgovorom
sastavljenim prema poljima izabranog procesa, da se server i WebApp provere bez telefona.

#### Scenario: Simulator predaje ispravan odgovor
- **GIVEN** pokrenut sistem sa demo procesom
- **WHEN** simulator preda odgovor sastavljen od demo vrednosti za taj proces
- **THEN** server potvrđuje prijem i podnesak se pojavljuje u WebApp-u šaltera

#### Scenario: Simulator predaje neispravan odgovor
- **WHEN** simulator preda odgovor bez obaveznog polja
- **THEN** server ga odbija, a u WebApp-u šaltera se pojavljuje odbijen podnesak
