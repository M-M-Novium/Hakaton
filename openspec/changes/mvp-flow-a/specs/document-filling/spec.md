# Spec Delta

## Purpose

Popunjavanje dokumenata pretvara prihvaćen podnesak i mapiranje polja u čitke, za štampu spremne dokumente,
po jedan za svaki obrazac procesa, u izgledu koji ustanova već koristi.

## ADDED Requirements

### Requirement: Jedan dokument po obrascu procesa
Sistem SHALL za prihvaćen podnesak napraviti po jedan popunjen PDF za svaki obrazac procesa, upisujući svaku
vrednost u polje dokumenta određeno mapiranjem tog obrasca.

#### Scenario: Proces sa dva obrasca
- **GIVEN** prihvaćen podnesak za proces sa dva obrasca
- **WHEN** se dokumenti naprave
- **THEN** postoje dva PDF-a, svaki sa vrednostima u svojim poljima

#### Scenario: Isto polje u dva obrasca
- **GIVEN** ime koje se traži u oba obrasca
- **WHEN** se dokumenti naprave
- **THEN** ime je upisano u oba dokumenta

### Requirement: Ispravan prikaz srpskog pisma
Popunjen dokument MUST ispravno prikazati latinicu sa dijakriticima (š, đ, č, ć, ž) i ćirilicu, na ekranu i u
štampi, nezavisno od fontova instaliranih na računaru radnika.

#### Scenario: Dijakritici
- **WHEN** se u dokument upiše „Đorđe Šćepanović“
- **THEN** tekst izdvojen iz dokumenta glasi „Đorđe Šćepanović“

#### Scenario: Ćirilica
- **WHEN** se u dokument upiše „Ђорђе Шћепановић“
- **THEN** tekst izdvojen iz dokumenta glasi „Ђорђе Шћепановић“

### Requirement: Izgled upisa
Popunjen dokument SHALL sadržati samo upisan tekst i oznake izbora, bez okvira, pozadine i drugih tragova mesta
upisa, fontom Times New Roman ili fontom istih mera (Liberation Serif) kad Times New Roman nije dostupan. Izbor
SHALL biti označen sa „X“ u praznom kvadratiću, a zaokružen kad je opcija odštampana reč ili slovo.

#### Scenario: Bez okvira
- **WHEN** se u običan PDF upišu ime, obrazloženje i JMBG
- **THEN** na stranici nema nijednog novog pravougaonika, linije ni pozadine, samo tekst

#### Scenario: Zaokružena opcija
- **GIVEN** pitanje sa odštampanim odgovorima „ДА“ i „НЕ“
- **WHEN** se upiše odgovor „ne“
- **THEN** „НЕ“ je zaokruženo, a „ДА“ nije

#### Scenario: Datum u delovima
- **GIVEN** mesto datuma „__.__.____“ sa tri dela
- **WHEN** se upiše `2026-11-29`
- **THEN** u delovima piše „29“, „11“ i „2026“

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
korisnik ili radnik popune rukom.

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
- **WHEN** radnik otvori popunjen dokument u pregledaču
- **THEN** vrednosti su vidljive kao deo stranice i ne mogu se menjati klikom

### Requirement: Greška pri popunjavanju ne gubi podnesak
Ako pravljenje nekog dokumenta ne uspe, sistem SHALL sačuvati prihvaćen podnesak, označiti koji dokument nije
napravljen i omogućiti radniku da pravljenje pokrene ponovo.

#### Scenario: Neispravno mapiranje jednog obrasca
- **GIVEN** proces u kojem mapiranje jednog obrasca upućuje na polje koje u PDF-u ne postoji
- **WHEN** stigne ispravan podnesak
- **THEN** podnesak je prihvaćen, ispravan dokument je napravljen, a sporni je označen kao neuspeo

#### Scenario: Ponovni pokušaj
- **WHEN** radnik ispravi mapiranje obrasca i ponovo pokrene pravljenje neuspelog dokumenta
- **THEN** dokument je napravljen bez ponovnog prislanjanja telefona

### Requirement: Preuzimanje dokumenta
Sistem SHALL radniku šaltera kojem podnesak pripada dati svaki popunjen dokument kao PDF, dok podnesak postoji.

#### Scenario: Preuzimanje
- **WHEN** radnik zatraži dokument podneska svog šaltera
- **THEN** dobija PDF fajl sa nazivom obrasca

#### Scenario: Posle brisanja
- **WHEN** se dokument zatraži pošto je podnesak označen kao odštampan
- **THEN** sistem odgovara da dokument više ne postoji
