# Tasks

Grupa 1 se radi prva i zajednički. Posle nje grupe 2–6 (backend), 7 (alati), 8 (WebApp) i 9–11 (mobilna) mogu
paralelno; grupa 12 je zajednička završna provera.

Grupe pripadaju tokovima iz `bootstrap-architecture/tasks.md` („Stanje i paralelni rad“). Tok ovde počinje kad
završi svoje taskove u `bootstrap-architecture` i kad je grupa 1 gotova:

| Grupe ovde | Tok | Čeka u `bootstrap-architecture` |
| --- | --- | --- |
| 1 (ugovori) | E | 3.1 i 3.3 (šeme i kripto test vektor na koje se nadovezuje) |
| 2–6 (backend) | A | testovi za 4.2–4.8, 4.9, 6.1 |
| 7 (alati) | E | 8.1–8.3 |
| 8 (WebApp) | C | 7.1–7.4 |
| 9–11 (mobilna) | D | 9.1–9.5 |

Svi tokovi poštuju ista pravila o zajedničkim fajlovima kao u `bootstrap-architecture`. Nova EF migracija iz grupe 3.1
ima jednog vlasnika (tok A).

## 1. Ugovori (zaključati pre koda)

- [ ] 1.1 Dovesti `contracts/schemas/session-info`, `submission-payload`, `submission-envelope` i `qr-payload` u oblik iz `design.md` odluke 1, sa primerima; provera: `tools/validate-contracts` prolazi za sve primere
- [ ] 1.2 Dopuniti `contracts/terminal-api.md` rutama terminala i javnim rutama, kodovima odbijanja i pravilom idempotentnosti; provera: tabela ruta se poklapa sa `design.md` odlukom 7
- [ ] 1.3 Dopuniti `contracts/realtime-events.md` događajima `SessionOpened`, `SessionClosed`, `SubmissionReceived` uz napomenu da ne nose vrednosti polja; provera: svaki događaj ima primer poruke
- [ ] 1.4 Ažurirati `TAPNI_SPEC.md` ako se neki oblik razlikuje od poglavlja 4 i 5; provera: nema neslaganja između speca i `contracts/`

## 2. Backend: paketi i demo podaci

- [ ] 2.1 Dodati treći demo obrazac (izjava uz upis) u `tools/sample-forms` i `samples/`, i `samples/*.mapping.json` za sva tri obrasca u obliku `analysis-result`; provera: test da svako mapiranje prolazi šemu i da svako `pdf_field_name` postoji u svom PDF-u
- [ ] 2.2 Proširiti `DbSeeder` da učita obrasce i mapiranja i napravi pakete „Upis na master“ i „Zahtev za potvrdu o studiranju“; provera: test nad praznom bazom nalazi dva paketa i tri obrasca, a posle drugog pokretanja isto
- [ ] 2.3 Implementirati računanje liste polja paketa (unija po ključu, obaveznost, `custom.` ključevi) i `GET /api/packages`; provera: testovi za isto polje u dva obrasca, obaveznost iz jednog obrasca, polje bez standardnog ključa i paket druge ustanove

## 3. Backend: sesije

- [ ] 3.1 Dodati migraciju za ono što sesiji nedostaje (lista polja, heš tokena, delimični jedinstveni indeks po šalteru) i generisanje para ključeva i tokena; provera: test da dve sesije u stanju `waiting` za isti šalter ne mogu da postoje
- [ ] 3.2 Implementirati `POST /api/sessions`, `GET /api/sessions/current` i `POST /api/sessions/{id}/cancel`; provera: testovi za uspešno otvaranje, paket druge ustanove, zatvaranje stare sesije pri otvaranju nove i otkazivanje
- [ ] 3.3 Implementirati `GET /api/terminal/session` i `GET /api/public/sessions/{id}`; provera: testovi za sadržaj `session-info` prema šemi, odsustvo privatnog ključa, terminal drugog šaltera, pogrešan token (isti odgovor kao za nepostojeću sesiju)
- [ ] 3.4 Implementirati istek (provera pri pristupu + pozadinski servis) sa brisanjem ključa; provera: test sa lažnim satom da istekla sesija odbija pristup i da joj je ključ obrisan
- [ ] 3.5 Slati `SessionOpened` i `SessionClosed` kroz hubove; provera: test sa SignalR klijentima da terminal šaltera prima sesiju, a terminal drugog šaltera ne

## 4. Backend: šifrovanje i podnesci

