# Version and updates

The server units behind the version, the update check and the update settings.
Moved word for word from the Layout part of `CLAUDE.md` (#237); the version command and
routes section from its Stack part (#238); the update files section from its Safety rules part (#239).
The page's side is `board.js` in `docs/jobs-board.md`.

- `AppVersion` (informational version without `+build`, else `dev`),
- `VersionCommand` (`version`),
- `VersionEndpoint` (`GET /api/version`),
- `UpdateCheck` (`SemVer` (2.0.0 precedence, no build metadata), `RunningVersion`, `UpdateTransport` (the injectable
  handler and timeout), `UpdateState` (latest release, in memory), `UpdateChecker` (hosted service, `Check()` at start
  and every 6 h on `TimeProvider`, the `update` push once per version)),
- `UpdateEndpoint` (`GET /api/update`, `POST /api/update/settings`),
- `UpdateSettingsStore` (`settings.json`),
- `UpdateResult` (`update-result.json` schema and `UpdateResultReader`),

## What the version command and the routes answer

`dotnet run --project src/ControlRoom.Server -- version` prints `ControlRoom <version>` (`dev` without `-p:Version`);
`GET /api/version` returns `{"version":"…"}`; `GET /api/update` returns `{current, available, latest, url,
command, autoUpdate, channel, updateInterval, lastCheck}` from the last update check (`dev` never checks), `settings.json` (`null` when refused)
and, since RoomKit 0.3.0, `lastCheck`: RoomKit's `last-check` stamp as UTC `YYYY-MM-DDTHH:MM:SSZ` (`null` when missing or refused).

## Update files

Moved word for word from the Safety rules part of `CLAUDE.md` (#239).
"The same folder, with the same rules" is the token file's folder and the rules for push files in `docs/push.md`.

- Update files live in the same folder, with the same rules (`PrivateFolder`): `settings.json` is exactly
  `{"autoUpdate":B}` (channel `stable`), `{"autoUpdate":B,"channel":"stable"}` or
  `{"autoUpdate":B,"channel":"develop"}` (each interval 30) or
  `{"autoUpdate":B,"channel":"stable|develop","updateInterval":N}` with `B` `true` or `false` and `N` 1-6 ASCII digits,
  `0` or no leading zero (a value not among the choices 30, 60, 120, 360, 720 minutes reads as 30) (one optional
  trailing line break; missing is off, `stable` and 30), written only by `POST /api/update/settings` as the four-key
  form plus a line break (body: one or more of `autoUpdate`, `channel` and `updateInterval` (an integer among the
  choices), a missing one keeps its value; a channel change starts one update check without waiting, an interval change
  none; a refused or invalid file gives `500 {"error":"settings_store"}` and is never overwritten). `update-result.json`
  is written only by `scripts/updater.sh`; the server reads it (no-follow, `0600`, owned by the user, at most 4 KiB,
  exact schema) and never writes or deletes it. `last-check` is written only by the updater (`scripts/updater.sh`,
  `updater.ps1`) (the updater's due-check stamp) and read only by RoomKit for `lastCheck` in `GET /api/update`;
  ControlRoom's own code never reads or writes it.
