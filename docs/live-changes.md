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
