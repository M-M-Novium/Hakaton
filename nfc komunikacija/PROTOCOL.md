# NFC JSON Gateway protocol, version 1

All application payloads are JSON objects encoded as UTF-8. Transport metadata is outside the payload. The laptop creates a UUID v4 request ID; Phone A carries it unchanged; Phone B stores it separately from the editable JSON. The configured maximum is **65,536 UTF-8 payload bytes** in either direction. This limit is a software bound, not a measured physical NFC performance claim.

## WebSocket (same port as HTTP)

Messages are JSON objects with `protocolVersion: 1` and `type`. `requestId` is a UUID where applicable. The browser sends `HELLO {role:"WEB_CLIENT"}` and Phone A sends `HELLO {role:"GATEWAY",deviceId}` before other messages. The server replies with `HELLO {role:"SERVER"}` and `STATUS` including `gatewayConnected`, `gatewayId`, `state`, and current `requestId`.

| Type | Sender → receiver | Meaning |
|---|---|---|
| HELLO | client ↔ server | Register role and protocol version. |
| REQUEST | browser → server → gateway | Browser supplies validated `payloadText` containing the exact editor text. API clients may supply a `payload` object; server then serializes it compactly. |
| REQUEST_ACCEPTED | server/gateway → browser | Accepted into server/gateway queue; NFC delivery has **not** happened. |
| REQUEST_DELIVERED | gateway → server → browser | Phone B committed all chunks and validated SHA-256. |
| RESPONSE | gateway → server → browser | Gateway supplies `payloadText`; server parses and validates it, then sends `payload` object plus actual NFC `payloadBytes` to browser. |
| RESPONSE_RECEIVED | server → gateway | Server accepted and correlated the response; `duplicate` tells whether it was already completed. |
| STATUS | any | Query, progress event, connection state, or `action:"CANCEL"`. |
| ERROR | any | `code` and optional `detail`; no silent drop. |
| PING/PONG | client ↔ server | Application messages; server also sends WebSocket control ping every 15 seconds and OkHttp sends control ping. |

The server holds one active request at a time. A new request while one is queued or delivered returns `REQUEST_ALREADY_ACTIVE`. A duplicate completed response is acknowledged with `duplicate:true` and is not delivered twice. Browser owner routing uses the originating WebSocket; if that browser disconnects, a later browser can recover the completed response via `STATUS`. Server state is in memory and is lost on server restart.

`payloadText` is deliberately a string on the browser–server–gateway link. The server validates it as a JSON object and enforces the size limit without changing its text. Phone A does not parse application fields and sends the exact UTF-8 bytes of this string over NFC. Phone B parses only after a complete checksum verified transfer. Phone B edits and reserializes its response; that is the intentional payload change.

## APDU byte order and commands

AID: `F0010203040506`, Android HCE category `other`. The reader sends ISO 7816 SELECT: `00 A4 04 00 07 F0 01 02 03 04 05 06 00`. Success returns version byte `01 90 00`.

Every custom command is a short APDU: `CLA=80 | INS | P1=00 | P2=00 | Lc (one unsigned byte) | Lc data bytes`. There is no Le on custom commands. Empty data uses `Lc=00`. All integer fields are unsigned big endian. Every response is `response-data | SW1 | SW2`; success ends in `90 00`. Commands with a wrong class, parameters, or length are rejected. No extended APDUs are needed.

| INS | Command | Data | Successful response data |
|---|---|---|---|
| `10` | GET_CAPABILITIES | empty | version U8, maxChunk U16, maxPayload U32 (7 bytes) |
| `11` | GET_STATUS | empty | state U8 (`0` idle, `1` request stored, `2` response ready), requestId UUID (zero if idle) |
| `20` | BEGIN_REQUEST | 73 byte metadata | empty |
| `21` | WRITE_CHUNK | transferId UUID, index U16, length U16, chunk bytes | empty |
| `22` | COMMIT_REQUEST | transferId UUID | empty |
| `30` | GET_RESPONSE_INFO | empty | 73 byte metadata |
| `31` | READ_CHUNK | transferId UUID, index U16 | raw chunk bytes (up to 200) |
| `32` | ACK_RESPONSE | requestId UUID, transferId UUID | empty; Phone B clears committed record |
| `40` | ABORT_TRANSFER | empty | empty; clears only incomplete in-memory transfer |

Metadata layout, exactly 73 bytes:

| Offset | Size | Field |
|---:|---:|---|
| 0 | 1 | protocolVersion = 1 |
| 1 | 16 | transferId, UUID binary (two big endian 64-bit halves) |
| 17 | 16 | requestId, same representation |
| 33 | 4 | totalPayloadBytes, U32, 1..65536 |
| 37 | 2 | chunkSize, U16, 1..200 |
| 39 | 2 | totalChunks, U16, exactly `ceil(totalPayloadBytes/chunkSize)` |
| 41 | 32 | SHA-256 of the complete UTF-8 payload bytes |

WRITE_CHUNK data has a 20 byte header followed by the fragment. Indexes start at zero. The reader chooses `min(200, peerMaxChunk, IsoDep.getMaxTransceiveLength()-25)`; it requires at least 226 bytes of transceive capacity for this implementation. Nonfinal chunks must equal `chunkSize`; the final chunk has the exact remainder. The receiver rejects missing, duplicate, out of order, wrong transfer ID, and wrong length fragments. It checks total length and SHA-256 before decoding UTF-8 and parsing JSON. READ_CHUNK responses contain only raw bytes; metadata from GET_RESPONSE_INFO supplies index and size context.

| SW | Meaning |
|---|---|
| `9000` | Success |
| `6700` | Malformed APDU length |
| `6A82` | Wrong AID/resource absent |
| `6A86` | Invalid parameters, metadata, fragment, or checksum |
| `6985` | Wrong state, no response, no selected application, or gateway role disabled |
| `6D00` | Unsupported INS |
| `6E00` | Unsupported CLA |
| `6F00` | Internal failure |

## Two contacts, retry, acknowledgment

At each contact Phone A SELECTs and checks capabilities and status. If Phone B is idle, Phone A sends BEGIN, sequential WRITE_CHUNK commands, then COMMIT. A successful COMMIT is the only request delivery acknowledgment. If contact is lost before COMMIT, a later BEGIN replaces the incomplete transfer and restarts at chunk 0. A committed request persists in Phone B app private storage through `onDeactivated()` and process recreation. An already committed matching request is not sent twice.

After the user explicitly prepares a response, Phone B reports state 2 on a later contact. Phone A reads metadata and all chunks, verifies SHA-256, parses JSON, and **durably writes the response to app private storage before sending ACK_RESPONSE** in the same NFC contact. If that ACK is lost, a later contact may return the response again; request ID correlation and server duplicate handling make this safe. Phone A retains the response until the server sends RESPONSE_RECEIVED, forwarding after WebSocket reconnection. Phone B never initiates APDUs or needs networking.

Example sequence: `SELECT → GET_CAPABILITIES → GET_STATUS(0) → BEGIN_REQUEST → WRITE_CHUNK × N → COMMIT_REQUEST`, separate phones, edit and prepare, then `SELECT → GET_CAPABILITIES → GET_STATUS(2) → GET_RESPONSE_INFO → READ_CHUNK × M → ACK_RESPONSE`.

SHA-256 detects accidental corruption; it is **not encryption, authentication, or protection against an active attacker**. Production needs TLS, device/user authentication, authenticated encryption, replay protection, authorization, and careful personal data handling.
