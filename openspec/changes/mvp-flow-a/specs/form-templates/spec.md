# Spec Delta

## Purpose

Obrazac je prazan PDF ustanove zajedno sa potvrđenim opisom polja koja traži. Ova mogućnost određuje kako
radnik otprema obrazac, ispravlja i potvrđuje ono što je analizator predložio, i održava obrasce svoje ustanove.

## ADDED Requirements

### Requirement: Otpremanje obrasca
Sistem SHALL omogućiti šalterskom radniku da otpremi PDF obrazac sa poljima za popunjavanje. Sistem čuva
originalni fajl, pokreće analizu i vraća obrazac u stanju „nacrt“ sa predlogom mapiranja.

#### Scenario: Ispravan PDF
- **WHEN** radnik otpremi PDF sa poljima za popunjavanje
- **THEN** obrazac je sačuvan kao nacrt i radnik vidi predložena polja

#### Scenario: Fajl nije PDF
- **WHEN** radnik otpremi fajl koji nije PDF
- **THEN** otpremanje se odbija porukom da tip fajla nije podržan i ništa nije sačuvano

#### Scenario: PDF bez polja
- **WHEN** radnik otpremi PDF koji nema polja za popunjavanje
- **THEN** otpremanje se odbija porukom da obrazac nema polja koja se mogu popuniti

#### Scenario: Analizator nije dostupan
- **WHEN** radnik otpremi PDF dok analizator ne radi
- **THEN** otpremanje se odbija porukom da analiza trenutno nije dostupna i ništa nije sačuvano

### Requirement: Pregled i ispravka predloga
WebApp SHALL prikazati predložena polja pored samog PDF-a i omogućiti radniku da za svako polje ispravi
oznaku, tip, standardni ključ, obaveznost i opcije, ili da ga označi kao polje koje se ne traži od korisnika.

#### Scenario: Ispravka ključa
- **GIVEN** polje „Ime i prezime oca“ kojem je analizator predložio ključ imena korisnika
- **WHEN** radnik ukloni predloženi ključ i označi polje kao ručni unos
- **THEN** polje više nema standardni ključ

#### Scenario: Polje za službu
- **WHEN** radnik polje „Broj predmeta“ označi kao polje koje se ne traži od korisnika
- **THEN** to polje se neće tražiti od korisnika i ostaće prazno u dokumentu

#### Scenario: Ključ iz kataloga
- **WHEN** radnik bira standardni ključ za polje
- **THEN** ponuđeni su samo ključevi iz kataloga, sa oznakama na srpskom

#### Scenario: Današnji datum
- **WHEN** radnik pregleda ili potvrđuje polje tipa `date` sa izvorom `auto`
- **THEN** izvor je prikazan kao „Današnji datum“, čuva se `auto_value: current_date` i obaveznost se ne podešava
- **AND** za druge tipove polja ovaj izvor nije dostupan

#### Scenario: Delovi i opcije na PDF-u
- **WHEN** radnik pregleda stranicu običnog PDF-a koja ima delove ili mesta opcija
- **THEN** pregled označava `placement.segments` i `options[].rect` na njihovim mestima

### Requirement: Potvrda mapiranja
Sistem SHALL sačuvati mapiranje uz obrazac tek kad ga radnik potvrdi, zajedno sa verzijom analizatora koji je
dao predlog. Obrazac tada prelazi u stanje „potvrđen“.

#### Scenario: Potvrda
- **WHEN** radnik potvrdi ispravljeno mapiranje
- **THEN** mapiranje je sačuvano uz taj PDF i obrazac je potvrđen

#### Scenario: Napuštanje bez potvrde
- **WHEN** radnik zatvori ekran mapiranja bez potvrde
- **THEN** obrazac ostaje nacrt i ne može da uđe u proces

### Requirement: Pravila potvrđenog mapiranja
Sistem MUST odbiti potvrdu mapiranja koje nije potpuno i navesti sporna polja: svako polje koje se traži od
korisnika ima određenu obaveznost i tip podržan u MVP-u; polje iz profila ima ključ koji postoji u katalogu;
polje ručnog unosa ima stabilnu oznaku jedinstvenu u obrascu; izborno polje ima opcije; svako mesto upisa
postoji u PDF-u.

#### Scenario: Neodređena obaveznost
- **WHEN** radnik potvrdi mapiranje u kojem jedno polje nema određenu obaveznost
- **THEN** potvrda se odbija i to polje je istaknuto

#### Scenario: Ključ van kataloga
- **WHEN** mapiranje sadrži standardni ključ koji nije u katalogu
- **THEN** potvrda se odbija i navodi to polje

#### Scenario: Izborno polje bez opcija
- **WHEN** polje tipa izbora nema nijednu opciju
- **THEN** potvrda se odbija i navodi to polje

### Requirement: Održavanje obrazaca
Sistem SHALL omogućiti radniku da pregleda listu obrazaca svoje ustanove sa stanjem svakog, otvori obrazac,
izmeni mu naziv i mapiranje, ponovi analizu i obriše ga. Obrasci drugih ustanova MUST NOT biti vidljivi.

#### Scenario: Lista obrazaca
- **WHEN** radnik otvori listu obrazaca
- **THEN** vidi nazive, stanje (nacrt ili potvrđen) i u koliko je procesa svaki obrazac

#### Scenario: Izmena potvrđenog obrasca
- **WHEN** radnik izmeni i ponovo potvrdi mapiranje potvrđenog obrasca
- **THEN** novo mapiranje važi za sve procese u kojima je obrazac

#### Scenario: Ponovna analiza
- **WHEN** radnik za nacrt pokrene ponovnu analizu
- **THEN** predlog je zamenjen novim rezultatom analize

### Requirement: Brisanje obrasca ne ostavlja proces praznim
Sistem MUST odbiti brisanje obrasca ako bi neki proces zbog toga ostao bez obrazaca, i navesti te procese.
Iz procesa koji imaju i druge obrasce obrisani obrazac se uklanja.

#### Scenario: Jedini obrazac procesa
- **GIVEN** obrazac koji je jedini u procesu „Odbrana završnog rada“
- **WHEN** radnik pokuša da ga obriše
- **THEN** brisanje se odbija i navodi taj proces

#### Scenario: Jedan od više obrazaca
- **GIVEN** obrazac koji je jedan od dva u procesu
- **WHEN** radnik ga obriše
- **THEN** obrazac je obrisan, a proces ima jedan obrazac

### Requirement: Obrazac je nepouzdan ulaz
Sistem MUST sadržaj otpremljenog fajla tretirati isključivo kao podatke: ograničiti mu veličinu, ne izvršavati
ništa iz njega i oštećen fajl odbiti kontrolisanom greškom.

#### Scenario: Prevelik fajl
- **WHEN** radnik otpremi PDF veći od dozvoljene veličine
- **THEN** otpremanje se odbija porukom o ograničenju veličine

#### Scenario: Oštećen PDF
- **WHEN** radnik otpremi oštećen PDF
- **THEN** otpremanje se odbija porukom da fajl ne može da se pročita, a sistem nastavlja da radi
