# Kanal uživo (SignalR): hubovi i događaji

Izvor istine za imena i oblik događaja koje server šalje WebApp-u službenika i NFC terminalu.
Oblik se menja prvo ovde, pa u kodu (`backend/src/TapNi.Api/Infrastructure/Realtime/`). Test
`ContractsTests` u `backend/tests` proverava da se imena događaja i ruta iz ovog dokumenta poklapaju sa kodom.

## Hubovi

| Hub | Ko se povezuje | Autentifikacija | Grupa (server je dodeljuje sam) |
| --- | --- | --- | --- |
| `/hubs/desk` | WebApp osoblja | JWT: zaglavlje `Authorization: Bearer <token>` ili parametar `access_token` (pregledač pri WebSocket rukovanju) | `desk:{deskId}` – šalter iz tokena službenika; admin ne ulazi u grupu šaltera |
| `/hubs/terminal` | NFC terminal, simulator | ključ šaltera: zaglavlje `X-Desk-Key` ili parametar `access_token` | `terminal:{deskId}` |

- Veza bez važećeg tokena odnosno sa nepoznatim ključem šaltera se odbija (HTTP 401 pri `negotiate`).
- Klijenti ne pozivaju metode na hubu; samo primaju događaje. Klijent treba da se sam ponovo poveže posle prekida
  (`withAutomaticReconnect`).
- Server pamti povezane terminale u memoriji (jedna instanca API-ja); posle restarta API-ja terminal se ponovo povezuje.

## Serijalizacija

SignalR JSON protokol. Imena polja su u `snake_case` obliku, vremena su ISO 8601 u UTC-u, identifikatori su UUID.
**Nijedan događaj ne nosi vrednosti polja korisnika** (lične podatke); najviše identifikatore i stanje.

## Događaji

| Događaj | Hub | Kada |
| --- | --- | --- |
| `Ping` | desk, terminal | službenik pošalje probni signal svom šalteru (`POST /api/realtime/ping`) |
| `TerminalStatusChanged` | desk | terminal šaltera se poveže ili mu veza pukne; i odmah po povezivanju WebApp-a, sa trenutnim stanjem |

### `Ping`

Stiže u WebApp službenika tog šaltera i na terminal tog šaltera, nikad drugom šalteru.

```json
{
  "ping_id": "0193f2a4-7c1e-7d2b-9a51-3c0f4b2e8d11",
  "desk_id": "0193f2a4-6a00-7c55-8a10-1b2c3d4e5f60",
  "sent_at": "2026-11-28T20:15:03.512Z",
  "sender": {
    "user_id": "0193f2a4-6a10-7e01-9b22-0a1b2c3d4e5f",
    "name": "Službenik šaltera 1 (simulacija)"
  }
}
```

### `TerminalStatusChanged`

```json
{
  "desk_id": "0193f2a4-6a00-7c55-8a10-1b2c3d4e5f60",
  "connected": true,
  "changed_at": "2026-11-28T20:14:58.020Z"
}
```

`connected` je `true` dok je bar jedna veza terminala tog šaltera otvorena.

## REST rute vezane za kanal

| Metod | Ruta | Ko | Odgovor |
| --- | --- | --- | --- |
| `POST` | `/api/realtime/ping` | službenik | `200` sa telom ispod; signal ide kroz oba huba |

```json
{
  "ping_id": "0193f2a4-7c1e-7d2b-9a51-3c0f4b2e8d11",
  "sent_at": "2026-11-28T20:15:03.512Z",
  "terminal_connected": false
}
```

`terminal_connected: false` znači da signal nije imao kome da stigne na strani terminala; WebApp ga i tada prima.

## Sledeće promene

`mvp-flow-a` dodaje `SessionOpened` (terminal: ceo `session-info`), `SessionClosed` (terminal i WebApp) i
`SubmissionReceived` (WebApp), po istim pravilima: bez vrednosti polja.
