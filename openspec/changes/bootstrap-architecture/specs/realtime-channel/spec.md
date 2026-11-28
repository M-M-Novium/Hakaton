# Spec Delta

## Purpose

Kanal uživo prenosi događaje sa servera do WebApp-a službenika i do NFC terminala istog šaltera bez
osvežavanja i čekanja, i predstavlja osnovu za dostavu sesija terminalu i dokumenata službeniku.

## ADDED Requirements

### Requirement: Veza WebApp-a uživo
Server SHALL prijavljenom osoblju omogućiti trajnu vezu uživo. Veza bez važećeg tokena pristupa MUST biti odbijena.

#### Scenario: Prijavljen službenik se povezuje
- **WHEN** WebApp prijavljenog službenika otvori vezu uživo
- **THEN** veza je uspostavljena i vezana za šalter tog službenika

#### Scenario: Veza bez prijave
- **WHEN** se veza uživo pokuša bez tokena
- **THEN** server je odbija

### Requirement: Veza terminala uživo
Server SHALL terminalu koji se predstavi ispravnim ključem šaltera omogućiti trajnu vezu uživo vezanu za taj
šalter. Veza sa nepoznatim ključem MUST biti odbijena.

#### Scenario: Terminal se povezuje
- **WHEN** terminal otvori vezu uživo sa ispravnim ključem šaltera
- **THEN** veza je uspostavljena i server beleži da je terminal tog šaltera povezan

#### Scenario: Nepoznat ključ
- **WHEN** se veza terminala pokuša sa nepoznatim ključem
- **THEN** server je odbija

### Requirement: Događaji su razdvojeni po šalteru
Server MUST događaj namenjen jednom šalteru dostaviti samo vezama tog šaltera (WebApp-u njegovog službenika
i njegovom terminalu), nikad vezama drugog šaltera.

#### Scenario: Dva šaltera
- **GIVEN** povezani klijenti šaltera A i šaltera B
- **WHEN** server pošalje događaj šalteru A
- **THEN** primaju ga samo klijenti šaltera A

### Requirement: Probni signal od kraja do kraja
Sistem SHALL omogućiti prijavljenom službeniku da pošalje probni signal svom šalteru. Signal MUST stići i u
WebApp tog službenika i na terminal tog šaltera, sa vremenom slanja i oznakom pošiljaoca.

#### Scenario: Službenik šalje probni signal
- **GIVEN** povezan WebApp službenika i povezan terminal istog šaltera
- **WHEN** službenik pošalje probni signal
- **THEN** oba klijenta ga prime u roku od dve sekunde

#### Scenario: Terminal nije povezan
- **GIVEN** nijedan terminal šaltera nije povezan
- **WHEN** službenik pošalje probni signal
- **THEN** WebApp ga prima, a odgovor na slanje navodi da terminal nije povezan

### Requirement: Prikaz stanja veze u WebApp-u
WebApp SHALL prikazati da li je veza uživo uspostavljena i da li je terminal šaltera povezan, i sam ponovo
uspostaviti vezu posle prekida.

#### Scenario: Prekid i povratak veze
- **GIVEN** WebApp sa uspostavljenom vezom
- **WHEN** server postane nedostupan pa se vrati
- **THEN** WebApp prikazuje da veze nema, a zatim je bez osvežavanja stranice ponovo uspostavlja

#### Scenario: Terminal se povezuje i odjavljuje
- **WHEN** se terminal šaltera poveže ili mu veza pukne
- **THEN** WebApp službenika tog šaltera prikazuje novo stanje terminala

### Requirement: Simulator terminala
Sistem SHALL imati razvojni simulator terminala koji se serveru predstavlja ključem šaltera, drži vezu uživo
i ispisuje primljene događaje, kako bi se server i WebApp mogli razvijati i proveravati bez Kotlin terminala.

#### Scenario: Simulator prima probni signal
- **GIVEN** pokrenut simulator sa ključem demo šaltera
- **WHEN** službenik tog šaltera pošalje probni signal
- **THEN** simulator ispisuje primljeni signal

#### Scenario: Simulator sa pogrešnim ključem
- **WHEN** se simulator pokrene sa nepoznatim ključem šaltera
- **THEN** ispisuje da je veza odbijena i završava sa greškom
