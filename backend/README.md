# Backend (TapNi.Api)

.NET 11 Minimal API organizovan po feature-ima (Vertical Slices): prijava radnika i terminala, katalog polja,
provera zdravlja, kanal uživo (SignalR), obrasci, procesi i podnesci. Ugovori sa ostalim komponentama su u
[`contracts/`](../contracts/README.md); oblik poruke se menja prvo tamo, pa u kodu.

## Pokretanje u kontejneru (dovoljan je Docker)

Iz korena repoa:

```sh
cp .env.example .env                       # samo prvi put; .env se ne commit-uje
docker compose up -d --build --wait db api
docker compose ps                          # db i api treba da budu healthy
```

API sluša na `http://localhost:8080` (port je `API_PORT` iz `.env`). Pri pokretanju primenjuje EF migracije i dodaje
demo podatke (ustanova, „Šalter 1“, nalog `sluzbenik` i demo obrasci i procesi iz `samples/`), ako ih nema. Brza
provera je u [`README.md`](../README.md) u korenu.

## Pokretanje lokalno (.NET 11 SDK)

Baza i dalje može iz Compose-a (`docker compose up -d --wait db`). Promenljive iz `.env` moraju biti u okruženju:

```sh
set -a; . ./.env; set +a                   # POSIX shell (Git Bash, WSL, macOS, Linux)
dotnet run --project backend/src/TapNi.Api # http://0.0.0.0:8080; katalog iz ../catalog (appsettings.Development.json)
```

## Testovi

Na oba načina testovi pokreću pravi API (`WebApplicationFactory`) nad sopstvenom praznom PostgreSQL bazom
`tapni_test_*`, koju posle testa brišu. Podaci sistema se ne menjaju.

| Način | Komanda | Odakle je baza |
| --- | --- | --- |
| bez SDK-a | `docker compose --profile test run --build --rm backend-tests` | server `db` iz Compose-a (`TAPNI_TEST_POSTGRES`) |
| lokalno | `dotnet test --solution backend/TapNi.slnx` | Testcontainers podiže `postgres:17` (treba Docker) |

Jedan test ili jedna klasa: `--filter-method "*Ime_testa"` ili `--filter-class "*DeskHubTests"` (xUnit v3 +
Microsoft Testing Platform). U Compose načinu filter ide posle `--entrypoint`:
`docker compose --profile test run --rm --entrypoint dotnet backend-tests test --solution backend/TapNi.slnx --no-restore --filter-class "*ContractsTests"`.

Pomoćni delovi u `tests/TapNi.Api.Tests/Infrastructure/`: `RunningApi` (API + baza + klijent), `TapNiApiFactory`
(test podešavanja), `FakeAnalyzerHandler` (lažni analizator), `TestTokens` (ručno sastavljen JWT), `TempCatalog`
(namerno pokvaren katalog), `DeskConnection` (SignalR veza kroz TestServer; beleži `Ping` i događaje podnesaka),
`FakeAnalyzerHandler.Filling(...)` i `FillCall` (lažni `/fill` koji pamti delove `file` i `request`),
`FakeAnalyzerHandler.Analyzing(...)` (lažni `/analyze`, pamti otpremljene fajlove), `TestPdfs` (pravi AcroForm PDF
sa zadatim poljima ili običan PDF zadatih stranica), `ContractExamples` (primeri iz `contracts/examples/`),
`TestData` (obrasci, proces sa potvrđenim obrascima, drugi šalter i druga ustanova upisani direktno u bazu),
`Terminal` i `Staff` (zahtevi terminala i radnika, uključujući otpremanje obrasca) i `CapturedLogs` (hvatanje logova
API-ja). `RunningApi.StartAsync(..., configureServices: ...)` menja servise za jedan test, na primer lažni sat
(`FakeTimeProvider`), a `overrides` podešavanja (npr. `PublicApi:ProcessRequestsPerMinute`). Testovi počinju bez
demo obrazaca (`Seed:DemoForms=false`); seed demo obrazaca proverava `DemoFormsSeederTests`.

`ContractsTests` poredi rute, hubove i događaje iz koda sa tabelama u `contracts/*.md`: nova ruta bez ugovora ili
ruta iz ugovora koje nema u kodu obara test.

