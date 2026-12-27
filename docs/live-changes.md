# Live changes (`GET /api/changes`)

The web app's live.js (RoomKit) polls `GET /api/changes` and fetches the board, a backlog section or the open story
again only when a fingerprint in the answer changes. ControlRoom's `ChangesEndpoint` serves it.

## The answer

`{"jobs":"<hex>","projects":{"<name>":{"backlog":"<hex>","stories":"<hex>","claims":"<hex>"},…}}`, with
`Cache-Control: no-store`. Every value is a lower-case 64-hex SHA-256; no file content or claim text is ever sent.

- `jobs`, and per project `backlog` and `stories`: RoomKit's `ChangeFingerprint.Build(root, worktree, claims)`, over file
  metadata only (`lstat`, never a file opened or a symlink followed). A GitHub project's `backlog` follows RoomKit's
  GitHub backlog memory instead of `backlog.md` (`docs/backlog.md`).
- per project `claims`: `ChangeFingerprint.Claims` over the project's claim state in `ClaimWatcher` (memory only).
- The projects come in `ProjectFinder` order, then one `factory` entry last (`FactoryBacklog.Name`, as in
  `/api/backlogs`).

## The claims-only `factory` entry (#908)

RoomKit's `Build` has no `factory` entry, so live.js never saw other machines' claims on factory items change. The
endpoint therefore returns RoomKit's jobs print and project entries unchanged and in the same order, followed by
`factory`:

- `claims`: `ChangeFingerprint.Claims(claims.State("factory"))`, the factory's claim state that `ClaimWatcher` reads from
  the root's origin on its scans. A request makes no git, gh, job.py or network call; the print changes only after a
  scan sees a claim appear or go. With no git repo or no origin in the root it equals
  `ChangeFingerprint.Claims(ClaimState.None)`.
- `backlog` and `stories`: fixed constants, `ChangesEndpoint.FactoryBacklogPrint` (SHA-256 of
  `"factory\0backlog\0claims-only"`) and `ChangesEndpoint.FactoryStoriesPrint` (SHA-256 of
  `"factory\0stories\0claims-only"`). They never change, so the entry keeps the response shape but a factory backlog
  edit does not trigger live.js's backlog path: the counts, health and status refreshes do not follow the factory
  backlog, and a factory backlog edit still shows only after a reload, as before.

live.js already refetches the section of a name whose `claims` print changes (`staleBacklogs`, `refreshBacklogs`,
skipping a section with focus or an open form), so the factory section's claim badges now refresh in place. No web
file changed. After an update to this version, the first poll sees the project list grow by one, which triggers one
extra refetch of the counts, health and status views, once.

## Units and script

- `ChangeFingerprint` (SHA-256 fingerprints from `lstat` metadata only: `jobs` over each `state.json` and `human.json`
  of `JobReader.ListFolders`, per project `backlog` over `backlog.md` and `stories` over `backlog/*.md`, each also
  over the worktree's copies when its folder exists; a symlink adds only a `link` marker, a missing path `missing`;
  `NoFollowStat`: `lstat`, `O_NOFOLLOW` folder listing and `fstatat` via P/Invoke, never a file opened or a target
  followed),
- `ChangesEndpoint` (`GET /api/changes`: `{"jobs":…,"projects":{"<name>":{"backlog":…,"stories":…,"claims":…}}}`,
  `no-store`; `claims` hashes the project's claim state, the checked time only while stale; plus a claims-only
  `factory` entry last (`docs/live-changes.md`)),
- `live.js` (the one `setInterval`: asks `/api/changes` every 5 s while visible, no token view and nothing pending,
  and at once on becoming visible; refetches only the board, the changed backlog sections (kept while a form is open
  or focus is inside) and the open story (in place, never while Edit story or Add note is open); a failed check shows
  the fixed `Connection lost. Reconnecting…` notice under the header, or in the `board-status` line on the board;
  script order `room.js`, `token.js`, `board.js`, `act.js`, `push.js`, `edit.js`, `counts.js`, `search.js`,
  `capture.js`, `history.js`, `doctor.js`, `status.js`, `releases.js`, `week.js`, `usage.js`, `live.js`, `app.js`; a
  changed `claims` fingerprint refetches that backlog section; a changed `backlog` fingerprint (or a recovered
  connection) refetches the Backlogs counts; a changed `jobs` fingerprint (or a recovered connection) sets
  `jobCountsStale` and refetches the Jobs tab counts on every view (`refreshStaleJobCounts`, retried after a failure;
  skipped when `pollBoard` succeeded in the same check); a changed `backlog` or `stories` fingerprint re-runs the
  current search; a changed `jobs` fingerprint refetches the history while it is shown; a changed `jobs`, `backlog` or
  `stories` fingerprint refetches the health view while it is shown; a changed `jobs` or `backlog` fingerprint
  refetches the status lines and the release blocks while Backlogs is shown),
