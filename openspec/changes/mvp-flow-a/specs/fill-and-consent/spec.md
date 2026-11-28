# Spec Delta

## Purpose

Popunjavanje i saglasnost su koraci na telefonu između prijema podataka o sesiji i slanja: aplikacija popuni
ono što zna, korisnik dopuni ostalo i izričito potvrdi šta ide kojoj ustanovi.

## ADDED Requirements

### Requirement: Popunjavanje iz profila
Aplikacija SHALL po prijemu podataka o sesiji prikazati sva tražena polja i unapred popuniti ona za koja profil
ima vrednost pod istim ključem.

#### Scenario: Profil ima sve
- **GIVEN** profil sa imenom, prezimenom i JMBG-om
- **WHEN** stigne sesija koja traži ta tri polja
- **THEN** sva tri su popunjena i korisnik može odmah na saglasnost

#### Scenario: Profil nema deo podataka
- **GIVEN** profil bez JMBG-a
- **WHEN** stigne sesija koja traži ime i JMBG
- **THEN** ime je popunjeno, a JMBG je istaknut kao polje koje nedostaje

### Requirement: Naziv ustanove i usluge
Aplikacija SHALL tokom popunjavanja i na saglasnosti prikazati naziv ustanove i usluge iz podataka o sesiji, i
preostalo vreme do isteka sesije.

#### Scenario: Prikaz zaglavlja
- **WHEN** stigne sesija za uslugu „Upis na master“
- **THEN** korisnik vidi naziv ustanove, „Upis na master“ i preostalo vreme

### Requirement: Dopuna i izmena polja
Aplikacija SHALL omogućiti korisniku da unese polja koja nedostaju i izmeni popunjena, kontrolom primerenom
tipu polja (tekst, broj, datum, izbor, višestruki izbor, da/ne), uz istu proveru kao u profilu.

#### Scenario: Polje sa izborom
- **WHEN** sesija traži polje tipa `select` sa tri opcije
- **THEN** korisnik bira jednu od te tri opcije

#### Scenario: Nepodržan tip polja
- **WHEN** sesija sadrži polje čiji tip aplikacija ne podržava
- **THEN** aplikacija prikazuje da polje ne može da popuni i ne dozvoljava slanje ako je polje obavezno

### Requirement: Obavezna polja pre saglasnosti
Aplikacija MUST sprečiti prelazak na saglasnost dok obavezna polja nisu popunjena ispravnim vrednostima, i
pokazati koja polja to sprečavaju. Neobavezna polja korisnik sme da ostavi prazna.

#### Scenario: Nedostaje obavezno polje
- **WHEN** korisnik pokuša da nastavi bez obaveznog polja
- **THEN** ostaje na popunjavanju i sporno polje je istaknuto

#### Scenario: Prazno neobavezno polje
- **WHEN** korisnik ostavi neobavezno polje prazno i nastavi
- **THEN** prelazi na saglasnost, a to polje nije u listi za slanje

### Requirement: Ekran saglasnosti
Aplikacija SHALL pre slanja prikazati naziv ustanove i tačnu listu polja sa vrednostima koje će biti poslate, i
tražiti izričitu potvrdu. Bez potvrde MUST NOT biti poslat nijedan podatak.

#### Scenario: Potvrda
- **WHEN** korisnik na saglasnosti potvrdi slanje
- **THEN** šalju se tačno prikazana polja

#### Scenario: Odustajanje
- **WHEN** korisnik na saglasnosti odustane
- **THEN** ništa nije poslato i sesija na telefonu je napuštena

### Requirement: Šalje se samo traženo
Aplikacija MUST poslati samo polja koja je sesija tražila i za koja je korisnik dao vrednost, nikad ostatak profila.

#### Scenario: Profil ima više od traženog
- **GIVEN** profil sa deset polja i sesija koja traži tri
- **WHEN** korisnik potvrdi slanje
- **THEN** podnesak sadrži samo ta tri polja

### Requirement: Istek sesije tokom popunjavanja
Aplikacija SHALL kad sesiji istekne rok tokom popunjavanja obavestiti korisnika i sprečiti slanje, uz
zadržavanje unetih vrednosti koje je korisnik već potvrdio za profil.

#### Scenario: Rok istekne na saglasnosti
- **GIVEN** korisnik na ekranu saglasnosti
- **WHEN** sesiji istekne rok
- **THEN** slanje je onemogućeno i prikazana je poruka da zatraži novu sesiju na šalteru