## Struktura

```
src/TapNi.Api/
  Program.cs              nabraja servise i slice-ove
  Features/<Slice>/       jedan slice = endpoint-i, validacija, logika i pristup podacima te mogućnosti
  Infrastructure/         zajedničko: Persistence (EF, migracije, seed), Security, Realtime, Catalog, Analyzer, Pdf, Http
tests/TapNi.Api.Tests/    testovi po slice-u i Infrastructure/ sa pomoćnim delovima
```

Jedan tip po fajlu; grupe istih tipova su u podfolderima (`Persistence/Entities`, `Persistence/Configurations`,
`Realtime/Hubs`, `Realtime/Contracts`, `Security/Constants`, `Catalog/Model`, `Features/*/Contracts`), uz
namespace foldera iznad njih.

## Podela slice-ova između uloga

| Uloga | Slice-ovi i delovi |
| --- | --- |
| 1 – backend: jezgro, podnesci, obrasci i procesi | `Auth`, `Health`, `Realtime`, `Terminal`, `Submissions`, `Catalog`, `Templates`, `Processes`; `Infrastructure/`, `Program.cs`, EF migracije, `docker-compose.yml`, `samples/` |
| 2 – analizator | `FormAnalysis`, `analyzer/` (analiza i popunjavanje, `contracts/analyzer-api.md`) |

`Templates` i `Processes` (mvp-flow-a grupa 3) radi uloga 1 po dogovoru tima od 29.11.2026.
`Infrastructure/`, `Program.cs` i migracije menja samo uloga 1; uloga 2 javlja šta joj treba
(`openspec/changes/bootstrap-architecture/tasks.md`, „Pravila da se uloge ne sudaraju“).

## Kako se dodaje slice

1. Ruta i oblik poruke prvo u `contracts/` (inače `ContractsTests` pada).
2. `Features/<Ime>/<Ime>Endpoints.cs` sa jednom metodom `Map<Ime>Endpoints(this IEndpointRouteBuilder app)`;
   DTO-ovi u `Features/<Ime>/Contracts/`, po jedan u fajlu.
3. Svaka ruta izričito navodi pristup: `RequireAuthorization(AuthPolicies.Clerk)` za radnika,
   `AuthPolicies.Terminal` za terminal ili `AllowAnonymous()` za javno. Bez toga važi podrazumevana politika
   (prijavljen radnik).
4. Greške su ProblemDetails sa poljem `code` iz ugovora (npr. `TemplateErrors`, `ProcessErrors`); telo zahteva se
   čita bez izuzetaka sa sadržajem (`Infrastructure/Http/JsonBody`).
5. Poziv `app.Map<Ime>Endpoints()` u `Program.cs` i testovi u `tests/TapNi.Api.Tests/<Ime>/`.

## Migracije (uloga 1)

```sh
dotnet tool restore
dotnet ef migrations add <Ime> --project backend/src/TapNi.Api --output-dir Infrastructure/Persistence/Migrations
```

Nikad se ne menja postojeća migracija; izmena oblika ide novom migracijom. API ih primenjuje sam pri pokretanju.

## Obrasci i procesi (tok C)

Radnik otprema prazan PDF obrazac, analizator predlaže mapiranje, radnik ga ispravlja i potvrđuje, pa od potvrđenih
obrazaca pravi procese. Oblik poruka je u `contracts/staff-api.md` („Obrasci“, „Procesi“) i
`contracts/phone-api.md`; kod je u `Features/Templates/` i `Features/Processes/`.

