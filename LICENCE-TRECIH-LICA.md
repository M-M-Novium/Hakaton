# Licence trećih lica

Spisak svih biblioteka, zavisnosti, kontejnerskih slika, fontova i drugih materijala trećih lica koje TapNi koristi,
sa licencama (zapisnik o primopredaji, tačka 3.e). Ništa od navedenog nije delo tima; delo tima je kod u ovom
repozitorijumu.

- **Stanje:** 29.11.2026., verzija iz ovog repozitorijuma (grana `main`).
- **Obuhvat:** direktne i tranzitivne (posredne) zavisnosti svih komponenti, alati za build i testove, osnovne
  Docker slike, fontovi, slike i prazni obrasci u `samples/`.
- **Upotreba:** *produkcija* znači da deo ulazi u isporučenu komponentu (Docker sliku, APK ili statički bild
  WebApp-a). *Build* i *testovi* označavaju delove koji služe samo za izradu i proveru i ne isporučuju se.

## Sadržaj

1. [Sažetak po licencama](#1-sažetak-po-licencama)
2. [Na šta treba obratiti pažnju](#2-na-šta-treba-obratiti-pažnju)
3. [Docker slike i sistemski paketi](#3-docker-slike-i-sistemski-paketi)
4. [Fontovi, grafika i obrasci](#4-fontovi-grafika-i-obrasci)
5. [Analizator (Python)](#5-analizator-python)
6. [Backend API (.NET)](#6-backend-api-net)
7. [WebApp šaltera (npm)](#7-webapp-šaltera-npm)
8. [Alati (npm)](#8-alati-npm)
9. [Android aplikacije (Gradle)](#9-android-aplikacije-gradle)
10. [Kako je spisak napravljen i kako se osvežava](#10-kako-je-spisak-napravljen-i-kako-se-osvežava)

## 1. Sažetak po licencama

| Licenca | Gde se koristi | Šta znači |
| --- | --- | --- |
| **AGPL-3.0** (ili komercijalna licenca) | analizator: `pymupdf`, `pymupdf_layout`, `pymupdf4llm` (produkcija); API: `itext`, `itext.commons`, `itext.bouncy-castle-adapter` (produkcija) | jak copyleft sa mrežnom odredbom: ko izmenjen program nudi korisnicima preko mreže, mora im ponuditi izvorni kod cele komponente pod AGPL-om. Za zatvorenu komercijalnu upotrebu treba kupiti komercijalnu licencu (Artifex za PyMuPDF, Apryse za iText) ili zameniti biblioteku. Vidi odeljak 2. |
| **MPL-2.0** | WebApp: `lightningcss` (samo build); analizator: `certifi` (samo testovi) | slab copyleft na nivou fajla; ništa od toga se ne isporučuje |
| **EPL-1.0** | Android: `junit` 4.13.2 (samo testovi) | ne isporučuje se |
| **SQLCipher Community** (BSD stil) | Android, aplikacija korisnika: `net.zetetic:sqlcipher-android` 4.6.1 (produkcija) | uz aplikaciju se navode obaveštenje o autorskim pravima i tekst licence ([zetetic.net/sqlcipher/license](https://www.zetetic.net/sqlcipher/license/)) |
| **SIL OFL-1.1** | fontovi: Instrument Sans (WebApp, obe Android aplikacije), Liberation (analizator, Docker slika) | font sme da se ugradi i distribuira uz softver, ali ne i da se prodaje sam. Izmenjen font ne sme da nosi rezervisano ime, a uz distribuciju ide tekst licence. |
| **PostgreSQL License** | API: `Npgsql`, `Npgsql.EntityFrameworkCore.PostgreSQL`; baza: PostgreSQL 17 | permisivna (BSD stil) |
| **MIT, Apache-2.0, BSD-2-Clause, BSD-3-Clause, ISC, 0BSD, PSF-2.0, Zlib, CC0-1.0, BlueOak-1.0.0, Unlicense, Public Domain** | sve ostalo | permisivne: pri distribuciji se čuvaju obaveštenja o autorskim pravima i tekst licence, a za Apache-2.0 i fajl `NOTICE`, ako ga paket ima |

Broj paketa po komponenti:

| Komponenta | Produkcija | Samo build i testovi |
| --- | --- | --- |
| Analizator (Python) | 33 | 7 |
| Backend API (.NET) | 21 | 20 (build) + 62 (testovi) |
| WebApp (npm) | 33 | 196 |
| Alati (npm) | – | 6 |
| Android (Gradle) | 105 | build alati i test biblioteke u odeljku 9 |

## 2. Na šta treba obratiti pažnju

1. **AGPL u dve komponente.** PyMuPDF (analizator) i iText (API) su pod AGPL-3.0. Za hakaton i demo to je
   prihvatljivo (`TAPNI_SPEC.md` 7.5). Za komercijalnu verziju zatvorenog koda postoje dve mogućnosti: kupiti
   komercijalne licence ili zameniti biblioteke. iText se u API-ju koristi samo da pri potvrdi mapiranja pročita
   nazive AcroForm polja i veličine stranica sačuvanog PDF-a
   (`backend/src/TapNi.Api/Infrastructure/Pdf/PdfFormInspector.cs`). Iste podatke analizator već čita (AcroForm
   bibliotekom `pypdf`, BSD-3-Clause), a mogu se dobiti i iz .NET biblioteke sa permisivnom licencom (npr. PdfPig,
   Apache-2.0). Zato se iText može ukloniti bez gubitka funkcije. Dok se AGPL koristi, izvorni kod komponente mora
   biti dostupan svakome ko servis koristi preko mreže.
2. **PyMuPDF 2.x povlači ML pakete.** `pymupdf` 2.2 obavezno instalira `pymupdf_layout`, `pymupdf4llm` i
   `onnxruntime` (sa `flatbuffers`, `protobuf`, `networkx` i drugima). Analizator te funkcije ne poziva, nijedan AI
   model se ne pokreće i proizvod ne koristi AI, ali su paketi u Docker slici i zato su navedeni ovde. Paketi
   `pymupdf_layout` i `pymupdf4llm` u svojim metapodacima nemaju upisanu licencu. Isporučuje ih Artifex kao deo
   PyMuPDF-a, pa je ovde navedena licenca PyMuPDF-a (¹).
3. **Poreklo fotografije `webapp/public/login-counter.jpg` nije zabeleženo.** To je fotografija šalterske sale u
   pozadini ekrana za prijavu (commit `38a70c5`). Fajl nema metapodatke o autoru ni izvoru. Pre predaje autor
   WebApp-a treba da potvrdi da li je fotografija sopstvena, generisana ili preuzeta, i pod kojom licencom. Ako
   se poreklo ne potvrdi, sliku treba zameniti.
4. **Tekst OFL licence uz fontove.** Instrument Sans je u APK-ovima kao TTF fajl (`android/*/src/main/res/font/`),
   a u WebApp-u ga donosi paket `@fontsource-variable/instrument-sans`. Pri distribuciji aplikacija tekst OFL-1.1
   licence treba da bude dostupan korisniku, na primer na ekranu „O aplikaciji“ ili u pratećoj dokumentaciji.
5. **Obaveštenja u aplikacijama.** Pre javne distribucije aplikacija treba dodati spisak licenci za korisnike. Za
   Android to može biti Google `oss-licenses-plugin`, a za WebApp fajl sa licencama koji generiše bild.

## 3. Docker slike i sistemski paketi

| Slika ili paket | Gde | Verzija (u trenutku provere) | Licenca glavnog softvera |
| --- | --- | --- | --- |
| `postgres:17` | baza (`docker-compose.yml`), testovi (Testcontainers) | PostgreSQL 17.12, Debian 13 | PostgreSQL License |
| `python:3.12-slim` | analizator | Python 3.12, Debian 13.8 | PSF-2.0 (Python) |
| `fonts-liberation` (Debian paket) | analizator, font za popunjavanje | 1:2.1.5-3 | SIL OFL-1.1 (fontovi), GPL-2+ (pakovanje) |
| `mcr.microsoft.com/dotnet/sdk:11.0` | build i testovi API-ja | .NET SDK 11.0 | MIT |
| `mcr.microsoft.com/dotnet/aspnet:11.0` | API (runtime) | .NET 11 / ASP.NET Core 11, Ubuntu 26.04 | MIT |
| `curl` (Ubuntu paket) | API, provera zdravlja u kontejneru | 8.18.0 | curl licenca (MIT stil) |
| `node:22-alpine` | build WebApp-a, alati | Node.js 22 | MIT |
| `nginx:1.30-alpine` | WebApp (runtime) | nginx 1.30.8, Alpine 3.24.4 | BSD-2-Clause |

Osnovne slike sadrže i pakete operativnog sistema (Debian, Ubuntu, Alpine) pod njihovim licencama. Spisak tih
paketa je u slici: `/usr/share/doc/*/copyright` (Debian, Ubuntu) i `apk info -L` (Alpine).

## 4. Fontovi, grafika i obrasci

| Materijal | Gde | Izvor | Licenca |
| --- | --- | --- | --- |
| Instrument Sans | `webapp` (paket `@fontsource-variable/instrument-sans` 5.3.0), `android/user-app` i `android/terminal-app` (`res/font/instrument_sans_*.ttf`) | Instrument Sans Project (Google Fonts) | SIL OFL-1.1 |
| Liberation Serif | Docker slika analizatora (Debian paket `fonts-liberation`) | Liberation Fonts (Red Hat) | SIL OFL-1.1 |
| Times New Roman | ne isporučuje se; analizator ga koristi samo ako je već instaliran na računaru | Monotype / Microsoft | licenca sistema na kome je instaliran |
| Ikonice aplikacija (`android/user-app/src/main/res/drawable/`, `mipmap-*`), `webapp/public/favicon.svg` | Android, WebApp | prema istoriji repozitorijuma dodali su ih članovi tima; nije zabeležen spoljni izvor | grafika tima (tačka 3.c) |
| Material ikonice iz `androidx.compose.material:material-icons-core` | aplikacija korisnika | Google | Apache-2.0 |
| `webapp/public/login-counter.jpg` | WebApp, pozadina prijave | **nije zabeleženo** (vidi odeljak 2, tačka 3) | **treba potvrditi** |
| Prazni obrasci u `samples/` (`zahtev-za-dodelu-teme-2024.pdf`, `zahtev-za-odbranu-2025.pdf`, `obrazac-sv20-2026-2027.pdf`) | demo podaci (seed baze, testovi) | ustanove koje su ih izdale (fakultet; statistički obrazac ŠV-20) | dokumenti trećih lica, bez ičijih ličnih podataka. Koriste se samo kao demo primer. U stvarnoj upotrebi ustanova otprema svoje obrasce. |

## 5. Analizator (Python)

Paketi u Docker slici su isti kao u lokalnom okruženju napravljenom po `analyzer/pyproject.toml` (proverom
`pip list` u slici `tapni-analyzer`).

### Python – direktne zavisnosti (`analyzer/pyproject.toml`)

| Paket | Verzija | Licenca | Namena | Upotreba |
| --- | --- | --- | --- | --- |
| `fastapi` | 0.165.0 | MIT | HTTP API | produkcija |
| `uvicorn` | 0.55.0 | BSD-3-Clause | HTTP server | produkcija |
| `python-multipart` | 0.0.34 | Apache-2.0 | prijem fajlova (multipart) | produkcija |
| `pydantic` | 2.14.4 | MIT | modeli i validacija | produkcija |
| `pypdf` | 7.2.0 | BSD-3-Clause | čitanje AcroForm strukture | produkcija |
| `pymupdf` | 2.2 | AGPL-3.0 ili komercijalna (Artifex) | tekst, raspored i popunjavanje PDF-a | produkcija |
| `numpy` | 2.5.5 | BSD-3-Clause AND 0BSD AND MIT AND Zlib AND CC0-1.0 | obrada piksela skeniranih obrazaca | produkcija |
| `jsonschema` | 4.26.0 | MIT | provera rezultata prema `contracts/` | produkcija |
| `pytest` | 9.2.0 | MIT | testovi | testovi |
| `httpx` | 0.29.0 | BSD-3-Clause | HTTP klijent u testovima | testovi |

### Python – sve zavisnosti u Docker slici analizatora (33 paketa, uključujući direktne)

| Paket | Verzija | Licenca |
| --- | --- | --- |
| `annotated-doc` | 0.0.7 | MIT |
| `annotated-types` | 0.8.0 | MIT |
| `anyio` | 4.16.0 | MIT |
| `attrs` | 26.1.0 | MIT |
| `click` | 8.5.1 | BSD-3-Clause |
| `fastapi` | 0.165.0 | MIT |
| `flatbuffers` | 25.12.19 | Apache-2.0 |
| `h11` | 0.16.0 | MIT |
| `idna` | 3.20 | BSD-3-Clause |
| `jsonschema` | 4.26.0 | MIT |
| `jsonschema-specifications` | 2025.9.1 | MIT |
| `networkx` | 3.7 | BSD-3-Clause |
| `numpy` | 2.5.5 | BSD-3-Clause AND 0BSD AND MIT AND Zlib AND CC0-1.0 |
| `onnxruntime` | 1.32.0 | MIT |
| `opentelemetry-api` | 1.45.2 | Apache-2.0 |
| `packaging` | 26.4 | Apache-2.0 OR BSD-2-Clause |
| `protobuf` | 7.36.2 | BSD-3-Clause |
| `psutil` | 7.2.2 | BSD-3-Clause |
| `pydantic` | 2.14.4 | MIT |
| `pydantic_core` | 2.50.5 | MIT |
| `pymupdf` | 2.2 | AGPL-3.0 ili komercijalna (Artifex) |
| `pymupdf_layout` | 2.2 | AGPL-3.0 ili komercijalna (Artifex)¹ |
| `pymupdf4llm` | 2.2 | AGPL-3.0 ili komercijalna (Artifex)¹ |
| `pypdf` | 7.2.0 | BSD-3-Clause |
| `python-multipart` | 0.0.34 | Apache-2.0 |
| `PyYAML` | 6.0.4 | MIT |
| `referencing` | 0.37.0 | MIT |
| `rpds-py` | 2026.9.1 | MIT |
| `starlette` | 1.10.0 | BSD-3-Clause |
| `tabulate` | 0.10.0 | MIT |
| `typing_extensions` | 4.16.0 | PSF-2.0 |
| `typing-inspection` | 0.4.5 | MIT |
| `uvicorn` | 0.55.0 | BSD-3-Clause |

### Python – samo za testove (7 paketa, nisu u Docker slici)

| Paket | Verzija | Licenca |
| --- | --- | --- |
| `certifi` | 2026.11.20 | MPL-2.0 |
| `httpcore` | 1.0.9 | BSD-3-Clause |
| `httpx` | 0.29.0 | BSD-3-Clause |
| `iniconfig` | 2.3.1 | MIT |
| `pluggy` | 1.7.0 | MIT |
| `Pygments` | 2.21.0 | BSD-2-Clause |
| `pytest` | 9.2.0 | MIT |

¹ `pymupdf_layout` i `pymupdf4llm` nemaju upisanu licencu u metapodacima. Deo su PyMuPDF 2.x distribucije
(Artifex) i instaliraju se kao obavezne zavisnosti paketa `pymupdf`, pa je navedena licenca PyMuPDF-a. Pre
komercijalne upotrebe to treba potvrditi sa Artifex-om.

## 6. Backend API (.NET)

Paketi su iz `backend/Directory.Packages.props` i restore podataka (`obj/project.assets.json`). Spisak „u Docker
slici“ odgovara DLL fajlovima u slici `tapni-api` (`/app`). Uz njih slika sadrži .NET 11 i ASP.NET Core 11
runtime (MIT). Alat `dotnet-ef` 11.0.0 (MIT, `backend/dotnet-tools.json`) služi samo za pravljenje migracija.

### .NET – direktne zavisnosti (`backend/Directory.Packages.props`)

| Paket | Verzija | Licenca | Namena | Upotreba |
| --- | --- | --- | --- | --- |
| `EFCore.NamingConventions` | 11.0.0 | Apache-2.0 | imena tabela i kolona u snake_case | produkcija |
| `itext` | 9.8.1.1 | AGPL-3.0-only | nazivi AcroForm polja i veličine stranica pri potvrdi mapiranja | produkcija |
| `itext.bouncy-castle-adapter` | 9.8.1.1 | AGPL-3.0-only | kriptografija za iText | produkcija |
| `Microsoft.AspNetCore.Authentication.JwtBearer` | 11.0.0 | MIT | JWT prijava radnika | produkcija |
| `Microsoft.EntityFrameworkCore.Design` | 11.0.0 | MIT | EF migracije (samo build) | build |
| `Npgsql.EntityFrameworkCore.PostgreSQL` | 11.0.0 | PostgreSQL | EF Core za PostgreSQL | produkcija |
| `Microsoft.AspNetCore.Mvc.Testing` | 11.0.0 | MIT | testovi API-ja | testovi |
| `Microsoft.AspNetCore.SignalR.Client` | 11.0.0 | MIT | testovi kanala uživo | testovi |
| `Microsoft.Extensions.TimeProvider.Testing` | 11.0.1 | MIT | lažni sat u testovima | testovi |
| `Testcontainers.PostgreSql` | 4.17.0 | MIT | PostgreSQL za testove | testovi |
| `xunit.v3` | 4.0.3 | Apache-2.0 | test okvir | testovi |

### .NET – sve zavisnosti u Docker slici API-ja (21 paket)

| Paket | Verzija | Licenca |
| --- | --- | --- |
| `BouncyCastle.Cryptography` | 2.7.0 | MIT |
| `EFCore.NamingConventions` | 11.0.0 | Apache-2.0 |
| `itext` | 9.8.1.1 | AGPL-3.0-only |
| `itext.bouncy-castle-adapter` | 9.8.1.1 | AGPL-3.0-only |
| `itext.commons` | 9.8.1.1 | AGPL-3.0-only |
| `Microsoft.AspNetCore.Authentication.JwtBearer` | 11.0.0 | MIT |
| `Microsoft.Bcl.Cryptography` | 10.0.2 | MIT |
| `Microsoft.DotNet.PlatformAbstractions` | 1.1.0 | MIT² |
| `Microsoft.EntityFrameworkCore` | 11.0.0 | MIT |
| `Microsoft.EntityFrameworkCore.Abstractions` | 11.0.0 | MIT |
| `Microsoft.EntityFrameworkCore.Relational` | 11.0.0 | MIT |
| `Microsoft.Extensions.DependencyModel` | 11.0.0 | MIT |
| `Microsoft.IdentityModel.Abstractions` | 8.19.2 | MIT |
| `Microsoft.IdentityModel.JsonWebTokens` | 8.19.2 | MIT |
| `Microsoft.IdentityModel.Logging` | 8.19.2 | MIT |
| `Microsoft.IdentityModel.Protocols` | 8.19.2 | MIT |
| `Microsoft.IdentityModel.Protocols.OpenIdConnect` | 8.19.2 | MIT |
| `Microsoft.IdentityModel.Tokens` | 8.19.2 | MIT |
| `Npgsql` | 11.0.0 | PostgreSQL |
| `Npgsql.EntityFrameworkCore.PostgreSQL` | 11.0.0 | PostgreSQL |
| `System.IdentityModel.Tokens.Jwt` | 8.19.2 | MIT |

### .NET – samo za build (EF alat za migracije, 20 paketa, nisu u slici)

- **MIT** (20): `Humanizer.Core` 3.0.10, `Microsoft.Build.Framework` 18.9.6, `Microsoft.CodeAnalysis.Analyzers` 5.9.0-1.26328.17, `Microsoft.CodeAnalysis.Common` 5.9.0, `Microsoft.CodeAnalysis.CSharp.Workspaces` 5.9.0, `Microsoft.CodeAnalysis.CSharp` 5.9.0, `Microsoft.CodeAnalysis.Workspaces.Common` 5.9.0, `Microsoft.CodeAnalysis.Workspaces.MSBuild` 5.9.0, `Microsoft.EntityFrameworkCore.Analyzers` 11.0.0, `Microsoft.EntityFrameworkCore.Design` 11.0.0, `Microsoft.NET.StringTools` 18.9.6, `Microsoft.VisualStudio.SolutionPersistence` 1.0.52, `Mono.TextTemplating` 3.0.0, `System.CodeDom` 6.0.0, `System.Composition.AttributedModel` 10.0.1, `System.Composition.Convention` 10.0.1, `System.Composition.Hosting` 10.0.1, `System.Composition.Runtime` 10.0.1, `System.Composition.TypedParts` 10.0.1, `System.Composition` 10.0.1

### .NET – samo za testove (62 paketa)

- **MIT** (53): `Docker.DotNet.Enhanced.Handler.Abstractions` 4.3.3, `Docker.DotNet.Enhanced.LegacyHttp` 4.3.3, `Docker.DotNet.Enhanced.NativeHttp` 4.3.3, `Docker.DotNet.Enhanced.NPipe` 4.3.3, `Docker.DotNet.Enhanced.Unix` 4.3.3, `Docker.DotNet.Enhanced.X509` 4.3.3, `Docker.DotNet.Enhanced` 4.3.3, `Microsoft.ApplicationInsights` 2.23.0, `Microsoft.AspNetCore.Connections.Abstractions` 11.0.0, `Microsoft.AspNetCore.Http.Connections.Client` 11.0.0, `Microsoft.AspNetCore.Http.Connections.Common` 11.0.0, `Microsoft.AspNetCore.Mvc.Testing` 11.0.0, `Microsoft.AspNetCore.SignalR.Client.Core` 11.0.0, `Microsoft.AspNetCore.SignalR.Client` 11.0.0, `Microsoft.AspNetCore.SignalR.Common` 11.0.0, `Microsoft.AspNetCore.SignalR.Protocols.Json` 11.0.0, `Microsoft.AspNetCore.TestHost` 11.0.0, `Microsoft.Bcl.AsyncInterfaces` 6.0.0, `Microsoft.Extensions.Caching.Memory` 11.0.0, `Microsoft.Extensions.Configuration.Binder` 11.0.0, `Microsoft.Extensions.Configuration.CommandLine` 11.0.0, `Microsoft.Extensions.Configuration.EnvironmentVariables` 11.0.0, `Microsoft.Extensions.Configuration.FileExtensions` 11.0.0, `Microsoft.Extensions.Configuration.Json` 11.0.0, `Microsoft.Extensions.Configuration.UserSecrets` 11.0.0, `Microsoft.Extensions.Configuration` 11.0.0, `Microsoft.Extensions.DependencyInjection` 11.0.0, `Microsoft.Extensions.Diagnostics` 11.0.0, `Microsoft.Extensions.Features` 11.0.0, `Microsoft.Extensions.FileProviders.Physical` 11.0.0, `Microsoft.Extensions.FileSystemGlobbing` 11.0.0, `Microsoft.Extensions.Hosting` 11.0.0, `Microsoft.Extensions.Logging.Configuration` 11.0.0, `Microsoft.Extensions.Logging.Console` 11.0.0, `Microsoft.Extensions.Logging.Debug` 11.0.0, `Microsoft.Extensions.Logging.EventLog` 11.0.0, `Microsoft.Extensions.Logging.EventSource` 11.0.0, `Microsoft.Extensions.Logging` 11.0.0, `Microsoft.Extensions.Options.ConfigurationExtensions` 11.0.0, `Microsoft.Extensions.TimeProvider.Testing` 11.0.1, `Microsoft.Testing.Extensions.Telemetry` 2.5.2, `Microsoft.Testing.Extensions.TrxReport.Abstractions` 2.5.2, `Microsoft.Testing.Platform.MSBuild` 2.5.2, `Microsoft.Testing.Platform` 2.5.2, `Microsoft.Win32.Registry` 5.0.0, `SharpZipLib` 1.4.2, `SSH.NET` 2026.0.0, `System.Diagnostics.EventLog` 11.0.0, `System.Security.AccessControl` 6.0.1, `System.Security.Cryptography.Pkcs` 6.0.5, `System.Security.Cryptography.Xml` 6.0.2, `Testcontainers.PostgreSql` 4.17.0, `Testcontainers` 4.17.0
- **Apache-2.0** (9): `xunit.analyzers` 2.3.0, `xunit.v3.assert` 4.0.3, `xunit.v3.common` 4.0.3, `xunit.v3.core.mtp-v2` 4.0.3, `xunit.v3.extensibility.core` 4.0.3, `xunit.v3.mtp-v2` 4.0.3, `xunit.v3.runner.common` 4.0.3, `xunit.v3.runner.inproc.console` 4.0.3, `xunit.v3` 4.0.3

² `Microsoft.DotNet.PlatformAbstractions` 1.1.0 (zavisnost paketa `itext`) nema upisanu licencu u `.nuspec`
fajlu. Izvorni repozitorijum `dotnet/core-setup` je pod MIT licencom.

## 7. WebApp šaltera (npm)

Izvor je `webapp/package-lock.json` (polje `license` svakog paketa). Produkcijske zavisnosti su sve koje
`npm ci --omit=dev` instalira. U statički bild ulazi samo kod koji WebApp stvarno uvozi. Paketi koje
`@microsoft/signalr` koristi samo pod Node.js-om (`node-fetch`, `ws`, `eventsource`, `fetch-cookie`,
`tough-cookie` i njihove zavisnosti) ne ulaze u bild za pregledač, ali su navedeni jer su u lock fajlu.

### npm – WebApp (`webapp/package-lock.json`): 229 paketa

Direktne zavisnosti:

| Paket | Verzija | Licenca | Upotreba |
| --- | --- | --- | --- |
| `@fontsource-variable/instrument-sans` | 5.3.0 | OFL-1.1 | produkcija |
| `@microsoft/signalr` | 11.0.0 | MIT | produkcija |
| `@tanstack/react-query` | 5.108.4 | MIT | produkcija |
| `pdfjs-dist` | 6.5.438 | Apache-2.0 | produkcija |
| `qrcode.react` | 4.2.0 | ISC | produkcija |
| `react` | 19.3.1 | MIT | produkcija |
| `react-dom` | 19.3.1 | MIT | produkcija |
| `react-router` | 8.5.3 | MIT | produkcija |
| `@tailwindcss/vite` | 4.3.5 | MIT | razvoj/build |
| `@testing-library/dom` | 10.4.2 | MIT | razvoj/build |
| `@testing-library/jest-dom` | 8.0.0 | MIT | razvoj/build |
| `@testing-library/react` | 16.3.3 | MIT | razvoj/build |
| `@testing-library/user-event` | 14.6.13 | MIT | razvoj/build |
| `@types/node` | 26.6.11 | MIT | razvoj/build |
| `@types/react` | 19.3.3 | MIT | razvoj/build |
| `@types/react-dom` | 19.3.0 | MIT | razvoj/build |
| `@vitejs/plugin-react` | 6.3.0 | MIT | razvoj/build |
| `jsdom` | 31.0.1 | MIT | razvoj/build |
| `oxlint` | 1.95.0 | MIT | razvoj/build |
| `tailwindcss` | 4.3.5 | MIT | razvoj/build |
| `typescript` | 7.0.2 | Apache-2.0 | razvoj/build |
| `vite` | 8.4.0 | MIT | razvoj/build |
| `vitest` | 5.1.2 | MIT | razvoj/build |

Sve produkcijske zavisnosti (33):

| Paket | Verzija | Licenca | Napomena |
| --- | --- | --- | --- |
| `@fontsource-variable/instrument-sans` | 5.3.0 | OFL-1.1 |  |
| `@microsoft/signalr` | 11.0.0 | MIT |  |
| `@napi-rs/canvas` | 1.2.1 | MIT | opciona |
| `@remix-run/route-pattern` | 0.22.1 | MIT |  |
| `@tanstack/query-core` | 5.108.4 | MIT |  |
| `@tanstack/react-query` | 5.108.4 | MIT |  |
| `@types/react` | 19.3.3 | MIT |  |
| `@types/react-dom` | 19.3.0 | MIT |  |
| `abort-controller` | 3.0.0 | MIT |  |
| `cookie-es` | 3.1.1 | MIT |  |
| `csstype` | 3.2.4 | MIT |  |
| `event-target-shim` | 5.0.1 | MIT |  |
| `eventsource` | 2.0.2 | MIT |  |
| `fetch-cookie` | 2.2.0 | Unlicense |  |
| `node-fetch` | 2.7.0 | MIT |  |
| `pdfjs-dist` | 6.5.438 | Apache-2.0 |  |
| `psl` | 1.15.0 | MIT |  |
| `punycode` | 2.3.1 | MIT |  |
| `qrcode.react` | 4.2.0 | ISC |  |
| `querystringify` | 2.2.0 | MIT |  |
| `react` | 19.3.1 | MIT |  |
| `react-dom` | 19.3.1 | MIT |  |
| `react-router` | 8.5.3 | MIT |  |
| `requires-port` | 1.0.0 | MIT |  |
| `scheduler` | 0.28.0 | MIT |  |
| `set-cookie-parser` | 2.7.3 | MIT |  |
| `tough-cookie` | 4.1.4 | BSD-3-Clause |  |
| `tr46` | 0.0.3 | MIT |  |
| `universalify` | 0.2.0 | MIT |  |
| `url-parse` | 1.5.10 | MIT |  |
| `webidl-conversions` | 3.0.1 | BSD-2-Clause |  |
| `whatwg-url` | 5.0.0 | MIT |  |
| `ws` | 7.5.14 | MIT |  |

Zavisnosti samo za razvoj, testove i build (196), po licenci:

- **MIT** (150): `@adobe/css-tools` 4.5.0, `@babel/code-frame` 7.29.7, `@babel/helper-validator-identifier` 7.29.7, `@babel/runtime` 7.29.16, `@emnapi/core` 1.11.3, `@emnapi/runtime` 1.11.3, `@emnapi/wasi-threads` 1.2.3, `@exodus/bytes` 1.16.0, `@jridgewell/gen-mapping` 0.3.13, `@jridgewell/remapping` 2.3.5, `@jridgewell/resolve-uri` 3.1.3, `@jridgewell/sourcemap-codec` 1.6.0, `@jridgewell/trace-mapping` 0.3.31, `@napi-rs/canvas-android-arm64` 1.2.1, `@napi-rs/canvas-darwin-arm64` 1.2.1, `@napi-rs/canvas-darwin-x64` 1.2.1, `@napi-rs/canvas-linux-arm-gnueabihf` 1.2.1, `@napi-rs/canvas-linux-arm64-gnu` 1.2.1, `@napi-rs/canvas-linux-arm64-musl` 1.2.1, `@napi-rs/canvas-linux-riscv64-gnu` 1.2.1, `@napi-rs/canvas-linux-x64-gnu` 1.2.1, `@napi-rs/canvas-linux-x64-musl` 1.2.1, `@napi-rs/canvas-win32-arm64-msvc` 1.2.1, `@napi-rs/canvas-win32-x64-msvc` 1.2.1, `@napi-rs/wasm-runtime` 1.2.2, `@oxc-project/types` 0.160.0, `@oxlint/binding-android-arm-eabi` 1.95.0, `@oxlint/binding-android-arm64` 1.95.0, `@oxlint/binding-darwin-arm64` 1.95.0, `@oxlint/binding-darwin-x64` 1.95.0, `@oxlint/binding-freebsd-x64` 1.95.0, `@oxlint/binding-linux-arm-gnueabihf` 1.95.0, `@oxlint/binding-linux-arm-musleabihf` 1.95.0, `@oxlint/binding-linux-arm64-gnu` 1.95.0, `@oxlint/binding-linux-arm64-musl` 1.95.0, `@oxlint/binding-linux-ppc64-gnu` 1.95.0, `@oxlint/binding-linux-riscv64-gnu` 1.95.0, `@oxlint/binding-linux-riscv64-musl` 1.95.0, `@oxlint/binding-linux-s390x-gnu` 1.95.0, `@oxlint/binding-linux-x64-gnu` 1.95.0, `@oxlint/binding-linux-x64-musl` 1.95.0, `@oxlint/binding-openharmony-arm64` 1.95.0, `@oxlint/binding-win32-arm64-msvc` 1.95.0, `@oxlint/binding-win32-ia32-msvc` 1.95.0, `@oxlint/binding-win32-x64-msvc` 1.95.0, `@rolldown/binding-android-arm-eabi` 1.3.4, `@rolldown/binding-android-arm64` 1.3.4, `@rolldown/binding-darwin-arm64` 1.3.4, `@rolldown/binding-darwin-x64` 1.3.4, `@rolldown/binding-freebsd-x64` 1.3.4, `@rolldown/binding-linux-arm-gnueabihf` 1.3.4, `@rolldown/binding-linux-arm64-gnu` 1.3.4, `@rolldown/binding-linux-arm64-musl` 1.3.4, `@rolldown/binding-linux-ppc64-gnu` 1.3.4, `@rolldown/binding-linux-s390x-gnu` 1.3.4, `@rolldown/binding-linux-x64-gnu` 1.3.4, `@rolldown/binding-linux-x64-musl` 1.3.4, `@rolldown/binding-openharmony-arm64` 1.3.4, `@rolldown/binding-wasm32-wasi` 1.3.4, `@rolldown/binding-win32-arm64-msvc` 1.3.4, `@rolldown/binding-win32-x64-msvc` 1.3.4, `@rolldown/pluginutils` 1.1.1, `@tailwindcss/node` 4.3.5, `@tailwindcss/oxide-android-arm64` 4.3.5, `@tailwindcss/oxide-darwin-arm64` 4.3.5, `@tailwindcss/oxide-darwin-x64` 4.3.5, `@tailwindcss/oxide-freebsd-x64` 4.3.5, `@tailwindcss/oxide-linux-arm-gnueabihf` 4.3.5, `@tailwindcss/oxide-linux-arm64-gnu` 4.3.5, `@tailwindcss/oxide-linux-arm64-musl` 4.3.5, `@tailwindcss/oxide-linux-x64-gnu` 4.3.5, `@tailwindcss/oxide-linux-x64-musl` 4.3.5, `@tailwindcss/oxide-wasm32-wasi` 4.3.5, `@tailwindcss/oxide-win32-arm64-msvc` 4.3.5, `@tailwindcss/oxide-win32-x64-msvc` 4.3.5, `@tailwindcss/oxide` 4.3.5, `@tailwindcss/vite` 4.3.5, `@testing-library/dom` 10.4.2, `@testing-library/jest-dom` 8.0.0, `@testing-library/react` 16.3.3, `@testing-library/user-event` 14.6.13, `@tybys/wasm-util` 0.10.3, `@types/aria-query` 5.0.4, `@types/chai` 5.2.3, `@types/deep-eql` 4.0.2, `@types/estree` 1.0.11, `@types/node` 26.6.11, `@vitejs/plugin-react` 6.3.0, `@vitest/mocker` 5.1.2, `@vitest/spy` 5.1.2, `ansi-regex` 5.0.1, `ansi-styles` 5.2.0, `assertion-error` 2.0.1, `bcp-47-match` 2.0.3, `bcp-47` 2.1.2, `chai` 6.3.0, `css.escape` 1.5.1, `data-urls` 8.0.0, `decimal.js` 10.6.0, `dequal` 2.0.3, `dom-accessibility-api` 0.5.16, `dom-accessibility-api` 0.6.3, `enhanced-resolve` 5.27.0, `es-module-lexer` 2.3.2, `estree-walker` 3.0.3, `fdir` 6.5.0, `fsevents` 2.3.3, `html-encoding-sniffer` 7.0.0, `indent-string` 4.0.0, `is-alphabetical` 2.0.1, `is-alphanumerical` 2.0.1, `is-decimal` 2.0.1, `is-potential-custom-element-name` 1.0.1, `jiti` 2.7.0, `js-tokens` 4.0.0, `jsdom` 31.0.1, `lz-string` 1.5.0, `magic-string` 1.4.5, `min-indent` 1.0.1, `nanoid` 3.3.20, `napi-windows-process-start-time` 0.1.0, `obug` 3.0.0, `oxlint` 1.95.0, `parse5-parser-stream` 8.1.1, `parse5` 8.1.1, `picomatch` 4.0.7, `postcss` 8.5.34, `pretty-format` 27.5.1, `react-is` 17.0.2, `redent` 3.0.0, `rolldown` 1.3.4, `std-env` 4.3.0, `strip-indent` 3.0.0, `tailwindcss` 4.3.5, `tapable` 2.3.4, `tinybench` 6.2.5, `tinyexec` 1.4.0, `tinyglobby` 0.2.17, `tldts-core` 7.6.3, `tldts` 7.6.3, `tr46` 7.0.0, `undici-types` 8.9.0, `undici` 8.14.0, `vite` 8.4.0, `vitest` 5.1.2, `w3c-xmlserializer` 6.0.0, `whatwg-mimetype` 5.0.0, `whatwg-url` 17.3.0, `why-is-node-running` 3.2.1, `xmlchars` 2.2.0
- **Apache-2.0** (25): `@typescript/typescript-aix-ppc64` 7.0.2, `@typescript/typescript-darwin-arm64` 7.0.2, `@typescript/typescript-darwin-x64` 7.0.2, `@typescript/typescript-freebsd-arm64` 7.0.2, `@typescript/typescript-freebsd-x64` 7.0.2, `@typescript/typescript-linux-arm64` 7.0.2, `@typescript/typescript-linux-arm` 7.0.2, `@typescript/typescript-linux-loong64` 7.0.2, `@typescript/typescript-linux-mips64el` 7.0.2, `@typescript/typescript-linux-ppc64` 7.0.2, `@typescript/typescript-linux-riscv64` 7.0.2, `@typescript/typescript-linux-s390x` 7.0.2, `@typescript/typescript-linux-x64` 7.0.2, `@typescript/typescript-netbsd-arm64` 7.0.2, `@typescript/typescript-netbsd-x64` 7.0.2, `@typescript/typescript-openbsd-arm64` 7.0.2, `@typescript/typescript-openbsd-x64` 7.0.2, `@typescript/typescript-sunos-x64` 7.0.2, `@typescript/typescript-win32-arm64` 7.0.2, `@typescript/typescript-win32-x64` 7.0.2, `aria-query` 5.3.0, `detect-libc` 2.1.2, `expect-type` 1.4.0, `typescript` 7.0.2, `xml-name-validator` 5.0.0
- **MPL-2.0** (12): `lightningcss-android-arm64` 1.33.0, `lightningcss-darwin-arm64` 1.33.0, `lightningcss-darwin-x64` 1.33.0, `lightningcss-freebsd-x64` 1.33.0, `lightningcss-linux-arm-gnueabihf` 1.33.0, `lightningcss-linux-arm64-gnu` 1.33.0, `lightningcss-linux-arm64-musl` 1.33.0, `lightningcss-linux-x64-gnu` 1.33.0, `lightningcss-linux-x64-musl` 1.33.0, `lightningcss-win32-arm64-msvc` 1.33.0, `lightningcss-win32-x64-msvc` 1.33.0, `lightningcss` 1.33.0
- **BSD-2-Clause** (2): `entities` 9.0.0, `webidl-conversions` 8.0.1
- **BSD-3-Clause** (2): `source-map-js` 1.2.4, `tough-cookie` 6.1.0
- **BlueOak-1.0.0** (2): `graceful-fs` 4.2.12, `lru-cache` 11.5.3
- **ISC** (2): `picocolors` 1.1.1, `saxes` 6.0.0
- **0BSD** (1): `tslib` 2.8.1

## 8. Alati (npm)

`tools/` služi za proveru ugovora i simulaciju terminala i ne ide u proizvod. Simulator terminala koristi samo
ugrađeni Node `fetch`. Generator primera obrazaca (`tools/sample-forms/generate.py`) koristi PyMuPDF iz
okruženja analizatora.

### npm – Alati (`tools/package-lock.json`): 6 paketa

Direktne zavisnosti:

| Paket | Verzija | Licenca | Upotreba |
| --- | --- | --- | --- |
| `ajv` | 8.20.0 | MIT | razvoj/build |
| `ajv-formats` | 3.0.1 | MIT | razvoj/build |

Zavisnosti samo za razvoj, testove i build (6), po licenci:

- **MIT** (5): `ajv-formats` 3.0.1, `ajv` 8.20.0, `fast-deep-equal` 3.1.3, `json-schema-traverse` 1.0.0, `require-from-string` 2.0.2
- **BSD-3-Clause** (1): `fast-uri` 3.1.9

## 9. Android aplikacije (Gradle)

Direktne zavisnosti (`android/*/build.gradle.kts`):

| Biblioteka | Verzija | Licenca | Modul | Upotreba |
| --- | --- | --- | --- | --- |
| `androidx.activity:activity-compose` | 1.9.3 | Apache-2.0 | user-app | produkcija |
| `androidx.biometric:biometric` | 1.1.0 | Apache-2.0 | user-app | produkcija |
| `androidx.core:core-splashscreen` | 1.0.1 | Apache-2.0 | user-app | produkcija |
| `androidx.compose:compose-bom` (`material3`, `ui`) | 2024.10.00 | Apache-2.0 | user-app | produkcija |
| `androidx.room:room-runtime` | 2.6.1 | Apache-2.0 | user-app | produkcija |
| `androidx.room:room-compiler` (KSP) | 2.6.1 | Apache-2.0 | user-app | build |
| `com.journeyapps:zxing-android-embedded` | 4.3.0 | Apache-2.0 | user-app | produkcija (skener QR koda) |
| `net.zetetic:sqlcipher-android` | 4.6.1 | SQLCipher Community (BSD stil)³ | user-app | produkcija (šifrovana baza) |
| `com.squareup.okhttp3:okhttp` | 4.12.0 | Apache-2.0 | terminal-app | produkcija (HTTP ka serveru) |
| `org.jetbrains.kotlin:kotlin-stdlib` | 2.2.21 | Apache-2.0 | svi | produkcija |
| `junit:junit` (sa `org.hamcrest:hamcrest-core` 1.3, BSD-3-Clause) | 4.13.2 | EPL-1.0 | svi | testovi |
| `org.json:json` | 20240303 | Public Domain | user-app, terminal-app | testovi |
| `com.google.code.gson:gson` | 2.11.0 | Apache-2.0 | user-app | testovi |
| `com.squareup.okhttp3:mockwebserver` | 4.12.0 | Apache-2.0 | terminal-app | testovi |
| `androidx.test.ext:junit`, `androidx.test:runner`, `androidx.compose.ui:ui-test-junit4`, `ui-test-manifest` | 1.2.1, 1.6.2, BOM | Apache-2.0 | user-app, terminal-app | testovi |

Alati za build: Gradle 8.9 (wrapper), Android Gradle Plugin 8.7.3, Kotlin 2.2.21 i KSP 2.2.21-2.0.4, svi pod
licencom Apache-2.0.

### Android – sve runtime zavisnosti aplikacija (105 artefakata)

- **Apache-2.0** (104): `androidx.activity:activity` 1.9.3, `androidx.activity:activity-compose` 1.9.3, `androidx.activity:activity-ktx` 1.9.3, `androidx.annotation:annotation` 1.8.1, `androidx.annotation:annotation-experimental` 1.4.1, `androidx.annotation:annotation-jvm` 1.8.1, `androidx.appcompat:appcompat` 1.2.0, `androidx.appcompat:appcompat-resources` 1.2.0, `androidx.arch.core:core-common` 2.2.0, `androidx.arch.core:core-runtime` 2.2.0, `androidx.autofill:autofill` 1.0.0, `androidx.biometric:biometric` 1.1.0, `androidx.collection:collection` 1.4.4, `androidx.collection:collection-jvm` 1.4.4, `androidx.collection:collection-ktx` 1.2.0, `androidx.compose.animation:animation` 1.7.4, `androidx.compose.animation:animation-android` 1.7.4, `androidx.compose.animation:animation-core` 1.7.4, `androidx.compose.animation:animation-core-android` 1.7.4, `androidx.compose.foundation:foundation` 1.7.4, `androidx.compose.foundation:foundation-android` 1.7.4, `androidx.compose.foundation:foundation-layout` 1.7.4, `androidx.compose.foundation:foundation-layout-android` 1.7.4, `androidx.compose.material:material-icons-core` 1.7.4, `androidx.compose.material:material-icons-core-android` 1.7.4, `androidx.compose.material:material-ripple` 1.7.4, `androidx.compose.material:material-ripple-android` 1.7.4, `androidx.compose.material3:material3` 1.3.0, `androidx.compose.material3:material3-android` 1.3.0, `androidx.compose.runtime:runtime` 1.7.4, `androidx.compose.runtime:runtime-android` 1.7.4, `androidx.compose.runtime:runtime-saveable` 1.7.4, `androidx.compose.runtime:runtime-saveable-android` 1.7.4, `androidx.compose.ui:ui` 1.7.4, `androidx.compose.ui:ui-android` 1.7.4, `androidx.compose.ui:ui-geometry` 1.7.4, `androidx.compose.ui:ui-geometry-android` 1.7.4, `androidx.compose.ui:ui-graphics` 1.7.4, `androidx.compose.ui:ui-graphics-android` 1.7.4, `androidx.compose.ui:ui-text` 1.7.4, `androidx.compose.ui:ui-text-android` 1.7.4, `androidx.compose.ui:ui-unit` 1.7.4, `androidx.compose.ui:ui-unit-android` 1.7.4, `androidx.compose.ui:ui-util` 1.7.4, `androidx.compose.ui:ui-util-android` 1.7.4, `androidx.concurrent:concurrent-futures` 1.1.0, `androidx.core:core` 1.13.1, `androidx.core:core-ktx` 1.13.0, `androidx.core:core-splashscreen` 1.0.1, `androidx.cursoradapter:cursoradapter` 1.0.0, `androidx.customview:customview` 1.0.0, `androidx.customview:customview-poolingcontainer` 1.0.0, `androidx.drawerlayout:drawerlayout` 1.0.0, `androidx.emoji2:emoji2` 1.3.0, `androidx.fragment:fragment` 1.2.5, `androidx.graphics:graphics-path` 1.0.1, `androidx.interpolator:interpolator` 1.0.0, `androidx.lifecycle:lifecycle-common` 2.8.3, `androidx.lifecycle:lifecycle-common-java8` 2.6.1, `androidx.lifecycle:lifecycle-common-jvm` 2.8.3, `androidx.lifecycle:lifecycle-livedata` 2.0.0, `androidx.lifecycle:lifecycle-livedata-core` 2.6.1, `androidx.lifecycle:lifecycle-process` 2.4.1, `androidx.lifecycle:lifecycle-runtime` 2.8.3, `androidx.lifecycle:lifecycle-runtime-android` 2.8.3, `androidx.lifecycle:lifecycle-runtime-compose` 2.8.3, `androidx.lifecycle:lifecycle-runtime-compose-android` 2.8.3, `androidx.lifecycle:lifecycle-runtime-ktx` 2.8.3, `androidx.lifecycle:lifecycle-runtime-ktx-android` 2.8.3, `androidx.lifecycle:lifecycle-viewmodel` 2.6.1, `androidx.lifecycle:lifecycle-viewmodel-ktx` 2.6.1, `androidx.lifecycle:lifecycle-viewmodel-savedstate` 2.6.1, `androidx.loader:loader` 1.0.0, `androidx.profileinstaller:profileinstaller` 1.3.1, `androidx.room:room-common` 2.6.1, `androidx.room:room-runtime` 2.6.1, `androidx.savedstate:savedstate` 1.2.1, `androidx.savedstate:savedstate-ktx` 1.2.1, `androidx.sqlite:sqlite` 2.4.0, `androidx.sqlite:sqlite-framework` 2.4.0, `androidx.startup:startup-runtime` 1.1.1, `androidx.tracing:tracing` 1.0.0, `androidx.vectordrawable:vectordrawable` 1.1.0, `androidx.vectordrawable:vectordrawable-animated` 1.1.0, `androidx.versionedparcelable:versionedparcelable` 1.1.1, `androidx.viewpager:viewpager` 1.0.0, `com.google.guava:listenablefuture` 1.0, `com.google.zxing:core` 3.4.1, `com.journeyapps:zxing-android-embedded` 4.3.0, `com.squareup.okhttp3:okhttp` 4.12.0, `com.squareup.okio:okio` 3.6.0, `com.squareup.okio:okio-jvm` 3.6.0, `org.jetbrains:annotations` 13.0, `org.jetbrains:annotations` 23.0.0, `org.jetbrains.kotlin:kotlin-stdlib` 2.2.21, `org.jetbrains.kotlin:kotlin-stdlib-common` 1.8.22, `org.jetbrains.kotlin:kotlin-stdlib-common` 1.9.10, `org.jetbrains.kotlin:kotlin-stdlib-jdk7` 1.8.22, `org.jetbrains.kotlin:kotlin-stdlib-jdk7` 1.9.10, `org.jetbrains.kotlin:kotlin-stdlib-jdk8` 1.8.22, `org.jetbrains.kotlin:kotlin-stdlib-jdk8` 1.9.10, `org.jetbrains.kotlinx:kotlinx-coroutines-android` 1.7.3, `org.jetbrains.kotlinx:kotlinx-coroutines-core` 1.7.3, `org.jetbrains.kotlinx:kotlinx-coroutines-core-jvm` 1.7.3
- **SQLCipher Community (BSD stil)³** (1): `net.zetetic:sqlcipher-android` 4.6.1

Spisak sadrži produkcijske zavisnosti oba APK-a i modula `nfc-core`. Gradle nije pokretan na računaru na kome je
spisak napravljen. Zavisnosti su zato izvedene iz Gradle module metadata i POM fajlova sa Google Maven-a i Maven
Central-a, za verzije iz `build.gradle.kts` i Compose BOM-a. Ako se verzija neke biblioteke razlikuje za jednu
sporednu verziju, licenca je ista. Tačan spisak koji Gradle razreši daje komanda iz odeljka 10.

³ SQLCipher Community Edition, Zetetic LLC: licenca u BSD stilu, uz obavezu da se zadrži obaveštenje o autorskim
pravima.

## 10. Kako je spisak napravljen i kako se osvežava

| Komponenta | Izvor podataka | Komanda za proveru |
| --- | --- | --- |
| Analizator | metapodaci instaliranih paketa (`importlib.metadata`) | `docker run --rm --entrypoint pip tapni-analyzer list`; licence: `pip install pip-licenses && pip-licenses` u `analyzer/.venv` |
| API | `obj/project.assets.json` posle `dotnet restore`, `.nuspec` fajlovi u `~/.nuget/packages` | `dotnet list backend/TapNi.slnx package --include-transitive` |
| WebApp, alati | `package-lock.json` | `npx license-checker --summary` u `webapp/` i `tools/` |
| Android | Gradle module metadata i POM fajlovi | `./gradlew :user-app:dependencies --configuration releaseRuntimeClasspath` i isto za `:terminal-app` |
| Docker slike | `docker-compose.yml`, `*/Dockerfile` | `docker compose config --images` |

Spisak treba osvežiti pri svakoj promeni zavisnosti (`pyproject.toml`, `Directory.Packages.props`,
`package.json`, `build.gradle.kts`, `Dockerfile`). Uz osvežavanje treba proveriti da nije stigla nova licenca iz
grupe copyleft (GPL, AGPL, LGPL, MPL, EPL).
