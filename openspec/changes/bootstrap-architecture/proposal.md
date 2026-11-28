# Proposal

## Why

Repo je sadržao samo specifikaciju i katalog u prozi, a rok je 29.11.2026. u 11:30. Tim ne može da radi
paralelno dok ne postoje projekti, zajednički ugovori poruka i jedno mesto sa dozvoljenim ključevima polja.
Ova promena pravi skelet svih komponenti i povezuje ih, tako da promena `mvp-flow-a` dodaje samo ponašanje,
a ne i infrastrukturu.

Promena je 28.11.2026. usklađena sa `TAPNI_SPEC.md` 2.0: stalan QR kod procesa umesto sesija, dve Kotlin
aplikacije umesto React Native-a, terminal koji samo šalje HTTP zahtev, bez šifrovanja u prenosu i jedna uloga osoblja.

## What Changes

- Projekti u ravnoj strukturi: `backend/` (.NET API), `webapp/` (React), `android/` (jedan Gradle projekat: aplikacija korisnika, aplikacija terminala, zajednički NFC modul), `analyzer/` (Python), `tools/`, `samples/`.
- Backend cilja .NET 11 (11.0.0, SDK 11.0.100) sa najnovijim stabilnim verzijama paketa.
- Ceo serverski deo je kontejnerizovan: `docker compose` bilda i podiže bazu, API, analizator i WebApp, pa je Docker jedini preduslov za pokretanje sistema i za testove backenda. API pri pokretanju primenjuje migracije i seed-uje izmišljenu ustanovu, šalter i nalog šalterskog radnika.
- Mašinski čitljiv katalog polja u `catalog/` (ključevi profila + tipovi polja) kao jedini izvor za sve komponente; API ga izlaže.
- Ugovori u `contracts/`: JSON šeme poruka sa primerima i dokumenti (API za radnika, telefon i terminal, događaji uživo, NFC), uz alat koji ih proverava. Pokrivaju i rute koje isporučuje `mvp-flow-a`.
- Prijava šalterskog radnika (jedna uloga); terminal se serveru predstavlja ključem šaltera.
- Kanal uživo između servera i WebApp-a šaltera, sa probnim signalom od kraja do kraja.
- Analizator kao dostupan servis sa utvrđenim oblikom izlaza; logika izvlačenja i mapiranja polja NIJE deo ove promene.
- Android: NFC kod sa grane `feat/nfc-komunikacija-20261128` ulazi u `android/` kao zajednički modul; aplikacija korisnika se pokreće, ima šifrovanu lokalnu bazu i katalog; aplikacija terminala ima podešavanja i proveru ključa šaltera.
- Slice-ovi `Templates`, `Processes`, `Submissions` i ruta terminala za predaju postoje kao mesta u kodu sa rutama koje javljaju da nisu implementirane; njihovo ponašanje propisuje `mvp-flow-a`.
- **BREAKING** (u odnosu na već napisan backend): uklanjaju se uloga `admin`, hub terminala sa događajem `TerminalStatusChanged`, slice `Sessions` i tabela `sessions`; `Packages` postaje `Processes`. Druga migracija dovodi šemu na model iz `TAPNI_SPEC.md` 5.2.

Van obima: polja procesa, predaja i verifikacija odgovora, popunjavanje PDF-a, izvlačenje polja i mapiranje, CRUD obrazaca i procesa, profil korisnika (sve u `mvp-flow-a`); šifrovanje u prenosu (van MVP-a).

## Capabilities

### New Capabilities

- `dev-environment`: pokretanje celog serverskog dela u kontejnerima jednom komandom, testovi backenda u kontejneru, priprema baze i demo podataka, izveštaj o zdravlju servisa, podesive adrese, izloženost servisa u mreži, simulator terminala.
- `field-catalog`: jedini izvor standardnih ključeva i tipova polja, njegova validnost i dostupnost komponentama.
- `staff-auth`: prijava šalterskog radnika i identitet terminala preko ključa šaltera.
- `realtime-channel`: veza uživo servera sa WebApp-om, razdvojena po šalteru.
- `form-analysis`: servis za analizu praznih obrazaca i oblik njegovog izlaza.
- `mobile-shell`: osnova Android aplikacija: pokretanje aplikacije korisnika, šifrovano lokalno skladište, katalog u aplikaciji, provera NFC mogućnosti; podešavanje terminala.

### Modified Capabilities

Nema; `openspec/specs/` je prazan.

## Impact

- **Kod:** direktorijumi `backend/`, `webapp/`, `android/`, `analyzer/`, `catalog/`, `contracts/`, `tools/`, `samples/` i fajlovi u korenu (`docker-compose.yml`, `.dockerignore`, `.env.example`, `.gitignore`, `.editorconfig`, `global.json`, `README.md`).
- **Zavisnosti:** .NET 11 (SDK 11.0.100; EF Core 11, Npgsql 11, SignalR, JWT, iText 9), Node 22 (Vite, React, Tailwind; Ajv u alatima), Python 3.12 (FastAPI, pypdf, PyMuPDF, Pydantic), Android (Kotlin, Jetpack Compose, Room, SQLCipher, OkHttp; JDK 17/21, Android SDK), Docker sa Compose-om (PostgreSQL 17; slike `mcr.microsoft.com/dotnet/sdk:11.0` i `mcr.microsoft.com/dotnet/aspnet:11.0`, `python:3.12-slim`, `node:22-alpine`, `nginx:1.30-alpine`).
- **Tim:** posao je podeljen na pet uloga (`tasks.md`, „Uloge“); svaka dobija projekat koji se bilda i ugovor prema kom radi.
- **Postojeći kod:** backend u `main`-u se prilagođava (taskovi 4.10–4.12); NFC kod se premešta iz foldera `nfc komunikacija/` u `android/`.
- **Bezbednost:** tajne samo u `.env` (nije u repou); `.env.example` sadrži isključivo demo vrednosti. Nema ličnih podataka ni AI ključeva.
- **Specifikacija:** `TAPNI_SPEC.md` je na verziji 2.0, na kojoj ova promena počiva.