| Metod | Ruta | Ko | Šta radi |
| --- | --- | --- | --- |
| `GET` | `/api/templates` | radnik | obrasci ustanove, najnoviji prvi, bez mapiranja |
| `POST` | `/api/templates` | radnik | otpremanje PDF-a (`multipart/form-data`: `file`, `name`); analiza i nacrt (`201`) |
| `GET` | `/api/templates/{id}` | radnik | obrazac sa mapiranjem |
| `GET` | `/api/templates/{id}/file` | radnik | originalni prazan PDF (`inline`) |
| `PUT` | `/api/templates/{id}` | radnik | naziv i potvrđeno mapiranje; obrazac postaje `confirmed` |
| `POST` | `/api/templates/{id}/reanalyze` | radnik | ponovna analiza; obrazac je ponovo nacrt (`409` ako je u procesu) |
| `DELETE` | `/api/templates/{id}` | radnik | brisanje; `409 template_in_use` ako bi proces ostao prazan |
| `GET` | `/api/processes` | radnik | procesi ustanove po nazivu, sa obrascima, brojem polja i `qr_text` |
| `POST` | `/api/processes` | radnik | nov proces (`{name, template_ids}`, `201`) |
| `GET` | `/api/processes/{id}` | radnik | proces sa poljima (`fields`) |
| `PUT` | `/api/processes/{id}` | radnik | naziv i obrasci; `qr_text` se ne menja |
| `DELETE` | `/api/processes/{id}` | radnik | brisanje; obrasci ostaju |
| `GET` | `/api/public/processes/{process_id}` | javno | polja procesa za aplikaciju korisnika; najviše 60 zahteva u minutu po adresi |

- **Otpremanje** (`Staff/UploadTemplate.cs`): najviše 10 MB, PDF zaglavlje (`%PDF-`), pa `AnalyzerClient.AnalyzeAsync`
  (rok `Analyzer:AnalyzeTimeoutSeconds`, 30 s). Greška fajla iz analizatora (`unsupported_file`, `file_too_large`,
  `unreadable_file`) ide radniku istim kodom; sve ostalo je `503 analyzer_unavailable`. Ako analiza ne uspe, ništa
  se ne čuva.
- **Potvrda** (`Staff/SaveTemplate.cs`, `Mapping/MappingRules.cs`): pravila iz ugovora, a nazive AcroForm polja i
  veličine stranica čita `Infrastructure/Pdf/PdfFormInspector` (iText) iz sačuvanog PDF-a. Svako sporno polje
  dobija jedan razlog (`MappingReasons`) u `422 invalid_mapping`. Izmena obrasca koji je u procesu ne sme da
  napravi isti ključ sa dva tipa (`409 field_conflict`).
- **Polja procesa** se ne čuvaju, nego računaju pri svakom čitanju (`Fields/ProcessFields.Compute`): unija po
  ključu, obavezno ako je obavezno u bar jednom obrascu, bez `ignored` i `auto`. Isti ključ sa dva tipa
  (`ProcessFields.FindTypeConflicts`) odbija proces sa `409 field_conflict`.
- **QR tekst** je `tapni://process?v=1&u=<PUBLIC_API_URL>&p=<id>` (`ProcessQrText`). Adresa je `PublicApi:Url`, u
  Compose-u `PUBLIC_API_URL` iz `.env`; mora biti adresa koju telefon vidi u lokalnoj mreži, a API ne kreće sa
  neispravnom adresom.
- **Brisanje** ne uklanja red: obrisan obrazac ili proces dobija `deleted_at`, nestaje iz lista i ruta, a podnesci
  koji već čekaju na šalteru zadržavaju proces i dokumente. QR kod obrisanog procesa daje `404 process_not_found`.

### Demo obrasci (`samples/`)

Pri pokretanju `Persistence/Seeding/DemoFormsSeeder` čita `samples/demo-processes.json` i za svaki proces pravi
potvrđene obrasce iz `samples/<ime>.pdf` i `samples/<ime>.mapping.json`. Sada su to tri procesa sa po jednim
obrascem: „Prijava teme završnog rada“, „Odbrana završnog rada“ i „Upis u školsku 2026/2027. godinu“ (ŠV-20).
Seed je idempotentan po nazivu: obrazac ili proces sa istim nazivom se ne dodaje ponovo, ni kad ga je radnik
obrisao. Isključuje se sa `Seed__DemoForms=false`, a folder je `Seed__DemoFormsPath` (podrazumevano `samples`).

Kako se dodaje demo obrazac:

1. Prazan PDF (bez ičijih podataka) u `samples/<ime>.pdf`.
2. Predlog analizatora: `docker compose run --rm --no-deps -v "${PWD}/samples:/samples:ro" -v "${PWD}/contracts:/app/contracts:ro" --entrypoint python analyzer -m app.cli /samples/<ime>.pdf`
   (sa `--preview` dobija se PDF sa iscrtanim mestima upisa).
