# Spec Delta

## Purpose

Prenos podataka pokriva put potvrđenih podataka od telefona do servera: šifrovan omotač koji samo server može
da pročita, načine na koje omotač stiže (QR/HTTP ili relej preko terminala) i povratnu informaciju korisniku.

## ADDED Requirements

### Requirement: Šifrovanje na telefonu
Aplikacija MUST pre slanja šifrovati podnesak javnim ključem sesije prema objavljenom ugovoru omotača, tako
da ga može pročitati samo server. Podnesak u čitljivom obliku MUST NOT napustiti telefon.

#### Scenario: Omotač prema ugovoru
- **WHEN** aplikacija napravi omotač za podnesak
- **THEN** omotač odgovara objavljenoj šemi i server ga uspešno dešifruje

#### Scenario: Usklađenost sa test vektorom
- **WHEN** se na telefonu i na serveru primeni objavljeni test vektor
- **THEN** obe strane dobijaju isti otvoreni tekst

#### Scenario: Posrednik ne može da čita
- **WHEN** terminal ili posmatrač mreže dobije omotač
- **THEN** bez privatnog ključa sesije ne može da pročita nijedno polje

### Requirement: Prijem sesije skeniranjem QR koda
Aplikacija SHALL omogućiti korisniku da skenira QR kod sesije i preuzme podatke o sesiji sa servera navedenog u
kodu. QR kod koji nije TapNi kod MUST biti odbijen uz objašnjenje.

#### Scenario: Ispravan QR kod
- **WHEN** korisnik skenira QR kod aktivne sesije
- **THEN** aplikacija prikazuje polja te sesije

#### Scenario: Tuđ QR kod
- **WHEN** korisnik skenira QR kod koji nije TapNi kod
- **THEN** aplikacija prikazuje da kod nije prepoznat i ne šalje nikakav zahtev

#### Scenario: Istekla sesija
- **WHEN** korisnik skenira QR kod sesije kojoj je istekao rok
- **THEN** aplikacija prikazuje da je sesija istekla i upućuje ga na šalter

### Requirement: Upozorenje o nepoznatom serveru
Aplikacija SHALL pre preuzimanja sesije upozoriti korisnika ako adresa servera iz QR koda nije adresa
podešena u aplikaciji, i nastaviti samo uz njegovu potvrdu.

#### Scenario: Drugi server
- **GIVEN** aplikacija podešena na jedan server
- **WHEN** korisnik skenira QR kod koji upućuje na drugi server
- **THEN** aplikacija prikazuje adresu iz koda i traži potvrdu pre bilo kakvog zahteva

### Requirement: Slanje omotača direktno serveru
Aplikacija SHALL na QR putu poslati omotač direktno serveru uz jednokratni token sesije i prikazati ishod.

#### Scenario: Uspešno slanje
- **WHEN** server potvrdi prijem
- **THEN** aplikacija prikazuje da su podaci predati i da službenik priprema dokument

#### Scenario: Server odbije podnesak
- **WHEN** server odbije podnesak zbog neispravnog polja
- **THEN** aplikacija vraća korisnika na popunjavanje sa istaknutim spornim poljem

### Requirement: Ponovni pokušaj bez dupliranja
Aplikacija SHALL pri prekidu veze tokom slanja ponuditi ponovni pokušaj sa istim omotačem. Ponovljeno slanje
MUST NOT napraviti drugi podnesak; ako je prvi pokušaj ipak stigao, korisnik dobija potvrdu uspeha.

#### Scenario: Prekid pre odgovora
- **GIVEN** omotač koji je stigao do servera, ali odgovor nije stigao do telefona
- **WHEN** korisnik pokuša ponovo
- **THEN** aplikacija prikazuje da su podaci predati, a na serveru postoji jedan podnesak

#### Scenario: Server nedostupan
- **WHEN** server nije dostupan tokom slanja
- **THEN** aplikacija prikazuje da slanje nije uspelo i nudi ponovni pokušaj dok sesija važi

### Requirement: Relej preko terminala
Terminal SHALL primljen omotač proslediti serveru neizmenjen i telefonu vratiti ishod koji je server javio.
Server MUST omotač primljen od terminala obraditi isto kao omotač primljen direktno.

#### Scenario: Simulator prosleđuje omotač
- **GIVEN** simulator terminala sa aktivnom sesijom svog šaltera
- **WHEN** simulator prosledi ispravan omotač
- **THEN** server potvrđuje prijem i službenik dobija dokument

#### Scenario: Izmenjen omotač
- **WHEN** posrednik izmeni bilo koji bajt omotača
- **THEN** server ga odbija kao nečitljiv

### Requirement: Isti tok nezavisno od načina prenosa
Aplikacija SHALL koristiti iste korake popunjavanja, saglasnosti i šifrovanja nezavisno od toga da li podaci o
sesiji stižu i odlaze preko QR/HTTP puta ili preko NFC-a.

#### Scenario: Zamena načina prenosa
- **WHEN** se podaci o sesiji dostave aplikaciji preko drugog načina prenosa
- **THEN** popunjavanje, saglasnost i omotač su isti
