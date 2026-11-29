# TapNi

TapNi je hakatonska simulacija popunjavanja i predaje obrazaca na šalteru prislanjanjem telefona.

## Pokretanje baze i API-ja

Potreban je Docker sa Compose dodatkom. Kopiraj `.env.example` u `.env` i pokreni:

```sh
docker compose up -d --build --wait db api
docker compose ps
```

Oba kontejnera treba da budu u stanju `healthy`. API pri pokretanju primenjuje migracije i dodaje demo podatke. Podaci baze ostaju u imenovanom volumenu, a port baze je dostupan samo preko `127.0.0.1`.

## Brza provera API-ja

Primeri koriste podrazumevani port `8080` i izmišljenu lozinku iz `.env.example`. Ako si ih promenio, koristi vrednosti iz svog `.env` fajla. Komande su za POSIX shell.

```sh
curl -fsS http://localhost:8080/health
curl -fsS http://localhost:8080/api/catalog
curl -fsS http://localhost:8080/api/auth/login \
  -H 'Content-Type: application/json' \
  --data '{"username":"sluzbenik","password":"Sluzbenik-Demo-2026"}'
```

- `/health` vraća HTTP 200 i `components.api.status` i `components.database.status` sa vrednošću `up`. Dok analizator nije pokrenut, ukupan status je `degraded`, a status analizatora `down`. Kada analizator bude dostupan, očekuju se `healthy` i `components.analyzer.status: up`.
- `/api/catalog` vraća HTTP 200 i katalog sa nizom `profile_keys`.
- `/api/auth/login` vraća HTTP 200, `access_token`, `token_type: Bearer` i podatke demo korisnika `sluzbenik`.

## Testovi backenda

```sh
docker compose --profile test run --build --rm backend-tests
```

Testovi koriste SDK iz kontejnera. Svaki prolaz pravi i na kraju briše zasebnu PostgreSQL bazu sa jedinstvenim imenom. Za lokalni `dotnet test --solution backend/TapNi.slnx` PostgreSQL pokreće Testcontainers.
