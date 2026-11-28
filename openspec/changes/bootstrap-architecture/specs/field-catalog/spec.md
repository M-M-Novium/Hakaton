# Spec Delta

## Purpose

Katalog polja je jedini izvor standardnih ključeva profila i tipova polja u TapNi sistemu, tako da server,
analizator, WebApp, mobilna aplikacija i terminal isto imenuju i isto tumače svako polje obrasca.

## ADDED Requirements

### Requirement: Jedan mašinski čitljiv katalog
Sistem SHALL imati jedan mašinski čitljiv katalog koji navodi sve dozvoljene standardne ključeve profila i sve
tipove polja. Sve komponente MUST čitati taj isti katalog, bez sopstvenih kopija ili lista.

#### Scenario: Komponente vide isti skup ključeva
- **WHEN** se uporede ključevi koje poznaju API, analizator, WebApp i mobilna aplikacija
- **THEN** skupovi su identični i potiču iz istog izvora

#### Scenario: Dodavanje ključa
- **WHEN** se u katalog doda nov ključ
- **THEN** sve komponente ga poznaju posle ponovnog pokretanja, bez izmene na drugom mestu

### Requirement: Sadržaj stavke kataloga
Svaki standardni ključ SHALL imati jedinstveno ime u obliku `grupa.polje`, tip polja iz kataloga, oznake na
srpskoj latinici, srpskoj ćirilici i engleskom, i listu sinonima za prepoznavanje naziva u obrascima.

#### Scenario: Ključ za ime
- **WHEN** se u katalogu potraži `personal.first_name`
- **THEN** stavka ima tip `text`, oznake „Ime“, „Име“ i „First name“ i sinonime koji ih obuhvataju

#### Scenario: Ključ sa pravilom formata
- **WHEN** se u katalogu potraži `personal.jmbg`
- **THEN** stavka navodi pravilo da vrednost ima tačno 13 cifara

### Requirement: Tipovi polja i obim MVP-a
Katalog SHALL za svaki tip polja navesti da li je podržan u MVP-u. U MVP-u su podržani `text`, `textarea`,
`number`, `date`, `email`, `tel`, `select`, `radio`, `multiselect` i `boolean`; ostali tipovi su označeni kao kasniji.

#### Scenario: Podržan tip
- **WHEN** se proveri tip `date`
- **THEN** katalog ga označava kao podržan u MVP-u

#### Scenario: Kasniji tip
- **WHEN** se proveri tip `matrix`
- **THEN** katalog ga označava kao tip koji nije u MVP-u

### Requirement: Validnost kataloga
Katalog SHALL biti proveriv prema objavljenoj šemi. Katalog sa dupliranim ključem, nepoznatim tipom ili
stavkom bez oznaka MUST biti odbijen pre nego što ga komponenta upotrebi.

#### Scenario: Ispravan katalog
- **WHEN** se katalog iz repoa proveri prema šemi
- **THEN** provera prolazi

#### Scenario: Dupliran ključ
- **WHEN** katalog sadrži isti ključ dva puta
- **THEN** provera ne prolazi i poruka imenuje sporni ključ

#### Scenario: API se ne pokreće sa neispravnim katalogom
- **WHEN** se API pokrene sa katalogom koji ne prolazi proveru
- **THEN** pokretanje ne uspeva uz poruku koja opisuje grešku

### Requirement: Katalog dostupan preko API-ja
API SHALL izložiti ceo katalog (ključeve i tipove polja) na javnoj adresi samo za čitanje, bez prijave, jer
katalog ne sadrži lične podatke.

#### Scenario: Čitanje kataloga
- **WHEN** klijent bez prijave zatraži katalog
- **THEN** dobija sve ključeve i tipove polja u istom obliku kao u izvoru

### Requirement: Odbijanje ključeva van kataloga
Sistem MUST tretirati kao nevažeći svaki `profile_key` koji ne postoji u katalogu, osim ključeva sa
prefiksom `custom.` koji su rezervisani za polja specifična za ustanovu.

#### Scenario: Nepoznat ključ
- **WHEN** se proverava ključ `personal.shoe_size`
- **THEN** provera ga označava kao nevažeći

#### Scenario: Prilagođeni ključ
- **WHEN** se proverava ključ `custom.fpn.broj_dosijea`
- **THEN** provera ga prihvata kao prilagođeni ključ