- [ ] 4.1 Implementirati dešifrovanje omotača prema `contracts/crypto.md`; provera: test prolazi objavljeni test vektor i odbija omotač sa izmenjenim bajtom
- [ ] 4.2 Implementirati proveru podneska (samo tražena polja, obavezna polja, tip i format iz kataloga) bez vrednosti u porukama; provera: testovi za višak polja, nedostajuće obavezno polje, JMBG od 12 cifara, i da odgovor i log ne sadrže vrednosti
- [ ] 4.3 Implementirati prijem na obe rute (`/api/terminal/…/submission`, `/api/public/…/submission`) sa atomskim prelazom `waiting → received`, hešom omotača i idempotentnim odgovorom; provera: testovi za ispravan podnesak, isteklu sesiju, ponovljen isti omotač (200, jedan podnesak), drugačiji omotač (409), dva istovremena omotača (jedan uspeva) i terminal drugog šaltera
- [ ] 4.4 Dodati ograničenje broja zahteva na javnim rutama; provera: test da prekoračenje vraća 429
- [ ] 4.5 Implementirati `GET /api/submissions/{id}` i `POST /api/submissions/{id}/printed` sa stvarnim brisanjem; provera: testovi za službenika drugog šaltera, i da posle `printed` red podneska i dokumenti ne postoje u bazi
- [ ] 4.6 Dodati pozadinsko čišćenje posle 24h i `SubmissionReceived` događaj; provera: test sa lažnim satom da je star podnesak obrisan, i test da događaj ne sadrži vrednosti polja

## 5. Backend: popunjavanje dokumenata

- [ ] 5.1 Dodati font Noto Sans i implementirati `ITextPdfFormFiller` (upis vrednosti ugrađenim fontom, poravnanje forme); provera: test upisuje „Đorđe Šćepanović“ i „Ђорђе Шћепановић“ i izdvaja isti tekst iz rezultata
- [ ] 5.2 Implementirati oblikovanje vrednosti po tipu (datum, potvrdno polje, izbor, višestruki izbor) i prazna polja; provera: testovi za `15.05.2002.`, označeno potvrdno polje i prazno neobavezno polje
- [ ] 5.3 Povezati popunjavanje sa prijemom podneska (dokument po obrascu, stanje po dokumentu, neuspeh ne poništava prijem) i rute za preuzimanje i ponovni pokušaj; provera: testovi za paket sa dva obrasca, neispravno mapiranje jednog obrasca i preuzimanje posle `printed` (404)
- [ ] 5.4 Dokumentovati u `backend/README.md` rute toka A, pozadinske servise i pravilo o logovanju; provera: svaka ruta iz `design.md` odluke 7 je navedena

## 6. Backend: provera slice-ova

- [ ] 6.1 Ukloniti 501 odgovore sa ruta `Sessions`, `Submissions` i `Packages` (čitanje) i ažurirati postojeće testove pristupa; provera: `dotnet test backend` zelen

## 7. Alati

- [ ] 7.1 Dodati u `tools/` zajednički modul za pravljenje omotača (isti test vektor) i režim releja u `terminal-sim` (`SessionOpened` ispis, komanda `submit-demo`); provera: uz pokrenut sistem i otvorenu sesiju, `submit-demo` dobija potvrdu prijema
- [ ] 7.2 Napisati `tools/flow-a-smoke` (prijava → sesija → omotač → PDF → provera teksta → `printed` → provera brisanja); provera: skripta završava sa kodom 0 na čisto podignutom sistemu
- [ ] 7.3 Ažurirati `terminal/README.md` i `tools/README.md` (redosled poziva terminala, kako se proverava prema simulatoru); provera: koraci iz README-ja se mogu izvesti kako su napisani

## 8. WebApp: radni prostor službenika

- [ ] 8.1 Implementirati izbor paketa i otvaranje sesije sa stanjem sa servera (`GET /api/sessions/current`); provera: testovi komponente za listu paketa, praznu listu i prelaz u stanje „čeka“
- [ ] 8.2 Implementirati prikaz sesije koja čeka (QR, odbrojavanje, stanje terminala, otkazivanje, istek sa „Otvori ponovo“); provera: testovi sa lažnim satom za istek i za otkazivanje
- [ ] 8.3 Implementirati prijem uživo (`SubmissionReceived`, `SessionClosed`) i ponovno učitavanje stanja posle povratka veze; provera: test da propušten događaj ne ostavlja ekran u stanju „čeka“ posle povratka veze
- [ ] 8.4 Implementirati pregled podataka i dokumenata (PDF u okviru, štampa, oznaka neuspelog dokumenta sa ponovnim pokušajem); provera: uz pokrenut sistem i `tools/flow-a-smoke` do koraka prijema, dokument se vidi i dijalog za štampu se otvara
- [ ] 8.5 Implementirati „Odštampano“ sa upozorenjem i čišćenje podataka iz memorije pri završetku i odjavi; provera: test da posle odjave keš upita ne sadrži podnesak i da ništa nije u `localStorage`/`sessionStorage` osim tokena
- [ ] 8.6 Dodati poruke o greškama na srpskom za sve kodove odbijanja i prekid veze, i ažurirati `webapp/README.md`; provera: test mapiranja kodova na poruke

