# Spec Delta

## Purpose

Popunjavanje dokumenata pretvara prihvaćen podnesak i mapiranje polja u čitke, za štampu spremne dokumente,
po jedan za svaki obrazac paketa, u izgledu koji ustanova već koristi.

## ADDED Requirements

### Requirement: Jedan dokument po obrascu paketa
Sistem SHALL za prihvaćen podnesak napraviti po jedan popunjen PDF za svaki obrazac paketa, upisujući svaku
vrednost u polje dokumenta određeno mapiranjem tog obrasca.

#### Scenario: Paket sa dva obrasca
- **GIVEN** prihvaćen podnesak za paket sa dva obrasca
- **WHEN** se dokumenti naprave
- **THEN** postoje dva PDF-a, svaki sa vrednostima u svojim poljima

#### Scenario: Isto polje u dva obrasca
- **GIVEN** ime koje se traži u oba obrasca
- **WHEN** se dokumenti naprave
- **THEN** ime je upisano u oba dokumenta

### Requirement: Ispravan prikaz srpskog pisma
Popunjen dokument MUST ispravno prikazati latinicu sa dijakriticima (š, đ, č, ć, ž) i ćirilicu, na ekranu i u
štampi, nezavisno od fontova instaliranih na računaru službenika.

#### Scenario: Dijakritici
- **WHEN** se u dokument upiše „Đorđe Šćepanović“
- **THEN** tekst izdvojen iz dokumenta glasi „Đorđe Šćepanović“

#### Scenario: Ćirilica
- **WHEN** se u dokument upiše „Ђорђе Шћепановић“
- **THEN** tekst izdvojen iz dokumenta glasi „Ђорђе Шћепановић“

### Requirement: Oblik vrednosti po tipu polja
Sistem SHALL vrednost upisati u obliku primerenom tipu polja: datum kao `dd.MM.yyyy.`, potvrdno polje kao
označeno ili neoznačeno, pojedinačni izbor kao izabranu opciju, a višestruki izbor kao sve izabrane opcije.

#### Scenario: Datum
- **WHEN** se upiše datum rođenja `2002-05-15`
- **THEN** u dokumentu piše `15.05.2002.`

#### Scenario: Potvrdno polje
- **WHEN** se vrednost „da“ upiše u polje za potvrdu
- **THEN** polje je u dokumentu označeno

### Requirement: Polja bez vrednosti ostaju prazna
Polje obrasca za koje podnesak nema vrednost, ili koje nije mapirano, SHALL ostati prazno u dokumentu, da ga
korisnik ili službenik popune rukom.

#### Scenario: Neobavezno polje bez vrednosti
- **GIVEN** podnesak bez vrednosti za neobavezno polje telefona
- **WHEN** se dokument napravi
- **THEN** polje telefona je prazno, a ostala polja su popunjena

#### Scenario: Polje za potpis
- **WHEN** se dokument napravi
- **THEN** mesto za potpis ostaje prazno

### Requirement: Dokument spreman za štampu
Popunjen dokument SHALL izgledati isto u svakom pregledaču PDF-a i u štampi, bez interaktivnih polja koja bi
pregledač prikazao drugačije ili dozvolio da se slučajno izmene.

#### Scenario: Otvaranje u pregledaču
- **WHEN** službenik otvori popunjen dokument u pregledaču
- **THEN** vrednosti su vidljive kao deo stranice i ne mogu se menjati klikom

### Requirement: Greška pri popunjavanju ne gubi podnesak
Ako pravljenje nekog dokumenta ne uspe, sistem SHALL sačuvati prihvaćen podnesak, označiti koji dokument nije
napravljen i omogućiti službeniku da pravljenje pokrene ponovo.

#### Scenario: Neispravno mapiranje jednog obrasca
- **GIVEN** paket u kojem mapiranje jednog obrasca upućuje na polje koje u PDF-u ne postoji
- **WHEN** stigne ispravan podnesak
- **THEN** podnesak je prihvaćen, ispravan dokument je napravljen, a sporni je označen kao neuspeo

#### Scenario: Ponovni pokušaj
- **WHEN** službenik ponovo pokrene pravljenje neuspelog dokumenta posle ispravke
- **THEN** dokument je napravljen bez ponovnog slanja sa telefona

### Requirement: Preuzimanje dokumenta
Sistem SHALL službeniku šaltera kojem sesija pripada dati svaki popunjen dokument kao PDF, dok podnesak postoji.

#### Scenario: Preuzimanje
- **WHEN** službenik zatraži dokument podneska svog šaltera
- **THEN** dobija PDF fajl sa nazivom obrasca

#### Scenario: Posle brisanja
- **WHEN** se dokument zatraži pošto je podnesak označen kao odštampan
- **THEN** sistem odgovara da dokument više ne postoji
