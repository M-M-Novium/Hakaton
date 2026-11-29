# TapNi analizator

Servis koji iz praznog PDF obrasca izvlači polja za popunjavanje i za svako predlaže standardni ključ iz
kataloga. Prvo primenjuje pravila i sinonime iz kataloga, a opciono koristi semantičko poređenje. Analiza radi samo
nad praznim obrascima. Popunjavanje dokumenta (`POST /fill`, `contracts/analyzer-api.md`) jedino dobija podatke
korisnika, i to samo za trajanje zahteva: ne čuva ih i ne loguje. Poziva ga samo API; port je vezan za `127.0.0.1`.

Radnik uvek proverava i potvrđuje predlog; analizator ne nagađa (polje bez pouzdanog poklapanja je ručni unos)
i ne pretpostavlja obaveznost (`required: null`).

## Rute

| Metod | Ruta | Odgovor |
| --- | --- | --- |
| `GET` | `/health` | `{"status": "healthy", "version": "rules-5", "catalog_keys": 29}` |
| `POST` | `/analyze` | `multipart/form-data` sa poljem `file` (PDF, najviše 10 MB) → rezultat prema `contracts/schemas/analysis-result.schema.json` |
| `POST` | `/fill` | `multipart/form-data` sa `file` (prazan obrazac) i `request` (`contracts/schemas/fill-request.schema.json`) → popunjen PDF; **još nije implementirano** (`mvp-flow-a` 2.1, 2.5), oblik je u `contracts/analyzer-api.md` |

Greške su `application/problem+json` sa poljem `code`, isti kodovi koje API prosleđuje WebApp-u
(`contracts/staff-api.md`):

| HTTP | `code` | Kada |
| --- | --- | --- |
| `400` | `unsupported_file` | fajl nije PDF (nema `%PDF-` zaglavlje) |
| `400` | `file_too_large` | veći od dozvoljene veličine |
| `422` | `unreadable_file` | PDF je oštećen, odsečen ili zaštićen lozinkom, ili u njemu nema polja za popunjavanje |
| `400` | `invalid_request` | zahtev nema polje `file` |

`analyzer_version` (`rules-N`) se povećava pri svakoj izmeni pravila izvlačenja ili mapiranja
(`app/config.py`); ista vrednost je u `/health` i u svakom rezultatu.

## Kako analizator čita obrazac

1. **Interaktivni PDF (AcroForm):** svako polje tačno jednom; oznaka iz opisa polja (`/TU`), inače tekst levo
   ili iznad, inače čitljiv naziv (`datum_rodjenja` → „Datum rodjenja“). Mesto upisa je `{"pdf_field_name": …}`.
2. **Običan PDF** (štampan iz Word-a, kao primeri u `docs/`): raspored stranice. Mesto upisa je
   `{"page": 0, "rect": [x0, y0, x1, y1]}` u PDF tačkama, početak gore levo; izborna polja imaju i
   `options[].rect` (gde se opcija zaokružuje).

| U obrascu | Postaje |
| --- | --- |
| `Број индекса ______`, nacrtana linija | polje; oznaka levo, natpis ispod („(име и презиме)“) ili tekst iznad |
| dve linije jedna ispod druge, druga bez oznake | jedno polje dužeg teksta (`textarea`) |
| `\|__\|__\|__\|` ili nacrtani kvadratići | jedno polje (JMBG, godina); jedan kvadratić posle reči je da/ne |
| `Стандардно \|__\|  Аферезно \|__\|` posle uvoda sa `:` | izbor (`radio`) |
| tabela: oznaka levo, prazna ćelija desno | polje sa oznakom iz leve ćelije (ili zaglavlja kolone) |
| ćelija `ДА   НЕ`, red tabele „pitanje \| ДА \| НЕ“ | izbor `da` / `ne` (i `ne_znam`) |
| prazan veliki okvir sa naslovom iznad | `textarea` |
| `9. ПОЛ` pa `Мушки ...... 1`, `Женски ...... 2` | izbor; uz „више одговора“ `multiselect` |
| tabela predmeta i „бира ... заокруживањем“ | `multiselect`, opcije su redovi |
| „Пол:  М    Ж“ (slova za zaokruživanje) | izbor; slovo se vezuje za vrednost iz kataloga (М → `male`) |
| ispod „СЛУЖБА ЗА …“, „ПОПУЊАВА СЛУЖБЕНО ЛИЦЕ“ do „ПОПУЊАВА ДАВАЛАЦ“; stranica „ову страну попуњава службено лице“ | `ignored`, osim ličnih podataka sa ključem iz kataloga (ime, JMBG, adresa…), koji ostaju iz profila |
| potpis, „Ментор“, „Студент“ iznad linije, broj predmeta, datum prijema | `ignored` |
| „У Нишу, ____ године“, „Дана __.__.____“, „Датум“ (bez opisa) | `auto` + `auto_value: current_date`: server upisuje datum izrade |
| datum `__.__.____`, kvadratići | jedno polje; `placement.segments` = dan/mesec/godina, odnosno po jedan znak |
| linija bez oznake, ivica okvira, podvučen tekst, tabela redova „1. 2. 3. …“ | ne vraća se |

