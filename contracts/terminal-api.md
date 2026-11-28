# API za NFC terminal

Ugovor između servera i Kotlin terminala (`terminal/`). Terminal je relej: prosleđuje šifrovan omotač i nikad
ne vidi lične podatke u čitljivom obliku (`TAPNI_SPEC.md` 4.3, 4.5). Oblik se menja prvo ovde, pa u kodu.

## Adresa i identitet

- Adresa servera je podesiva (u demou `PUBLIC_API_URL`, npr. `http://192.168.1.20:8080`); terminal je čuva u podešavanjima.
- Terminal se predstavlja **ključem šaltera** u zaglavlju `X-Desk-Key` na svakom zahtevu. Ključ izdaje admin
  (u demou je to `Seed__DeskKey` iz `.env`); server čuva samo njegov SHA-256 heš.
- Na SignalR hubu `/hubs/terminal` važi isto zaglavlje (Java/Kotlin klijent: `.withHeader("X-Desk-Key", key)`);
  ako klijent ne može da pošalje zaglavlje, ključ ide kao parametar `access_token`.
- Nepoznat ili izostavljen ključ: `401` sa telom `application/problem+json`.
- Terminal vidi samo podatke svog šaltera.

## Rute

| Metod | Ruta | Stanje | Svrha |
| --- | --- | --- | --- |
| `GET` | `/api/terminal/me` | radi | provera ključa i identitet šaltera |
| `GET` | `/api/terminal/session` | `501` do `mvp-flow-a` | aktivna sesija šaltera (`session-info`) ili `204` ako je nema |
| `POST` | `/api/terminal/sessions/{id}/submission` | `501` do `mvp-flow-a` | relej šifrovanog omotača (`submission-envelope`) |

### `GET /api/terminal/me`

```json
{
  "desk": { "id": "0193f2a4-6a00-7c55-8a10-1b2c3d4e5f60", "name": "Šalter 1" },
  "institution": { "id": "0193f2a4-69f0-7a11-8c00-aa11bb22cc33", "slug": "fpn", "name": "Fakultet primenjenih nauka – simulacija" }
}
```

### Rute koje još nisu isporučene

Vraćaju `501` sa telom `application/problem+json`, na primer:

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.6.2",
  "title": "Nije implementirano",
  "status": 501,
  "detail": "Mogućnost „Sesije na šalteru“ još nije isporučena; dolazi sa promenom mvp-flow-a.",
  "code": "not_implemented"
}
```

Tačan oblik tela i kodovi odbijanja podneska stižu sa promenom `mvp-flow-a`.

## Kanal uživo

Hub `/hubs/terminal`; događaji i njihov oblik su u `realtime-events.md`. Terminal saznaje za novu sesiju
događajem (od `mvp-flow-a`: `SessionOpened`), a ista informacija je dostupna i preko `GET /api/terminal/session`
za periodično preuzimanje i posle ponovnog povezivanja.

## Provera bez Kotlin terminala

Razvojni simulator (`tools/terminal-sim`) se predstavlja istim ključem i ispisuje primljene događaje. Brza ručna
provera ključa:

```bash
curl -s -H "X-Desk-Key: $Seed__DeskKey" http://localhost:8080/api/terminal/me
```
