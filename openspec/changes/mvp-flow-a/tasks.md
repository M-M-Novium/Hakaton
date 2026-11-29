# Tasks

Svaka uloga iz `bootstrap-architecture/tasks.md` („Uloge“) ima ovde dve grupe. Uloga počinje kad završi svoje
taskove u `bootstrap-architecture`; ugovori u `contracts/` su već zaključani, pa grupe 1–10 idu paralelno. Grupa 11
je zajednička završna provera.

| Grupe | Uloga | Folderi | Čeka |
| --- | --- | --- | --- |
| 1, 2 | 1 – Backend: jezgro i podnesci | `backend/` (`Submissions`, `Terminal`, `Infrastructure/Pdf`) | `bootstrap` 4.10–4.12; za 1.2 funkciju polja procesa iz 3.1 |
| 3, 4 | 2 – Backend: obrasci, procesi i analizator | `backend/` (`Templates`, `Processes`, `FormAnalysis`), `analyzer/`, `samples/` | `bootstrap` 4.12 (šema baze), 8.3 (primeri obrazaca) |
| 5, 6 | 3 – WebApp | `webapp/` | `bootstrap` 7.1–7.4; radi prema `contracts/` i simulatoru |
| 7, 8 | 4 – Android: aplikacija korisnika | `android/user-app/` | `bootstrap` 9.3–9.5; za 8.4 NFC operacije iz 9.1 |
| 9, 10 | 5 – Android: NFC modul i terminal; ugovori i alati | `android/nfc-core/`, `android/terminal-app/`, `tools/`, `contracts/` | `bootstrap` 9.1, 9.2, 9.6 |

**Dogovori pre početka:**

- Uloge 1 i 2: potpis funkcije polja procesa (`design.md`, odluka 2). Uloga 2 je piše (3.1) i isporučuje prva.
- Uloge 4 i 5: operacije HCE skladišta („postavi spreman odgovor“, „povuci“, obaveštenje o potvrdi) i konačan AID (`contracts/nfc-apdu.md`).
- Važe ista pravila o zajedničkim fajlovima kao u `bootstrap-architecture`; izmena oblika poruke ide prvo u `contracts/`.

## 1. Backend: prijem i verifikacija podnesaka (uloga 1)

- [x] 1.1 Implementirati verifikaciju odgovora prema poljima procesa (samo tražena polja, obavezna, oblik po tipu, pravila formata iz kataloga i opisa polja, opcije) bez vrednosti u porukama; provera: testovi za svaki razlog (`not_requested`, `required`, `type`, `format`, `option`), za `contracts/examples/submission.json` nad `process-fields.json` (prolazi) i da poruke i log ne sadrže vrednosti
- [x] 1.2 Implementirati `POST /api/terminal/submissions`: provera oblika, proces u ustanovi šaltera, jedan red po `submission_id`, verifikacija, stanje `received` ili `rejected` (bez vrednosti), potvrda ili odbijanje prema `contracts/terminal-api.md`; provera: testovi za ispravan odgovor, bez ključa (401), proces druge ustanove (404), neispravno telo (400), odbijen odgovor (422, u bazi nema vrednosti)
- [x] 1.3 Implementirati idempotentnost: ponovljen `submission_id` vraća isti ishod sa `duplicate: true`, zatvoren podnesak vraća 409; provera: testovi za ponovljeno slanje, dva istovremena ista zahteva (jedan red) i slanje posle štampe (409, podaci se ne vraćaju u bazu)
- [x] 1.4 Implementirati `GET /api/submissions` i `GET /api/submissions/{id}` (primljen: vrednosti sa oznakama i `display_value`; odbijen: samo sporna polja) prema `contracts/staff-api.md`; provera: testovi za redosled liste, listu bez vrednosti, radnika drugog šaltera (404) i oblik oba stanja
- [x] 1.5 Implementirati `POST /api/submissions/{id}/printed` i `DELETE /api/submissions/{id}` sa stvarnim brisanjem vrednosti, spornih polja i dokumenata i praznim zapisom `closed`; provera: testovi da posle oba poziva u bazi nema vrednosti ni dokumenata, da rute podneska vraćaju 404 i da `printed` za odbijen podnesak vraća 409
- [x] 1.6 Slati `SubmissionReceived` i `SubmissionRemoved` u grupu šaltera, bez vrednosti polja; provera: test sa SignalR klijentima dva šaltera (prima samo svoj šalter) i test da telo događaja ne sadrži nijednu vrednost iz odgovora
- [x] 1.7 Dodati pozadinsko čišćenje posle 24h (vrednosti, dokumenti, prazni zapisi kojima je rok prošao) uz `SubmissionRemoved`; provera: test sa lažnim satom da je star podnesak obrisan i da je događaj poslat

