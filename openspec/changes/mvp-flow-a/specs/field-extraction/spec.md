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

### Requirement: Polja običnog PDF-a
Za PDF bez AcroForm polja analizator SHALL pronaći mesta za upis iz rasporeda stranice: linije `____` u tekstu,
nacrtane linije, nizove kvadratića, prazne ćelije tabela, prazne okvire, liste ponuđenih odgovora sa šiframa,
odgovore „ДА / НЕ“ i tabele iz kojih se bira zaokruživanjem. Mesto upisa MUST biti stranica i pravougaonik
(`placement.page`, `placement.rect`), a za izborna polja i mesto svake opcije (`options[].rect`). Linija bez
oznake (razdvajanje delova), ivica okvira i podvučen tekst MUST NOT postati polje, a numerisane tabele praznih
redova (tip `array`) se ne vraćaju.

#### Scenario: Linija sa oznakom levo ili natpisom ispod
- **WHEN** se analizira obrazac sa „Број индекса ______“ i linijom iznad natpisa „(име и презиме)“
- **THEN** rezultat sadrži polja „Број индекса“ i „име и презиме“ sa pravougaonikom iznad svake linije

#### Scenario: Lista ponuđenih odgovora
- **WHEN** obrazac ima pitanje „9. ПОЛ“ sa redovima „Мушки ...... 1“ i „Женски ...... 2“
- **THEN** polje „Пол“ je izbor sa ključem `personal.sex`, opcije su vrednosti iz kataloga, a svaka opcija ima mesto šifre koju treba zaokružiti

#### Scenario: Više odgovora
- **WHEN** uz pitanje piše „могуће је заокружити више одговора“
- **THEN** polje je višestruki izbor

#### Scenario: Kvadratići
- **WHEN** obrazac ima „ЈМБГ“ i niz od 13 kvadratića
- **THEN** rezultat sadrži jedno polje sa ključem `personal.jmbg` čiji pravougaonik obuhvata sve kvadratiće

#### Scenario: Tabela pitanja sa odgovorima
- **WHEN** red tabele ima pitanje i ćelije „ДА“ i „НЕ“
- **THEN** pitanje je izbor sa opcijama `da` i `ne` i mestom svake opcije

#### Scenario: Deo za službu
- **WHEN** je polje bez ključa iz kataloga ispod naslova „СЛУЖБА ЗА СТУДЕНТСКА ПИТАЊА“ ili na stranici sa napomenom da je popunjava službeno lice
- **THEN** polje je predloženo kao polje koje se ne traži od korisnika

#### Scenario: Lični podatak u delu za službu
- **WHEN** stranica nosi napomenu „ову страну попуњава службено лице“, a na njoj su „Име и презиме“, „ЈМБГ“ i „Занимање“
- **THEN** ta polja dobijaju ključeve iz kataloga i popunjavaju se iz profila, a šifre, nalazi i potpisi na istoj stranici se ne traže od korisnika

#### Scenario: Linija bez oznake
- **WHEN** obrazac ima liniju preko cele širine koja razdvaja delove, bez oznake
- **THEN** rezultat je ne sadrži kao polje

### Requirement: Skeniran obrazac
Za stranu koja je skenirana slika analizator SHALL koristiti tekst koji je dodao OCR alat samo za oznake, a mesta
za upis (linije, kvadratiće, ćelije tabela) SHALL pronaći u pikselima slike. Analizator MUST NOT sam raditi OCR:
sken bez teksta MUST biti odbijen porukom da ga treba provući kroz prepoznavanje teksta ili otpremiti digitalni PDF.
Deo strane koji počinje naslovom dela za službu („ПОПУЊАВА СЛУЖБЕНО ЛИЦЕ“) završava se naslovom dela za korisnika
(„ПОПУЊАВА ДАВАЛАЦ“) ili krajem strane.

#### Scenario: Sken sa OCR tekstom
- **WHEN** se analizira sken upitnika na kom je OCR linije `____` pročitao bez tačne dužine
- **THEN** mesta za upis leže na linijama sa slike, a kvadratići za broj davaoca imaju onoliko delova koliko ih je na papiru

#### Scenario: Sken bez teksta
- **WHEN** se analizira sken bez ijednog znaka teksta
- **THEN** zahtev se odbija porukom da obrazac treba provući kroz OCR ili otpremiti digitalni PDF

#### Scenario: Slova za zaokruživanje
- **WHEN** obrazac ima „Пол:  М    Ж“
- **THEN** polje „Пол“ je izbor sa ključem `personal.sex`, „М“ je `male`, „Ж“ je `female`, i svako slovo ima svoje mesto

#### Scenario: Odgovor koji OCR nije pročitao
- **WHEN** u tabeli pitanja OCR u jednom redu nije pročitao „НЕ“
- **THEN** pitanje ipak ima obe opcije, a mesto za „НЕ“ je u koloni odgovora „НЕ“ iz ostalih redova

### Requirement: Datum popunjavanja
Analizator SHALL polje datuma bez dodatnog opisa („У Нишу, ____ године“, „Dana ____“, „Датум“) predložiti kao polje
koje se ne traži od korisnika, a koje server popunjava datumom izrade dokumenta (`source: auto`,
`auto_value: current_date`). Datum sa opisom (npr. „Датум рођења“, „Датум подношења“) MUST ostati polje iz profila
ili ručni unos. Datum napisan u delovima (`__.__.____`) MUST biti jedno polje čije mesto upisa navodi delove za
dan, mesec i godinu (`placement.segments`); isto važi za kvadratiće, po jedan deo za svaki znak.

#### Scenario: Mesto i datum na kraju obrasca
- **WHEN** obrazac ima „У Нишу, дана __.__.______. године“
- **THEN** rezultat ima jedno polje tipa datum sa izvorom `auto`, vrednošću `current_date` i tri dela mesta upisa

#### Scenario: Datum sa opisom
- **WHEN** obrazac ima „Датум рођења ______“
- **THEN** polje ima ključ `personal.date_of_birth`, a ne izvor `auto`

#### Scenario: Datum u delu za službu
- **WHEN** je „У Нишу, ____ године“ ispod naslova dela za službu
- **THEN** polje je predloženo kao polje koje se ne traži od korisnika i ostaje prazno

### Requirement: Verzija analizatora
Rezultat analize SHALL nositi verziju analizatora, koja se menja kad se promene pravila izvlačenja ili mapiranja.

#### Scenario: Verzija u rezultatu
- **WHEN** se analizira obrazac
- **THEN** rezultat sadrži verziju analizatora koju prijavljuje i provera zdravlja analizatora
