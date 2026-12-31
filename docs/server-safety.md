# Server safety

What the server may run, which paths it uses, how it shows text, which network calls it makes and the one address that
sends factory data without the token.
Moved word for word from the Safety rules part of `CLAUDE.md` (#239).
What it may write is in `docs/backlog-writes.md`.

## Programs and git

"The factory backlog rule below" is in `docs/backlog-writes.md`.

- The server never runs a shell command, `claude` or any program built from request input. Git is called
  with a fixed argument list (`ProcessStartInfo.ArgumentList`), never through a shell. Besides the project repos,
  git runs in the factory repo only for two things: the read-only `git status --porcelain --untracked-files=all --
  factory/jobs` in the factory root for `GET /api/doctor` (`ProjectGit.Run`, `GIT_OPTIONAL_LOCKS=0`), and the factory
  backlog rule below (#147: in the root the read-only `worktree list` and the `backlog` worktree setup calls of
  `BacklogWorktree`; commits and the `develop` push only in the develop worktree or a `backlog` worktree, never in
  the root checkout). `GET /api/status` runs no git and no other program and
  never calls the network (`docs/project-status.md`). `GET /api/releases` runs only the read-only `git for-each-ref
  --format=%(refname:strip=2)%09%(creatordate:unix) refs/tags/` (`ProjectGit.Tags`), `git rev-list --count <range>`
  (`CommitsSince`) and `git log --first-parent --format=%h%x1f%s --max-count=1000 <range>` (`LogSince`), `<range>`
  `refs/tags/<tag>..refs/heads/develop` (or `refs/heads/develop` without a tag), the tag used only after it matches
  `ProjectGit.IsReleaseTag` (`^v(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$`); no fetch, `gh` or network. For edits while
  a job has the checkout on another branch, `BacklogWorktree` runs (fixed arguments; the only variable one is the
  worktree path built from the token folder and a discovered project name) `rev-parse --verify --quiet
  refs/heads/backlog`, `branch backlog refs/heads/develop`, `worktree prune`, `worktree add -q <path> backlog`,
  `worktree list --porcelain`, `rev-list --count refs/heads/develop..refs/heads/backlog` in the project repo, and
  `branch --show-current`, `merge -q --ff-only refs/heads/develop` (only when `backlog` has nothing develop lacks),
  `status`, `add` and `commit` in the worktree; it never pushes `backlog`. The project repo's own hooks run there as
  they do for a commit on develop (`worktree add`: post-checkout, `merge`: post-merge). The backlog reads
  (`BacklogSource`) run `branch --show-current` and that `rev-list` per project.

## Paths

- Paths come only from the discovered project list and the jobs folder, never from a request as a path;
  names from a request are matched against that list.

## Text

- Text from files (backlog lines, job records) is shown as text, never as raw HTML; Markdown is rendered
  with raw HTML turned off.

## Outbound calls

The `ClaimWatcher` reads "above" are under "Claim reads" in `docs/backlog-units.md`.

- The only outbound calls are Web Push POSTs to subscription endpoints, allowed only as `https`, port 443, no
  userinfo, on `*.push.apple.com`, `fcm.googleapis.com` or `updates.push.services.mozilla.com`, and the update
  check: one fixed `GET https://api.github.com/repos/nothisisnotdaniel/controlroom/releases/latest` at start and
  every 6 h (no `Authorization` or cookies, body capped at 1 MiB, only a `v`+SemVer `tag_name` kept, the release
  URL rebuilt from it); on the `develop` channel instead one fixed
  `GET https://api.github.com/repos/nothisisnotdaniel/controlroom/releases?per_page=100` (same rules; from the
  array only non-draft `vX.Y.Z` or `vX.Y.Z-develop.N` tags, the highest by SemVer); no redirects, 10 s timeout.
  The banner shows a result only for the channel it was found on. Endpoints, keys and the token are never logged (status
  codes only). A payload holds only `kind`, `project`, `job`, `stage`, `version`, a fixed `reason` and `count`, never
  record or backlog text; an `update` payload is exactly `kind`, `version`, `reason` and `badge`, sent once per version;
  an `updated` payload is exactly `kind`, `version`, `previous`, `reason`, an `update_failed` payload exactly
  `kind`, `version` and the result's fixed code as `reason`, each sent once per updater run. Apart from these, git
  runs `push -q origin develop` after a backlog edit on develop (a project's checkout or the factory's develop
  worktree, only when there is an `origin`) and the `ClaimWatcher`'s read-only `ls-remote` and `fetch` of
  `refs/factory/claims/*` from `origin` (above); nothing else of git goes to the network.

## Factory data without the token

- `GET|HEAD /week-counts.json` (#246) is the only address that sends factory data without the access token, by the
  owner's decision ([decision 003](decisions/003-token-free-week-counts.md)): any device that can reach ControlRoom
  through Tailscale Serve can read it. It may send only the current plan's two dates and its task counts, or one of two
  fixed error bodies; never task or goal text, a project name, a ref, a note, a file name, a path or another week, also
  not in an error, a header or the log. Only the token check is dropped: the Host check, the GET and HEAD rule, the
  security headers and `no-store` stay. Every `/api/` path keeps needing the token, and any further exception needs its
  own decision from the owner. Fields, answers and cache times are in `docs/week.md`.