## 9. Mobilna: profil

- [ ] 9.1 Implementirati `src/profile` (čitanje/pisanje po ključu, provera prema katalogu) i komponentu `FieldInput` za svih 10 MVP tipova; provera: jedinični testovi provere (JMBG, mejl, datum) i testovi komponente po tipu
- [ ] 9.2 Implementirati ekran Profil (grupe iz kataloga, unos, izmena, brisanje vrednosti, brisanje svih podataka uz potvrdu); provera: test da sačuvana vrednost ostaje posle ponovnog otvaranja baze
- [ ] 9.3 Implementirati otključavanje (biometrija ili zaključavanje ekrana; upozorenje ako ga nema); provera: testovi sa lažnim modulom za uspeh, otkazivanje i uređaj bez zaključavanja
- [ ] 9.4 Implementirati demo profil (samo razvojno izdanje, oznaka „simulacija“) i ekran Istorija; provera: test da demo profil sadrži samo izmišljene vrednosti iz jednog fajla i da se u istoriji ne čuvaju vrednosti polja

## 10. Mobilna: omotač i transport

- [ ] 10.1 Implementirati `src/crypto` (omotač po `contracts/crypto.md`) sa `@noble/*` i `expo-crypto`; provera: test prolazi objavljeni test vektor, i merenje na telefonu ispod 500 ms
- [ ] 10.2 Implementirati `HttpTransport.fetchSession` i `submit` (token iz QR koda, kodovi odbijanja, rok, ponovni pokušaj sa istim omotačem); provera: testovi sa lažnim serverom za uspeh, svaki kod odbijanja, nedostupan server i ponovljeno slanje
- [ ] 10.3 Implementirati skeniranje QR koda (parsiranje `tapni://`, odbijanje tuđeg koda, upozorenje za server koji nije podešen); provera: testovi parsiranja za ispravan kod, tuđ kod i drugi server

## 11. Mobilna: popunjavanje, saglasnost, ishod

- [ ] 11.1 Implementirati `src/session` (polja, vrednosti iz profila, polja koja nedostaju, istek) i ekran popunjavanja sa zaglavljem ustanove, usluge i preostalog vremena; provera: testovi za profil koji ima sve, profil kojem nešto nedostaje, obavezno polje i nepodržan tip
- [ ] 11.2 Implementirati upis u profil pri potvrdi obrasca (nova polja bez pitanja, izmenjena uz pitanje, `custom.` ključevi); provera: testovi za novo standardno polje, prilagođeno polje i izmenjenu vrednost
- [ ] 11.3 Implementirati ekran saglasnosti (ustanova, tačna lista polja i vrednosti, potvrda, odustajanje) i pravljenje podneska samo od traženih polja; provera: test da podnesak za sesiju od tri polja sadrži tačno ta tri ključa
- [ ] 11.4 Implementirati slanje i ekran ishoda (uspeh, povratak na sporno polje, ponovni pokušaj, istek) i zapis u istoriju posle uspeha; provera: testovi za svaki ishod i da neuspeh ne pravi zapis u istoriji
- [ ] 11.5 Ažurirati `mobile/README.md` (tok na telefonu, demo profil, podešavanje servera za demo); provera: koraci iz README-ja se mogu izvesti kako su napisani

## 12. Završna provera toka

- [ ] 12.1 Pokrenuti `tools/flow-a-smoke` na čisto podignutom sistemu; provera: kod 0
- [ ] 12.2 Proći tok A sa stvarnim telefonom preko QR puta za oba demo paketa (demo profil, dopuna jednog polja, saglasnost, dokument u WebApp-u, štampa, „Odštampano“); provera: zabeležen ishod po koraku, uključujući prikaz dijakritika u odštampanom dokumentu
- [ ] 12.3 Proveriti brisanje: posle „Odštampano“ baza nema podnesak ni dokumente, a logovi API-ja ne sadrže vrednosti polja; provera: upit nad bazom i pretraga logova za demo JMBG
- [ ] 12.4 Pokrenuti `openspec validate mvp-flow-a --strict`; provera: bez grešaka

## Workflow follow-up

- Snimiti rezervni video demoa toka A (`TAPNI_SPEC.md` 9).
- Arhivirati promenu kad tok prođe na telefonu, pa nastaviti sa `mvp-flow-c` i `nfc-transport`.
