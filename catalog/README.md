# Katalog polja

Jedini izvor standardnih ključeva profila (`profile_key`) i tipova polja u TapNi sistemu
(`TAPNI_SPEC.md` 6.1). API, analizator, WebApp i mobilna aplikacija čitaju ove fajlove direktno;
nijedna komponenta ne drži sopstvenu listu ključeva.

| Fajl | Sadržaj |
| --- | --- |
| `field-types.json` | tipovi polja, status (`mvp` / `later`), oblik vrednosti u podnesku, da li tip traži opcije |
| `profile-keys.json` | grupe i standardni ključevi: tip, oznake (latinica, ćirilica, engleski), sinonimi, validacija, opcije |
| `catalog.schema.json` | JSON Schema 2020-12 za oba fajla |

Ko kako dolazi do kataloga:

| Komponenta | Način |
| --- | --- |
| API | putanja iz podešavanja `Catalog:Path`; u kontejneru `/app/catalog`; izlaže ga na `GET /api/catalog` |
| Analizator | promenljiva `TAPNI_CATALOG_DIR` |
| WebApp | `GET /api/catalog` |
| Mobilna | uvoz JSON-a iz `../catalog` (ulazi u paket aplikacije) |

## Pravila

- Ključ ima oblik `grupa.polje` (mala slova, cifre, `_`), a grupa mora postojati u `groups`.
- Tip ključa mora postojati u `field-types.json`. Tipovi sa `has_options: true` (`select`, `radio`,
  `multiselect`) moraju da navedu `options`.
- Svaki ključ ima oznake `lat`, `cyr` i `en` i bar jedan sinonim. Sinonimi služe analizatoru za predlog
  mapiranja (poređenje bez razlike u veličini slova, dijakriticima i interpunkciji).
- Prefiks `custom.` je rezervisan za polja specifična za ustanovu (`custom.<ustanova>.<polje>`, npr.
  `custom.fpn.broj_dosijea`) i ne ulazi u katalog; sistem takve ključeve prihvata bez stavke u katalogu.
- `validation.pattern` je regularan izraz koji razumeju .NET, Python i JavaScript (bez specifičnih proširenja).

Šta proverava šema, a šta kod: šema pokriva strukturu; jedinstvenost ključeva i tipova, postojanje tipa
i grupe, opcije i ispravnost regularnih izraza proverava API pri pokretanju (API se ne pokreće sa
neispravnim katalogom i poruka imenuje sporni ključ) i testovi analizatora.

## Kako se dodaje ključ

1. Dodaj stavku u `profile-keys.json` (tip, tri oznake, sinonimi, po potrebi `validation` i `options`).
2. Proveri katalog:
   - backend testovi: `dotnet test` u `backend/` (ili `docker compose --profile test run --rm backend-tests`);
   - ili samo pokreni API (`docker compose up -d --build api`); neispravan katalog zaustavlja pokretanje uz opis greške.
3. Commit-uj izmenu kataloga zajedno sa kodom koji novi ključ koristi.

Posle ponovnog pokretanja sve komponente znaju za novi ključ bez izmene na drugom mestu.

Primeri iz `katalog-tipova-polja-i-kontrola-u-obrascima.md` služe kao obrazloženje; ako se razlikuju od
ovih fajlova, važe ovi fajlovi. Početna lista ključeva je predlog koji tim dopunjava prema stvarnim obrascima.