## 2. Popunjavanje dokumenata (uloga 1: API; uloga 2: analizator)

Odluka tima 29.11.2026.: PDF popunjava analizator rutom `POST /fill` (`contracts/analyzer-api.md`). API priprema
podatke, poziva analizator i čuva dokumente; analizator upisuje vrednosti u obrazac.

- [x] 2.1 (uloga 2) U analizatoru implementirati `POST /fill` za AcroForm obrasce prema `contracts/analyzer-api.md`: vrednost u polje iz `placement.pdf_field_name` (`text` za tekstualna, `value` za potvrdna i izborna polja), font ugrađen u dokument, poravnanje forme, kodovi grešaka `invalid_request`, `unreadable_file`, `field_missing_in_template`, `fill_failed`, bez logovanja vrednosti; provera: test upisuje „Đorđe Šćepanović“ i „Ђорђе Шћепановић“ i izdvaja isti tekst iz rezultata, test za označeno potvrdno polje, za nepostojeće polje PDF-a (422) i da log ne sadrži vrednosti
- [x] 2.2 (uloga 1) U API-ju pripremati zahtev `/fill`: vrednost i tekst po tipu (datum `dd.MM.yyyy.`, „Da“/„Ne“, oznaka opcije, oznake višestrukog izbora), polja `auto` (`current_date`: datum izrade dokumenta), izostavljanje polja `ignored` i polja bez vrednosti; `AnalyzerPdfFormFiller` iza `IPdfFormFiller`; analizator u Compose-u (`bootstrap-architecture` 6.2); provera: testovi sa lažnim analizatorom za `15.05.2002.`, „Da“, oznaku opcije, izostavljeno neobavezno polje, današnji datum u `auto` polju i nedostupan analizator (`analyzer_unavailable`)
- [x] 2.3 (uloga 1) Povezati popunjavanje sa prijemom (dokument po obrascu procesa, stanje po dokumentu, neuspeh ne poništava prijem) i implementirati preuzimanje dokumenta i ponovni pokušaj; provera: testovi za proces sa dva obrasca, mapiranje na nepostojeće polje PDF-a (jedan `ready`, jedan `failed`), ponovni pokušaj i preuzimanje posle štampe (404)
- [x] 2.4 Dokumentovati u `backend/README.md` rute podnesaka i terminala, pozadinsko čišćenje i pravilo o logovanju; provera: svaka ruta podnesaka i terminala iz `contracts/` je navedena
- [x] 2.5 (uloga 2) U analizatoru `POST /fill` za običan PDF (mesto upisa `{page, rect}`): samo tekst, bez okvira, fontom Times New Roman ili Liberation Serif, u pravougaonik (smanjen da stane, `textarea` u više redova), izbor kao „X“ u praznom kvadratiću izabrane opcije ili krug oko odštampane opcije („ДА“, „М“); ako mesto ima `segments`, vrednost se deli po delovima (datum: dan, mesec, godina; kvadratići: po jedan znak); koordinate imaju početak gore levo (`contracts/schemas/analysis-result.schema.json`); provera: test nad PDF-om bez AcroForm-a da izdvojen tekst sadrži vrednost unutar pravougaonika, da je „X“ u pravougaoniku izabrane opcije i da su dan, mesec i godina svaki u svom delu, da nema novog pravougaonika i da je odštampana opcija zaokružena

