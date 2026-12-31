# Backlog writes

Where backlog edits are written and committed: the project checkouts, the factory's develop worktree and the `backlog`
worktrees.
Moved word for word from the Safety rules part of `CLAUDE.md` (#239).
Backlogs kept on GitHub are changed through job.py instead (`docs/backlog.md`).

## The factory's own backlog

"As above" for the `rev-list` and `merge` calls means the git rule in `docs/server-safety.md`.

- The factory's own backlog (#147, `FactoryBacklog`): the develop worktree is the config key `FACTORY_DEVELOP_DIR`
  (never a request), else `<parent of root>/<root name>-factory-develop`. In the factory root the server runs the
  read-only `git worktree list --porcelain -z` (the folder's real path must be listed on `refs/heads/develop`, else
  `not_develop`; a missing folder is `no_worktree`; nothing is ever created for it). With no factory job in
  `spike|spec|build|review|approve|needs-human`, edits run `status`, `add`, `commit` and `push -q origin develop` (only
  with an `origin`; a failed push only warns) in the develop worktree. While one runs they go to the root repo's
  local `backlog` branch: a worktree that already has it checked out (never the root checkout; checked: real folder,
  `branch --show-current`, the `rev-list` and `merge -q --ff-only refs/heads/develop` as above), else
  `BacklogWorktree.Ensure` with the root as repo (`worktrees/factory`); never pushed. Every factory git path is
  `factory/backlog.md` or `factory/backlog/…`, and git runs in the worktree's top folder (`GIT_CEILING_DIRECTORIES`).
  The root checkout and `main` are never written.

## Writes

"The factory backlog rule above" is the section before this one. `POST /api/job/act` ("see below") is in
`docs/job-page.md`.

- Writes are limited to a project's `backlog.md` and its `backlog/NNN-slug.md` story files (and, by the factory
  backlog rule above, the factory's `factory/backlog.md` and `factory/backlog/` in its develop or `backlog` worktree,
  with the same checks): only through
  `POST /api/backlog/change`, one change at a time, only with a clean `backlog.md` and `backlog/`, checked against
  the version (SHA-256) the client saw (refused as changed otherwise), written atomically without following symlinks
  (`SafeFileWriter`), then committed with only the changed files. With the checkout on `develop` they go into the
  checkout and are pushed when there is an `origin`. With the checkout on any other branch (a job's `factory/<id>`
  or a detached HEAD) they go, with the same checks, into the server's own git worktree of the local `backlog`
  branch at `<token folder>/worktrees/<project>` (outside the factory root; `BacklogWorktree.Ensure` first: creates
  `backlog` from develop when missing, prunes, adds the worktree when its folder is missing, checks the
  `worktree list` path, no symlink and the branch, and fast-forwards to develop when `backlog` has nothing of its
  own; any failure gives `500 {"error":"worktree_failed"}` before a write), committed on `backlog`, never pushed
  (`pushed:false`, no warning); `job.py` merges `backlog` into develop between jobs. The checkout is never touched
  then. A project folder without its own repo gives `409 {"error":"not_develop"}` before every other check. The actions
  are approve (a `[?]` line), drop (a `[ ]`, `[?]` or `[h]` line, `[h]` since RoomKit 0.9.0, #236; the line and its
  story file go in one commit, a `[h]` one without marking it done), `top`, `place` (body `line`, `target` (integers
  >= 0) and `where` `before|after`: both lines are of one group, the `[ ]` lines or the `[?]` lines, and
  differ; the line goes directly before or after `target` in the
  group's order and the group's lines are written back into the indexes the group occupied, every other line keeps its
  index and bytes; a no-op is `invalid`; committed as `backlog: move #N` or `backlog: move line K`; with a stop line
  the `[ ]` group includes it, so `target` may be its index, and `top` goes before the first item that is not done or
  the stop line, whichever comes first), the stop line actions (the line is exactly `- [stop] Auto stops here`, the
  text fixed by the server; the first exact one counts, as in `job.py`): `stop_add` (body `line`, a `[ ]` line; the
  stop line goes directly after it with the file's line ending; `invalid` when the file has one), `stop_move` (body
  `line` the stop line, `target` a `[ ]` line, `where` `before|after`; written back like `place`; a no-op is
  `invalid`) and `stop_remove` (body `line` the stop line), each committed as `backlog: stop line`; a file with a
  second exact stop line or a line starting with `- [stop]` (any case) that is not exact gives every `stop_*`
  `409 {"error":"stop_line"}` before other plan checks, add, title, story, `done` (only a `[h]` line becomes `[x]`) and
  `note` (on a numbered open item, with `storyVersion`: the note is cleaned to one line (whitespace runs to one space,
  trimmed), at most 1000 characters, no control characters and no `Proposed by job`; dated `- YYYY-MM-DD: <note>` from
  the `TimeProvider` local date and appended under the story's first `## Notes` (after its last non-blank line, a blank
  line first unless that line is a dated note; a missing section is added at the end); only the story file is committed,
  as `backlog: note on #N`) and `capture` (body `text`, cleaned like a note but up to 2000 characters; the title is the
  text cut at the last space at or before character 60 (else at 60), trailing `.,;:!?` and spaces removed, and must
  pass the title rule; with the `add` checks a `- [?] [#N](backlog/NNN-slug.md) <title>` line goes after the last item
  (and after the stop line, like `add` bottom; `add` top never goes below it, as `job.py add`)
  and a draft story (`## What` the text, a fixed `## Why`, `## Notes` with `- YYYY-MM-DD: Draft from ControlRoom`) is
  created; committed as `backlog: capture #N`) and `category` (body `category`, exactly one of the nine `StoryCategory`
  names, with `storyVersion` and the `note` checks on a numbered item that is not done: the story's first counting
  `Category:` line is replaced, else one goes before the first `## ` with a blank line each side, else it is appended;
  the same category, or `category` on any other action, is `invalid`; only the story file is committed, as
  `backlog: category #N`). The one other file the server writes in the factory root is a
  job's request file `factory/jobs/<id>/human.json`, only through `POST /api/job/act` (see below). Nothing else in
  the factory root is written (factory backlog edits go only into the develop or `backlog` worktree, see above).

## Backlog worktrees

"The same folder" is the token file's folder, where the push files live too (`docs/push.md`).

- Backlog worktrees live in `worktrees/` in the same folder (`worktrees/<project>`, one per project, made by
  `git worktree add`); `worktrees/` follows the `PrivateFolder` rules (`0700`, owned by the user, not a symlink,
  created `0700` when missing) and a symlinked `worktrees/<project>` is refused.
