# Alati

Razvojni alati koji ne idu u proizvod. Traže Node 22 ili noviji.

```bash
cd tools
npm install
npm run check
```

| Komanda | Šta radi |
| --- | --- |
| `npm run check` | proverava šeme i primere u `contracts/` i njihovu usklađenost sa `catalog/` (opis: `contracts/README.md`); pokreće se pre svakog PR-a koji dira `contracts/` ili `catalog/` |

## Simulator terminala (8.1–8.2)

Simulator koristi ugrađeni Node `fetch`, bez dodatnih paketa. Pokrenite API, pa iz korena repozitorijuma podesite `TAPNI_API_URL` na njegovu osnovnu adresu i `TAPNI_DESK_KEY` na ključ šaltera (`Seed__DeskKey` iz lokalnog `.env`). Komanda `me` šalje `GET /api/terminal/me` sa zaglavljem `X-Desk-Key` i ispisuje naziv ustanove i šaltera. Komanda `submit <fajl>` šalje neizmenjen JSON objekat na `POST /api/terminal/submissions` sa istim ključem i ispisuje HTTP status, potvrdu ili kod greške. Vrednosti iz odgovora korisnika i ključ se ne ispisuju. HTTP greška daje izlazni kod 1.

```powershell
$env:TAPNI_API_URL = 'http://localhost:8080'
$env:TAPNI_DESK_KEY = '<ključ šaltera iz lokalnog .env>'
node tools/terminal-sim/index.mjs me
node tools/terminal-sim/index.mjs submit contracts/examples/submission.json
```

Primer `contracts/examples/submission.json` koristi proces koji još nije napravljen u početnoj bazi, pa važeći ključ trenutno daje `404 process_not_found`. Kada postoji proces sa tim identifikatorom i odgovarajućim poljima, ispravan odgovor daje `200 accepted`; neispravan daje `422 invalid_submission`. Pogrešan ključ daje `401` nezavisno od procesa. Bez pokrenutog API-ja, identitet (`me`) se može probati uz `node tools/terminal-settings-test-server.mjs` i probni ključ `tapni-test-only-key`; taj probni server ne podržava `submit`.

Lokalni testovi bez dodatnih zavisnosti: `node --test tools/terminal-sim/index.test.mjs`.

Stižu sa taskovima promene `bootstrap-architecture`:

- `sample-forms` – generator izmišljenih AcroForm obrazaca za `samples/`.
