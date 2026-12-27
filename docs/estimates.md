# Estimates on backlog items

Each open (`[ ]`) and proposed (`[?]`) numbered item shows how long the factory will likely take and how many tokens it
will use, worked out from the factory's past jobs (#1030).

## Where the numbers come from

- RoomKit works them out (its `docs/roomkit.md`, "Estimates") and sends them as `estimate` on each entry of
  `GET /api/backlogs`. It is off by default; `ControlRoomApp.Module()` turns it on with
  `EstimateStateFile = JobReader.StateFileName`, and both start paths (`Program.cs`, `ServerApp.cs`) use that one module.
  ControlRoom has no estimate code of its own in C#.
- The server never runs job.py for the estimate, starts no other process and writes no file.
- Files read: every job's `state.json` in `<root>/factory/jobs`, and in the records clone when `factory/records.json`
  names one (`FACTORY_RECORDS_DIR`, else `<root>-factory-records`), plus the stories for the categories. The result is
  kept until one of those files changes.
- A job counts when its stage is `done`, its decision `APPROVE`, it is not a spike and its `started` and `ended` stamps
  are valid and in order. `[h]`, `[x]` and unnumbered lines, and every line while no job counts, have `null`.
- A linked `factory/jobs`, a linked job folder and a linked `state.json` are never followed.
- **Known limit:** RoomKit 0.8.0 checks only the last part of the jobs path, so a linked `<root>/factory` folder is
  followed and its jobs are counted, while the app's own `JobReader` refuses it. Making that link needs write access to
  the user's own root, and only numbers and a group name reach the page.
- Tests: `ServerFactory` points `FACTORY_RECORDS_DIR` at a missing folder, so no test reads the real clone.

## What is shown

- **Backlog row:** its own muted line under the title, from the medians: `~35 min · ~6M tokens · 12 jobs`. A visually
  hidden `Estimate: ` comes before it, so a screen reader says what the numbers are.
- **Story page:** a line under the header chips with the 25th to 75th percentile and the jobs it is based on:
  `Estimate: 25 to 50 min · 4M to 8M tokens · from 12 similar jobs in this project`. Ends that read the same show one
  number. `placeStoryEstimate` puts it after the last header part there is (title, category, severity, status,
  position), so a new header chip must be added to its list.
- The group texts (`EstimateGroups` in `app.js`), with `job` for one:

  | `group` | Text |
  |---------|------|
  | `project+category` | `similar jobs in this project` |
  | `category` | `similar jobs` |
  | `all` | `jobs` |

  `all` means all counted jobs, so the story line ends `from 1 job` or `from 5 jobs`.

- Minutes: seconds / 60, rounded, at least 1, always in `min` (`~300 min`).
- Tokens: from 999,500 up in `M` with one decimal and no `.0` (`6M`, `17.4M`); below that in whole `k`, at least `1k`.
- `tokens` is `null` when no past job recorded any: both lines leave out only the token part.
- **Malformed** (`readEstimate` gives `null`, and neither line is shown): not an object; a `group` outside the table;
  `jobs` not a whole number of 1 or more; `runtime`, or a `tokens` that is not `null`, without whole numbers
  `0 <= p25 <= median <= p75`. Every text is fixed and set with `textContent`; no server text is shown.

## When it refreshes

- The estimates are part of `planSignature`, so a live refresh replaces a section when only its estimates changed.
- RoomKit's own lookup of a story's line drops the estimate, so `fetchBacklogs` keeps the estimates of every answer
  (`keptEstimates`; an older answer never replaces a newer one). The story page draws its line from there at once, then
  each story load, retry of a waiting page and live refresh reads `/api/backlogs` again (`updateStoryEstimate`) and
  sets, replaces or removes the line. If that request fails, the line stays and the next live check tries again.
- A job that finishes without a backlog change shows in the numbers at the next load.

`tests/ControlRoom.Server.Tests/Browser/estimate.html` checks the rendered texts in a browser: open it by hand after a
change to these functions; `#result` must show `PASS`.

## Safety rule

Moved word for word from the Safety rules part of `CLAUDE.md` (#239).

- Estimates (#1030, `docs/estimates.md`): the server never runs job.py for the estimate; RoomKit works it out from
  the jobs' `state.json` files, in the records clone too, `factory/records.json` and the story files.
