# This week

The This week view and its endpoint, and the week counts that are readable without the token.
Moved word for word from the Layout part of `CLAUDE.md` (#237).
What the reader may read is under "What the reader may read" below.

- `WeekEndpoint` (#192, #202, `GET|HEAD /api/week`, `no-store`: RoomKit's `WeekPlanReader` wired as PlayRoom does it:
  `TryReadQuery` (`?week=<YYYYWW>`, the only query parameter, once, matching `^[0-9]{4}(0[1-9]|[1-4][0-9]|5[0-3])$`,
  else `400 invalid` before anything is read), `Reader(root, config)` (`FACTORY_PLANS_DIR`, `FACTORY_DEVELOP_DIR`,
  `WeekJobFiles`), `Today` (the injected `TimeProvider`'s local date), then `Answer(week, today, github.Snapshot())`,
  sent as `Results.Json(answer.Response)` or RoomKit's fixed error body with its status; the plans list, then the plan
  of the `current:true` week or the asked one (a week not in the list `404 no_plan`); `tests/.../WeekCases/` holds
  job.py's own output for the parity tests); `{weeks:[{week,from,to,current}], week, plan}` with `week`/`plan` `null`
  when no listed week is current; the plan holds only `week{from,to}`, `file`, `goals[{title,status,note}]`,
  `tasks[{text,owner,ref?,after?,status,waitsFor[],item?{title,mark}}]` and
  `releases[{project,version?,after?,lastTag,mergesSince,status}]`, every status from its fixed set and every ref
  `<Project>#<n>`; a missing plans folder, doubled week, broken plan, unreadable backlog or any exception gives `502
  week_failed`),
- `week.js` (#192: the This week view `main#week`, `#week` for the current week and `#week/<YYYYWW>` for another, both
  opened from the More menu's `This week` link; one `/api/week` call per show or week change, never on a timer or a
  RoomKit hook, older answers dropped by a request counter; a bar with `button.week-prev`, `select#week-pick` (every
  listed week, `<from> – <to>`, ` (current)` on the current one) and `button.week-next`, the arrows disabled at the
  ends, a choice pushes `#week/<YYYYWW>`; the picker is never replaced while it has focus; sections Goals (title,
  status chip, note), Tasks in groups You, Collaborator, Factory (not-done tasks first, done ones last and muted; a
  `<Project>#<n>` ref links `#story/<Project>/<n>`, `waits for` links) and Releases (project, `v<version>`, status
  chip, `N merges since <tag>` / `N merges, no release yet`), empty ones left out; `No plan covers today.`, `No weekly
  plans yet.`, `No plan for that week.` (404) or `This week is unavailable.`; fixed texts in `WeekTexts`; by hand
  after a change, `Browser/week-page.html` must show `PASS`),

## Week counts without the token

`GET|HEAD /week-counts.json` (#246, `TokenFreeWeekCounts`) is for an iPhone widget that must not hold the access token.
It is the one address with factory data that answers without the token; the exception and its limits are in
`docs/server-safety.md` and [decision 003](decisions/003-token-free-week-counts.md).

It reads the current week's plan with the same reader and rules as `/api/week` (`WeekEndpoint.Reader`), so both agree.
The query is never read, so other weeks can't be asked for. The answers, all `application/json` and `no-store`:

- **Counts:** `200` with exactly these fields, in this order: `from` and `to` (`YYYY-MM-DD`), then whole numbers:
  `total`, `done`, `running`, `open`, `blocked`, `waiting`, `missing` and `waitingForYou`. `total` is the sum of the six
  status counts; `waitingForYou` counts the waiting tasks whose owner is `you`. A plan without tasks has zeros. Tasks
  of a project without a `backlog.md` count as `missing`.
- **No plan covers today:** `200 {"error":"no_plan"}`. A counts answer never has `error`, so a widget can tell this from
  an empty week.
- **Any failure:** `502 {"error":"week_failed"}` (missing plans folder, broken plan, unreadable backlog, a GitHub
  backlog that is loading or failed). The `reason` that `/api/week` can add is left out. An exception nobody expected
  is such a failure too and logs one fixed line with its type name only, never its message.

`PlanCountsCache` keeps one result per app: counts and "no plan" for 5 minutes, a failure for 1 minute. So the counts
can be up to 5 minutes behind `/api/week`. A new local date, or a clock set back to before the result, reads again. One
read runs at a time, and callers that arrive meanwhile get its result.

## What the reader may read

Moved word for word from the Safety rules part of `CLAUDE.md` (#239).
"The factory's file above" is the `factory/` `backlog.md` named earlier in the same rule.

- This week (#192, #202, RoomKit's `WeekPlanReader`): `GET /api/week` starts no Python and no `job.py`; RoomKit's
  reader works the week out in process with job.py's rules (factory #102, #129; kept in step by `WeekCases`), and
  ControlRoom has no week code of its own beyond `WeekEndpoint` and the counting in `TokenFreeWeekCounts`, which reads
  through the same reader. It reads, never writes:
  the names in the plans folder (config key `FACTORY_PLANS_DIR`, never a request; default `<root>/plans`) and one
  plan file, which must be a regular file (not a link, no FIFO) of at most 1 MiB; `<root>/<P>/backlog.md` of each
  referenced project (a root folder with a `CLAUDE.md`) and the factory's `backlog.md` from
  `<develop dir>/factory/` (config key `FACTORY_DEVELOP_DIR`, default `<parent>/<root name>-factory-develop`) when
  that folder exists, else `<root>/factory/`, each a regular file (not a link, no FIFO) of at most 4 MiB
  (anything else there is an unreadable backlog); `<root>/factory/projects.json` (at most 64 KiB,
  not a link); and each `state.json` (at most 1 MiB, not a link) in the root's `factory/jobs` only (dot names and
  linked folders skipped; none is read through a linked `<root>/factory` or a linked `factory/jobs` (RoomKit 0.9.0,
  #236), so such a task has the status it has without a job;
  `WeekJobFiles(JobsFolderPath, JobReader.StateFileName)`). Every file is checked with
  `lstat` and read only through `SafeFileReader` (backlogs and job states through `ReadBytesAt`).
  Per release line it runs two read-only git calls with fixed arguments and no shell, in the project repo (the
  factory root for `factory`): `tag --list v* --sort=-version:refname`, then
  `rev-list --count --merges --first-parent refs/tags/<tag>..refs/heads/develop` (or `refs/heads/develop` without a
  tag), the tag used only after it matches `^v[0-9A-Za-z._+-]{0,100}$`; no fetch, `gh` or network. The week in the
  query is used only after it is in the list. Every failure (missing plans folder, doubled week, broken plan,
  unreadable backlog) gives the fixed `502 {"error":"week_failed"}`; no path, exception or git output is sent or
  logged. A project with a `"backlog": "github"` row (the factory too, by its `factory` row, #211; without it the
  factory's file above is read) is read from RoomKit's watcher memory (one
  `GithubBacklogReader.Snapshot()` per request, never job.py); when it is loading or failed and nothing else fails, the
  answer is `502 {"error":"week_failed","reason":"loading"}` or `…"reason":"github_failed"}` (failed wins; see
  `docs/backlog.md`). By choice, unlike job.py: jobs only in the records clone are not read, refs and prerequisites take
  ASCII digits only, a last tag outside that pattern gives `missing`, a linked, non-regular or over-cap file is never
  followed, and a project folder or `CLAUDE.md` that is a link is no project (its refs and release `missing`).
