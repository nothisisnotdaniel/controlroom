# Backlog units

The server units that read, plan, change and serve backlogs and stories.
Moved word for word from the Layout part of `CLAUDE.md` (#237).

"The claim reads above" of `ClaimWatcher` are the rule "Other machines' item claims (#409)" under "Claim reads" below.

- `BacklogReader` (safe `backlog.md` read),
- `BacklogParser` (lines to entries, old and numbered `[#N](…)` format; `StopLineText`, `IsStopLine` and
  `Backlog.StopLine`, the first exact stop line's index, never an entry),
- `BacklogWaiting` (the Ready/Waiting rule: a dependency is met only by a done line of the named, or the same,
  project; a name matches exactly, else the single project equal ignoring case; unknown counts as unmet; `IsMissing`:
  unknown project or no line with that number in a readable backlog, never for an unreadable one or `factory`),
- `BacklogPlan` (the rule of `job.py next`: numbered `[ ]` lines in file order, blocked while a dependency is unmet,
  the first one not blocked is next, spikes too; the stop line is ignored, `belowStop` says the next item is after
  it),
- `BacklogsEndpoint` (`GET /api/backlogs`, with `waiting`, `line`, `category` (from each numbered line's story, read
  once through `StoryReader`, else `null`) and the file `version`, and per project `pending` (true when read from the
  worktree) and `reason` (only on the unreadable `factory` entry: `no_worktree`/`not_develop`); the `factory` entry
  comes last, read through `BacklogSource.ForFactory`, `next` (`{number, title, story, spike, belowStop}` or `null`),
  `stopLine` (0-based index or `null`), `stopped` (a blocked line has a missing dependency) and `blocked` (`[{number,
  title, story, after:[{project, number, missing}]}]`, only unmet dependencies); `null`, `false`, `[]` when
  unreadable; `claims` (`[{item, job, machine, claimed}]`, other machines' claims from `ClaimWatcher`: only items with
  a numbered line, never a job with a local `factory/jobs/<id>` folder, lowest first), `claimsChecked` (last good read
  or `null`) and `claimsStale`),
- `ClaimWatcher` (#409: the claim reads above, `State(project)`, `Scan()`),
- `BacklogEditor` (`EditableText` lines that keep their bytes; approve, drop, done, move (top), place, title and add
  edits (`Add` takes the mark), `StopAdd`, `StopMove`, `StopRemove`, `StopLine` and `HasStopLineProblem`, `CleanNote`
  and `AppendNote`, `CleanCapture`, `CaptureTitle` and `RenderDraft`, slug, next number and story template like
  `job.py`),
- `ProjectGit` (fixed-argument git calls with timeouts and `GIT_TERMINAL_PROMPT=0`),
- `BacklogWorktree` (the `backlog` branch worktree at `<token folder>/worktrees/<project>`: `Ensure`, `Pending`
  (`backlog` has commits develop lacks and the folder exists), `Exists` (no git)) and
- `BacklogSource` (where `backlog.md` and stories are read: the worktree while the checkout is not on `develop` and
  `Pending`, else the project; used by `GET /api/backlogs`, `/api/story`, `/api/inbox`, `/api/tasks` (both no longer
  used by the web app since #135) and `/api/search`),
- `BacklogChangeEndpoint` (`POST /api/backlog/change`: request checks, `not_develop` (no
  repo)/`worktree_failed`/`dirty`/`changed`, write, commit, push (develop only); `done` commits `backlog: done #N`,
  `note` commits `backlog: note on #N`, `capture` commits `backlog: capture #N`, `stop_*` commit `backlog: stop
  line`),
- `StoryReader` (fenced read of `<project>/backlog/NNN-slug.md` through `SafeFileReader.ReadBytesAt`, so no symlink
  swap can redirect it; `ResolvePath` is for writes only; every story read in `BacklogChangeEndpoint` goes through
  `StoryReader.ReadBytes`),
- `StoryCategory` (the story's `Category: <name>` line like `job.py with_category`: the nine names in `job.py` order,
  `Parse` (first `Category:` line before the first `## `, else `null`) and `Set`),
- `StoryMarkdown` (Markdown to a JSON block tree, no HTML),
- `StoryEndpoint` (`GET /api/story?project=&number=`, with `markdown`, `storyVersion` and `category`),
- `InboxEndpoint` (`GET /api/inbox`: every `[?]` line as `{project, version, line, number, title, rest, job}` plus
  `unreadable` project names, `no-store`; `job` from the first `Proposed by job <id>` in the story's `## Notes`
  through `StoryReader`, kept only as `^[0-9]{1,6}-[a-z0-9]+(-[a-z0-9]+)*(\.[0-9a-f]{32})?$` with up to 80 chars
  before the optional suffix; with a job first by its number, then without, ties by project (ordinal) and line),
- `TasksEndpoint` (`GET /api/tasks`: every `[h]` line as `{project, version, line, number, title, rest, story, after}`
  split into `ready` and `waiting` by `BacklogWaiting` (`after` only the unmet dependencies, `project` always set),
  plus `unreadable` names, `no-store`; project order, then file order),

## Claim reads

Moved word for word from the Safety rules part of `CLAUDE.md` (#239).

- Other machines' item claims (#409, `ClaimWatcher`): a hosted service, never a request, runs every 60 s in each
  project repo and in the factory root (both only when `git remote` lists `origin`, at most once per repo per
  minute) the read-only `ls-remote origin refs/factory/claims/*`, then (only when a ref is new or changed)
  `fetch --no-tags --quiet origin +refs/factory/claims/*:refs/factory/remote-claims/*` (it writes only
  `refs/factory/remote-claims/*`; the repo's own `reference-transaction` hook may run), `cat-file -t <sha>`,
  `cat-file -s <sha>` and `log -1 --format=%B <sha>` (the sha only 40 or 64 lower-case hex from `ls-remote`; only a
  `commit` is read, any other object type keeps the claim with unknown fields, so a tag is never peeled). It never
  pushes, deletes or writes a claim. A ref name counts only as `refs/factory/claims/<1-6 digits>`, at most 200 per repo;
  a message over 4 KiB keeps the claim with unknown fields; `Job` only by `JobReader.IdPattern`, `Machine` cleaned
  (category C removed, at most 120 chars), `Claimed` only `YYYY-MM-DDTHH:MM:SSZ`. A failed read keeps the last claims
  marked stale (a fixed log text, no path); claims older than 10 min are dropped.