3. Predlog sačuvaj kao `samples/<ime>.mapping.json` i potvrdi ga: `required` za svako `profile` i `manual` polje,
   kratak `field_slug` i čitljiva oznaka; `document_name` je naziv obrasca u sistemu.
4. Dodaj `<ime>` u proces u `samples/demo-processes.json`.
5. `DemoFormsSeederTests` proverava da mapiranje prolazi pravila potvrde za svoj PDF i da seed pravi procese.

Obrazac dodat posle prvog pokretanja ulazi u bazu pri sledećem pokretanju; postojeći obrazac sa istim nazivom se ne
menja (za izmenu: `docker compose down -v` briše bazu).

## Podnesci i terminal (uloga 1)

Tok A iz `TAPNI_SPEC.md` 3.1: terminal šaltera preda odgovor korisnika, server ga verifikuje i čuva najviše 24h, a
WebApp šaltera ga prikaže, odštampa i obriše. Oblik poruka je u `contracts/terminal-api.md`,
`contracts/staff-api.md` („Podnesci“) i `contracts/realtime-events.md`; kod je u `Features/Submissions/`.

| Metod | Ruta | Ko | Šta radi | Stanje |
| --- | --- | --- | --- | --- |
| `GET` | `/api/terminal/me` | terminal (`X-Desk-Key`) | identitet šaltera i ustanove | radi |
| `POST` | `/api/terminal/submissions` | terminal (`X-Desk-Key`) | prijem i verifikacija odgovora korisnika | radi |
| `GET` | `/api/submissions` | radnik | podnesci šaltera na čekanju, najstariji prvi, bez vrednosti | radi |
| `GET` | `/api/submissions/{id}` | radnik | vrednosti sa oznakama (primljen) ili sporna polja (odbijen); `Cache-Control: no-store` | radi |
| `GET` | `/api/submissions/{id}/documents/{template_id}` | radnik | popunjen PDF (`inline`, `Cache-Control: no-store`) | radi |
| `POST` | `/api/submissions/{id}/documents/{template_id}/retry` | radnik | ponovno pravljenje dokumenta iz sačuvanih vrednosti | radi |
| `POST` | `/api/submissions/{id}/printed` | radnik | „Odštampano“: trajno brisanje podataka | radi |
| `DELETE` | `/api/submissions/{id}` | radnik | odbacivanje bez štampe, isto brisanje | radi |

Ključ šaltera važi samo na `/api/terminal/*`; na rutama radnika važi samo JWT radnika, i to za njegov šalter. Tuđ,
zatvoren ili istekao podnesak se ponaša kao nepostojeći (`404 submission_not_found`).

**Prijem** (`Receiving/ReceiveSubmission.cs`) ide redom:

1. Oblik tela prema `contracts/schemas/submission.schema.json`, najviše 65.536 bajtova (`SubmissionRequestReader`);
   inače `400 invalid_request`.
2. Proces postoji i pripada ustanovi šaltera; inače `404 process_not_found`.
3. Jedan red po `submission_id`. Ponovljen identifikator vraća isti ishod kao prvi put: `200` sa
   `duplicate: true` ili isto odbijanje `422`. Za zatvoren podnesak vraća `409 submission_closed`. Dva istovremena
   ista zahteva rešava primarni ključ u bazi.
4. Verifikacija (`Validation/SubmissionValidator.cs`) prema poljima procesa. Polja računa
   `Features/Processes/Fields/ProcessFields.Compute` iz potvrđenih mapiranja obrazaca. Pravila formata za
   standardne ključeve su iz `catalog/`, a za prilagođena polja iz opisa polja.
5. Uspeh: stanje `received`, a uz vrednosti se pamte i oznake i tipovi polja, u obliku odgovora `GET /api/submissions/{id}`
   (`SubmissionSnapshot`). Zatim se pravi po jedan dokument za svaki potvrđen obrazac procesa (vidi ispod).
   Neuspeh: stanje `rejected`, **bez ijedne vrednosti**, samo `{key, label, reason}` za sporna polja, i
   `422 invalid_submission`.