## 3. Backend: obrasci i procesi (uloga 2; radi uloga 1 po dogovoru 29.11.2026.)

- [x] 3.1 Implementirati funkciju polja procesa (unija po ključu, obaveznost, redosled, preskakanje `ignored` i `auto`, `custom.` ključevi, otkrivanje sukoba tipova) i javnu rutu `GET /api/public/processes/{id}` sa ograničenjem broja zahteva; provera: testovi za isto polje u dva obrasca, obaveznost iz jednog obrasca, polje `ignored`, sukob tipova, nepostojeći proces (404) i odgovor koji prolazi `contracts/schemas/process-fields.schema.json`
- [x] 3.2 Implementirati `POST /api/templates` (čuvanje PDF-a, poziv analizatora, stanje `draft`), `GET` listu, `GET` jedan, `GET .../file` i `POST .../reanalyze`; provera: testovi za ispravan PDF, fajl koji nije PDF, prevelik fajl, PDF bez polja, nedostupan analizator (ništa nije sačuvano) i obrazac druge ustanove (404)
- [x] 3.3 Implementirati `PUT /api/templates/{id}` sa pravilima potvrđenog mapiranja (`contracts/staff-api.md`), uključujući proveru da svako `pdf_field_name` postoji u sačuvanom PDF-u, a svaki `{page, rect}` je unutar stranice; provera: testovi za potvrdu, `auto` polje bez obaveznosti, `auto` polje koje nije datum (odbija se), neodređenu obaveznost, ključ van kataloga, izborno polje bez opcija, nepostojeće polje PDF-a, pravougaonik van stranice i dupliran `field_slug`
- [x] 3.4 Implementirati `DELETE /api/templates/{id}` (odbija ako bi proces ostao prazan, inače uklanja iz procesa); provera: testovi za jedini obrazac procesa (409 sa listom procesa) i jedan od dva (obrisan, proces ima jedan)
- [x] 3.5 Implementirati CRUD procesa (`/api/processes`) sa `qr_text` iz `PUBLIC_API_URL`: bar jedan obrazac, samo potvrđeni, redosled, sukob tipova; provera: testovi za nov proces, prazan `template_ids`, nepotvrđen obrazac, sukob tipova, isti obrazac u dva procesa, brisanje (obrasci ostaju) i `qr_text` koji prolazi `contracts/schemas/qr-payload.schema.json`
- [x] 3.6 Napisati `samples/*.mapping.json` za tri demo obrasca i proširiti seed da napravi obrasce i procese „Prijava teme završnog rada“, „Odbrana završnog rada“ i „Upis u školsku 2026/2027. godinu“ (stvarni prazni obrasci umesto izmišljenih, odluka tima 29.11.2026.); provera: test nad praznom bazom nalazi tri potvrđena obrasca i tri procesa (i posle drugog pokretanja isto), svako mapiranje prolazi pravila potvrde i svako mesto upisa je u svom PDF-u
- [x] 3.7 Dokumentovati u `backend/README.md` rute obrazaca i procesa i kako se dodaje demo obrazac; provera: svaka ruta obrazaca i procesa iz `contracts/staff-api.md` je navedena

## 4. Analizator: izvlačenje i pravila (uloga 2)

