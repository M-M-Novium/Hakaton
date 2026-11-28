# Spec Delta

## Purpose

Izvlačenje polja je posao analizatora: iz praznog PDF obrasca pronaći polja za popunjavanje i za svako
predložiti standardni ključ po pravilima, bez AI-ja, tako da radnik samo proverava i ispravlja.

## ADDED Requirements

### Requirement: Izvlačenje polja iz PDF obrasca
Analizator SHALL iz PDF-a sa poljima za popunjavanje izvući svako polje: mesto upisa u dokumentu, oznaku, tip
i, za izborna polja, ponuđene opcije. Rezultat MUST imati utvrđen oblik rezultata analize.

#### Scenario: Tekstualna polja
- **WHEN** se analizira obrazac sa poljima „ime“, „prezime“ i „jmbg“
- **THEN** rezultat sadrži tri polja sa mestom upisa koje odgovara svakom polju u PDF-u

#### Scenario: Potvrdno polje i izbor
- **WHEN** se analizira obrazac sa potvrdnim poljem i padajućom listom
- **THEN** potvrdno polje ima tip da/ne, a lista tip izbora sa svojim opcijama

#### Scenario: Svako polje jednom
- **WHEN** se analizira obrazac
- **THEN** svako polje PDF-a se u rezultatu javlja tačno jednom, sa jedinstvenim identifikatorom

### Requirement: Oznaka polja
Analizator SHALL za oznaku polja uzeti opis polja iz PDF-a ako postoji, inače tekst uz polje na stranici,
inače naziv polja pretvoren u čitljiv oblik. Oznaka MUST ostati na pismu na kojem je u obrascu.

#### Scenario: Opis polja postoji
- **WHEN** polje u PDF-u ima opis „Datum rođenja“
- **THEN** oznaka polja je „Datum rođenja“

#### Scenario: Samo naziv polja
- **WHEN** polje ima samo naziv `datum_rodjenja`
- **THEN** oznaka polja je čitljiv oblik tog naziva

#### Scenario: Ćirilična oznaka
- **WHEN** je oznaka u obrascu „Презиме“
- **THEN** oznaka u rezultatu je „Презиме“

### Requirement: Predlog ključa po pravilima
Analizator SHALL predložiti standardni ključ poređenjem oznake i naziva polja sa sinonimima iz kataloga, bez
razlike u veličini slova, dijakriticima, pismu (latinica ili ćirilica) i interpunkciji. Analizator MUST NOT
koristiti spoljne servise ni AI.

#### Scenario: Latinica
- **WHEN** je oznaka polja „Ime“
- **THEN** predložen ključ je `personal.first_name`

#### Scenario: Ćirilica
- **WHEN** je oznaka polja „ЈМБГ“
- **THEN** predložen ključ je `personal.jmbg`

#### Scenario: Bez dijakritika
- **WHEN** je oznaka polja „Datum rodjenja:“
- **THEN** predložen ključ je `personal.date_of_birth`

#### Scenario: Tip iz kataloga
- **WHEN** polje dobije predložen standardni ključ
- **THEN** tip polja u rezultatu je tip tog ključa iz kataloga

### Requirement: Bez nagađanja
Analizator MUST polju bez pouzdanog poklapanja ostaviti prazan ključ i označiti ga kao ručni unos, i MUST NOT
pretpostavljati obaveznost polja.

#### Scenario: Nepoznato polje
- **WHEN** je oznaka polja „Svrha zahteva“ i nijedan sinonim joj ne odgovara
- **THEN** polje nema standardni ključ i označeno je kao ručni unos

#### Scenario: Obaveznost
- **WHEN** se analizira bilo koji obrazac
- **THEN** obaveznost svakog polja je neodređena

#### Scenario: Dva polja za isti ključ
- **WHEN** dva polja u obrascu odgovaraju istom ključu
- **THEN** ključ dobija samo ono sa boljim poklapanjem, a drugo ostaje ručni unos

### Requirement: Podnosilac i druge osobe
Analizator MUST NOT polju koje se odnosi na drugu osobu (roditelj, staratelj, supružnik, zastupnik) predložiti
ključ koji pripada podnosiocu.

#### Scenario: Ime roditelja
- **WHEN** je oznaka polja „Ime oca“
- **THEN** predložen ključ nije `personal.first_name`

#### Scenario: JMBG supružnika
- **WHEN** je oznaka polja „JMBG supružnika“
- **THEN** polje nema standardni ključ i označeno je kao ručni unos

### Requirement: Polja koja ne popunjava korisnik
Analizator SHALL polja za potpis i polja namenjena službi (npr. broj predmeta, pečat, datum prijema) predložiti
kao polja koja se ne traže od korisnika.

#### Scenario: Potpis
- **WHEN** je oznaka polja „Potpis podnosioca“
- **THEN** polje je predloženo kao polje koje se ne traži od korisnika

#### Scenario: Polje za službu
- **WHEN** je oznaka polja „Popunjava služba: broj predmeta“
- **THEN** polje je predloženo kao polje koje se ne traži od korisnika

### Requirement: Verzija analizatora
Rezultat analize SHALL nositi verziju analizatora, koja se menja kad se promene pravila izvlačenja ili mapiranja.

#### Scenario: Verzija u rezultatu
- **WHEN** se analizira obrazac
- **THEN** rezultat sadrži verziju analizatora koju prijavljuje i provera zdravlja analizatora