6. Događaj `SubmissionReceived` ide u grupu šaltera, i za prihvaćen i za odbijen odgovor.

### Dokumenti (popunjava analizator)

PDF popunjava analizator (`POST /fill`, `contracts/analyzer-api.md`; odluka tima 29.11.2026.). API za svaki
potvrđen obrazac procesa, redom kao u procesu, šalje prazan obrazac, potvrđeno mapiranje i vrednosti vezane za
`field_id` polja mapiranja, a vraćen PDF čuva uz podnesak (`Documents/SubmissionDocumentBuilder.cs`):

- `DocumentValues` pravi `value` (iz odgovora) i `text` (ispis: `15.05.2002.`, „Da“, oznaka opcije, `8,75`);
  polje `auto` dobija današnji datum po vremenu Srbije; polja `ignored` i polja bez vrednosti se ne šalju;
- `Infrastructure/Pdf/AnalyzerPdfFormFiller` (iza `IPdfFormFiller`) i `AnalyzerClient.FillAsync` šalju
  `multipart/form-data` (`file` + `request`); rok je `Analyzer:FillTimeoutSeconds` (podrazumevano 20 s);
- neuspeh jednog dokumenta ne poništava prijem: dokument je `failed` sa kodom iz `contracts/staff-api.md`
  (`analyzer_unavailable` kad analizator ne radi ili još nema `/fill`), a radnik ga pravi ponovo rutom `retry`.

iText ostaje u API-ju samo za čitanje PDF-a (`PdfFormInspector`, provera mesta upisa pri potvrdi mapiranja).

**Završetak:** `printed` i `DELETE` brišu vrednosti, sporna polja i dokumente, a ostaje prazan zapis `closed`
(identifikator, šalter, proces, vremena) do `delete_after`. Tako ponovljen zahtev terminala dobija `409` i ne vraća
podatke u sistem. Za odbijen podnesak `printed` vraća `409 not_printable`. Posle oba poziva šalter dobija
`SubmissionRemoved` sa razlogom `printed` ili `dismissed`.

### Pozadinsko čišćenje

`Cleanup/SubmissionCleanupService.cs` pokreće `SubmissionCleaner` pri startu API-ja i zatim na svakih
`Submissions:CleanupInterval` (podrazumevano `00:10:00`). Briše sve podneske kojima je prošao `delete_after`
(prijem + 24h): vrednosti, dokumente i prazne zapise `closed`. Za podnesak koji je još bio na listi šalje
`SubmissionRemoved` sa razlogom `expired`. Čitanja već sakrivaju podnesak čim mu prođe rok, pa se ne vidi ni u
razmaku između dva čišćenja. Neuspelo čišćenje se loguje i ponavlja u sledećem krugu.

### Logovanje na rutama podnesaka

- Telo zahteva terminala se nikad ne loguje, a izuzeci pri čitanju tela se ne prenose dalje (`SubmissionRequestReader`).
- Log prijema nosi identifikator podneska, šalter i, za odbijen odgovor, ključeve polja sa razlogom, na primer
  `personal.jmbg (format)`, ali nikad vrednost.
- Greške (`SubmissionErrors`), događaji kanala uživo i odbijanje terminalu nose samo ključeve, oznake, razloge i
  identifikatore.
- Zahtev analizatoru za popunjavanje (`/fill`) nosi vrednosti, ali se ne loguje; log nosi samo obrazac, podnesak,
  HTTP status i kod greške (`SubmissionDocumentsTests.Filling_never_writes_values_to_logs`).
- EF ne loguje vrednosti parametara: `EnableSensitiveDataLogging` se ne uključuje.
- Test `SubmissionReceiveTests.Logs_name_submission_and_field_keys_but_never_values` hvata sve logove API-ja i
  proverava da u njima nema nijedne vrednosti iz odgovora.

## Pravila koja se ne zaobilaze

- Lične vrednosti polja se ne upisuju u logove ni u događaje kanala uživo (`TAPNI_SPEC.md` 4.3, 8).
- Tajne (JWT ključ, lozinke, ključ šaltera) dolaze samo iz okruženja; u repou je samo `.env.example` sa demo vrednostima.
- Ključevi polja dolaze samo iz `catalog/`.