- [x] 4.1 Implementirati izvlačenje AcroForm polja (naziv, opis, tip, opcije, mesto upisa; oznaka iz opisa, teksta uz polje ili naziva); provera: testovi nad AcroForm obrascima napravljenim u testu da je svako polje izvučeno tačno jednom, sa očekivanim tipom i mestom upisa
- [x] 4.2 Implementirati normalizaciju teksta (mala slova, ćirilica u latinicu, dijakritici, interpunkcija) i poklapanje sa sinonimima iz kataloga; provera: tabelarni testovi: „Ime“, „ЈМБГ“, „Datum rodjenja:“, „E-mail adresa“ daju očekivane ključeve, a „Svrha zahteva“ ostaje bez ključa
- [x] 4.3 Implementirati pravila za drugu osobu, polja koja se ne traže od korisnika i dva polja za isti ključ; provera: testovi: „Ime oca“ ne daje `personal.first_name`, „JMBG supružnika“ je ručni unos, „Potpis podnosioca“ i „Popunjava služba“ su `ignored`, a od dva polja za isti ključ ključ dobija jedno
- [x] 4.4 Povezati sa `POST /analyze`: rezultat u obliku `contracts/schemas/analysis-result.schema.json`, tip iz kataloga za predložen ključ, neodređena obaveznost, verzija analizatora, odbijanje PDF-a bez polja; provera: test da rezultat za svaki demo obrazac prolazi šemu i da se verzija slaže sa `/health`
- [x] 4.5 Ažurirati `analyzer/README.md` (kako se dodaju sinonimi i pravila, kako se pokreću testovi); provera: komande iz README-ja rade kako su napisane
- [x] 4.6 Implementirati polja običnog PDF-a (linije, kvadratići, ćelije, okviri, liste sa šiframa, „ДА / НЕ“, tabele izbora, deo za službu, preskakanje razdvajanja i numerisanih tabela) sa mestom `{page, rect}` i `options[].rect`; provera: testovi nad obrascima nacrtanim u testu za svako pravilo, i testovi nad svim PDF-ovima iz `docs/` da rezultat prolazi šemu i katalog i da su ključna polja prepoznata
- [x] 4.7 Implementirati datum popunjavanja (`source: auto`, `auto_value: current_date` za datum bez opisa i „У <место>, ____ године“), datum u delovima `__.__.____` kao jedno polje sa `placement.segments` i delove kvadratića; provera: testovi za „U Nisu, dana __.__.______. godine“ (jedan datum, tri dela, `auto`), „Datum rodjenja“ (ključ iz profila, nije `auto`), datum u delu za službu (`ignored`), 13 delova JMBG-a i obrazac `obrasci/izjava-pristanak-obarade-podataka-o-licnosti2026.pdf`
- [x] 4.8 U delu i na stranici za službu `ignored` su samo polja bez ključa iz kataloga; lični podaci podnosioca ostaju iz profila; katalog dopunjen ključevima `employment.employer`, `employment.occupation`, `contact.phone_home`, `contact.phone_work`; provera: test da na prvoj strani `docs/upitnik_za_davaoce.pdf` ime, JMBG, datum rođenja, pol, mesto, adresa, telefoni, preduzeće i zanimanje dolaze iz profila, a šifra, krvna grupa, nalazi i potpisi su `ignored`, i test dela za službu nacrtanog u testu
- [x] 4.9 Sken koji je prošao kroz OCR: oznake iz OCR teksta, linije, kvadratići i ćelije iz piksela slike (OCR crte se odbacuju); sken bez teksta se odbija uz uputstvo; odeljci „ПОПУЊАВА СЛУЖБЕНО ЛИЦЕ“ / „ПОПУЊАВА ДАВАЛАЦ“; izbor slovom („Пол: М Ж“); dopuna ДА/НЕ iz kolone i podela fraze „ДА НЕ“; ispravljeno spajanje delova linije iste visine; provera: testovi nad `obrasci/Upitnik-za-davaoce-ocr.pdf` (6 kvadratića broja davaoca, adresa, današnji datum, pol М/Ж, bar 33 pitanja sa ДА i НЕ) i `obrasci/upitnik-davaoci-nis.pdf` (odbijen uz uputstvo), bez promena na ostalim obrascima

## 5. WebApp: radni prostor šaltera (uloga 3)

