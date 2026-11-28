# Kanal uživo (SignalR): hub i događaji

Izvor istine za imena i oblik događaja koje server šalje WebApp-u šalterskog radnika. Oblik se menja prvo
ovde, pa u kodu (`backend/src/TapNi.Api/Infrastructure/Realtime/`). Test `ContractsTests` u `backend/tests`
proverava da se imena događaja i ruta iz ovog dokumenta poklapaju sa kodom.

## Hub

| Hub | Ko se povezuje | Autentifikacija | Grupa (server je dodeljuje sam) |
| --- | --- | --- | --- |
| `/hubs/desk` | WebApp radnika | JWT: zaglavlje `Authorization: Bearer <token>` ili parametar `access_token` (pregledač pri WebSocket rukovanju) | `desk:{deskId}` – šalter iz tokena radnika |

- Veza bez važećeg tokena se odbija (HTTP 401 pri `negotiate`).
- Klijent ne poziva metode na hubu; samo prima događaje i sam se ponovo povezuje posle prekida (`withAutomaticReconnect`).
- Događaj namenjen jednom šalteru stiže samo vezama tog šaltera.
- **Događaji su obaveštenja, ne izvor istine.** Posle povezivanja i posle svakog povratka veze WebApp sam učita
  listu podnesaka (`GET /api/submissions`, `staff-api.md`), jer propušten događaj ne stiže ponovo.

Terminal se **ne** povezuje na kanal uživo: on samo šalje HTTP zahtev (`terminal-api.md`).

## Serijalizacija

SignalR JSON protokol. Imena polja su u `snake_case` obliku, vremena su ISO 8601 u UTC-u, identifikatori su UUID.
**Nijedan događaj ne nosi vrednosti polja korisnika** (lične podatke); najviše identifikatore, nazive i stanje.

## Događaji

| Događaj | Stanje | Kada |
| --- | --- | --- |
| `Ping` | radi | radnik pošalje probni signal svom šalteru (`POST /api/realtime/ping`) |
| `SubmissionReceived` | oblik zaključan; isporučuje `mvp-flow-a` | terminal šaltera preda odgovor, a server ga prihvati ili odbije |
| `SubmissionRemoved` | oblik zaključan; isporučuje `mvp-flow-a` | podnesak šaltera je odštampan, odbačen ili obrisan posle 24h |

### `Ping`

```json
{
  "ping_id": "0193f2a4-7c1e-7d2b-9a51-3c0f4b2e8d11",
  "desk_id": "0193f2a4-6a00-7c55-8a10-1b2c3d4e5f60",
  "sent_at": "2026-11-28T20:15:03.512Z",
  "sender": {
    "user_id": "0193f2a4-6a10-7e01-9b22-0a1b2c3d4e5f",
    "name": "Radnik šaltera 1 (simulacija)"
  }
}
```

### `SubmissionReceived`

Nova stavka u listi šaltera. Isti oblik kao stavka liste iz `GET /api/submissions`:

```json
{
  "submission_id": "0193f2a5-2c10-7b4d-8e53-6f7081920314",
  "desk_id": "0193f2a4-6a00-7c55-8a10-1b2c3d4e5f60",
  "status": "received",
  "process": { "id": "0193f2a4-8a00-7c10-9e00-112233445566", "name": "Upis na master" },
  "received_at": "2026-11-29T09:02:41.118Z",
  "document_count": 2,
  "failed_document_count": 0
}
```

`status` je `received` (verifikacija prošla, dokumenti su napravljeni ili je pokušano) ili `rejected`
(verifikacija nije prošla; dokumenata nema). Vrednosti polja i spisak spornih polja WebApp učitava rutom
`GET /api/submissions/{id}`.

### `SubmissionRemoved`

```json
{
  "submission_id": "0193f2a5-2c10-7b4d-8e53-6f7081920314",
  "desk_id": "0193f2a4-6a00-7c55-8a10-1b2c3d4e5f60",
  "reason": "printed"
}
```

`reason` je `printed`, `dismissed` ili `expired`. WebApp uklanja stavku iz liste (važno kad je isti šalter
otvoren u dve kartice).

## REST rute vezane za kanal

| Metod | Ruta | Ko | Odgovor |
| --- | --- | --- | --- |
| `POST` | `/api/realtime/ping` | radnik | `200` sa telom ispod; signal stiže svim vezama tog šaltera |

```json
{
  "ping_id": "0193f2a4-7c1e-7d2b-9a51-3c0f4b2e8d11",
  "sent_at": "2026-11-28T20:15:03.512Z"
}
```

## Uklanja se iz koda

Raniji tok je imao hub `/hubs/terminal`, događaj `TerminalStatusChanged` i polje `terminal_connected` u odgovoru
na probni signal. Terminal više ne drži vezu sa serverom, pa se to uklanja (task u `bootstrap-architecture`).
Dok se ne ukloni, klijenti ih ne koriste.
