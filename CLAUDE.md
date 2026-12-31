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
  (DNS-rebinding defence): the whole `Host` must be exactly `127.0.0.1:8100`, `localhost:8100` (the given port instead
  with `--urls`) or the `--TailnetHost <mac>.<tailnet>.ts.net` name (no port, ignoring case), or with `--TailnetPort
  <port>` (1–65535, only with `TailnetHost`) that name with exactly `:<port>` too, else `421 {"error":"bad_host"}`
  before the method check and token gate; an invalid `TailnetHost` or `TailnetPort` stops the server; the request log
  category (`Microsoft.AspNetCore.Hosting.Diagnostics`) is at `Warning` so a `Host` is never logged. Every `/api/`
  request (read or write) needs `Authorization: Bearer <token>` (else `401 {"error":"unauthorized"}`); the static app
  shell stays public, and so does `GET|HEAD /health`, which returns only `{"version":"…"}` (`no-store`, still behind
  `HostCheck` and the method rule) for the updater, and `GET|HEAD /week-counts.json`, which gives only this week's plan
  dates and task counts (`docs/server-safety.md`). The one token (32 random bytes, base64url, 43 chars) lives in
  `~/Library/Application Support/ControlRoom/access-token` (folder `0700`, file `0600`, outside the factory root;
  `--TokenFile <path>` overrides it) and is read on every request. On Windows the default token path is
  `%LOCALAPPDATA%\ControlRoom\access-token`. The token and its private folder must have the current SID as owner and no
  grants to another SID. `.\controlroom.exe token` prints it. `dotnet run --project src/ControlRoom.Server -- token`
  prints it (creating it when missing), `-- token --new` replaces it; a symlinked, loose-mode or invalid file stops the
  server until `token --new`. The token is never logged, put in a URL or cached by the service worker.
