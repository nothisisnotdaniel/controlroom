# ControlRoom — conventions

Every factory agent reads this file before working on ControlRoom. Keep it short and accurate.

- **What it is:** the user's control room for the software factory. A small server on the user's Mac reads
  the factory root (the parent folder of `ControlRoom/`) and serves one web app that shows every project's
  backlog and the factory's jobs (it replaces `factory/server` and `factory/dashboard.html` over time), and
  lets the user edit backlogs. The same web app is used on the Mac in a browser and on the iPhone, installed
  to the home screen as a web app (PWA). There is no native app.
- **Projects:** a project is a top-level folder of the factory root, apart from `factory` and dot-folders,
  that has a `CLAUDE.md` (the same rule as the `/factory` skill). Each has its own git repo, `backlog.md`
  and `develop` branch. Jobs are `factory/jobs/<id>/state.json` plus their Markdown records; a job id
  (`JobReader.IdPattern`, and the same rule in `board.js`, `releases.js` and `sw.js`) is
  `[0-9]{1,6}-[a-z0-9-]{1,80}`, optionally followed by `.` and exactly 32 lower-case hex characters (job.py's
  `<n>-<slug>.<uuid>` since factory #40).
- **Access:** the server listens on `127.0.0.1` only, never on `0.0.0.0` or a LAN address (port 8100, or the one
  loopback port of `--urls`/`ASPNETCORE_URLS`, `docs/server-port.md`; any other value stops it). The user reaches
  it from the iPhone through Tailscale (`tailscale serve` gives HTTPS on the user's own tailnet and proxies to
  the local port), so nothing is reachable from the internet. Every request is first checked by `HostCheck`
  (DNS-rebinding defence): the whole `Host` must be exactly `127.0.0.1:8100`, `localhost:8100` (the given port instead with `--urls`) or the
  `--TailnetHost <mac>.<tailnet>.ts.net` name (no port, ignoring case), or with `--TailnetPort <port>` (1–65535,
  only with `TailnetHost`) that name with exactly `:<port>` too, else `421 {"error":"bad_host"}` before the
  method check and token gate; an invalid `TailnetHost` or `TailnetPort` stops the server; the request log category
  (`Microsoft.AspNetCore.Hosting.Diagnostics`) is at `Warning` so a `Host` is never logged. Every `/api/` request (read or write) needs
  `Authorization: Bearer <token>` (else `401 {"error":"unauthorized"}`); the static app shell stays public, and so does `GET|HEAD /health`, which
  returns only `{"version":"…"}` (`no-store`, still behind `HostCheck` and the method rule) for the updater. The
  one token (32 random bytes, base64url, 43 chars) lives in `~/Library/Application Support/ControlRoom/access-token`
  (folder `0700`, file `0600`, outside the factory root; `--TokenFile <path>` overrides it) and is read on every
  request. On Windows the default token path is `%LOCALAPPDATA%\ControlRoom\access-token`. The token and its private
  folder must have the current SID as owner and no grants to another SID. `.\controlroom.exe token` prints it.
  `dotnet run --project src/ControlRoom.Server -- token` prints it (creating it when missing),
  `-- token --new` replaces it; a symlinked, loose-mode or invalid file stops the server until `token --new`.
  The token is never logged, put in a URL or cached by the service worker.
- **Safety rules:**
  - Estimates (#1030, `docs/estimates.md`): the server never runs job.py for the estimate; RoomKit works it out from
    the jobs' `state.json` files, in the records clone too, `factory/records.json` and the story files.
  - GitHub backlogs (#193, `docs/backlog.md`): the server runs the factory's `job.py` only through RoomKit
    (`IJobPyRunner`): `<root>/factory/tools/job.py` by the config key `FACTORY_PYTHON` (default `python3`, `python`
    on Windows) with a fixed argument list and no shell, in the factory root: `backlog show --project=<P> --stories` from RoomKit's watcher (once at start, then every 30 s) and every write of
    `/api/backlog/change` (order, stop line, approve, done, drop, add, capture, title, story, note and category, with the
    story text on job.py's stdin). Requests read only the watcher's memory (one `GithubBacklogReader.Snapshot()` per
    request), never run job.py and never read such a project's `backlog.md`; file projects never run it. Since
    RoomKit 0.7.1 the `factory` row counts too (#211): with `"backlog": "github"` the factory is read the same way
    (`--project=factory`); without it the factory keeps its file backlog and never runs job.py. job.py inherits RoomKit's whole environment (it needs `gh`'s login and `PATH`), so `FACTORY_PYTHON` and
    that environment are trusted operator input.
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
    `ProjectGit.IsReleaseTag` (`^v(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$`); no fetch, `gh` or network. For edits while a job has the checkout on another branch, `BacklogWorktree` runs (fixed
    arguments; the only variable one is the worktree path built from the token folder and a discovered project name)
    `rev-parse --verify --quiet refs/heads/backlog`, `branch backlog refs/heads/develop`, `worktree prune`,
    `worktree add -q <path> backlog`, `worktree list --porcelain`, `rev-list --count refs/heads/develop..refs/heads/backlog`
    in the project repo, and `branch --show-current`, `merge -q --ff-only refs/heads/develop` (only when `backlog` has
    nothing develop lacks), `status`, `add` and `commit` in the worktree; it never pushes `backlog`. The project repo's own hooks run there as
    they do for a commit on develop (`worktree add`: post-checkout, `merge`: post-merge). The backlog reads
    (`BacklogSource`) run `branch --show-current` and that `rev-list` per project.
  - Plan usage (#26, `PlanUsageReader`, `docs/usage.md`): `GET /api/usage` reads one file, PRWatch's `status.json`
    (config key `PRWATCH_STATUS_FILE`, never a request), as a regular file (no link, no FIFO) of at most 16 MiB, and
    answers only the `planUsage` fields; it starts no process, no `claude` call and no network call, and reads no
    credential.
  - This week (#192, #202, RoomKit's `WeekPlanReader`): `GET /api/week` starts no Python and no `job.py`; RoomKit's
    reader works the week out in process with job.py's rules (factory #102, #129; kept in step by `WeekCases`), and
    ControlRoom has no week code of its own beyond `WeekEndpoint`. It reads, never writes:
    the names in the plans folder (config key `FACTORY_PLANS_DIR`, never a request; default `<root>/plans`) and one
    plan file, which must be a regular file (not a link, no FIFO) of at most 1 MiB; `<root>/<P>/backlog.md` of each
    referenced project (a root folder with a `CLAUDE.md`) and the factory's `backlog.md` from
    `<develop dir>/factory/` (config key `FACTORY_DEVELOP_DIR`, default `<parent>/<root name>-factory-develop`) when
    that folder exists, else `<root>/factory/`, each a regular file (not a link, no FIFO) of at most 4 MiB
    (anything else there is an unreadable backlog); `<root>/factory/projects.json` (at most 64 KiB,
    not a link); and each `state.json` (at most 1 MiB, not a link) in the root's `factory/jobs` only (dot names and
    linked folders skipped; `WeekJobFiles(JobsFolderPath, JobReader.StateFileName)`). Every file is checked with
    `lstat` and read only through `SafeFileReader` (backlogs and job states through `ReadBytesAt`).
    Per release line it runs two read-only git calls with fixed arguments and no shell, in the project repo (the
    factory root for `factory`): `tag --list v* --sort=-version:refname`, then
    `rev-list --count --merges --first-parent refs/tags/<tag>..refs/heads/develop` (or `refs/heads/develop` without a
    tag), the tag used only after it matches `^v[0-9A-Za-z._+-]{0,100}$`; no fetch, `gh` or network. The week in the
    query is used only after it is in the list. Every failure (missing plans folder, doubled week, broken plan,
    unreadable backlog) gives the fixed `502 {"error":"week_failed"}`; no path, exception or git output is sent or
    logged. A project with a `"backlog": "github"` row (the factory too, by its `factory` row, #211; without it the
    factory's file above is read) is read from RoomKit's watcher memory (one
    `GithubBacklogReader.Snapshot()` per request, never job.py); when it is loading or failed and nothing else fails, the answer is
    `502 {"error":"week_failed","reason":"loading"}` or `…"reason":"github_failed"}` (failed wins; see `docs/backlog.md`). By choice, unlike job.py: jobs only in the records clone are not read, refs and prerequisites take ASCII digits only, a
    last tag outside that pattern gives `missing`, a linked, non-regular or over-cap file is never followed, and a
    project folder or `CLAUDE.md` that is a link is no project (its refs and release `missing`).
  - Other machines' item claims (#409, `ClaimWatcher`): a hosted service, never a request, runs every 60 s in each
    project repo and in the factory root (both only when `git remote` lists `origin`, at most once per repo per
    minute) the read-only `ls-remote origin refs/factory/claims/*`, then (only when a ref is new or changed)
    `fetch --no-tags --quiet origin +refs/factory/claims/*:refs/factory/remote-claims/*` (it writes only
    `refs/factory/remote-claims/*`; the repo's own `reference-transaction` hook may run), `cat-file -t <sha>`,
    `cat-file -s <sha>` and `log -1 --format=%B <sha>` (the sha only 40 or 64 lower-case hex from `ls-remote`; only a
    `commit` is read, any other object type keeps the claim with unknown fields, so a tag is never peeled). It never pushes, deletes or
    writes a claim. A ref name counts only as `refs/factory/claims/<1-6 digits>`, at most 200 per repo; a message over
    4 KiB keeps the claim with unknown fields; `Job` only by `JobReader.IdPattern`, `Machine` cleaned (category C
    removed, at most 120 chars), `Claimed` only `YYYY-MM-DDTHH:MM:SSZ`. A failed read keeps the last claims marked
    stale (a fixed log text, no path); claims older than 10 min are dropped.
  - The factory's own backlog (#147, `FactoryBacklog`): the develop worktree is the config key `FACTORY_DEVELOP_DIR`
    (never a request), else `<parent of root>/<root name>-factory-develop`. In the factory root the server runs the
    read-only `git worktree list --porcelain -z` (the folder's real path must be listed on `refs/heads/develop`, else
    `not_develop`; a missing folder is `no_worktree`; nothing is ever created for it). With no factory job in
    `spike|spec|build|review|approve|needs-human`, edits run `status`, `add`, `commit` and `push -q origin develop` (only
    with an `origin`; a failed push only warns) in the develop worktree. While one runs they go to the root repo's
    local `backlog` branch: a worktree that already has it checked out (never the root checkout; checked: real folder, `branch --show-current`,
    the `rev-list` and `merge -q --ff-only refs/heads/develop` as above), else `BacklogWorktree.Ensure` with the root as
    repo (`worktrees/factory`); never pushed. Every factory git path is `factory/backlog.md` or `factory/backlog/…`, and
    git runs in the worktree's top folder (`GIT_CEILING_DIRECTORIES`). The root checkout and `main` are never written.
  - Paths come only from the discovered project list and the jobs folder, never from a request as a path;
    names from a request are matched against that list.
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
    then. A project folder without its own repo gives `409 {"error":"not_develop"}` before every other check. The actions are approve,
    drop, `top`, `place` (body `line`, `target` (integers >= 0) and `where` `before|after`: both lines are of one group,
    the `[ ]` lines or the `[?]` lines, and differ; the line goes directly before or after `target` in the group's
    order and the group's lines are written back into the indexes the group occupied, every other line keeps its
    index and bytes; a no-op is `invalid`; committed as `backlog: move #N` or `backlog: move line K`; with a stop line
    the `[ ]` group includes it, so `target` may be its index, and `top` goes before the first item that is not done or
    the stop line, whichever comes first), the stop line actions (the line is exactly `- [stop] Auto stops here`, the
    text fixed by the server; the first exact one counts, as in `job.py`): `stop_add` (body `line`, a `[ ]` line; the
    stop line goes directly after it with the file's line ending; `invalid` when the file has one), `stop_move` (body
    `line` the stop line, `target` a `[ ]` line, `where` `before|after`; written back like `place`; a no-op is
    `invalid`) and `stop_remove` (body `line` the stop line), each committed as `backlog: stop line`; a file with a
    second exact stop line or a line starting with `- [stop]` (any case) that is not exact gives every `stop_*`
    `409 {"error":"stop_line"}` before other plan checks, add, title, story, `done` (only a `[h]` line becomes `[x]`) and `note` (on a numbered open
    item, with `storyVersion`: the note is cleaned to one line (whitespace runs to one space, trimmed), at most 1000
    characters, no control characters and no `Proposed by job`; dated `- YYYY-MM-DD: <note>` from the `TimeProvider`
    local date and appended under the story's first `## Notes` (after its last non-blank line, a blank line first
    unless that line is a dated note; a missing section is added at the end); only the story file is committed, as
    `backlog: note on #N`) and `capture` (body `text`, cleaned like a note but up to 2000 characters; the title is the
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
  - `POST /api/job/act` (body `{"id","action","round","note"?}`, at most 8 KiB, exact fields; `action` `approve`,
    `rework` (with `note`, cleaned like a backlog note) or `cancel`) asks the next `/factory` session for the project to
    approve or rework a `needs-human` job; the server itself runs nothing (no git, no `claude`). Under one lock
    (`JobActLock`) it matches `id` exactly against `JobReader.ListFolders` (never joined into a path; else
    `404 {"error":"not found"}`), reads `state.json` again (`409 not_waiting` unless `needs-human`, `409 changed` unless
    `round` matches), then writes `human.json` through `SafeFileWriter` or deletes it (no-follow). A request is pending
    while `human.json` is a regular file (`lstat`): `approve`/`rework` then give `409 pending`, `cancel` without a file
    `409 not_pending`; a symlinked (even dangling) or non-file `human.json` gives `500 write_failed` and is left as it
    is; a bad body `400 invalid` (a non-JSON `Content-Type` `415 invalid`). The file is exactly `{"action":"approve","round":R,"requested":"YYYY-MM-DDTHH:MM:SSZ"}`
    or `{"action":"rework","round":R,"note":"…","requested":"…"}` (UTF-8, one line break, at most 4 KiB; `R` the
    state's `round` (0 when missing), `requested` UTC from `TimeProvider`), not committed; the factory (`job.py human`)
    drops a stale one. The note is the user's own text and is never passed to a shell.
  - Text from files (backlog lines, job records) is shown as text, never as raw HTML; Markdown is rendered
    with raw HTML turned off.
  - Push files live next to the token file (never in the factory root): `push-keys.json` (VAPID P-256 key pair,
    a secret like the token) and `push.json` (subscriptions, `notifyDone`, `notifyUpdate` (default on) and `updateNotified`, `updateResultNotified` (the last updater run sent)). Both `0600`, written atomically
    (`0600` temp file, then rename); their folder must be `0700` and owned by the current user (created `0700`
    when missing; owner read with `lstat` in `UnixOwner`). A symlinked, loose-mode or invalid file or folder (or
    one owned by someone else) makes every `/api/push*` route return `500 {"error":"push_store"}` and is never
    overwritten. `POST /api/push/test` sends at most once per 10 s server-wide (`PushTestLimiter` on
    `TimeProvider`); a call inside that window returns `429 {"error":"too_many_requests"}` and sends nothing.
  - Backlog worktrees live in `worktrees/` in the same folder (`worktrees/<project>`, one per project, made by
    `git worktree add`); `worktrees/` follows the `PrivateFolder` rules (`0700`, owned by the user, not a symlink,
    created `0700` when missing) and a symlinked `worktrees/<project>` is refused.
  - Update files live in the same folder, with the same rules (`PrivateFolder`): `settings.json` is exactly
    `{"autoUpdate":B}` (channel `stable`), `{"autoUpdate":B,"channel":"stable"}` or
    `{"autoUpdate":B,"channel":"develop"}` (each interval 30) or `{"autoUpdate":B,"channel":"stable|develop","updateInterval":N}`
    with `B` `true` or `false` and `N` 1-6 ASCII digits, `0` or no leading zero (a value not among the choices 30,
    60, 120, 360, 720 minutes reads as 30) (one optional trailing line break; missing is
    off, `stable` and 30), written only by `POST /api/update/settings` as the four-key form plus a line break (body: one
    or more of `autoUpdate`, `channel` and `updateInterval` (an integer among the choices), a missing one keeps its
    value; a channel change starts one update check without waiting, an interval change none; a refused or invalid file gives `500 {"error":"settings_store"}` and is never overwritten). `update-result.json` is written only by `scripts/updater.sh`; the server reads it (no-follow,
    `0600`, owned by the user, at most 4 KiB, exact schema) and never writes or deletes it. `last-check` is written only by the updater (`scripts/updater.sh`, `updater.ps1`)
    (the updater's due-check stamp) and read only by RoomKit for `lastCheck` in `GET /api/update`; ControlRoom's own code never reads or writes it.
  - The only outbound calls are Web Push POSTs to subscription endpoints, allowed only as `https`, port 443, no
    userinfo, on `*.push.apple.com`, `fcm.googleapis.com` or `updates.push.services.mozilla.com`, and the update
    check: one fixed `GET https://api.github.com/repos/nothisisnotdaniel/controlroom/releases/latest` at start and
    every 6 h (no `Authorization` or cookies, body capped at 1 MiB, only a `v`+SemVer `tag_name` kept, the release
    URL rebuilt from it); on the `develop` channel instead one fixed
    `GET https://api.github.com/repos/nothisisnotdaniel/controlroom/releases?per_page=100` (same rules; from the
    array only non-draft `vX.Y.Z` or `vX.Y.Z-develop.N` tags, the highest by SemVer); no redirects, 10 s timeout.
    The banner shows a result only for the channel it was found on. Endpoints, keys and the token are never logged (status codes
    only). A payload holds only `kind`, `project`, `job`, `stage`, `version`, a fixed `reason` and `count`, never
    record or backlog text; an `update` payload is exactly `kind`, `version`, `reason` and `badge`, sent once per version;
    an `updated` payload is exactly `kind`, `version`, `previous`, `reason`, an `update_failed` payload exactly
    `kind`, `version` and the result's fixed code as `reason`, each sent once per updater run. Apart from these, git
    runs `push -q origin develop` after a backlog edit on develop (a project's checkout or the factory's develop
    worktree, only when there is an `origin`) and the `ClaimWatcher`'s read-only `ls-remote` and `fetch` of
    `refs/factory/claims/*` from `origin` (above); nothing else of git goes to the network.
  - Scripts (`launch-agent.sh`, `updater.sh`) never read the token. The updater's only network calls are the
    latest-release redirect (`stable`) or the release list `GET` above (`develop`, `curl --proto =https --tlsv1.2
    -fsS --max-time 30 --max-filesize 1048576`, no `-L`), the release download (as `install --release`) and
    `GET http://127.0.0.1:8100/health`, without `Authorization`.
    On Windows (#154) `scripts/launch-agent.ps1` and `scripts/updater.ps1` never read the token either. The
    updater's only network calls, all through `HttpWebRequest` with the system proxy, `AllowAutoRedirect` off and no
    `Authorization`: the release list
    `GET https://api.github.com/repos/nothisisnotdaniel/controlroom/releases?per_page=100&page=N` (up to 10 pages, on
    both channels, 1 MiB, 30 s); the `SHA256SUMS` and ZIP downloads from
    `https://github.com/nothisisnotdaniel/controlroom/releases/download/<tag>/` (4 KiB and 200 MiB, 30 s), following
    at most 6 redirects, only `https` on port 443 without userinfo, to `github.com` (same path only),
    `release-assets.githubusercontent.com` and `objects.githubusercontent.com`; and
    `GET http://127.0.0.1:8100/health` (4 KiB, 2 s). `launch-agent.ps1` makes only these calls, through the updater's
    functions it dot-sources (`install` without `-Release` reads the list), and none of its own.
  - Release signing (self-signed certificate, no Developer ID or notarization) is off until `signing-cert.sha1` (the
    certificate's SHA-1 fingerprint) is committed at the repo root. The rule everywhere: a regular file (not a
    symlink) of exactly 40 hex characters plus at most one trailing line break; missing is off, present but invalid
    always fails. Once on, `check_and_extract` (both scripts) runs `codesign --verify --strict` with
    `-R=identifier "ControlRoom.Server" and certificate leaf = H"<sha1>"` on the server and
    `-R=certificate leaf = H"<sha1>"` on every top-level `*.dylib` and `createdump`; a failure or no absolute
    `codesign` on `PATH` is the check-failed result. `SIGNING_CERT_SHA1` is set only from the file, never from the
    environment. `install --release` reads `<repo>/signing-cert.sha1` before any download and writes its copy
    `<support>/signing-cert.sha1` (`0600`, `put_file`; removed when signing is off and with the updater); the updater
    reads that copy (must be `0600`, owned by the user, not a symlink, else `check_failed`). The private key is only
    in the `SIGNING_CERT_P12`/`SIGNING_CERT_PASSWORD` secrets and a per-run temp keychain. The pin covers only the
    Mach-O files (identity for macOS permissions), not the managed `*.dll` files: it is not tamper protection.
- **Stack:** .NET 10 ASP.NET Core minimal API (`Microsoft.NET.Sdk.Web`, only the `RoomKit` package) serving a plain
  HTML/CSS/JS web app from its own `wwwroot` (no CDN, no build step, strict CSP), xUnit tests with
  `Microsoft.AspNetCore.Mvc.Testing` to host the app in memory. No new package without a reason in the spec.
  Since #386 the shared core is the class library RoomKit (namespace `RoomKit`): everything that is not about this
  factory's job format. Since #151 it lives in its own repo `nothisisnotdaniel/roomkit` and ControlRoom uses the
  package `RoomKit` from GitHub Packages (`https://nuget.pkg.github.com/nothisisnotdaniel/index.json`; docs:
  `https://github.com/nothisisnotdaniel/roomkit/blob/main/docs/roomkit.md`), pinned to one exact version
  (`<PackageReference Include="RoomKit" Version="0.8.0" GeneratePathProperty="true" />`) in both
  `ControlRoom.Server.csproj` and `ControlRoom.Server.Tests.csproj`; to bump the pin, change `Version` in both csproj
  files together (`RoomKitPinTests` checks they match). `nuget.config` clears inherited sources and maps `RoomKit` to
  the source `github` only and `*` to `nuget.org` only (no credentials in the repo). Restore needs a read credential
  once per machine: a classic PAT with only `read:packages`, stored as the env var
  `NuGetPackageSourceCredentials_github` (`Username=<user>;Password=<token>`, recommended) or as a user-level NuGet
  source named `github`, never in the repo (README "RoomKit"); in CI the dotnet steps get `GITHUB_TOKEN` that way.
  Before the first `dotnet build` or `dotnet test` on a Mac, and after a RoomKit bump, run `scripts/restore.sh` once
  (token in the Keychain item `roomkit-nuget`, account `$USER`).
  Its web files are static web assets at base path `/` (same URLs; a path in both the app's `wwwroot` and the
  package fails the build; outside Development `RoomKitApp` loads them through the static web assets manifest). `src/ControlRoom.Server` is the app on it: `ControlRoomApp` (`RoomKitOptions` with today's values,
  `StateJsonJobFormat`, its endpoints), and `RoomKitApp.Run(args, options, Map, Module())` ends
  `Program.cs` (`ControlRoomApp.Module()`, the one `FactoryModule` of both start paths). Since #153 RoomKit is a core (shell, security, push with pluggable `IPushSource`s, updates; no job
  format, factory root or git) plus the opt-in `FactoryModule` (factory root, backlog/job endpoints and web files,
  `BacklogWorktree`, the job/backlog push source, `CaptureNote`); a core-only app answers 404 for the module's routes
  and files. ControlRoom uses RoomKit's
  public API only (the package's `InternalsVisibleTo ControlRoom.Server.Tests` lets the tests reach internals).
  Run: `dotnet run --project src/ControlRoom.Server` (listens on `127.0.0.1:8100` only; the factory root is the
  parent of the folder holding `ControlRoom.slnx`, or `--FactoryRoot <path>`).
  Browser check on a free port (8100 is the user's): `dotnet run --project src/ControlRoom.Server -- --urls
  http://127.0.0.1:<free port> --FactoryRoot <temp root> --TokenFile <temp folder>/access-token`, then open that
  port; only one `http://127.0.0.1|localhost:<port>` is accepted (`docs/server-port.md`).
  `--PushSubject <mailto:…>` sets the VAPID `sub` (default `mailto:controlroom@localhost`).
  `--TailnetHost <mac>.<tailnet>.ts.net` is needed before the iPhone works through Tailscale.
  Start at login: `scripts/launch-agent.sh install [--tailnet-host <name> [--tailnet-port <port>]] [--factory-root <path>] [--push-subject <subject>]|status|uninstall`
  (`--tailnet-port` adds `--TailnetPort`; `--factory-root`, an existing absolute folder, replaces the parent folder default;
  `--push-subject mailto:<address>|https://<host>` adds `--PushSubject`, needed for iPhone notifications, since Apple refuses `@localhost`) (LaunchAgent `local.controlroom.server`,
  published server in `~/Library/Application Support/ControlRoom/server/`, log `~/Library/Logs/ControlRoom/server.log`).
  `scripts/launch-agent.sh install --release [vX.Y.Z] [--tailnet-host <name>]` installs a GitHub release instead (latest
  when no tag, or the newest `develop_tag` build when `settings.json` holds the develop channel; no .NET SDK needed; launchd runs `server/ControlRoom.Server` directly). It also installs the
  updater (`local.controlroom.updater`, `RunAtLoad` with `--start-delay 60` so the first check is about a minute
  after install or login; `StartInterval` 900, so launchd starts it every 15 min and each run goes on only when due
  (see `scripts/updater.sh`: by default every 30 min, or the interval chosen in the app), and every 15 min (up to 5 h 45 min) while a factory job runs; `<support>/updater.sh`, marker `<support>/installed-release`, log
  `~/Library/Logs/ControlRoom/updater.log`), which installs newer releases (by SemVer; on `stable` prereleases are
  ignored, on `develop` the newest `vX.Y.Z` or `vX.Y.Z-develop.N`) only while `settings.json` says on and
  no job is in `spike|spec|build|review`, and with each one also its own `updater.sh` and plist; a plain `install` and
  `uninstall` remove it (with `updater.sh.previous` and `updater.plist.previous`).
  `dotnet run --project src/ControlRoom.Server -- version` prints `ControlRoom <version>` (`dev` without `-p:Version`);
  `GET /api/version` returns `{"version":"…"}`; `GET /api/update` returns `{current, available, latest, url,
  command, autoUpdate, channel, updateInterval, lastCheck}` from the last update check (`dev` never checks), `settings.json` (`null` when refused)
  and, since RoomKit 0.3.0, `lastCheck`: RoomKit's `last-check` stamp as UTC `YYYY-MM-DDTHH:MM:SSZ` (`null` when missing or refused).
- **Releases:** `.github/workflows/release.yml` runs for a merged PR from `develop` into `main` titled
  `release vX.Y.Z` (`.github/scripts/release-version.sh` checks the title and existing tags, and refuses
  `-develop`) and for every push to `develop` (a prerelease
  `X.Y.(Z+1)-develop.<run number>` from `.github/scripts/develop-version.sh` on `GITHUB_SHA`, checked against
  `refs/heads/develop` and `HEAD`); the version and commit reach later steps as `RELEASE_VERSION` and
  `RELEASE_TARGET`, never `VERSION`, so MSBuild can't read them as `$(Version)`. No `paths-ignore`, so every pushed
  commit gets a run (`job.py ci` finds it by commit). Seven jobs: `changes` (#471, `ubuntu-latest`, no `needs`, only
  `contents: read`, checkout `fetch-depth: 0` and `persist-credentials: false`, one `run:` `python3
  .github/scripts/ci_changes.py`, standard library only, tests in `.github/scripts/tests/test_ci_changes.py`, run by
  `CiChangesScriptTests`) sets output `tests`: `false` only when every changed file is `backlog.md`, under `backlog/`
  (repo root only) or an existing `CLAUDE.md` changed only inside its `## Lessons` section (up to the next `# `/`## `
  line); push compares `before..GITHUB_SHA`, `pull_request` `base.sha...head.sha`; any doubt (zero or unknown base,
  other event, bad payload or SHA, empty diff, git error) says `true`, and it exits 1 only when `GITHUB_OUTPUT` can't be
  written. `version` (`needs: changes`, on `macos-15`, arm64; a push runs it only when `tests == 'true'`, a merged
  release PR always, so a skipped push skips every later job, makes no prerelease and ends green) re-checks the PR
  and works out the version; then the tests run in two parts per OS before the
  builds (#415: jobs `windows-tests` on `windows-latest` and `macos-tests` on `macos-15`, each `needs: version`,
  `strategy: { fail-fast: false, matrix: { part: [1, 2] } }`, `TEST_PART` only through `env:`, `dotnet test -c Release
  --filter "$TEST_FILTER"` with the filter from `.github/scripts/test-filter.sh .github/test-part-1.txt "$TEST_PART"`:
  part 1 every test whose fully qualified name contains a name listed in `.github/test-part-1.txt` (one name per line,
  only `[A-Za-z_][A-Za-z0-9_.]*`, blank and `#` lines ignored), part 2 the exact negation, so a new class runs in part 2;
  the guard `TestPartsGuardTests` checks that every test lands in exactly one part and that no listed name is stale; to rebalance, move names by the trx times); the Windows
  and macOS builds run in parallel after `version` (jobs `windows`, `needs: [version, windows-tests]`, and `macos`,
  `needs: [version, macos-tests]`), each only after its own OS's test parts passed; the final `release` job
  (`ubuntu-latest`, `needs: [version, windows, macos]`) builds nothing. The `macos` job (`macos-15`) publishes `-r osx-arm64 --self-contained
  -p:Version=X.Y.Z`, signs and verifies it when `signing-cert.sha1` is committed (steps `Sign`, `Verify signature`,
  `Remove signing keychain` with `if: always()`; README "Signing"; `.github/scripts/signing-cert.sh` reads the file,
  `.github/scripts/signing-keychain.sh` puts the temp keychain on the user search list after `unlock-keychain` (`add`),
  checks the pinned identity before the first `codesign` (`check`, fails with its own error) and takes it off again in
  `Remove signing keychain` (`remove`, only a `::warning::` on failure, then `delete-keychain`),
  `.github/signing/entitlements.plist` holds the three hardened-runtime entitlements; the secrets reach only `Sign`
  through its `env:`; missing file is a `::warning::` and an ad-hoc build), smoke-checks `ControlRoom.Server version`, packs `controlroom-X.Y.Z-osx-arm64.tar.gz` (one top
  folder, with a byte copy of `scripts/updater.sh` (`0755`) as `<top>/updater.sh`), writes its SHA-256 as job
  output `tarball_sha256` (step `Hash the macOS files`) and uploads it as artifact `macos-release`; `windows` does the same for its ZIP (`zip_sha256`, `Hash the verified
  ZIP`, artifact `windows-release`). The `release` job downloads both artifacts into `dist/` (`Collect the build
  artifacts`) and, in `Check the downloaded files`, checks the downloaded files' hashes against the hashes the build
  jobs reported (exactly the two expected files, each hash 64 lower-case hex characters, reaching the shell only
  through `env:`), then sums, attests and publishes them: it writes `SHA256SUMS`, attests build provenance and runs `gh release create vX.Y.Z` on the merge commit or pushed commit
  (`--title "ControlRoom X.Y.Z" --generate-notes`, plus `--prerelease` for a prerelease version). After a stable
  release, `Prune old prereleases` (`continue-on-error`) deletes every `-develop` prerelease and tag at or below
  that version (`.github/scripts/old-prereleases.sh`). Top-level `permissions: {}`; `changes` and `version` have only `contents:
  read`; `windows-tests`, `macos-tests`, `windows` and `macos` (the jobs with a dotnet step: a step whose `run:` calls
  `dotnet` or `windows-release.ps1`) have only `contents: read` and `packages: read`; `release` only `contents: write`,
  `id-token: write`, `attestations: write`; no job has `packages: write`. Only the dotnet steps get
  `env: NuGetPackageSourceCredentials_github: Username=github;Password=${{ secrets.GITHUB_TOKEN }}`; the signing
  secrets reach only `Sign` in `macos`; every action pinned to a commit SHA; PR and ref fields only through `env:`.
  Check a tarball with `gh attestation verify <tarball> --repo nothisisnotdaniel/controlroom`. The repo slug is fixed
  in `launch-agent.sh`; renaming the repo breaks `--release`. A release holds only the tarball, the ZIP and
  `SHA256SUMS`: RoomKit is released from its own repo, not with ControlRoom.
- **Pull requests:** `.github/workflows/pull-request.yml` (#194, `name: Pull request`) runs the full tests on every
  pull request into `develop` or `main` (only `pull_request`, types `opened`, `synchronize`, `reopened`,
  `ready_for_review`; never `pull_request_target` or `workflow_run`; top-level `permissions: {}`; `concurrency` per PR
  number with `cancel-in-progress`). Its `changes`, `windows-tests` and `macos-tests` jobs copy release.yml's (same
  runner, matrix, `fail-fast`, permissions, test step and credential line), but the test jobs need only `changes`,
  run only when `tests == 'true'` and test the PR's default merge ref. The final job `result` has the fixed name
  `PR tests`, the one check to require in branch protection: `if: always()`, `needs: [changes, windows-tests,
  macos-tests]`, `permissions: {}`, a sparse checkout of only `.github/scripts/pr-tests-result.sh` (POSIX `sh`;
  `<changes-result> <tests-output> <windows-result> <macos-result>`, the needs results only through `env:`), which
  passes only for `success true success success` or `success false skipped skipped` and otherwise exits 1 with a
  fixed stderr line. No ZIP or tarball builds on pull requests. A fork PR gets a read-only token and may fail the
  RoomKit restore (the check fails closed). `.github/CODEOWNERS` (#196) holds the one rule `/.github/
  @nothisisnotdaniel` (it covers the workflows, `pr-tests-result.sh` and the file itself; `CodeOwnersTests` keeps it);
  it only requests review until the owner turns on "Require review from Code Owners" for `develop` in branch
  protection, which is the owner's step, never a job's.
- **Windows releases:** CI tests the same release commit on `windows-latest` and macOS, each OS in two parallel
  parts (`windows-tests`, `macos-tests`); the `windows` job runs after `windows-tests` and in parallel with `macos`. The Windows ZIP contains
  the self-contained single-file `controlroom.exe`, both PowerShell scripts and `wwwroot`. CI runs the extracted
  executable and checks its version, health and served asset bytes, then reports the ZIP's SHA-256 (`zip_sha256`),
  which the `release` job checks before the common checksums and attestation.
  The Windows installer registers two limited, interactive tasks for the current SID. The updater verifies the ZIP,
  checks the configured interval and job stages, and swaps the whole server directory. It checks the task PID,
  listener and health version before writing the marker and result. See the Windows section in `README.md`.
- **Test command:** `dotnet test` (from `ControlRoom/`; `dotnet build` must stay at 0 warnings). Tests build a
  temporary factory root (`TempFactoryRoot`) and host the server with `ServerFactory`; no test reads the real
  factory root or opens a real port. xUnit runs test classes in parallel and the tests of one class one after
  another, so a big class is split into public nested classes (for example `BacklogChangeApiTests.Requests`), each
  its own collection; `FullyQualifiedName~<Outer>` still finds them all. A theory with many read-only cases shares one
  host through a class fixture (`SharedServer`: `EmptyRootServer`, `TokenApiTests.SamplesServer`); a test that writes,
  or checks that a write is refused, builds its own root and `ServerFactory`.
- **Layout:**
  - `ControlRoom.slnx`, `Directory.Build.props` (nullable, implicit usings, code style in build), `.editorconfig`.
  - Map (each folder with the docs that describe it; `docs/claude-md-migration.md` says where each older part went):
    - `src/ControlRoom.Server/`: the server on RoomKit. Shared units and the RoomKit split `docs/server-units.md`; per
      feature `docs/backlog-units.md`, `docs/jobs-board.md`, `docs/job-page.md`, `docs/push.md`, `docs/updates.md`,
      `docs/history.md`, `docs/health.md`, `docs/releases.md`, `docs/week.md`, `docs/search.md`,
      `docs/live-changes.md`, `docs/project-status.md`.
    - `src/ControlRoom.Server/wwwroot/`: the web app. Page, styles, routing and service worker `docs/web-app.md`;
      Backlogs, story and Capture `docs/backlog-page.md`; every other view in its feature's file above.
    - `tests/ControlRoom.Server.Tests/`: test classes, fixtures and fakes `docs/tests.md`.
    - `scripts/` and `.github/`: the bullets below. Every other feature file is under `## Docs`.
  - Scripts: every app value of `launch-agent.sh` and `updater.sh` is in the block between `# roomkit:app-begin`
    and `# roomkit:app-end` (assignments only); outside it `scripts/launch-agent.sh` and `scripts/updater.sh` are
    byte-identical to the restored package's copies (`RoomKitScriptTests`, which reads `$(PkgRoomKit)` through the test assembly's
    `AssemblyMetadata` `RoomKitPackage`; `RoomKitPackage.Folder()` fails, naming the folder, when it is missing).
  - `scripts/launch-agent.sh`: POSIX `sh` LaunchAgent installer (publish, `bootout`, replace, plist `0644`,
    `bootstrap`; refuses symlinks; never reads the token). After every `bootout` (server and updater) it polls
    `launchctl print` until the service is gone (`sleep 0.5` between polls, at most 30 polls, then goes on); a failed
    `bootstrap` is retried after `sleep 1` up to 5 times (6 attempts) before the fixed `launchctl bootstrap failed`
    message; `sleep` is found on `PATH` (not for `status`). With `--release` it runs `curl`, `tar` and `shasum`
    instead of `dotnet`: tag and latest-release redirect checked as `v`+SemVer, downloads into a `mktemp -d` folder
    in the support folder (removed on every exit), `curl --max-filesize` 200 MiB for the tarball and 4 KiB
    for `SHA256SUMS`, one matching `SHA256SUMS` line, archive entries only regular files and folders under
    `controlroom-<ver>-osx-arm64/`, at most 10000 entries and 512 MiB of unpacked content (counted through a pipe
    before extraction), checked again after extraction, then `verify_signature` when `signing-cert.sha1` pins the
    signing certificate. Without a tag it uses `develop_tag` when `<support>/settings.json` is a regular file (not a
    symlink) of at most 64 bytes holding `{"autoUpdate":true|false,"channel":"develop"}` or the same with
    `,"updateInterval":N` (`N` as in `settings.json`) plus at most one line break,
    else `latest_tag`. `remove_updater` also removes `updater.sh.previous` and `updater.plist.previous` (a symlink at
    either is refused by `install` and `uninstall`) and the updater's `last-check` stamp. The updater plist comes from the shared `updater_plist`. Not
    part of the server.
  - `scripts/restore.sh`: POSIX `sh`, macOS only (ControlRoom's own, not from RoomKit): reads the GitHub Packages
    token from the login Keychain (generic password, service `roomkit-nuget`, account `$USER` or `id -un`; a lookup
    without `-w` first, which never prompts), refuses a token that is empty, longer than 255 or not `A-Z a-z 0-9 _`
    (exit 2), and runs `dotnet restore --disable-build-servers -nodeReuse:false "$@"` in the repo root with
    `NuGetPackageSourceCredentials_github` set only as that command's prefix (never exported; no MSBuild node or build
    server outlives it; a value already in the environment is ignored with a warning and unset).
    Exit 1 without `security`, without the item or when the Keychain does not hand out the token, else dotnet's.
  - `scripts/updater.sh`: POSIX `sh` updater run by launchd (`--factory-root <root> [--start-delay <1-600>]`; any
    other argument list ends `job_running`; the delay is one `sleep` before anything is read, skipped without `sleep`
    on `PATH`). Then the due check: a run is due when it is the first since the agent loaded (`launchctl print
    gui/<uid>/local.controlroom.updater` shows `runs = 1` at one tab; a failed print or no `runs` line counts as due),
    when `<support>/last-check` is missing, not a private `0600` regular file of the user (at most 16 bytes), not digits plus
    one line break or in the future, or when at least the interval from `settings.json` (the server's rules; refused or
    invalid is 30 min) minus 60 s has passed; a run that is not due exits 0 at once (no log line, lock, result or network
    call); a due one writes `date +%s` to `last-check` (`write_private`; an unreadable clock writes none) and goes on. While a job runs it logs `<UTC> waiting <installed>`, removes its lock, waits `sleep 900` (in the
    background with `wait`, so `bootout`'s TERM ends it at once) and repeats steps 1-4, at most 23 times, then ends
    `job_running` (no wait without `sleep` on `PATH`). It prints one final log line
    `<UTC> <word>[ <tags>]` (`off`, `not_release`, `busy`, `job_running`, `current`, `latest_failed`,
    `download_failed`, `check_failed`, `skipped_failed`, `updated`, `rolled_back`, `bootstrap_failed`, `swap_failed`,
    `rollback_failed`). Lock `<support>/.update.lock` (stale after 1 h); every bootout is followed by `wait_gone`
    (polls `launchctl print` until it fails, `sleep 0.5` between, at most 30 polls, then goes on) and every bootstrap
    is retried after `sleep 1` up to 5 times; a new server that never bootstraps is rolled back as `bootstrap_failed`
    (result reason `bootstrap_failed`, not skipped next run), an old one that never bootstraps is `rollback_failed`,
    both without polling `/health`; swap: bootout, `server` to
    `server.previous`, new folder to `server`, bootstrap, poll `/health` up to 15 times (an answer counts only while
    `launchctl print` shows the server running and its pid is the only listener `lsof` shows on port 8100); rolls
    back when it does not answer, and (as `swap_failed`) when the marker can't be updated. Self-update (all inside
    `swap()` after the signal trap): before the bootout it stages the release's `$WORK/out/$TOP/updater.sh` (a regular
    file of at most 256 KiB whose first line is exactly `#!/bin/sh`; `ROOT`/`HOME` without control characters) as
    `<support>/.updater.XXXXXX` (`0700`) and the `updater_plist` output (`0644`); after the new server folder is in
    place and before the bootstrap it copies the installed `updater.sh` and updater plist to `<support>/updater.sh.previous`
    (`0700`) and `<support>/updater.plist.previous` (`0644`), then renames the staged files over `<support>/updater.sh`
    and `~/Library/LaunchAgents/local.controlroom.updater.plist` (every write a rename). Every rollback (through
    `roll_back`) renames the `.previous` copies back, only for files this run replaced. It never bootouts, bootstraps or
    runs the updater itself. When the release's copy is not used it logs `<UTC> updater_kept missing|bad|write_failed`
    before the final line (a failed write puts back what it renamed) and the server update goes on. A `state.json` over
    64 KiB counts as a running job. `valid_tag` (`v`+SemVer, `-develop.N` allowed, no build
    metadata), `latest_tag`, `download`, `check_and_extract`, `fingerprint_file`, `verify_signature`, `xml_escape`,
    `updater_plist`, `number_greater`, `text_greater`, `semver_newer`, `channel_tag` and `develop_tag` are byte-identical
    to `launch-agent.sh` (a test compares them). The channel comes from `settings.json` (at most 64 bytes).
  - `.github/workflows/pull-request.yml` and `.github/scripts/pr-tests-result.sh` (the `PR tests` check);
    `.github/workflows/release.yml` and `.github/scripts/release-version.sh` (title `release vX.Y.Z` to `X.Y.Z`;
    existing tags on stdin), `.github/scripts/develop-version.sh` (run number to the next `-develop.<run>`
    version; tags on stdin), `.github/scripts/old-prereleases.sh` (version to the `-develop` tags at or below
    it; tags on stdin) and `.github/scripts/signing-cert.sh` (prints the fingerprint from `signing-cert.sha1`,
    nothing when it is missing, exit 1 when invalid), `.github/scripts/signing-keychain.sh` (`add|remove <keychain>`
    on the `security list-keychains -d user` search list, keeping the others in order; `check <keychain> <sha1>`
    through `find-identity -p codesigning` without `-v`; never prints `security`'s output, no password argument; exit 1
    on a `security` failure, 2 on wrong usage); `.github/signing/entitlements.plist`.
- **Style:** C# like Context: file-scoped namespaces, `internal sealed` unless a type must be public, no
  primary constructors, no `var`, braces on every body, camelCase private fields without `_`; the build
  stays at 0 warnings. The web app is mobile first (iPhone width), works in light and dark mode and uses
  fixed error texts, never exception messages.
- **Git:** `develop` is the working branch: factory work branches off it as `factory/<job-id>` and is merged back with `--no-ff`. `main` holds releases only and is pushed to only for a new release.

## Docs
- `docs/backlog.md`: GitHub backlogs (#193): what is read from RoomKit's watcher, when job.py runs, the failure
  states and texts, which writes go through job.py and which are refused.
- `docs/usage.md`: the plan usage card on the Jobs board (#26): where `/api/usage` reads PRWatch's report, the
  answer's fields, the rounding and age rules, the card's texts and when it refreshes.
- `docs/app-icon.md`: the app icon (#206): its design source, the crop numbers, how to remake the icons with
  `design/make-icons.swift`, and the cache bump every icon change needs.
- `docs/live-changes.md`: what `GET /api/changes` sends (#908): RoomKit's prints, the claims-only `factory` entry with
  its constant `backlog`/`stories` prints and why, how live.js uses it, and the units `ChangeFingerprint`,
  `ChangesEndpoint` and `live.js` (with the script order).
- `docs/job-page.md`: the job page's status line (#901): where `#job-status` sits, that it mirrors `#board-status`,
  when it changes; also `JobEndpoint`, `JobAction`, `JobActEndpoint` and `act.js` (the decision section, its hooks,
  `room.css` and hand fixture).
- `docs/server-port.md`: running a second server on a free loopback port (#925): what `--urls`/`ASPNETCORE_URLS`
  accept, what is refused, what follows the port and how the tests keep `RoomContext` safe.
- `docs/search.md`: where search gets its project (#222): RoomKit 0.8.0's `setRoomKitSearchProject`, fed by the
  Backlogs picker through `syncSearchProject`, when it runs, that `""` means All projects, the picker's
  stored choice and place (#214), story links and the hand fixture; also `SearchEndpoint` and `search.js`.
- `docs/jobs-filter.md`: the Project drop-down on the Jobs page (#1036): where its list comes from, the stored choice and
  its fallback, the no-jobs texts, what a live refresh may change and the hand fixture.
- `docs/estimates.md`: the factory estimate on backlog rows and the story page (#1030): where RoomKit gets it, the files
  read, the texts and rounding, what counts as malformed, when it refreshes and the linked-`factory` limit.
- `docs/severity.md`: the severity pill of security items (#188): where the level comes from, its markup and colours,
  where it shows and the hand fixture.
- `docs/project-status.md`: the project status line on Backlogs (#25, #224): what it shows, the `/api/status` fields,
  that no git runs, and why it does not compare `develop` with `main`; also `ProjectStatusEndpoint` and `status.js`.
- `docs/server-units.md`: the split between RoomKit and ControlRoom, and the shared server units: `Program.cs`,
  `ServerApp`, the token, `HostCheck`, project discovery, safe file reads and writes, `PrivateFolder`, `UnixOwner`.
- `docs/web-app.md`: the web app shell: `room.js` (with `CacheVersion`), `index.html`, `app.css`, `token.js`, the routing
  in `app.js`, `sw.js`, the manifest and the icons.
- `docs/backlog-units.md`: the backlog and story server units, from `BacklogReader` to `TasksEndpoint`, with
  `ClaimWatcher`, `ProjectGit`, `BacklogWorktree` and `POST /api/backlog/change`.
- `docs/backlog-page.md`: the Backlogs, story and Capture views: `app.js` (backlogs and story), `edit.js`, `counts.js`
  (the tab badges) and `capture.js`.
- `docs/jobs-board.md`: the Jobs board: `JobReader`, `BoardEndpoint` and `board.js` (cards, times, agents, the version
  line and the update settings).
- `docs/push.md`: the app badge (#476), the push server units from `PushCrypto` to `PushTestLimiter`, and `push.js`.
- `docs/updates.md`: the version and update units, from `AppVersion` to `UpdateResult`.
- `docs/history.md`: the History view: `HistoryEndpoint` and `history.js`.
- `docs/health.md`: `GET /health`, the doctor report (`DoctorCheck`, `DoctorEndpoint`) and `doctor.js`.
- `docs/releases.md`: the release blocks on Backlogs: `ReleasesEndpoint` and `releases.js`.
- `docs/week.md`: the This week view: `WeekEndpoint` and `week.js`.
- `docs/tests.md`: `RepoCopy`, what the test classes run, and the shared fixtures and fakes.
- `docs/claude-md-migration.md`: where each part of the old `CLAUDE.md` text went.
- `docs/decisions/README.md`: the index of the decision records (`docs/decisions/NNN-<slug>.md`) that `/factory grill` writes; read the records whose item or topic your job touches.
- `docs/security-checklist.md`: the security points every spec and build of this project is checked against.

## Lessons
- Only use RoomKit types that are public in the pinned package; if a change needs an internal one, add a RoomKit item and release first.
- When page CSS or markup uses a RoomKit variable or class, check it exists in the pinned RoomKit app.css and name it in build.md.
- When starting a child process, give it only the environment it needs; keep tokens out of children that don't use them, and say in build.md what they inherit.
- When the spec asks for a browser check, run the server on a free port (not 8100) and check the page; say in build.md what you saw.
- When a test pins served JS or script text, match statements with whitespace collapsed, never exact line breaks or indentation.
- Before you commit, check that no line you added or changed is over 120 characters, in tests and in CLAUDE.md, and rewrap it.
- When you change a behaviour, search CLAUDE.md and docs/ for sentences that describe it and correct each one in the same commit.
