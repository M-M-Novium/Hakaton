# Bidirectional NFC JSON Communication Gateway — PoC

One Node.js server and one native Android app demonstrate a two-contact JSON round trip: laptop browser → WebSocket → Phone A (Reader Mode) → physical NFC ISO-DEP/APDUs → Phone B (HCE), then the user edits JSON on Phone B and the response returns by the reverse route. Phone B needs no network connection. The transport carries arbitrary JSON objects and has no PDF or document business logic.

## Architecture and stack

The laptop uses Node.js 22, vanilla HTML/CSS/JavaScript, and `ws` 8.23.1 on a single HTTP/WebSocket port (default 8080, bound to `0.0.0.0`). Android uses Kotlin 2.2.21, Android Gradle Plugin 8.7.3, Gradle 8.9, SDK 34 / min SDK 24, JDK 17+, and OkHttp 4.12.0. One APK offers Gateway/Reader and Client/HCE modes. A shared Android protocol module implements short APDUs, 200 byte fragments, SHA-256, 64 KiB payload limit, and UUID correlation.

```text
server/       HTTP/WebSocket service, browser UI, Node integration tests
android/      one Android app, protocol, reader, HCE, storage, unit tests
protocol/     WebSocket message schema
mock-data/    four deterministic example payloads
*.md          setup, architecture, protocol, integration documentation
```

## Quick start

```powershell
cd server
npm.cmd install
npm.cmd start
```

Open `http://localhost:8080`. On Phone A enter `ws://LAPTOP_IP:8080`; install the same APK on both phones. Full first-time installation and physical test steps are in [SETUP_AND_TESTING.md](SETUP_AND_TESTING.md) (Serbian Latin script).

```powershell
cd server
npm.cmd test
cd ..\android
.\gradlew.bat assembleDebug
.\gradlew.bat testDebugUnitTest
```

The debug APK is `android/app/build/outputs/apk/debug/app-debug.apk` **only after a successful Android build**. On this Windows workspace the directory contains Cyrillic characters; see the build note in the setup guide if Kotlin tooling rejects that path.

## Status and limits

The server and browser are implemented; the Android reader and HCE paths, persistence, mock editor, APDU test, and two-contact workflow are implemented. On 2026-11-28, `npm.cmd test` passed **2 server integration tests**, `testDebugUnitTest` passed **6 Android unit tests**, and `assembleDebug` generated the debug APK. The Android tests include one simulated two-contact APDU exchange through the real handler and codec, without RF. **No physical NFC acceptance criterion has been verified here.**

One active request is supported. The server stores correlation in memory; restart loses it. Phone A and B store their active records in app private files. NFC interrupted transfers restart from chunk zero. The client mock button is demonstration logic and can be removed. Use fictional data only. Local `ws://` and SHA-256 do not provide production authentication or confidentiality.

See [ARCHITECTURE.md](ARCHITECTURE.md), [PROTOCOL.md](PROTOCOL.md), and [INTEGRATION.md](INTEGRATION.md) for component, byte-level, and reuse details.