3. **Sken koji je prošao kroz OCR** (npr. Adobe „Prepoznaj tekst“): oznake se uzimaju iz prepoznatog teksta, a
   mesta za upis iz piksela slike (duge tamne horizontalne i uspravne crte: linije, kvadratići, tabele), jer
   OCR linije `____` čita bez tačnog položaja i dužine. Analizator sam ne radi OCR: sken bez teksta se odbija
   porukom da ga treba provući kroz OCR ili otpremiti digitalni PDF.
4. **Predlog ključa:** oznaka (i naziv AcroForm polja) se poredi sa sinonimima i oznakama iz
   `catalog/profile-keys.json`, bez razlike u veličini slova, pismu, dijakriticima i interpunkciji; prvo tačno,
   pa po rečima (najduži sinonim, bez padežnog nastavka). Oznaka koja pominje drugu osobu (otac, majka,
   staratelj, supružnik, mentor…) ne dobija ključ podnosioca, osim `personal.parent_name`. Ako dva polja dobiju
   isti ključ, zadržava ga bolje poklapanje, a drugo je ručni unos. Tip polja je tip ključa iz kataloga; opcije
   obrasca se vezuju za vrednosti kataloga po oznaci („Мушки“ → `male`).

## Kako se dodaju sinonimi i pravila

- **Sinonim ili nov ključ:** u `catalog/profile-keys.json` (`catalog/README.md`); važi za sve komponente posle
  ponovnog pokretanja.
- **Pravila** su podaci u `app/rules.json` (reči u normalizovanom obliku: latinica, mala slova, bez dijakritika,
  `đ` → `dj`; reč važi i kao početak duže reči):

  | Ključ | Značenje |
  | --- | --- |
  | `other_person_prefixes` | reči koje označavaju drugu osobu |
  | `ignored_phrases` | polje se ne traži od korisnika (potpis, pečat, broj predmeta…) |
  | `service_section_phrases` | naslov dela za službu; sve ispod na stranici je `ignored` |
  | `service_page_phrases` | cela stranica je za službu |
  | `user_section_phrases` | naslov dela koji popunjava korisnik („ПОПУЊАВА ДАВАЛАЦ“); završava deo za službu |
  | `signature_roles` | uloga iznad linije znači liniju za potpis |
  | `multiselect_hints`, `selection_table_hints` | višestruki izbor, tabela izbora |
  | `type_hints` | tip ručnog polja iz reči u oznaci (datum, mejl, telefon, broj) |
  | `auto_today_labels` | oznake datuma bez opisa koje server popunjava današnjim datumom |
  | `document_types`, `institution_words` | vrsta i naziv dokumenta |

- Posle svake izmene pravila povećaj `ANALYZER_VERSION` u `app/config.py` i dodaj test u `tests/`.

## Provera nad drugim dokumentom

Bez pokretanja servisa, iz foldera `analyzer/`:

```bash
.venv/bin/python -m app.cli putanja/obrazac.pdf                       # JSON koji dobija backend, na izlaz
.venv/bin/python -m app.cli putanja/obrazac.pdf --out rezultat.json --preview pregled.pdf
```

Na stderr ide kratak pregled (broj polja po izvoru i da li rezultat prolazi šemu ugovora i katalog). `pregled.pdf`
je kopija obrasca sa iscrtanim mestima upisa: zeleno = iz profila, plavo = ručni unos, sivo = ne traži se,
ljubičasto = popunjava server (današnji datum), narandžasto = mesto opcije, tanke crte = delovi mesta (dan,
mesec, godina; kvadratići), uz `id` polja iz JSON-a. Izlazni kod: 0 ispravno, 1 rezultat ne prolazi ugovor ili
katalog, 2 fajl je odbijen (problem na stderr). U kontejneru:
`docker run --rm -v "$PWD/docs:/in:ro" tapni-analyzer python -m app.cli /in/obrazac.pdf`.

