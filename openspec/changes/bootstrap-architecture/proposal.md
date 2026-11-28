# Proposal

## Why

Repo sadrži samo specifikaciju i katalog u prozi; koda nema, a rok je 29.11.2026. u 11:30. Tim ne može da radi
paralelno dok ne postoje projekti, zajednički ugovori poruka i jedno mesto sa dozvoljenim ključevima polja.
Ova promena pravi skelet svih komponenti i povezuje ih, tako da svaka naredna promena (tok A, tok C, NFC)
dodaje samo ponašanje, a ne i infrastrukturu.

## What Changes

- Novi projekti u ravnoj strukturi: `backend/` (.NET API), `webapp/` (React), `mobile/` (Expo), `analyzer/` (Python), `terminal/` (samo README; Kotlin kod piše kolega), `tools/`, `samples/`.
- Backend cilja .NET 11 (11.0.0, SDK 11.0.100) sa najnovijim stabilnim verzijama paketa; .NET 9 je izašao iz podrške 10.11.2026.
- Ceo serverski deo je kontejnerizovan: `docker compose` bilda i podiže bazu, API, analizator i WebApp službe, pa je Docker jedini preduslov za pokretanje sistema i za testove backenda. API pri pokretanju primenjuje migracije i seed-uje izmišljenu ustanovu, šalter i naloge osoblja.
- Mašinski čitljiv katalog polja u `catalog/` (ključevi profila + tipovi polja) kao jedini izvor za sve komponente; API ga izlaže.
- Ugovori u `contracts/`: JSON šeme poruka i dokumenti protokola (terminal ↔ server, NFC predlog, šifrovani omotač, događaji uživo).
- Prijava osoblja (službenik, admin) sa ulogama; terminal se serveru predstavlja ključem šaltera.
- Kanal uživo između servera, WebApp-a i terminala, sa probnim signalom od kraja do kraja i simulatorom terminala.
- Analizator kao dostupan servis sa utvrđenim oblikom izlaza; logika izvlačenja i mapiranja polja NIJE deo ove promene.
- Mobilna aplikacija koja se pokreće, ima šifrovanu lokalnu bazu, podešavanje adrese servera i apstrakciju transporta (NFC / HTTP) bez toka popunjavanja.
- Slice-ovi `Sessions`, `Templates`, `Packages`, `Submissions` postoje kao mesta u kodu sa rutama koje javljaju da nisu implementirane; njihovo ponašanje propisuju naredne promene.

Van obima: tok A, tok C, popunjavanje PDF-a, NFC razmena, stvarno šifrovanje podnesaka (ugovor postoji, implementacija dolazi sa tokom A).

## Capabilities

### New Capabilities

- `dev-environment`: pokretanje celog serverskog dela u kontejnerima jednom komandom, testovi backenda u kontejneru, priprema baze i demo podataka, izveštaj o zdravlju servisa, podesive adrese, izloženost servisa u mreži.
- `field-catalog`: jedini izvor standardnih ključeva i tipova polja, njegova validnost i dostupnost komponentama.
- `staff-auth`: prijava osoblja, uloge, i identitet terminala preko ključa šaltera.
- `realtime-channel`: veza uživo servera sa WebApp-om i terminalom, razdvojena po šalteru.
- `form-analysis`: servis za analizu praznih obrazaca i oblik njegovog izlaza.
- `mobile-shell`: osnova mobilne aplikacije: pokretanje, šifrovano lokalno skladište, podešavanje servera, izbor transporta.

### Modified Capabilities

Nema; `openspec/specs/` je prazan.

## Impact

- **Kod:** novi direktorijumi `backend/`, `webapp/`, `mobile/`, `analyzer/`, `terminal/`, `catalog/`, `contracts/`, `tools/`, `samples/` i fajlovi u korenu (`docker-compose.yml`, `.dockerignore`, `.env.example`, `.gitignore`, `.editorconfig`, `global.json`, `README.md`).
- **Zavisnosti:** .NET 11 (SDK 11.0.100; EF Core 11, Npgsql 11, SignalR, JWT, iText 9), Node 22 (Vite, React, Tailwind, Expo), Python 3.12 (FastAPI, pypdf, PyMuPDF, Pydantic), Docker sa Compose-om (PostgreSQL 17; slike `mcr.microsoft.com/dotnet/sdk:11.0` i `mcr.microsoft.com/dotnet/aspnet:11.0`, `python:3.12-slim`, `node:22-alpine`, `nginx:1.30-alpine`).
- **Tim:** kolega koji piše terminal dobija ugovor i simulator prema kojima usklađuje svoj kod; ostali dobijaju projekat koji se bilda i testira.
- **Bezbednost:** tajne samo u `.env` (nije u repou); `.env.example` sadrži isključivo demo vrednosti. Nema ličnih podataka ni AI ključeva.
- **Specifikacija:** `TAPNI_SPEC.md` je ažuriran na verziju 1.1 (.NET 11, kontejnerizacija) sa odlukama na kojima ova promena počiva.
