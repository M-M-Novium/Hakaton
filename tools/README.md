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

## Simulator terminala: provera identiteta (8.1)

Simulator koristi ugrađeni Node `fetch`, bez dodatnih paketa. Pokrenite API, pa iz korena repozitorijuma podesite `TAPNI_API_URL` na njegovu osnovnu adresu i `TAPNI_DESK_KEY` na ključ šaltera (`Seed__DeskKey` iz lokalnog `.env`). Komanda `me` šalje `GET /api/terminal/me` sa zaglavljem `X-Desk-Key` i ispisuje naziv ustanove i šaltera. Za pogrešan ključ ispisuje grešku i završava se kodom 1; ključ se ne ispisuje.

```powershell
$env:TAPNI_API_URL = 'http://localhost:8080'
$env:TAPNI_DESK_KEY = '<ključ šaltera iz lokalnog .env>'
node tools/terminal-sim/index.mjs me
```

Bez pokrenutog API-ja, identitet se može probati uz `node tools/terminal-settings-test-server.mjs` i probni ključ `tapni-test-only-key`. Provera bez dodatnih zavisnosti: `node --test tools/terminal-sim/index.test.mjs`.

Stižu sa taskovima promene `bootstrap-architecture`:

- `terminal-sim submit` – predaja odgovora na `POST /api/terminal/submissions` dolazi u zadatku 8.2;
- `sample-forms` – generator izmišljenih AcroForm obrazaca za `samples/`.
