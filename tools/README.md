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

Stižu sa taskovima promene `bootstrap-architecture`:

- `terminal-sim` – simulator terminala: sa ključem šaltera šalje odgovor na `POST /api/terminal/submissions`, da se
  server i WebApp mogu razvijati bez telefona i NFC-a;
- `sample-forms` – generator izmišljenih AcroForm obrazaca za `samples/`.