- [x] 5.1 Implementirati listu podnesaka (učitavanje sa servera, prazno stanje, znak za novu stavku) uz događaje `SubmissionReceived` i `SubmissionRemoved` i ponovno učitavanje posle povratka veze; provera: testovi komponente za praznu listu, novu stavku na događaj, uklanjanje na događaj i da podnesak stigao tokom prekida veze bude prikazan posle povratka
- [x] 5.2 Implementirati pregled primljenog podneska (vrednosti sa oznakama, dokumenti, oznaka neuspelog dokumenta sa ponovnim pokušajem); provera: testovi sa lažnim odgovorom iz `contracts/staff-api.md` za oba stanja dokumenta
- [x] 5.3 Implementirati pregled odbijenog podneska (sporna polja sa razlogom na srpskom, odbacivanje); provera: test da se svaki razlog prikazuje svojom porukom i da nijedna vrednost nije prikazana
- [ ] 5.4 Implementirati pregled PDF-a u okviru i štampu; provera: uz pokrenut sistem i podnesak predat simulatorom, dokument se vidi i dijalog za štampu se otvara
- [x] 5.5 Implementirati „Odštampano“ i odbacivanje sa upozorenjem, i čišćenje podataka iz memorije pri završetku i odjavi; provera: test da posle odjave keš upita ne sadrži podnesak i da u `localStorage`/`sessionStorage` nema ničeg osim tokena
- [x] 5.6 Dodati tabelu poruka za kodove grešaka i prikaz greške „podnesak više ne postoji“; provera: test mapiranja svakog koda iz `contracts/staff-api.md` na poruku

## 6. WebApp: obrasci i procesi (uloga 3)

- [x] 6.1 Implementirati listu obrazaca (naziv, stanje, broj procesa) i otpremanje PDF-a sa porukama za svaki kod odbijanja; provera: testovi za listu, uspešno otpremanje i svaku grešku otpremanja
- [x] 6.2 Implementirati ekran mapiranja: PDF pored tabele polja; izmena oznake, tipa, izvora (profil, ručni unos, ne traži se), ključa iz kataloga, obaveznosti i opcija; potvrda sa prikazom grešaka uz polje; ponovna analiza; provera: testovi za izmenu ključa, označavanje polja da se ne traži, potvrdu i prikaz greške `invalid_mapping` uz pravo polje
- [x] 6.3 Implementirati brisanje obrasca sa porukom kad je obrazac jedini u nekom procesu; provera: test za uspešno brisanje i za odbijanje sa listom procesa
- [x] 6.4 Implementirati listu i formu procesa (naziv, izbor potvrđenih obrazaca, redosled), izmenu i brisanje, sa porukama za prazan izbor, nepotvrđen obrazac i sukob tipova; provera: testovi za svaki od ta tri slučaja i za uspešno čuvanje
- [ ] 6.5 Implementirati prikaz procesa sa listom polja i QR kodom, i stranicu za štampu QR koda sa nazivom procesa i ustanove; provera: test da QR sadrži tačno `qr_text` sa servera, i ručna provera da ga aplikacija korisnika skenira sa ekrana i sa papira
- [x] 6.6 Ažurirati `webapp/README.md` (stranice, tok radnika, kako se dodaje poruka za nov kod greške); provera: komande iz README-ja rade kako su napisane
- [x] 6.7 U ekranu mapiranja dodati izvor „današnji datum“ (`source: auto`, `auto_value: current_date`, samo za tip `date`, bez obaveznosti) i prikaz delova mesta upisa (`placement.segments`) i mesta opcija (`options[].rect`) na pregledu PDF-a; provera: test da se predlog analizatora sa `auto` poljem prikazuje i potvrđuje bez greške, i da promena izvora u `auto` za polje koje nije datum nije dozvoljena

## 7. Aplikacija korisnika: profil (uloga 4)

