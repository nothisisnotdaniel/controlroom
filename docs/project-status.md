# Project status line

Each readable project on Backlogs has one status line (`div.project-status`, `status.js`) between its head and the
release card. It shows the last CI result the factory recorded for the project, and nothing about git.

## What it shows

- The CI text: `CI passed`, `CI failed`, `CI timed out`, `CI skipped` or `No CI recorded`. It is a link only when the
  server kept an `https://github.com/` URL; a failed or timed-out result has the class `ci-bad`.
- The local time of that job's last update, left out when it is unknown.
- Only `Status unavailable.` when the call failed.

It is fetched on every Backlogs show and, while Backlogs is shown, after a changed `jobs` or `backlog` fingerprint.

## `GET /api/status`

`{"projects":[{"name":"…","ci":{"status":"…","url":"…","sha":"…","time":"…"}}]}`, one entry per project in
`ProjectFinder` order, `no-store`; any query parameter gives `400 {"error":"invalid"}`. `ci` is `null` when no job of
the project has a valid result, and `url`, `sha` and `time` are each `null` when not usable. The endpoint reads only
the job records: it runs no git, no `gh` and no other program, and makes no network call.

## Why there is no comparison with `main`

Until #224 the line also counted the commits on `develop` that `main` lacks. It compared with this Mac's local `main`,
which the release flow never updates, so the count kept growing after releases (171 for RoomKit when 2 commits were
unreleased). The count that matters is in the release card below the line: `N commits on develop since <last release>`,
counted from the last release tag (`GET /api/releases`).

## Tests

`ProjectStatusEndpointTests` (the endpoint) and `StatusWebAppTests` (the texts and rules of `status.js`).
