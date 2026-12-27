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
  files together (`RoomKitPinTests` checks they match).
  Before the first `dotnet build` or `dotnet test` on a Mac, and after a RoomKit bump, run `scripts/restore.sh` once
  (token in the Keychain item `roomkit-nuget`, account `$USER`).
- **Releases:** `.github/workflows/release.yml` makes a release from a merged `release vX.Y.Z` pull request into `main`
  and a prerelease from every push to `develop`. Read `docs/release-workflow.md` before touching releases or `.github/`.
- **Pull requests:** `.github/workflows/pull-request.yml` tests every pull request into `develop` or `main` (check
  `PR tests`): `docs/pull-requests.md`.
- **Scripts:** start at login, install, restore and update (`scripts/`): `docs/scripts.md`.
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
    - `scripts/`: `docs/scripts.md`. `.github/`: `docs/release-workflow.md` and `docs/pull-requests.md`. Every other
      feature file is under `## Docs`.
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
- `docs/updates.md`: the version and update units, from `AppVersion` to `UpdateResult`, and what the `version` command,
  `GET /api/version` and `GET /api/update` answer.
- `docs/roomkit-package.md`: the `RoomKit` package: `nuget.config`, the read credential for restore, its web files and
  what RoomKit's core and `FactoryModule` hold.
- `docs/running.md`: running the server by hand: the factory root, a browser check on a free port, `--PushSubject` and
  `--TailnetHost`.
- `docs/scripts.md`: start at login and the scripts: `launch-agent.sh`, `restore.sh`, `updater.sh` and the
  `roomkit:app` block.
- `docs/release-workflow.md`: `release.yml` job by job (versions, test parts, signing, checksums, attestation, pruning),
  the Windows release and the `.github/scripts/` files.
- `docs/pull-requests.md`: `pull-request.yml`, the required `PR tests` check and `.github/CODEOWNERS`.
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
