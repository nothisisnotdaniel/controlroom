# Where the CLAUDE.md text went

`CLAUDE.md` is being split into `docs/` files (decision record 002). Each section here lists the pieces of one old part
in their old order: the first words of the piece and the file that holds it now, word for word at the move.

## Layout (#237)

The Layout part of `CLAUDE.md` as of commit `fc66f24`. A piece runs up to the first words of the next row.

| Piece starts with | File |
|---|---|
| - `ControlRoom.slnx`, `Directory.Build.props` | `CLAUDE.md` |
| - Since #386 the units below are split | `docs/server-units.md` |
| - `wwwroot/room.js` (ControlRoom) | `docs/web-app.md` |
| - App badge (#476) | `docs/push.md` |
| - Scripts: every app value | `docs/scripts.md` |
| - `src/ControlRoom.Server/`: `Program.cs` | `docs/server-units.md` |
| `ServerApp` (builds the app | `docs/server-units.md` |
| `AccessToken` (token file | `docs/server-units.md` |
| `TokenCommand` (`token` | `docs/server-units.md` |
| `HostCheck` (allowed | `docs/server-units.md` |
| `ServerEndpoint` (the one listen address) | `docs/server-units.md` |
| `FactoryRootLocator`, `ProjectFinder` (project discovery) | `docs/server-units.md` |
| `SafeFileReader` (no-follow | `docs/server-units.md` |
| `SafeFileWriter` (temp file | `docs/server-units.md` |
| `BacklogReader` (safe | `docs/backlog-units.md` |
| `BacklogParser` (lines to entries | `docs/backlog-units.md` |
| `BacklogWaiting` (the Ready/Waiting rule | `docs/backlog-units.md` |
| `BacklogPlan` (the rule of | `docs/backlog-units.md` |
| `BacklogsEndpoint` (`GET | `docs/backlog-units.md` |
| `ClaimWatcher` (#409 | `docs/backlog-units.md` |
| `BacklogEditor` (`EditableText` | `docs/backlog-units.md` |
| `ProjectGit` (fixed-argument | `docs/backlog-units.md` |
| `BacklogWorktree` (the `backlog` branch | `docs/backlog-units.md` |
| `BacklogSource` (where | `docs/backlog-units.md` |
| `BacklogChangeEndpoint` (`POST | `docs/backlog-units.md` |
| `StoryReader` (fenced read | `docs/backlog-units.md` |
| `StoryCategory` (the story's | `docs/backlog-units.md` |
| `StoryMarkdown` (Markdown | `docs/backlog-units.md` |
| `StoryEndpoint` (`GET | `docs/backlog-units.md` |
| `InboxEndpoint` (`GET | `docs/backlog-units.md` |
| `TasksEndpoint` (`GET | `docs/backlog-units.md` |
| `HistoryEndpoint` (`GET | `docs/history.md` |
| `SearchEndpoint` (`GET | `docs/search.md` |
| `JobReader` (`factory/jobs | `docs/jobs-board.md` |
| `BoardEndpoint` (`GET | `docs/jobs-board.md` |
| `ChangeFingerprint` (SHA-256 | `docs/live-changes.md` |
| `ChangesEndpoint` (`GET | `docs/live-changes.md` |
| `JobEndpoint` (`GET | `docs/job-page.md` |
| `JobAction` (the `human.json` schema | `docs/job-page.md` |
| `JobActEndpoint` (`POST | `docs/job-page.md` |
| `PushCrypto` (RFC 8291 | `docs/push.md` |
| `PrivateFolder` (the `0700` folder | `docs/server-units.md` |
| `PushStore` (`push-keys.json` | `docs/push.md` |
| `PushSender` (`PushPayload` | `docs/push.md` |
| `PushWatcher` (hosted service | `docs/push.md` |
| `PushEndpoint` (`GET | `docs/push.md` |
| `PushTestLimiter` (one test send | `docs/push.md` |
| `UnixOwner` (`geteuid` | `docs/server-units.md` |
| `AppVersion` (informational | `docs/updates.md` |
| `VersionCommand` (`version`) | `docs/updates.md` |
| `VersionEndpoint` (`GET | `docs/updates.md` |
| `UpdateCheck` (`SemVer` | `docs/updates.md` |
| `UpdateEndpoint` (`GET | `docs/updates.md` |
| `UpdateSettingsStore` (`settings.json`) | `docs/updates.md` |
| `UpdateResult` (`update-result.json` | `docs/updates.md` |
| `HealthEndpoint` (`GET | `docs/health.md` |
| `DoctorCheck` (the health report | `docs/health.md` |
| `DoctorEndpoint` (`GET | `docs/health.md` |
| `ProjectStatusEndpoint` (`GET | `docs/project-status.md` |
| `ReleasesEndpoint` (`GET | `docs/releases.md` |
| `WeekEndpoint` (#192 | `docs/week.md` |
| `wwwroot/` (`index.html` (the header | `docs/web-app.md` |
| `app.css` (the bar is fixed | `docs/web-app.md` |
| `token.js` (stored token | `docs/web-app.md` |
| `app.js` (the `factory` section (#147) | `docs/backlog-page.md` |
| routing (`showView` first | `docs/web-app.md` |
| backlogs (each readable project's | `docs/backlog-page.md` |
| story (the same chip under the title | `docs/backlog-page.md` |
| `edit.js` (per-project edit mode | `docs/backlog-page.md` |
| `board.js` (jobs board and job page | `docs/jobs-board.md` |
| `live.js` (the one `setInterval` | `docs/live-changes.md` |
| `act.js` (the "Your decision" section | `docs/job-page.md` |
| `counts.js` (#135 | `docs/backlog-page.md` |
| `search.js` (search at the top | `docs/search.md` |
| `capture.js` (the `#capture` view | `docs/backlog-page.md` |
| `history.js` (the `#history` view | `docs/history.md` |
| `doctor.js` (the `#doctor` view | `docs/health.md` |
| `status.js` (a `div.project-status` line | `docs/project-status.md` |
| `releases.js` (a `div.project-release` block | `docs/releases.md` |
| `week.js` (#192 | `docs/week.md` |
| `push.js` (Notifications section | `docs/push.md` |
| `sw.js` (service worker | `docs/web-app.md` |
| `manifest.webmanifest`, `icons/` (opaque | `docs/web-app.md` |
| - `scripts/launch-agent.sh`: POSIX | `docs/scripts.md` |
| - `scripts/restore.sh`: POSIX | `docs/scripts.md` |
| - `scripts/updater.sh`: POSIX | `docs/scripts.md` |
| - `.github/workflows/pull-request.yml` and | `docs/release-workflow.md` |
| - `RepoCopy` copies | `docs/tests.md` |
| - `tests/ControlRoom.Server.Tests/`: one test class | `docs/tests.md` |

## Stack, releases, pull requests and scripts (#238)

The Stack, Releases, Pull requests and Windows releases parts of `CLAUDE.md` and the script and workflow bullets of its
Layout part, as of commit `90ed012`. A piece runs up to the first words of the next row.

| Piece starts with | File |
|---|---|
| - **Stack:** .NET 10 | `CLAUDE.md` |
| `nuget.config` clears inherited sources | `docs/roomkit-package.md` |
| Before the first `dotnet build` | `CLAUDE.md` |
| Its web files are static web assets | `docs/roomkit-package.md` |
| Run: `dotnet run | `docs/running.md` |
| Start at login: | `docs/scripts.md` |
| `dotnet run --project src/ControlRoom.Server -- version` | `docs/updates.md` |
| - **Releases:** | `docs/release-workflow.md` |
| - **Pull requests:** | `docs/pull-requests.md` |
| - **Windows releases:** | `docs/release-workflow.md` |
| - Scripts: every app value | `docs/scripts.md` |
| - `scripts/launch-agent.sh`: POSIX | `docs/scripts.md` |
| - `scripts/restore.sh`: POSIX | `docs/scripts.md` |
| - `scripts/updater.sh`: POSIX | `docs/scripts.md` |
| - `.github/workflows/pull-request.yml` and | `docs/release-workflow.md` |

## Safety rules (#239)

The Safety rules part of `CLAUDE.md` as of commit `f5573b4`. A piece runs up to the first words of the next row.
`CLAUDE.md` keeps one short line for each moved rule.

| Piece starts with | File |
|---|---|
| - **Safety rules:** | `CLAUDE.md` |
| - Estimates (#1030 | `docs/estimates.md` |
| - GitHub backlogs (#193 | `docs/backlog.md` |
| - The server never runs a shell command | `docs/server-safety.md` |
| - Plan usage (#26 | `docs/usage.md` |
| - This week (#192, #202 | `docs/week.md` |
| - Other machines' item claims (#409 | `docs/backlog-units.md` |
| - The factory's own backlog (#147 | `docs/backlog-writes.md` |
| - Paths come only from | `docs/server-safety.md` |
| - Writes are limited to | `docs/backlog-writes.md` |
| - `POST /api/job/act` (body | `docs/job-page.md` |
| - Text from files (backlog lines | `docs/server-safety.md` |
| - Push files live next to | `docs/push.md` |
| - Backlog worktrees live in | `docs/backlog-writes.md` |
| - Update files live in | `docs/updates.md` |
| - The only outbound calls are | `docs/server-safety.md` |
| - Scripts (`launch-agent.sh` | `docs/scripts.md` |
| - Release signing (self-signed | `docs/release-workflow.md` |
