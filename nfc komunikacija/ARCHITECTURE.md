# Architecture

```mermaid
flowchart LR
  Web[Browser UI] <-->|WebSocket| Server[Node HTTP + ws\nRequestManager]
  Server <-->|Wi-Fi WebSocket| A[Phone A\nGatewayCoordinator]
  A --> Reader[NfcReaderTransport\nIsoDep]
  Reader <-->|physical NFC APDUs| HCE[Phone B\nHostApduService]
  HCE --> Handler[HceProtocolHandler]
  Handler --> Store[ClientRepository\napp private file]
```

The server serves static UI and WebSocket traffic on port 8080, bound to `0.0.0.0`. It validates roles and request IDs, holds one active request in memory, and correlates responses. The browser sends its original validated JSON editor text as `payloadText`. Phone A is a transparent bridge: it converts that text to UTF-8 bytes, moves those bytes through ISO-DEP, and forwards the response text. It does not inspect document fields. Phone B receives and validates a complete JSON object, exposes it for manual editing, then prepares a response only after a button press.

## Components

| Component | Responsibility |
|---|---|
| `server/src/websocket-server.js` | Client role registration, routing, ping/pong, status, ACK, duplicate detection. |
| `server/src/request-manager.js` | Single active request state and correlation. |
| `server/src/protocol.js` | WebSocket envelope and size validation. |
| `GatewayWebSocketClient` | OkHttp socket, bounded exponential reconnect (up to 10 attempts, delay capped at 30s). |
| `GatewayCoordinator` | Queue, persistence, NFC worker serialization, status events, forwarding. |
| `NfcReaderTransport` | Reader initiated SELECT and custom APDUs, ISO-DEP I/O. |
| `ApduProtocol`, `ApduCodec`, `Transfer.kt` | Shared Android protocol constants, codec, fragments, SHA-256. No Activity dependency. |
| `NfcHceService`, `HceProtocolHandler` | HCE endpoint and APDU state machine. |
| `ClientRepository`, `GatewayRepository` | App private request/response storage. |
| `MainActivity` | Two mode demo interface; mock editing lives here, outside transport. |

## Lifecycle

```mermaid
sequenceDiagram
  participant W as Browser
  participant S as Server
  participant A as Phone A
  participant B as Phone B HCE
  W->>S: REQUEST(payload, requestId)
  S->>A: REQUEST(payloadText, requestId)
  A->>A: Persist queue
  A-->>S: REQUEST_ACCEPTED
  Note over A,B: First physical contact
  A->>B: SELECT, GET_STATUS, BEGIN, WRITE × N, COMMIT
  B->>B: Verify SHA-256 + JSON, persist request
  B-->>A: 9000
  A-->>S: REQUEST_DELIVERED
  B->>B: User edits, presses Prepare Response
  Note over A,B: Second physical contact
  A->>B: SELECT, GET_STATUS, GET_RESPONSE_INFO, READ × M
  A->>A: Verify SHA-256 + JSON, persist response
  A->>B: ACK_RESPONSE
  A-->>S: RESPONSE(payloadText, requestId)
  S-->>A: RESPONSE_RECEIVED
  S-->>W: RESPONSE(payload, requestId)
```

Phone A's persisted states are `WAITING_FOR_FIRST_TAP`, `WAITING_FOR_SECOND_TAP`, `FORWARDING_RESPONSE`, `COMPLETED`, and `CANCELLED`. Temporary transfer progress is logged, not persisted: interrupted transfers restart from BEGIN. Phone B's persistent states are no request, request stored, and response ready. `onDeactivated()` clears only the volatile APDU session. The request and response files survive normal NFC disconnection and Activity recreation. Both repositories use app private files and temporary-file rename writes.

The reader is enabled only while Gateway Mode Activity is resumed; it is disabled in `onPause()` and when changing role. The HCE service checks the persisted mode on every APDU and returns `6985` outside Client Mode. `HostApduService` responds only to reader initiated commands. Phone B has no WebSocket client.

## Design limits

The server's active request is in memory, so restart loses correlation. Phone A and B persist one active request each; Phone B must be reset if it still holds a different request ID. The app does not provide HCE partial fragment resume, background Reader Mode, multi request concurrency, production authentication, or performance guarantees. The mock APDU unit test exercises the handler and shared codec but does not prove device specific RF behavior.
