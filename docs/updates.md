# Version and updates

The server units behind the version, the update check and the update settings.
Moved word for word from the Layout part of `CLAUDE.md` (#237); the last section from its Stack part (#238).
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
