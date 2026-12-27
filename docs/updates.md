# Version and updates

The server units behind the version, the update check and the update settings.
Moved word for word from the Layout part of `CLAUDE.md` (#237).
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