## Podešavanja

| Promenljiva | Podrazumevano | Značenje |
| --- | --- | --- |
| `TAPNI_CATALOG_DIR` | `../catalog` (u kontejneru `/app/catalog`) | folder sa `profile-keys.json`, `field-types.json` i `catalog.schema.json` |
| `TAPNI_MAX_UPLOAD_BYTES` | `10485760` | najveća veličina fajla |
| `TAPNI_EMBEDDING_URL` | prazno | puna adresa kompatibilnog embedding endpointa, npr. `http://host.docker.internal:11434/v1/embeddings` |
| `TAPNI_EMBEDDING_MODEL` | prazno | naziv višejezičnog modela na endpointu |
| `TAPNI_EMBEDDING_API_KEY` | prazno | opcioni Bearer token za endpoint |

Kada su adresa i model podešeni, analizator šalje oznake i interne nazive neprepoznatih polja grupno.
Vektore kataloga računa pri prvom takvom zahtevu i čuva ih u procesu. Semantički predlog prolazi kada je
kosinusna sličnost veća od 0,80, drugi kandidat zaostaje najmanje 0,05 i tip polja odgovara. Polja bez
predloga ostaju ručni unos, uključujući slučaj kada embedding servis nije dostupan.

Neispravan katalog zaustavlja pokretanje uz poruku koja imenuje sporni ključ.

## Pokretanje u kontejneru

Iz korena repoa (build kontekst je koren zbog `catalog/`):

```bash
docker build -f analyzer/Dockerfile -t tapni-analyzer .
docker run --rm -p 127.0.0.1:8000:8000 tapni-analyzer
curl -s localhost:8000/health
curl -s -F file=@putanja/do/obrasca.pdf localhost:8000/analyze
```

U Compose-u je to servis `analyzer` (`docker compose up -d analyzer`).

## Lokalno (Python 3.12+)

```bash
cd analyzer
python3 -m venv .venv && .venv/bin/pip install -e '.[dev]'
# Ubuntu bez paketa python3-venv:
#   python3 -m venv --without-pip .venv && python3 -m pip --python .venv/bin/python install -e '.[dev]'
.venv/bin/uvicorn --factory app.main:app_factory --host 127.0.0.1 --port 8000 --reload
```

## Testovi

```bash
cd analyzer
.venv/bin/python -m pytest
```

| Fajl | Šta proverava |
| --- | --- |
| `test_service.py` | zdravlje, prijem fajla (ispravan, nije PDF, prevelik, oštećen, odsečen, bez polja), rad bez mreže |
| `test_catalog.py` | katalog: šema, jedinstvenost, tipovi, `custom.` ključevi |
| `test_contract.py` | model i JSON šema iz `contracts/` prihvataju i odbijaju iste primere |
| `test_matching.py` | normalizacija, predlog ključa, druga osoba, `ignored`, dva polja za isti ključ |
| `test_acroform.py` | AcroForm obrasci napravljeni u testu: svako polje tačno jednom, izvor, tip, ključ, oznaka |
| `test_plain.py` | svako pravilo običnog PDF-a nad obrascem nacrtanim u testu |
| `test_examples.py` | stvarni obrasci iz `docs/` (folder nije u repou; testovi se preskaču ako ga nema) |

## Struktura

```
app/
  main.py        FastAPI aplikacija, rute i greške
  config.py      podešavanja i verzija pravila
  catalog.py     učitavanje i provera kataloga
  models.py      modeli rezultata (prate contracts/schemas/analysis-result.schema.json)
  pdf_input.py   provera tipa, veličine i čitljivosti; otvaranje PDF-a
  analysis.py    od PDF-a do rezultata: izvor, ključ, tip, naziv dokumenta
  acroform.py    polja interaktivnog PDF-a
  layout.py      raspored stranice: fraze, linije, ćelije, kvadratići, liste
  plain.py       polja običnog PDF-a iz rasporeda
  rules.py       pravila i poklapanje sa katalogom
  rules.json     pravila kao podaci
  text.py        normalizacija, čitljive oznake
tests/
```

## Licence

PyMuPDF je pod AGPL licencom (`TAPNI_SPEC.md` 7.5): prihvatljivo za hakaton, a za
komercijalnu verziju treba kupiti licencu ili ga zameniti.
