# GitHub backlogs (#193)

A project whose row in the factory's `factory/projects.json` says `"backlog": "github"` (exactly) keeps its backlog
in a GitHub Project, not in its `backlog.md`. ControlRoom reads and changes it only through RoomKit (0.7.0 or later),
which runs the factory's `job.py`. A missing, unreadable or invalid `projects.json` counts every project as a file
backlog. File projects work as before and never run job.py.

## The factory's own backlog (#211)

The `factory` row counts too, with RoomKit 0.7.1 or later (RoomKit#35): when it says `"backlog": "github"`, RoomKit's
watcher also runs `backlog show --project=factory --stories`, and the factory's backlog is read from that memory
like a GitHub project's, as job.py's `local_items` does (`github_row("factory")`). Its develop worktree, the root's
`factory/backlog.md` and the `backlog` branch are then neither read nor written.

- **Backlogs:** the `factory` entry (still the last one) shows the GitHub items. While its read is loading or
  failed it shows the fixed `Loading the backlog…` or `Couldn't read this backlog from GitHub…` text of the table
  under Failure states and stays in the picker, like any GitHub project (`githubReasonText` in `app.js`). Its own
  `noWorktree`/`notDevelop` texts still apply to a factory without the row.
- **This week:** a `factory#<n>` ref takes the GitHub item's title and mark; a number only in the frozen
  `factory/backlog.md` is `missing`. A loading or failed factory read gives the same `502` reasons as a project's.

Without that row the factory keeps its file backlog: the week view and the Backlogs page read `factory/backlog.md`
from the develop worktree (else the root) exactly as before, and job.py is never run for the factory.

## Reading

- RoomKit's watcher runs `<root>/factory/tools/job.py backlog show --project=<P> --stories` for each GitHub project
  once at start and then every 30 s (job.py's `CACHE_AGE`), one at a time, with a 60 s limit, and keeps the last result in
  memory. `--stories` (RoomKit 0.6.0, RoomKit#27) adds each item's `story`: its GitHub issue text, or `null` when it
  has none. The text is untrusted; RoomKit cleans it (control characters dropped, capped) and keeps it in memory only.
  The interpreter is the config key `FACTORY_PYTHON` (default `python3`, `python` on Windows); the
  arguments are a fixed list, never a shell, and run in the factory root.
- Requests read only that memory: `/api/backlogs`, `/api/changes`, `/api/tasks`, `/api/inbox`, `/api/search` and
  `/api/doctor` (RoomKit), and ControlRoom's `/api/week`, `/api/board` and `/api/releases`. Each ControlRoom
  request takes one `GithubBacklogReader.Snapshot()` and reads every GitHub project from it, so one answer never
  mixes two reads. No request runs job.py, and a GitHub project's `backlog.md` and `backlog/` are never read.
- `/api/changes` changes for the project when its items, stop line, failure state or error change, so an open page
  reloads within one live check after the next read. A story text change alone keeps the backlog's `version` and
  changes only the project's `stories` fingerprint, so an open story of that project is fetched again and replaced
  in place (no `Loading…`), as a file story is.
- The environment: job.py runs with RoomKit's whole environment, because it needs `gh`'s login and `PATH`. So
  `FACTORY_PYTHON` and that environment are trusted operator input, like the factory root. No token is put in an
  argument. `gh` must be logged in on the Mac (`gh auth login`).

## What each view shows

- **Backlogs:** the items, the stop line and each item's category from `backlog show`. Items have no story file;
  each numbered row, `Next:` link and `Waits for` link still opens `#story/<P>/<n>`.
- **This week:** a `<P>#<n>` ref resolves to the GitHub item's title and mark; a number that is not on GitHub is
  `missing`, even when the stale `backlog.md` has it. While a GitHub backlog the plan reads is loading or its read
  failed, the whole answer is a `502` (job.py itself would fail too), not a partial plan. When that is the only
  failure, the body names it: `{"error":"week_failed","reason":"loading"}` or
  `{"error":"week_failed","reason":"github_failed"}` (a failed one wins when both apply), and the view shows the
  matching fixed text of the table below. Any other failure (a broken plan, another unreadable backlog) keeps the
  plain `{"error":"week_failed"}` and the view's "This week is unavailable." The reason is one of the two fixed
  strings, never job.py or exception text.
  Since #202 the reader is RoomKit's (`WeekPlanReader`, RoomKit 0.8.0): `WeekEndpoint` passes it one
  `GithubBacklogReader.Snapshot()` per request (`Answer(week, today, snapshot)`), and the reasons and bodies above are
  RoomKit's (`WeekPlanReader.LoadingBody`, `GithubFailedBody`, `FailedBody`).
- **Jobs:** the board's `[h]` tasks of a GitHub project come from its items. A GitHub backlog that is not ready adds
  no tasks.
- **Releases:** a merged job titled `#N …` takes item N's category from the GitHub item (`bug`, `tidy-up` and the
  other non-feature categories give `patch`, `feature` or none gives `minor`). A backlog that is not ready, an
  item that is missing or has no category count as unknown, which gives `minor`.
- **Story:** RoomKit's `/api/story` serves a GitHub item's story from the watcher's memory (never job.py, never the
  project's `backlog.md` or `backlog/`): `200` with `title`, `markdown`, `blocks`, `storyVersion` and `category`,
  which the story page renders exactly like a file story (the same block renderer, text only, raw HTML shown as
  text). The other answers get a fixed text, never the server's `message`:

  | Answer | Text |
  |--------|------|
  | `404` with `reason: "github_backlog"` (the item has no story) | This item has no story on GitHub. |
  | `503` with `reason: "loading"` | Loading the backlog… |
  | `503` with `reason: "github_failed"` | Couldn't read this backlog from GitHub. It will try again shortly. |
  | anything else | Can't load this story. |

  A page that shows the loading or failed text waits for the backlog (#922): `loadStory` marks that `p.error` with
  `data-story-retry`, and the next live check (live.js calls `refreshStory` when the project's `backlog` or
  `stories` fingerprint changes, and again on its next check while `refreshStory` returns `false`) fetches the story
  once more. A `200` shows the story exactly as a direct load does (`showLoadedStory`: the article, Edit story, Add
  note, status chip, position and decision buttons; focus moves to the title only when it was on the page or
  nowhere); a `404` shows its text above and the page stops waiting; any other answer (`503`, a network failure,
  another status) keeps the same text and is tried again on the next check. No timer is added and no new text is
  shown. A page with any other error text, or a story already shown, makes no extra `/api/story` call. The rare
  case where the backlog becomes ready before live.js's first (baseline) check leaves the text until a reload.

  The story page of a GitHub item shows the edit buttons, and its story edits (Edit story, Add note, Category,
  Approve, Drop, Done) apply through job.py (see Writes). Search matches and links GitHub items with a story: a word
  found only in the story text gives `match: "story"`, and such an item has `story: true`; an item without a story
  text keeps `story: false` and is found only by its number, title or rest.

## Failure states and texts

`/api/backlogs` lists an unreadable GitHub project with `readable: false` and one of two reasons (`/api/story` and
`/api/week` use the same two). The web app shows only a fixed text for it, in the `p.error` style (RoomKit's existing class, light and dark mode), and never the
entry's `error` line:

| Reason | When | Text |
|--------|------|------|
| `loading` | before the first read finished | Loading the backlog… |
| `github_failed` | the read exited non-zero, timed out or printed invalid JSON | Couldn't read this backlog from GitHub. It will try again shortly. |

The project stays in the picker; its section shows only that text (no groups, no `Next:` line, no
"Nothing ready to run."). The next read that works shows the backlog again.

## Writes

Every change is one `POST /api/backlog/change` with the version the page loaded; a version that is no longer the
watcher's is `409 changed` and runs nothing. RoomKit runs these through job.py; `backlog.md` and the project repo
are never touched:

| Action | job.py |
|--------|--------|
| `top` | `backlog move --project=P N --top` |
| `place` | before item M: `backlog move --project=P N --before M`; after item M: `--before` the item that follows M, or `--bottom` when M is the last; before the stop line that move, then `backlog stop --project=P --after N` |
| `stop_add` | `backlog stop --project=P --after N` |
| `stop_move` | `backlog stop --project=P --before N` or `--after N` |
| `stop_remove` | `unstop --project=P` |
| `approve` | `backlog approve --project=P N` |
| `done` | `backlog done --project=P N` |
| `drop` | `backlog drop --project=P N` |
| `title` | `backlog title --project=P N -- <title>` |
| `note` | `backlog note --project=P N -- <note>` |
| `category` | `category --project=P N <name>` |
| `capture` | `backlog capture --project=P --title=<title> --text=<text> --note=<CaptureNote>` |
| `add` | `add --project=P [--top] -- <json>` |
| `story` | `backlog story --project=P --expect-story=<storyVersion> N`, the markdown on stdin |

N is the item number at the request's `line`, taken from the watcher's backlog. Request text goes only after `--` or
as `--opt=value`, and the story text only on job.py's stdin. `approve` needs a `[?]` item, `done` a `[h]` item and
`drop` a `[ ]`, `[?]` or `[h]` item (`[h]` since RoomKit 0.9.0, #236; it removes the task without marking it done, and
job.py refuses it before the factory release with factory #287, which the page shows as `409 refused`); a `drop` that
another open item waits for is `409 waited_on` with `waiting`. `story`, `note` and `category` need an open item with a
story text and the `storyVersion` the page loaded (else `409 changed`). On GitHub `add` needs a category: the Add form's
Category select (RoomKit's `edit-input` class, `No category` first, every category but `security`) sends it, and an add
without one is `409 refused` with RoomKit's message to choose a category; file backlogs still allow "No category". The
add JSON (`GithubChange.AddJson`) holds `title`, `category`, `what`, `why` and `story` when given. `capture` takes its
title from the text as on a file backlog, and the note is the app's `CaptureNote` ("Draft from ControlRoom").

After a write that worked, RoomKit reads the backlog again at once and answers `200` with that read's `version`.
job.py's exit 1 is `409 refused`, 6 or 11 `409 changed`, anything else or a timeout `502 github_failed`; RoomKit's
`edit.js` shows its fixed text, followed by job.py's cleaned last stderr line. The live job.py has `backlog stop`
only after the factory release that adds it.

## File backlogs since RoomKit 0.5.0

Two RoomKit behaviours that ControlRoom takes as they are (no hook can change them):

- `drop` also removes an approved `[ ]` line, and since RoomKit 0.9.0 (#236) a `[h]` line without marking it done,
  with its story file in one commit, and it is `409 waited_on` with nothing changed while another item says
  `(after: #N)` on it.
- An edit notice shows RoomKit's fixed text, a space and the server's refusal `message` (trimmed, at most 300
  characters, set as text), for file backlogs too.

## Tests

`WeekApiTests.Github` also covers the factory's own row (#211): a `factory#<n>` ref from GitHub, a number only in
the file `missing`, the develop file never read, the loading and failed reasons, and a root without the row (no
`factory` key, or a row that is not github) that reads the file and runs no job.py for the factory.

`GithubBacklogApiTests` (stories in its nested class `Stories`), `WeekApiTests.Github` and `WeekCases/github` use
`FakeJobPy`, registered as RoomKit's `IJobPyRunner`, which answers `backlog show --project=P --stories` with each
item's `story`, and `FakeTime.Advance`. `FakeJobPy` also implements the input overload `Run(arguments, input,
cancellation)` that RoomKit calls for `backlog story`, and records each run's input in `Inputs` (`null` for a run
without one), so `GithubBacklogApiTests.Writes` checks the story that goes to stdin. So no test starts Python, `gh` or the network, and none waits for real time.

`StoryRetryWebAppTests` checks the story page retry (#922) in the served `app.js` as text. The behaviour is checked by
hand with `Browser/story-retry.html` (after any change to the story functions in `app.js`): open the file in a
browser and wait until `#result` no longer shows `Running` (it must show `PASS`). It loads the real `app.js` with
stand-ins for the RoomKit globals and a fake `authFetch` that serves queued `/api/story` answers and counts calls;
each step calls `loadStory` or `refreshStory` directly, as live.js does, and waits on its promise, never on a timer.

## Safety rule

Moved word for word from the Safety rules part of `CLAUDE.md` (#239).

- GitHub backlogs (#193, `docs/backlog.md`): the server runs the factory's `job.py` only through RoomKit
  (`IJobPyRunner`): `<root>/factory/tools/job.py` by the config key `FACTORY_PYTHON` (default `python3`, `python`
  on Windows) with a fixed argument list and no shell, in the factory root: `backlog show --project=<P> --stories` from
  RoomKit's watcher (once at start, then every 30 s) and every write of `/api/backlog/change` (order, stop line,
  approve, done, drop, add, capture, title, story, note and category, with the story text on job.py's stdin). Requests
  read only the watcher's memory (one `GithubBacklogReader.Snapshot()` per request), never run job.py and never read
  such a project's `backlog.md`; file projects never run it. Since RoomKit 0.7.1 the `factory` row counts too (#211):
  with `"backlog": "github"` the factory is read the same way (`--project=factory`); without it the factory keeps its
  file backlog and never runs job.py. job.py inherits RoomKit's whole environment (it needs `gh`'s login and `PATH`), so
  `FACTORY_PYTHON` and that environment are trusted operator input.
