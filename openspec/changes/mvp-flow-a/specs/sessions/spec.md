# Spec Delta

## Purpose

Sesija je jedan zahtev na jednom šalteru: otvara je službenik za izabrani paket, važi kratko i prima tačno
jedan podnesak. Ova mogućnost određuje životni ciklus sesije i kako podaci o njoj stižu do terminala i telefona.

## ADDED Requirements

### Requirement: Otvaranje sesije
Sistem SHALL omogućiti prijavljenom službeniku da za svoj šalter otvori sesiju za izabrani paket. Nova sesija
ima stanje `waiting`, rok važenja od 5 minuta (podesivo) i sopstveni par ključeva za šifrovanje.

#### Scenario: Uspešno otvaranje
- **WHEN** službenik otvori sesiju za paket svoje ustanove
- **THEN** dobija sesiju u stanju `waiting` sa vremenom isteka i sadržajem za QR kod

#### Scenario: Paket druge ustanove
- **WHEN** službenik pokuša da otvori sesiju za paket druge ustanove
- **THEN** zahtev se odbija i sesija nije otvorena

### Requirement: Jedna aktivna sesija po šalteru
Šalter MUST imati najviše jednu sesiju u stanju `waiting`. Otvaranje nove sesije dok prethodna čeka SHALL
prethodnu zatvoriti kao isteklu.

#### Scenario: Nova sesija dok stara čeka
- **GIVEN** šalter sa sesijom u stanju `waiting`
- **WHEN** službenik otvori novu sesiju
- **THEN** stara sesija prelazi u `expired`, a nova je jedina koja čeka

### Requirement: Podaci o sesiji
Podaci o sesiji koje dobijaju terminal i telefon SHALL sadržati identifikator sesije, naziv ustanove, naziv
usluge, vreme isteka, javni ključ sesije i listu polja (ključ, tip, oznaka, obaveznost, opcije za izborna polja).
Podaci o sesiji MUST NOT sadržati privatni ključ ni podatke o drugim sesijama.

#### Scenario: Sadržaj podataka o sesiji
- **WHEN** terminal preuzme podatke o aktivnoj sesiji
- **THEN** dobija naziv ustanove i usluge, listu polja sa ključevima iz kataloga ili sa prefiksom `custom.`, i javni ključ

### Requirement: Dostava sesije terminalu
Sistem SHALL po otvaranju sesije odmah poslati podatke o njoj terminalu tog šaltera preko kanala uživo, i
omogućiti terminalu da u svakom trenutku na zahtev preuzme aktivnu sesiju svog šaltera.

#### Scenario: Terminal povezan u trenutku otvaranja
- **GIVEN** povezan terminal šaltera
- **WHEN** službenik otvori sesiju
- **THEN** terminal prima podatke o sesiji u roku od dve sekunde

#### Scenario: Terminal se poveže kasnije
- **GIVEN** sesija otvorena dok terminal nije bio povezan
- **WHEN** terminal zatraži aktivnu sesiju svog šaltera
- **THEN** dobija podatke o toj sesiji

#### Scenario: Nema aktivne sesije
- **WHEN** terminal zatraži aktivnu sesiju, a nijedna ne čeka
- **THEN** dobija odgovor da aktivne sesije nema

#### Scenario: Terminal drugog šaltera
- **WHEN** terminal šaltera B zatraži aktivnu sesiju
- **THEN** ne dobija sesiju šaltera A

### Requirement: Pristup sesiji preko QR koda
Sadržaj QR koda SHALL nositi adresu servera, identifikator sesije i jednokratni token. Sistem SHALL telefonu
koji predoči ispravan token dati podatke o toj sesiji, bez naloga i prijave.

#### Scenario: Ispravan token
- **WHEN** telefon zatraži podatke o sesiji sa tokenom iz QR koda
- **THEN** dobija iste podatke o sesiji kao terminal

#### Scenario: Pogrešan token
- **WHEN** se podaci o sesiji zatraže sa pogrešnim tokenom
- **THEN** zahtev se odbija, bez otkrivanja da li sesija postoji

### Requirement: Istek i otkazivanje
Sesija u stanju `waiting` SHALL preći u `expired` kad joj istekne rok ili kad je službenik otkaže. Istekla
sesija MUST odbiti svaki podnesak, a njen privatni ključ MUST biti obrisan.

#### Scenario: Istek roka
- **GIVEN** sesija kojoj je prošao rok važenja
- **WHEN** se zatraže njeni podaci ili stigne podnesak
- **THEN** sistem odgovara da je sesija istekla

#### Scenario: Otkazivanje
- **WHEN** službenik otkaže sesiju koja čeka
- **THEN** sesija prelazi u `expired`, a terminal i WebApp su obavešteni

### Requirement: Obaveštenje o zatvaranju sesije
Sistem SHALL obavestiti terminal i WebApp šaltera kad sesija prestane da čeka (primljen podnesak, istek ili
otkazivanje), da prestanu da je nude korisniku.

#### Scenario: Istek dok je WebApp otvoren
- **GIVEN** WebApp koji prikazuje sesiju koja čeka
- **WHEN** sesiji istekne rok
- **THEN** WebApp prikazuje da je sesija istekla i nudi otvaranje nove
