# Spec Delta

## Purpose

Paket obrazaca predstavlja jednu uslugu ustanove (npr. „Upis na master“) kao skup obrazaca koji se popunjavaju
zajedno. Ova mogućnost određuje kako se paketi nude službeniku i koja polja jedan paket traži od korisnika.

## ADDED Requirements

### Requirement: Službenik vidi pakete svoje ustanove
Sistem SHALL prijavljenom službeniku ponuditi listu paketa njegove ustanove, sa nazivom usluge i brojem
obrazaca u paketu. Paketi drugih ustanova MUST NOT biti vidljivi.

#### Scenario: Lista paketa
- **WHEN** službenik zatraži listu paketa
- **THEN** dobija pakete svoje ustanove sa nazivom usluge i brojem obrazaca

#### Scenario: Druga ustanova
- **GIVEN** paket koji pripada drugoj ustanovi
- **WHEN** službenik zatraži listu paketa
- **THEN** taj paket nije u listi

### Requirement: Polja paketa
Paket SHALL imati listu polja koja se traže od korisnika, dobijenu spajanjem mapiranih polja svih obrazaca u
paketu. Polje sa istim ključem u više obrazaca MUST se pojaviti jednom, i obavezno je ako je obavezno u bar jednom obrascu.

#### Scenario: Isto polje u dva obrasca
- **GIVEN** paket sa dva obrasca koja oba traže `personal.first_name`
- **WHEN** se odredi lista polja paketa
- **THEN** `personal.first_name` se pojavljuje jednom

#### Scenario: Obaveznost iz jednog obrasca
- **GIVEN** polje koje je obavezno u prvom, a neobavezno u drugom obrascu
- **WHEN** se odredi lista polja paketa
- **THEN** polje je označeno kao obavezno

### Requirement: Ključ svakog polja
Svako polje paketa SHALL imati ključ: standardni ključ iz kataloga, ili za polje bez standardnog ključa
prilagođeni ključ oblika `custom.<ustanova>.<polje>`. Tip polja MUST biti jedan od tipova podržanih u MVP-u.

#### Scenario: Polje bez standardnog ključa
- **GIVEN** polje obrasca „Svrha zahteva“ koje nema standardni ključ
- **WHEN** se odredi lista polja paketa
- **THEN** polje ima ključ sa prefiksom `custom.` i identifikatorom ustanove

### Requirement: Demo paketi posle pokretanja
Sistem SHALL posle pokretanja nad praznom bazom imati za demo ustanovu paket „Upis na master“ sa dva obrasca
i paket „Zahtev za potvrdu o studiranju“ sa jednim obrascem, svaki sa potvrđenim mapiranjem polja.

#### Scenario: Prvo pokretanje
- **WHEN** se sistem pokrene nad praznom bazom
- **THEN** službenik demo ustanove vidi oba demo paketa

#### Scenario: Ponovno pokretanje
- **WHEN** se sistem ponovo pokrene
- **THEN** demo paketi nisu duplirani
