# Push and the app badge

Web Push: the server units, the Notifications section and the app icon's badge.
Moved word for word from the Layout part of `CLAUDE.md` (#237).
`PrivateFolder` and `UnixOwner` are in `docs/server-units.md`.

## App badge

- App badge (#476): in `app.js`, directly after the first `jobCounts` hook a second one sets the app icon's badge to
  the blocked (`needs-human`) count over every project (`appBadgeCount`: RoomKit's `countJobs`, the same count as
  `#blocked-count`, capped at 999, `null` while unknown, then nothing is set) through RoomKit's `setRoomKitBadge`
  (`push.js`), which clears it at 0; no app file calls the Badging API itself. iOS shows the badge only for the Home
  Screen web app with notification permission. While the app is closed, every server push carries `badge` = the
  blocked count (#185, RoomKit 0.8.0's `FactoryModule` default source: jobs in `BlockedStages`, the in-app rule, read
  fresh at each push, capped at 999, 0 when none is blocked; test and update pushes too), and the service worker sets
  it; ControlRoom registers no badge source of its own (no `IPushBadgeSource`, no `SetPushBadge`).

## Server

- `PushCrypto` (RFC 8291 `aes128gcm`, RFC 8292 VAPID ES256 JWT, P-256 point check, `Base64Url`),
- `PushStore` (`push-keys.json`/`push.json` next to the token file; `PushSubscriptionRules`: endpoint host allowlist
  and key checks),
- `PushSender` (`PushPayload` with the fixed reason table, `PushTransport` (the injectable `HttpMessageHandler`), one
  POST per subscription, `404`/`410` removes it),
- `PushWatcher` (hosted service, `Scan()` every 30 s on `TimeProvider` over every `IPushSource` (a throwing one logs
  only a fixed text) plus the updater result; first scan is the baseline),
- `PushEndpoint` (`GET /api/push`, `POST /api/push/subscribe|unsubscribe|settings|test`),
- `PushTestLimiter` (one test send per 10 s),

## `push.js`

- `push.js` (Notifications section on the board: state texts, Turn on (permission only from the tap), done and update
  switches, Send test, Turn off),
