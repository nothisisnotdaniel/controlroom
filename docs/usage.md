# Plan usage card (#26)

The Jobs board shows a `Plan usage` card above the board bar with the last 5-hour and weekly plan usage that a
Claude Code run reported, each with its reset time, and how old that report is. ControlRoom asks nobody for it: it
reads the report PRWatch already saves.

## Source

- One file: PRWatch's `status.json`. Its path comes from the config key `PRWATCH_STATUS_FILE` (command line
  `--PRWATCH_STATUS_FILE=<path>` or the environment), never from a request. Without it the path is
  `<LocalApplicationData>/PRWatch/status.json` (`~/Library/Application Support/PRWatch/status.json` on macOS,
  `~/.local/share/PRWatch/status.json` on Linux, `%LOCALAPPDATA%\PRWatch\status.json` on Windows), where PRWatch
  writes it.
- `PlanUsageReader` checks the path with RoomKit's `NoFollowStat` first: no directory entry means no data; a link
  (also a dangling one), a FIFO, a folder or anything else that is not a regular file is refused and never opened.
  A regular file is read with `SafeFileReader.ReadBytes` (no-follow open, at most 16 MiB); anything over the cap or
  broken JSON, or a root that is not a JSON object, is refused.
- Only `planUsage.fiveHour`, `planUsage.sevenDay` and `planUsage.at` are looked at. No other key of the file (the
  login, runs, pull requests, errors) is read into the answer.
- No process, no `claude` call, no network call and no credential read: the report is only as fresh as the last
  Claude Code run that PRWatch saw, so the card says how old it is.

## `GET|HEAD /api/usage`

Token-gated like every `/api/` route, `Cache-Control: no-store`. Any query parameter gives `400 {"error":"invalid"}`
before anything is read.

- `200 {"usage":{"fiveHour":{"percent":7,"resetsAt":"2026-12-25T02:00:00Z"},"sevenDay":{...},"at":"2026-12-24T21:45:12Z","ageSeconds":887}}`
- `200 {"usage":null}`: no file, `planUsage` missing, `null` or not an object, or no valid `at`.
- `502 {"error":"usage_failed"}`: the file was refused or could not be read or parsed. The log line names no path.

Fields:

- `percent`: `utilization` (a JSON number, 0 to 1) clamped to 0..1, times 100, rounded half away from zero.
  A window whose `utilization` is missing, not a number or not finite is `null`.
- `resetsAt`: the window's `resetsAt` when it is a UTC time `yyyy-MM-ddTHH:mm:ss[.fffffff]Z`, written without
  fractions of a second; anything else is `null`.
- `at`: the report time in the same form; an `at` that is not such a time means no data.
- `ageSeconds`: whole seconds from the raw `at` to the server's clock (`TimeProvider`), `0` for a report from the
  future.

## The card (`wwwroot/usage.js`)

`section#usage-card` in `main#board`, hidden until the first answer. All texts are fixed in `UsageTexts` and set with
`textContent`, never server text as markup:

- heading `Plan usage`
- `5-hour: P% used · resets <local time>` and `Weekly: P% used · resets <local time>` (the reset part left out when
  `resetsAt` is `null`; a `null` window reads `5-hour: no data`)
- `As of <age> ago` (for example `As of 15 min ago`) in the muted colour, the age from `formatDuration` in
  `board.js`
- `No usage data yet` for `{"usage":null}`
- `Usage unavailable.` in the error colour for a 502, any other status or a network error

## Refresh

One `/api/usage` call on every Jobs board show (`route()` in `app.js` calls `showUsage()`), and, while the board is
shown, on RoomKit's `liveChecked` hook when at least 60 s have passed since the last call. Never on a timer, never
while the token view is shown, and an older answer that arrives after a newer request is dropped (request counter).

## Styles

`room.css`: `.usage-card`, `.usage-title`, `.usage-line`, `.usage-none`, `.usage-age`, `.usage-failed`, using the
RoomKit variables `--line`, `--card`, `--fg`, `--muted` and `--error`.

## Tests

`UsageApiTests` (the endpoint, every no-data and refused case, the planted secrets, the source checks),
`UsageWebAppTests` (markup, script order, texts and rules of `usage.js`) and the hand fixture
`tests/ControlRoom.Server.Tests/Browser/usage-card.html`. `ServerFactory.PrwatchStatusFile` points a test's server
at its own file; the default is a missing file under the test root.

## Safety rule

Moved word for word from the Safety rules part of `CLAUDE.md` (#239).

- Plan usage (#26, `PlanUsageReader`, `docs/usage.md`): `GET /api/usage` reads one file, PRWatch's `status.json`
  (config key `PRWATCH_STATUS_FILE`, never a request), as a regular file (no link, no FIFO) of at most 16 MiB, and
  answers only the `planUsage` fields; it starts no process, no `claude` call and no network call, and reads no
  credential.
