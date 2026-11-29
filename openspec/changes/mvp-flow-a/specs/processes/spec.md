# Spec Delta

## Purpose

Proces predstavlja jednu uslugu ustanove (npr. „Upis na master“) kao skup obrazaca koji se popunjavaju zajedno.
Ova mogućnost određuje kako radnik održava procese, koja polja proces traži od korisnika i kako korisnik do njih
dolazi preko stalnog QR koda.

## ADDED Requirements

### Requirement: Održavanje procesa
Sistem SHALL omogućiti šalterskom radniku da pravi, pregleda, menja i briše procese svoje ustanove. Proces ima
naziv i uređenu listu obrazaca. Procesi drugih ustanova MUST NOT biti vidljivi ni izmenjivi.

#### Scenario: Nov proces
- **WHEN** radnik napravi proces „Upis na master“ sa dva potvrđena obrasca
- **THEN** proces postoji i navodi ta dva obrasca u zadatom redosledu

#### Scenario: Izmena procesa
- **WHEN** radnik procesu promeni naziv i doda treći obrazac
- **THEN** proces ima nov naziv i tri obrasca

#### Scenario: Brisanje procesa
- **WHEN** radnik obriše proces
- **THEN** proces više nije u listi, a njegovi obrasci i dalje postoje

#### Scenario: Proces druge ustanove
- **WHEN** radnik zatraži proces koji pripada drugoj ustanovi
- **THEN** sistem odgovara kao da proces ne postoji

### Requirement: Proces ima bar jedan obrazac
Proces MUST imati najmanje jedan obrazac. Isti obrazac sme biti u više procesa.

#### Scenario: Proces bez obrazaca
- **WHEN** radnik pokuša da sačuva proces bez ijednog obrasca
- **THEN** čuvanje se odbija uz poruku da proces mora imati bar jedan obrazac

#### Scenario: Obrazac u dva procesa
- **WHEN** radnik isti obrazac doda u dva procesa
- **THEN** oba procesa ga sadrže

### Requirement: Samo potvrđeni obrasci
U proces SHALL moći da uđe samo obrazac čije je mapiranje radnik potvrdio.

#### Scenario: Nepotvrđen obrazac
- **WHEN** radnik pokuša da u proces doda obrazac čije mapiranje nije potvrđeno
- **THEN** čuvanje se odbija uz poruku da obrazac prvo treba potvrditi

### Requirement: Polja procesa
Proces SHALL imati listu polja koja se traže od korisnika, dobijenu spajanjem potvrđenih mapiranja svih njegovih
obrazaca. Polje sa istim ključem u više obrazaca MUST se pojaviti jednom i obavezno je ako je obavezno u bar
jednom obrascu. Polja označena da se ne traže od korisnika MUST NOT biti u listi.

#### Scenario: Isto polje u dva obrasca
- **GIVEN** proces sa dva obrasca koja oba traže `personal.first_name`
- **WHEN** se odredi lista polja procesa
- **THEN** `personal.first_name` se pojavljuje jednom

#### Scenario: Obaveznost iz jednog obrasca
- **GIVEN** polje koje je obavezno u prvom, a neobavezno u drugom obrascu
- **WHEN** se odredi lista polja procesa
- **THEN** polje je označeno kao obavezno

#### Scenario: Polje za službu
- **GIVEN** obrazac sa poljem „Broj predmeta“ označenim da se ne traži od korisnika
- **WHEN** se odredi lista polja procesa
- **THEN** to polje nije u listi

#### Scenario: Izmena obrasca menja polja procesa
- **WHEN** radnik u potvrđenom obrascu doda novo obavezno polje
- **THEN** lista polja svakog procesa koji sadrži taj obrazac sadrži to polje

### Requirement: Ključ svakog polja
Svako polje procesa SHALL imati ključ: standardni ključ iz kataloga ili, za polje bez standardnog ključa,
prilagođeni ključ oblika `custom.<ustanova>.<polje>`. Tip polja MUST biti jedan od tipova podržanih u MVP-u.

#### Scenario: Polje bez standardnog ključa
- **GIVEN** polje obrasca „Svrha zahteva“ koje nema standardni ključ
- **WHEN** se odredi lista polja procesa
- **THEN** polje ima ključ sa prefiksom `custom.` i oznakom ustanove

### Requirement: Isti ključ ne sme imati dva tipa
Sistem MUST odbiti čuvanje procesa u kojem se isti ključ javlja u dva obrasca sa različitim tipom polja i
navesti sporne ključeve.

#### Scenario: Sukob tipova
- **GIVEN** jedan obrazac u kojem je `custom.fpn.godina` broj i drugi u kojem je tekst
- **WHEN** radnik pokuša da oba stavi u isti proces
- **THEN** čuvanje se odbija i navodi `custom.fpn.godina`

### Requirement: Javni pristup poljima procesa
Sistem SHALL bez prijave dati naziv ustanove, naziv procesa i listu polja procesa svakome ko zna identifikator
procesa. Odgovor MUST NOT sadržati ništa osim toga: ni obrasce, ni podatke o šalterima, ni podatke korisnika.

#### Scenario: Preuzimanje polja
- **WHEN** aplikacija korisnika zatraži polja postojećeg procesa
- **THEN** dobija naziv ustanove, naziv procesa i listu polja sa ključem, tipom, oznakom, obaveznošću i opcijama

#### Scenario: Obrisan proces
- **WHEN** se zatraže polja obrisanog ili nepostojećeg procesa
- **THEN** sistem odgovara da proces ne postoji

### Requirement: Stalan QR kod procesa
Sistem SHALL za svaki proces dati tekst stalnog QR koda koji nosi adresu servera i identifikator procesa, i
ništa više. Tekst MUST ostati isti dok proces postoji, i kad se menjaju njegov naziv ili obrasci.

#### Scenario: QR kod posle izmene procesa
- **GIVEN** odštampan QR kod procesa
- **WHEN** radnik promeni obrasce tog procesa
- **THEN** isti QR kod vodi na nova polja procesa

#### Scenario: Prikaz i štampa
- **WHEN** radnik otvori proces u WebApp-u
- **THEN** vidi QR kod procesa sa nazivom procesa i može da ga odštampa

### Requirement: Demo procesi posle pokretanja
Sistem SHALL posle pokretanja nad praznom bazom imati za demo ustanovu procese „Prijava teme završnog rada“,
„Odbrana završnog rada“ i „Upis u školsku 2026/2027. godinu“, svaki sa jednim obrascem iz `samples/` i
potvrđenim mapiranjem.

#### Scenario: Prvo pokretanje
- **WHEN** se sistem pokrene nad praznom bazom
- **THEN** radnik demo ustanove vidi sva tri demo procesa i njihove QR kodove

#### Scenario: Ponovno pokretanje
- **WHEN** se sistem ponovo pokrene
- **THEN** demo procesi i obrasci nisu duplirani