- **Safety rules:** read the named docs file before you change code that a rule covers.
  - Estimates (#1030): the server never runs job.py for the estimate: `docs/estimates.md`.
  - GitHub backlogs (#193): job.py runs only through RoomKit's `IJobPyRunner`, with a fixed argument list and no
    shell. Requests read only the watcher's memory; file projects never run job.py: `docs/backlog.md`.
  - The server never runs a shell command, `claude` or any program built from request input. Git runs only with a
    fixed argument list, never through a shell, and never commits or pushes in the factory's root checkout:
    `docs/server-safety.md`.
  - Plan usage (#26): reads one file, PRWatch's `status.json`; no process, no network call, no credential:
    `docs/usage.md`.
  - This week (#192, #202): reads, never writes; no Python and no job.py. It reads only regular files up to a size
    cap, never a link, and runs only two read-only git calls per release line. Every failure gives the fixed
    `week_failed` error, with no path, exception or git output: `docs/week.md`.
  - Other machines' item claims (#409): read only by the background service, never by a request; it never pushes,
    deletes or writes a claim: `docs/backlog-units.md`.
  - The factory's own backlog (#147): edits go only into the develop worktree or the `backlog` branch's worktree,
    never into the root checkout or `main`: `docs/backlog-writes.md`.
  - Paths come only from the discovered project list and the jobs folder, never from a request; names from a request
    are matched against that list: `docs/server-safety.md`.
  - Writes are limited to a project's or the factory's `backlog.md` and its story files, only through
    `POST /api/backlog/change`: only when both are clean, checked against the version the client saw, atomic, never
    through a symlink. The only other file the server writes in the factory root is a job's `human.json`:
    `docs/backlog-writes.md`.
  - `POST /api/job/act` writes or deletes only a job's `human.json` and runs nothing. `id` is matched exactly against
    the listed job folders, never joined into a path; the note is never passed to a shell: `docs/job-page.md`.
  - Text from files is shown as text, never as raw HTML; Markdown is rendered with raw HTML turned off:
    `docs/server-safety.md`.
  - Push files live next to the token file, never in the factory root: `0600` in a `0700` folder owned by the user.
    The VAPID key is a secret like the token. A symlinked, loose-mode or invalid file or folder is refused and never
    overwritten: `docs/push.md`.
  - Backlog worktrees live in `worktrees/` in the token file's folder: `0700`, owned by the user, never a symlink:
    `docs/backlog-writes.md`.
  - Update files live in the token file's folder, with the same rules as push files. `update-result.json` and
    `last-check` are written only by the updater, never by the server: `docs/updates.md`.
  - The server's only outbound calls: Web Push to the three allowed push hosts, the fixed GitHub update check, and
    git's push of `develop` after a backlog edit and its read-only claim reads. Endpoints, keys and the token are
    never logged; a push payload never holds record or backlog text: `docs/server-safety.md`.
  - The launch-agent and updater scripts (`.sh`, `.ps1`) never read the access token. They make only the network calls
    listed in `docs/scripts.md`, without `Authorization`.
  - Release signing is off until `signing-cert.sha1` is committed; a file that is present but invalid always fails.
    The private key is only in the secrets and a per-run temp keychain. The pin is not tamper protection:
    `docs/release-workflow.md`.
- **Stack:** .NET 10 ASP.NET Core minimal API (`Microsoft.NET.Sdk.Web`, only the `RoomKit` package) serving a plain
  HTML/CSS/JS web app from its own `wwwroot` (no CDN, no build step, strict CSP), xUnit tests with
  `Microsoft.AspNetCore.Mvc.Testing` to host the app in memory. No new package without a reason in the spec.
  Since #386 the shared core is the class library RoomKit (namespace `RoomKit`): everything that is not about this
  factory's job format. Since #151 it lives in its own repo `nothisisnotdaniel/roomkit` and ControlRoom uses the
  package `RoomKit` from GitHub Packages (`https://nuget.pkg.github.com/nothisisnotdaniel/index.json`; docs:
  `https://github.com/nothisisnotdaniel/roomkit/blob/main/docs/roomkit.md`), pinned to one exact version
  (`<PackageReference Include="RoomKit" Version="0.9.0" GeneratePathProperty="true" />`) in both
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
- **Git:** `develop` is the working branch: factory work branches off it as `factory/<job-id>` and is merged back with
  `--no-ff`. `main` holds releases only and is pushed to only for a new release.

## Docs
- `docs/backlog.md`: GitHub backlogs (#193): what is read from RoomKit's watcher, when job.py runs, the failure
  states and texts, which writes go through job.py and which are refused; its safety rule.
- `docs/usage.md`: the plan usage card on the Jobs board (#26): where `/api/usage` reads PRWatch's report, the
  answer's fields, the rounding and age rules, the card's texts, when it refreshes and its safety rule.
- `docs/app-icon.md`: the app icon (#206): its design source, the crop numbers, how to remake the icons with
  `design/make-icons.swift`, and the cache bump every icon change needs.
- `docs/live-changes.md`: what `GET /api/changes` sends (#908): RoomKit's prints, the claims-only `factory` entry with
  its constant `backlog`/`stories` prints and why, how live.js uses it, and the units `ChangeFingerprint`,
  `ChangesEndpoint` and `live.js` (with the script order).
- `docs/job-page.md`: the job page's status line (#901): where `#job-status` sits, that it mirrors `#board-status`,
  when it changes; also `JobEndpoint`, `JobAction`, `JobActEndpoint` and `act.js` (the decision section, its hooks,
  `room.css` and hand fixture) and the rule for what a decision may write.
- `docs/server-port.md`: running a second server on a free loopback port (#925): what `--urls`/`ASPNETCORE_URLS`
  accept, what is refused, what follows the port and how the tests keep `RoomContext` safe.
- `docs/search.md`: where search gets its project (#222): RoomKit 0.8.0's `setRoomKitSearchProject`, fed by the
  Backlogs picker through `syncSearchProject`, when it runs, that `""` means All projects, the picker's
  stored choice and place (#214), story links and the hand fixture; also `SearchEndpoint` and `search.js`.
- `docs/jobs-filter.md`: the Project drop-down on the Jobs page (#1036): where its list comes from, the stored choice
  and its fallback, the no-jobs texts, what a live refresh may change and the hand fixture.
- `docs/estimates.md`: the factory estimate on backlog rows and the story page (#1030): where RoomKit gets it, the files
  read, the texts and rounding, what counts as malformed, when it refreshes, which links
  are never followed and the safety rule.
- `docs/severity.md`: the severity pill of security items (#188): where the level comes from, its markup and colours,
  where it shows and the hand fixture.
- `docs/project-status.md`: the project status line on Backlogs (#25, #224): what it shows, the `/api/status` fields,
  that no git runs, and why it does not compare `develop` with `main`; also `ProjectStatusEndpoint` and `status.js`.
- `docs/server-safety.md`: what the server may run (git calls), where paths come from, how text is shown and the only
  outbound calls.
- `docs/backlog-writes.md`: where backlog edits are written and committed, `POST /api/backlog/change` action by action,
  the factory's own backlog and the `backlog` worktrees.
- `docs/server-units.md`: the split between RoomKit and ControlRoom, and the shared server units: `Program.cs`,
  `ServerApp`, the token, `HostCheck`, project discovery, safe file reads and writes, `PrivateFolder`, `UnixOwner`.
- `docs/web-app.md`: the web app shell: `room.js` (with `CacheVersion`), `index.html`, `app.css`, `token.js`, the
  routing in `app.js`, `sw.js`, the manifest and the icons.
- `docs/backlog-units.md`: the backlog and story server units, from `BacklogReader` to `TasksEndpoint`, with
  `ClaimWatcher`, `ProjectGit`, `BacklogWorktree` and `POST /api/backlog/change`; the rule for claim reads.
- `docs/backlog-page.md`: the Backlogs, story and Capture views: `app.js` (backlogs and story), `edit.js`, `counts.js`
  (the tab badges) and `capture.js`.
- `docs/jobs-board.md`: the Jobs board: `JobReader`, `BoardEndpoint` and `board.js` (cards, times, agents, the version
  line and the update settings).
- `docs/push.md`: the app badge (#476), the push server units from `PushCrypto` to `PushTestLimiter`, `push.js` and
  the rule for the push files.
- `docs/updates.md`: the version and update units, from `AppVersion` to `UpdateResult`, and what the `version` command,
  `GET /api/version` and `GET /api/update` answer; the rule for the update files.
- `docs/roomkit-package.md`: the `RoomKit` package: `nuget.config`, the read credential for restore, its web files and
  what RoomKit's core and `FactoryModule` hold.
- `docs/running.md`: running the server by hand: the factory root, a browser check on a free port, `--PushSubject` and
  `--TailnetHost`.
- `docs/scripts.md`: start at login and the scripts: `launch-agent.sh`, `restore.sh`, `updater.sh` and the
  `roomkit:app` block; what the scripts may read and which network calls they make.
- `docs/release-workflow.md`: `release.yml` job by job (versions, test parts, signing, checksums, attestation, pruning),
  the Windows release, the `.github/scripts/` files and the signing rule.
- `docs/pull-requests.md`: `pull-request.yml`, the required `PR tests` check and `.github/CODEOWNERS`.
- `docs/history.md`: the History view: `HistoryEndpoint` and `history.js`.
- `docs/health.md`: `GET /health`, the doctor report (`DoctorCheck`, `DoctorEndpoint`) and `doctor.js`.
- `docs/releases.md`: the release blocks on Backlogs: `ReleasesEndpoint` and `releases.js`.
- `docs/week.md`: the This week view: `WeekEndpoint`, `week.js`, the token-free `/week-counts.json` and
  what the reader may read.
- `docs/tests.md`: `RepoCopy`, what the test classes run, the shared fixtures and fakes, and the `CLAUDE.md` size test.
- `docs/claude-md-migration.md`: where each part of the old `CLAUDE.md` text went.
- `docs/decisions/README.md`: the index of the decision records (`docs/decisions/NNN-<slug>.md`) that `/factory grill`
  writes; read the records whose item or topic your job touches.
- `docs/security-checklist.md`: the security points every spec and build of this project is checked against.

## Lessons
- Only use RoomKit types that are public in the pinned package; if a change needs an internal one, add a RoomKit item
  and release first.
- When page CSS or markup uses a RoomKit variable or class, check it exists in the pinned RoomKit app.css and name it in
  build.md.
- When starting a child process, give it only the environment it needs; keep tokens out of children that don't use them,
  and say in build.md what they inherit.
- When the spec asks for a browser check, run the server on a free port (not 8100) and check the page; say in build.md
  what you saw.
- When a test pins served JS or script text, match statements with whitespace collapsed, never exact line breaks or
  indentation.
- Before you commit, check that no line you added or changed is over 120 characters, in tests and in CLAUDE.md, and
  rewrap it.
- When you change a behaviour, search CLAUDE.md and docs/ for sentences that describe it and correct each one in the
  same commit.