- [x] 7.1 Implementirati `profile` (čitanje i pisanje po ključu, provera prema katalogu) i komponentu `FieldInput` za svih 10 MVP tipova; provera: jedinični testovi provere (JMBG, mejl, datum, opcije) i testovi komponente po tipu
- [x] 7.2 Implementirati ekran Profil (grupe iz kataloga, unos, izmena, brisanje vrednosti, brisanje svih podataka uz potvrdu); provera: test da sačuvana vrednost ostaje posle ponovnog otvaranja baze i da izmena ne pokreće nijedan mrežni zahtev
- [x] 7.3 Implementirati otključavanje (`BiometricPrompt` sa dozvoljenim zaključavanjem ekrana; upozorenje ako ga nema) pre prikaza profila i pripremljenih odgovora; provera: testovi sa lažnim modulom za uspeh, otkazivanje i uređaj bez zaključavanja
- [ ] 7.4 Implementirati demo profil (samo debug varijanta, oznaka „simulacija“) i ekran Istorija; provera: test da demo profil sadrži samo izmišljene vrednosti iz jednog fajla i da se u istoriji ne čuvaju vrednosti polja

## 8. Aplikacija korisnika: skeniranje, popunjavanje i predaja (uloga 4)

- [x] 8.1 Implementirati skeniranje i parsiranje QR koda procesa (odbijanje tuđeg koda, objašnjenje za dozvolu kamere) i preuzimanje polja procesa sa rokom od 10 s; provera: testovi parsiranja nad `contracts/examples/qr-payload.txt` i tuđim kodom, i testovi sa lažnim serverom za uspeh, 404, nedostupan server i da zahtev ne nosi podatke korisnika
- [x] 8.2 Implementirati popunjavanje (zaglavlje ustanove i procesa, vrednosti iz profila, istaknuta polja koja nedostaju, nepodržan tip) sa istim pravilima provere kao server; provera: testovi nad `contracts/examples/process-fields.json`: profil koji ima sve, profil kojem nešto nedostaje, obavezno polje, neispravan format, i da `contracts/examples/submission.json` prolazi proveru
- [x] 8.3 Implementirati ekran potvrde i pravljenje odgovora samo od traženih polja sa novim `submission_id`; upis u profil pri potvrdi (nova polja bez pitanja, izmenjena uz pitanje, `custom.` ključevi); provera: testovi da odgovor za proces od tri polja sadrži tačno ta tri ključa i prolazi `contracts/schemas/submission.schema.json`, i testovi učenja polja
- [x] 8.4 Implementirati pripremljene odgovore (lista, izmena sa novim identifikatorom, brisanje) i ekran „Prisloni telefon“ koji odgovor postavlja u HCE skladište pri ulasku i povlači pri izlasku; provera: testovi da je terminalu dostupan samo izabrani odgovor i samo dok je ekran otvoren
- [ ] 8.5 Implementirati stanje posle predaje (na potvrdu terminala odgovor prelazi u istoriju, poruka da ishod saopštava radnik) i ponovno otvaranje procesa iz istorije radi ispravke; provera: testovi za potvrđenu predaju, prekinut prenos (odgovor ostaje pripremljen) i ispravku sa novim identifikatorom
- [ ] 8.6 Dopuniti `android/README.md` delom o aplikaciji korisnika (tok, demo profil, šta treba od mreže i kad); provera: koraci iz README-ja se mogu izvesti kako su napisani

## 9. NFC modul i terminal (uloga 5)

