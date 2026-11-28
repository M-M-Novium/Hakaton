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
demo podatke (ustanova, „Šalter 1“, nalog `sluzbenik`), ako ih nema. Brza provera je u [`README.md`](../README.md)
u korenu.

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
(namerno pokvaren katalog), `DeskConnection` (SignalR veza kroz TestServer).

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
| 1 – backend: jezgro i podnesci | `Auth`, `Health`, `Realtime`, `Terminal`, `Submissions`, `Catalog`; `Infrastructure/`, `Program.cs`, EF migracije, `docker-compose.yml` |
| 2 – obrasci, procesi i analizator | `Templates`, `Processes`, `FormAnalysis` |

`Infrastructure/`, `Program.cs` i migracije menja samo uloga 1; uloga 2 javlja šta joj treba
(`openspec/changes/bootstrap-architecture/tasks.md`, „Pravila da se uloge ne sudaraju“).

## Kako se dodaje slice

1. Ruta i oblik poruke prvo u `contracts/` (inače `ContractsTests` pada).
2. `Features/<Ime>/<Ime>Endpoints.cs` sa jednom metodom `Map<Ime>Endpoints(this IEndpointRouteBuilder app)`;
   DTO-ovi u `Features/<Ime>/Contracts/`, po jedan u fajlu.
3. Svaka ruta izričito navodi pristup: `RequireAuthorization(AuthPolicies.Clerk)` za radnika,
   `AuthPolicies.Terminal` za terminal ili `AllowAnonymous()` za javno. Bez toga važi podrazumevana politika
   (prijavljen radnik).
4. Ruta koja još nije isporučena: `MapNotImplemented(...)` vraća `501 not_implemented` (ProblemDetails).
5. Poziv `app.Map<Ime>Endpoints()` u `Program.cs` i testovi u `tests/TapNi.Api.Tests/<Ime>/`.

## Migracije (uloga 1)

```sh
dotnet tool restore
dotnet ef migrations add <Ime> --project backend/src/TapNi.Api --output-dir Infrastructure/Persistence/Migrations
```

Nikad se ne menja postojeća migracija; izmena oblika ide novom migracijom. API ih primenjuje sam pri pokretanju.

## Pravila koja se ne zaobilaze

- Lične vrednosti polja se ne upisuju u logove ni u događaje kanala uživo (`TAPNI_SPEC.md` 4.3, 8).
- Tajne (JWT ključ, lozinke, ključ šaltera) dolaze samo iz okruženja; u repou je samo `.env.example` sa demo vrednostima.
- Ključevi polja dolaze samo iz `catalog/`.
