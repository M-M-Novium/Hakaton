# Spec Delta

## Purpose

Kanal uživo prenosi događaje sa servera do WebApp-a šalterskog radnika bez osvežavanja i čekanja, i
predstavlja osnovu za obaveštenje o podnesku koji je terminal upravo predao.

## ADDED Requirements

### Requirement: Veza WebApp-a uživo
Server SHALL prijavljenom radniku omogućiti trajnu vezu uživo vezanu za njegov šalter. Veza bez važećeg tokena
pristupa MUST biti odbijena.

#### Scenario: Prijavljen radnik se povezuje
- **WHEN** WebApp prijavljenog radnika otvori vezu uživo
- **THEN** veza je uspostavljena i vezana za šalter tog radnika

#### Scenario: Veza bez prijave
- **WHEN** se veza uživo pokuša bez tokena
- **THEN** server je odbija

### Requirement: Događaji su razdvojeni po šalteru
Server MUST događaj namenjen jednom šalteru dostaviti samo vezama tog šaltera, nikad vezama drugog šaltera.

#### Scenario: Dva šaltera
- **GIVEN** povezani radnici šaltera A i šaltera B
- **WHEN** server pošalje događaj šalteru A
- **THEN** primaju ga samo veze šaltera A

#### Scenario: Isti šalter u dve kartice
- **GIVEN** radnik sa WebApp-om otvorenim u dve kartice
- **WHEN** server pošalje događaj njegovom šalteru
- **THEN** obe kartice ga prime

### Requirement: Probni signal od kraja do kraja
Sistem SHALL omogućiti prijavljenom radniku da pošalje probni signal svom šalteru. Signal MUST stići u WebApp
tog šaltera kroz kanal uživo, sa vremenom slanja i oznakom pošiljaoca.

#### Scenario: Radnik šalje probni signal
- **GIVEN** WebApp radnika sa uspostavljenom vezom
- **WHEN** radnik pošalje probni signal
- **THEN** WebApp ga primi u roku od dve sekunde

### Requirement: Prikaz stanja veze u WebApp-u
WebApp SHALL prikazati da li je veza uživo uspostavljena i sam je ponovo uspostaviti posle prekida.

#### Scenario: Prekid i povratak veze
- **GIVEN** WebApp sa uspostavljenom vezom
- **WHEN** server postane nedostupan pa se vrati
- **THEN** WebApp prikazuje da veze nema, a zatim je bez osvežavanja stranice ponovo uspostavlja

### Requirement: Terminal ne koristi kanal uživo
Terminal MUST komunicirati sa serverom isključivo zahtevima koje sam započinje. Server MUST NOT zahtevati od
terminala trajnu vezu niti mu slati događaje.

#### Scenario: Terminal bez trajne veze
- **WHEN** terminal proveri svoj ključ i ne otvori nikakvu trajnu vezu
- **THEN** server ga i dalje prihvata pri sledećem zahtevu
