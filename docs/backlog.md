# GitHub backlogs (#193)

A project whose row in the factory's `factory/projects.json` says `"backlog": "github"` (exactly; never the
`factory` row) keeps its backlog in a GitHub Project, not in its `backlog.md`. ControlRoom reads and changes it only
through RoomKit (0.6.0 or later), which runs the factory's `job.py`. A missing, unreadable or invalid
`projects.json` counts every project as a file backlog. File projects and the factory's own backlog work as before
and never run job.py.

## Reading

- RoomKit's watcher runs `<root>/factory/tools/job.py backlog show --project <P> --stories` for each GitHub project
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

  The story page of a GitHub item still shows the edit buttons; a change other than order and the stop line is
  refused with `409 github_backlog` and RoomKit's fixed text (see Writes). Search does not link GitHub items
  (RoomKit's `/api/search` sends `story:false` for them).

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
| `top` | `backlog move --project P N --top` |
| `place` | before item M: `backlog move --project P N --before M`; after item M: `--before` the item that follows M, or `--bottom` when M is the last; before the stop line that move, then `backlog stop --project P --after N` |
| `stop_add` | `backlog stop --project P --after N` |
| `stop_move` | `backlog stop --project P --before N` or `--after N` |
| `stop_remove` | `unstop --project P` |

After a write that worked, RoomKit reads the backlog again at once and answers `200` with that read's `version`.
job.py's exit 1 is `409 refused`, 6 or 11 `409 changed`, anything else or a timeout `502 github_failed`; RoomKit's
`edit.js` shows its fixed text, followed by job.py's cleaned last stderr line. The live job.py has `backlog stop`
only after the factory release that adds it.

Refused, with `409 {"error":"github_backlog"}`, no job.py run and no file written: `approve`, `drop`, `done`, `add`,
`capture`, `title`, `story`, `note` and `category`. The web app shows RoomKit's fixed text "This backlog is on
GitHub and can't be changed here yet. Nothing was changed."

## File backlogs since RoomKit 0.5.0

Two RoomKit 0.5.0 behaviours that ControlRoom takes as they are (no hook can change them):

- `drop` also removes an approved `[ ]` line and its story file in one commit, and it is `409 waited_on` with nothing
  changed while another item says `(after: #N)` on it.
- An edit notice shows RoomKit's fixed text, a space and the server's refusal `message` (trimmed, at most 300
  characters, set as text), for file backlogs too.

## Tests

`GithubBacklogApiTests` (stories in its nested class `Stories`), `WeekApiTests.Github` and `WeekCases/github` use
`FakeJobPy`, registered as RoomKit's `IJobPyRunner`, which answers `backlog show --project P --stories` with each
item's `story`, and `FakeTime.Advance`. So no test starts Python, `gh` or the network, and none waits for real time.