- [x] 9.1 U `nfc-core` dodati režim čitača „samo čitaj“ (prihvata identifikator iz stanja telefona) i operacije HCE skladišta „postavi spreman odgovor“ i „povuci“; provera: jedinični testovi protokola za čitanje bez prethodnog zahteva, za telefon bez spremnog odgovora i za povučen odgovor
- [x] 9.2 U `terminal-app` zameniti WebSocket klijent pozivom `POST /api/terminal/submissions` uz `X-Desk-Key`, jednom dok je telefon prislonjen, uz potvrdu telefonu tek posle presude servera; terminal ništa ne čuva i ne ponavlja; provera: testovi sa lažnim serverom za prihvatanje, odbijanje (422) i ostale kodove, i nedostupan server (telefon ne dobija potvrdu, odgovor ostaje spreman)
- [x] 9.3 Implementirati ekran terminala (čeka, čita, šalje, predato, odbijeno, proces se ne obrađuje ovde, nema spremnog odgovora, greška) bez prikaza sadržaja odgovora; provera: testovi mapiranja ishoda na stanje ekrana, i pregled logova da ne sadrže sadržaj odgovora
- [ ] 9.4 Proveriti na dva telefona: predaja jednim prislanjanjem, telefon u režimu rada u avionu, prekid i ponovno prislanjanje, izgubljena potvrda (jedan podnesak na serveru); provera: zabeležen ishod po slučaju u `android/README.md`
- [ ] 9.5 Ažurirati `contracts/nfc-apdu.md` prema onome što je implementirano (zatvorene tačke za usklađivanje, konačan AID) i skinuti oznaku `PREDLOG` kad se kod i dokument slažu; provera: svaka komanda i statusna reč u dokumentu postoji u `nfc-core`

## 10. Alati i provera toka (uloga 5)

- [ ] 10.1 Dodati u `tools/terminal-sim` komandu `submit-demo <process_id>` (polja sa javne rute, odgovor od izmišljenog demo profila, opcija za neispravan odgovor); provera: uz pokrenut sistem ispravan odgovor dobija potvrdu, a neispravan `invalid_submission`
- [ ] 10.2 Napisati `tools/flow-smoke` (prijava → procesi → predaja → lista podnesaka → PDF → provera teksta → „Odštampano“ → podnesak nestao → ponovljena predaja daje 409); provera: skripta završava sa kodom 0 na čisto podignutom sistemu
- [ ] 10.3 Ažurirati `tools/README.md` i, ako je tokom implementacije nešto promenjeno, `contracts/` i `TAPNI_SPEC.md`; provera: `npm run check` prolazi i nema neslaganja između ugovora i koda (`ContractsTests`)

## 11. Završna provera (svi)

- [ ] 11.1 Pokrenuti `tools/flow-smoke` na čisto podignutom sistemu; provera: kod 0
- [ ] 11.2 Proći tok A sa dva telefona za oba demo procesa: skeniranje QR koda sa papira, demo profil, dopuna jednog polja, potvrda, prislanjanje, dokument u WebApp-u, štampa, „Odštampano“; provera: zabeležen ishod po koraku, uključujući prikaz dijakritika u odštampanom dokumentu
- [ ] 11.3 Proći tok B (odgovor pripremljen unapred, aplikacija zatvorena pa otvorena, telefon bez mreže pri prislanjanju) i odbijanje (ručno pokvaren odgovor preko simulatora, radnik vidi sporna polja); provera: zabeležen ishod
- [ ] 11.4 Proći tok C sa novim PDF-om: otpremanje, ispravka mapiranja, potvrda, nov proces, štampa QR koda, pa tok A za taj proces; provera: zabeležen ishod
- [ ] 11.5 Proveriti brisanje: posle „Odštampano“ baza nema vrednosti ni dokumente, a logovi API-ja i terminala ne sadrže vrednosti polja; provera: upit nad bazom i pretraga logova za demo JMBG
- [x] 11.6 Pokrenuti `openspec validate mvp-flow-a --strict`; provera: bez grešaka (29.11.2026.)

## Workflow follow-up

- Snimiti rezervni video demoa čim tok A prvi put prođe na telefonima (`TAPNI_SPEC.md` 9; nema rezervnog puta bez NFC-a).
- Arhivirati `bootstrap-architecture`, pa `mvp-flow-a`, kad su svi taskovi čekirani.
