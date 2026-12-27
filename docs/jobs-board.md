# Jobs board

How jobs are read and shown on the Jobs board; `board.js` also draws the job page, the version line and the update
settings.
Moved word for word from the Layout part of `CLAUDE.md` (#237).

## Server

- `JobReader` (`factory/jobs/<id>/state.json` to a typed `JobSummary`; `request` is the `human.json` action, filled
  only for `needs-human`; `tokens` is `null` when no agent gives a valid count; `Updated`, `CiUrl` and `CiSha` (never
  in JSON); `Updated` only from an exact `YYYY-MM-DDTHH:MM:SSZ` `updated`; `started`/`ended` sent only in that form,
  else `null`; `Agents` (never in its JSON) one `JobAgent{name, tokens, seconds}` per object in `tokens`, file order,
  `seconds` only a non-negative integer, else `null`),
- `BoardEndpoint` (`GET /api/board`: jobs and `[h]` tasks),

## `board.js`

- `board.js` (jobs board and job page: the board shows jobs only, never `[h]` tasks (the Tasks tab lists them):
  `needs-human` jobs go in a `section.stuck` `Stuck (n)` before the stages, left out when there are none, each card
  with a `Needs you` chip (`chip-human`); job page (a read-only state section between the facts and the record tabs:
  stage and round, review rows per round with visible values, decision chip, CI and note; a board card of a
  `needs-human` job with a request shows `Approve sent` or `Rework sent`; #136: every card and the job page have a
  times line (`card-times`/`job-times`: `Started <t> · running <d>` in `spike|spec|build|review|approve`, else
  `Started <t> · ended <t> · took <d>`, a missing part left out, no line without times; local time zone,
  `formatDuration` `< 1 min`/`N min`/`H h M min`; running spans carry `data-running-since` and `updateRunningTimes`,
  called by `live.js` after each check, recomputes them) and the job page an `Agents` list (name, tokens, time only
  when `seconds` is known)), `pollBoard` fetched by `live.js`; `fetchBoard` holds the one `/api/board` request (text,
  throws on error), used by `pollBoard` and `loadJobCounts`; `pollBoard` sets the Jobs tab counts from every answer it
  reads (`setJobCounts`) and makes them unknown when it fails; a live refresh of the job page is held back while
  `act.js` says the decision section is in use; the `ControlRoom <version>` line at the foot of Jobs and the update
  banner under its heading, each asked once per page load; under the version line the "Install updates automatically"
  switch, the `Update channel` select and the `Check for updates` interval select (`renderUpdateInterval`, the five
  fixed `Every …` options, only where the channel select shows; a change POSTs only `updateInterval` and on any error
  puts the saved value back with the fixed `intervalFailed` text; between that label and its note one muted
  `p.update-last-check` (`textContent`) with `Last checked <local date and time>` (`formatTime(date, false)`) from
  `lastCheck` when it is a RoomKit UTC time (`LastCheckPattern`), else `Not checked yet`, as of the page load)),
