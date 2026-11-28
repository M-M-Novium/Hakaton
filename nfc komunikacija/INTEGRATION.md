# Integration guide

## Reuse in an Android application

Copy `android/app/src/main/java/com/example/nfcbridge/protocol/` as a unit. Both roles must use the same `ApduProtocol`, `ApduCodec`, and `Transfer` definitions. For Gateway Mode, reuse `GatewayCoordinator`, `GatewayRepository`, `GatewayWebSocketClient`, and `NfcReaderTransport`. For Client Mode, reuse `NfcHceService`, `HceProtocolHandler`, and `ClientRepository`. Change package names consistently if integrating into another app.

The Android manifest needs `android.permission.NFC`, `android.permission.INTERNET` for the Gateway role, optional `android.hardware.nfc` and `android.hardware.nfc.hce` feature declarations, and an exported `HostApduService` protected by `android.permission.BIND_NFC_SERVICE`. Include `res/xml/apduservice.xml` with AID `F0010203040506`, category `other`, and `requireDeviceUnlock=true`. The Gateway role calls `enableReaderMode()` with `FLAG_READER_NFC_A | FLAG_READER_SKIP_NDEF_CHECK` while its Activity is resumed, and `disableReaderMode()` on pause. The Client role must set the mode to `CLIENT`; the HCE service refuses commands otherwise. Verify HCE support with `PackageManager.FEATURE_NFC_HOST_CARD_EMULATION` and NFC enabled state before use.

The Gradle dependencies are Android Gradle Plugin 8.7.3, Kotlin plugin 2.2.21, and `com.squareup.okhttp3:okhttp:4.12.0`. The module uses SDK 34, minimum SDK 24, and Java/JVM target 17. Debug builds allow cleartext `ws://`; release builds disable cleartext. A production host should use `wss://` and its own security policy.

Replace `MainActivity` with your product UI. It only displays state and performs demo mock edits. The transport APIs are independent of it:

```kotlin
// Phone A: create once while the gateway screen is active.
val gateway = GatewayCoordinator(context) { /* refresh state UI */ }
gateway.connect("ws://192.168.1.105:8080")
// In NfcAdapter.ReaderCallback: gateway.onTag(tag)
// On mode exit: gateway.close()

// Phone B: after the HCE service has stored a request.
val store = ClientRepository(context)
val request = store.get() // requestId and exact received JSON text
if (request != null) {
    onRequestReceived(request.requestId, request.requestText)
    // After user confirmation; pass a valid JSON object, max 65,536 UTF-8 bytes.
    store.prepareResponse(request.requestId, modifiedPayloadJson)
}
```

Do not derive the request ID from editable JSON. Preserve `ClientRecord.requestId`. The editor or product logic is responsible for valid JSON object output. `HceProtocolHandler` calls a JSON validation callback at COMMIT so no partial data becomes visible. The response is unavailable until `prepareResponse` runs.

## Reuse on the laptop

`server/src/websocket-server.js` attaches to a Node HTTP server and exposes the `RequestManager`. `server/src/protocol.js` defines envelope/size validation. An existing backend can call `attachWebSocket(httpServer)` and send `REQUEST` envelopes to its connected gateway; the demo browser in `server/public/` can be removed. `server/src/gateway.js` offers a small promise wrapper for an integration that supplies a `send` callback and calls `acceptResponse()` upon a correlated response:

```javascript
const gateway = new Gateway(message => gatewaySocket.send(JSON.stringify(message)));
const { requestId, promise } = gateway.sendRequest({ documentId: 'DOC-001', fields: { firstName: null } });
// In the backend WebSocket response handler: gateway.acceptResponse(message);
const completedPayload = await promise;
```

The current demo server uses its `RequestManager` directly to enforce one active request and route to the original browser. If you use the promise wrapper in a different backend, provide your own persistence, timeout, cancellation, and gateway registration. Requests use UUID IDs; the payload is any JSON object, not document specific. Full schema and byte format are in [PROTOCOL.md](PROTOCOL.md).

Before production use, add TLS, mutual/device authentication, authenticated encryption for NFC payloads, replay protection, authorization, durable server state, data retention rules, and safe personal information handling. SHA-256 alone only detects accidental corruption.
