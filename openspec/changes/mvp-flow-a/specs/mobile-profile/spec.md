# Spec Delta

## Purpose

Profil su podaci korisnika sačuvani isključivo na njegovom telefonu, po standardnim ključevima iz kataloga.
Ova mogućnost određuje kako korisnik unosi i menja profil, kako aplikacija uči nova polja i šta pamti o predajama.

## ADDED Requirements

### Requirement: Unos i izmena profila
Aplikacija SHALL omogućiti korisniku da unese, izmeni i obriše vrednost za svaki standardni ključ iz kataloga,
sa poljima grupisanim po grupama kataloga i oznakama na srpskom jeziku.

#### Scenario: Unos imena
- **WHEN** korisnik u delu Profil unese ime i sačuva
- **THEN** vrednost je sačuvana pod ključem `personal.first_name` i vidljiva posle ponovnog pokretanja aplikacije

#### Scenario: Brisanje vrednosti
- **WHEN** korisnik obriše vrednost telefona
- **THEN** ključ `contact.phone` više nema vrednost u profilu

### Requirement: Provera unosa
Aplikacija SHALL pri unosu proveriti vrednost prema tipu polja i pravilu formata iz kataloga i odbiti čuvanje
neispravne vrednosti uz objašnjenje na srpskom jeziku.

#### Scenario: Neispravan JMBG
- **WHEN** korisnik unese JMBG od 12 cifara
- **THEN** vrednost nije sačuvana i prikazana je poruka da JMBG ima 13 cifara

#### Scenario: Neispravan mejl
- **WHEN** korisnik unese mejl bez znaka `@`
- **THEN** vrednost nije sačuvana i prikazana je poruka o formatu

### Requirement: Profil ostaje na telefonu
Profil MUST biti sačuvan samo u šifrovanoj lokalnoj bazi telefona. Aplikacija MUST NOT slati profil ni njegov
deo na server. Telefon napuštaju samo polja koja je korisnik potvrdio za jedan proces, i to predajom terminalu.

#### Scenario: Izmena profila bez mreže
- **GIVEN** telefon bez veze sa internetom
- **WHEN** korisnik izmeni profil
- **THEN** izmena je sačuvana i nijedan mrežni zahtev nije pokušan

### Requirement: Učenje novih polja
Aplikacija SHALL vrednost koju korisnik prvi put unese tokom popunjavanja procesa sačuvati u profil pod ključem
tog polja, uključujući prilagođene ključeve `custom.<ustanova>.<polje>`, da je sledeći put ponudi sama.

#### Scenario: Novo standardno polje
- **GIVEN** profil bez broja telefona
- **WHEN** korisnik tokom popunjavanja unese telefon i potvrdi odgovor
- **THEN** `contact.phone` je sačuvan u profilu

#### Scenario: Prilagođeno polje ustanove
- **WHEN** korisnik unese vrednost za polje sa ključem `custom.fpn.svrha_zahteva` i potvrdi odgovor
- **THEN** vrednost je sačuvana pod tim ključem i ponuđena pri sledećem procesu iste ustanove koji traži to polje

#### Scenario: Izmenjena postojeća vrednost
- **GIVEN** profil sa adresom
- **WHEN** korisnik tokom popunjavanja izmeni adresu i potvrdi odgovor
- **THEN** aplikacija pita da li da novu adresu sačuva u profil

### Requirement: Otključavanje aplikacije
Aplikacija SHALL, kad telefon ima podešenu biometriju ili zaključavanje ekrana, tražiti otključavanje pre
prikaza profila i pripremljenih odgovora. Na telefonu bez ikakvog zaključavanja aplikacija radi uz upozorenje.

#### Scenario: Telefon sa biometrijom
- **WHEN** korisnik otvori aplikaciju na telefonu sa podešenim otiskom prsta
- **THEN** profil se prikazuje tek posle uspešnog otključavanja

#### Scenario: Neuspešno otključavanje
- **WHEN** otključavanje ne uspe ili ga korisnik otkaže
- **THEN** profil nije prikazan i ponuđen je ponovni pokušaj

### Requirement: Istorija predaja
Aplikacija SHALL za svaku predaju terminalu lokalno zabeležiti ustanovu, proces, vreme i ključeve predatih polja,
bez njihovih vrednosti, i prikazati te zapise u delu Istorija.

#### Scenario: Zapis posle predaje
- **WHEN** terminal potvrdi da je preuzeo odgovor
- **THEN** u delu Istorija postoji zapis sa ustanovom, procesom, vremenom i listom predatih polja

#### Scenario: Prekinuta predaja
- **WHEN** prenos terminalu bude prekinut pre potvrde
- **THEN** zapis u Istoriji nije napravljen

### Requirement: Brisanje svih podataka
Aplikacija SHALL omogućiti korisniku da uz potvrdu obriše ceo profil i istoriju sa telefona.

#### Scenario: Brisanje uz potvrdu
- **WHEN** korisnik izabere brisanje svih podataka i potvrdi
- **THEN** profil i istorija su prazni

### Requirement: Demo profil za simulaciju
Aplikacija SHALL u razvojnom izdanju ponuditi učitavanje izmišljenog demo profila, jasno označenog kao
simulacija, da se demo može izvesti bez ručnog unosa. Demo profil MUST NOT sadržati podatke stvarne osobe.

#### Scenario: Učitavanje demo profila
- **WHEN** korisnik u razvojnom izdanju izabere učitavanje demo profila
- **THEN** profil je popunjen izmišljenim podacima i prikazana je oznaka „simulacija“
