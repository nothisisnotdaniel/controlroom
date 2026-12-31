# Server units

The shared server units and how they are split between RoomKit and ControlRoom.
Moved word for word from the Layout part of `CLAUDE.md` (#237).
The units of one feature are in that feature's file (see `## Docs` in `CLAUDE.md`).

## The RoomKit and ControlRoom split

"The units below" are the units in this file and in the feature files.

- Since #386 the units below are split, and since #151 the RoomKit half is the `RoomKit` package (its own repo):
  RoomKit holds `RoomKitApp` (was `ServerApp`'s build: Kestrel, headers, `HostCheck`, the method rule with the POST
  allow-list built from RoomKit's routes plus the app's `RoomRoutes.MapPost` routes (fixed `/api/` paths only), the
  token gate, static files, push and update services, the `version` and `token` commands; without the module a
  `HiddenFileProvider` hides the module's web files), `FactoryModule` (#153: the opt-in factory root, services,
  endpoints, `POST /api/backlog/change` and web files), `RoomServices` (`AddPushSource` hook before the host is
  built), `IPushSource` and `PushEvent` (an app's own `{"kind","title","tag"}` pushes), `FactoryPushSource` (the job
  and backlog events), `RoomKitOptions`, `IJobFormat` (`RoomJob`, `RoomJobFolder`), `RoomRoutes`, `RoomContext` (the
  process-wide options and job format; the core-only `Use(options)` makes `Jobs` throw) and the shared units
  `AccessToken`, `TokenCommand`, `HostCheck`, `ServerEndpoint`, `FactoryRootLocator`, `ProjectFinder`,
  `SafeFileReader`, `SafeFileWriter`, `BacklogReader`, `BacklogParser`, `BacklogWaiting`, `BacklogPlan`,
  `BacklogsEndpoint`, `BacklogEditor`, `ProjectGit`, `ClaimWatcher`, `BacklogWorktree`, `BacklogSource`,
  `BacklogChangeEndpoint`, `StoryReader`, `StoryCategory`, `StoryMarkdown`, `StoryEndpoint`, `InboxEndpoint`,
  `TasksEndpoint`, `HistoryEndpoint`, `SearchEndpoint`, `ChangeFingerprint`, `PushCrypto`, `PrivateFolder`,
  `PushStore`, `PushSender`, `PushWatcher`, `PushEndpoint`, `PushTestLimiter`, `UnixOwner`, `AppVersion`,
  `VersionCommand`, `VersionEndpoint`, `UpdateCheck`, `UpdateEndpoint`, `UpdateSettingsStore`, `UpdateResult`,
  `HealthEndpoint`, `DoctorCheck`, `DoctorEndpoint` and `FactoryBacklog` (the factory's develop worktree,
  `FactorySource`, `JobRunning`), reading jobs only through `IJobFormat`; its web files (the package's
  `staticwebassets/`) are `app.css`, `sw.js`, `token.js`, `push.js`, `edit.js`, `counts.js`, `search.js`,
  `capture.js`, `history.js`, `doctor.js` and `live.js`, and the package's `scripts/` hold the neutral
  `launch-agent.sh`, `updater.sh`, `launch-agent.ps1` and `updater.ps1`. `src/ControlRoom.Server/` keeps `Program.cs`,
  a thin `ServerApp`, `ControlRoomApp`, `StateJsonJobFormat`, `JobReader`, `JobAction`, `JobActEndpoint`,
  `BoardEndpoint`, `ChangesEndpoint`, `JobEndpoint`, `ProjectStatusEndpoint`, `ReleasesEndpoint`, `WeekEndpoint`,
  `TokenFreeWeekCounts` (with `PlanCountsCache`), `PlanUsageReader`, `UsageEndpoint`, and in `wwwroot/`
  `index.html`, `manifest.webmanifest`, `icons/`, `app.js`, `board.js`, `act.js`, `status.js`, `releases.js`,
  `week.js`, `usage.js`, `room.js` and `room.css`.

## Start, access and file units

- `src/ControlRoom.Server/`: `Program.cs` (entry; `token` runs `TokenCommand`, `version` runs `VersionCommand`),
- `ServerApp` (builds the app: Kestrel, headers, the `HostCheck`, GET/HEAD only (POST only on `/api/backlog/change`,
  `/api/job/act`, `/api/update/settings` and the four `/api/push/*` POST routes), the `/api/` token gate, static
  files, endpoints, push services),
- `AccessToken` (token file path, create, safe read, atomic replace, constant-time check),
- `TokenCommand` (`token`, `token --new`),
- `HostCheck` (allowed `Host` values, `TailnetHost` rule, fixed `421` body),
- `ServerEndpoint` (the one listen address),
- `FactoryRootLocator`, `ProjectFinder` (project discovery),
- `SafeFileReader` (no-follow, regular-file, size-capped text or bytes read, SHA-256 version; `OpenFolder` +
  `ReadBytesAt` read one name relative to a folder opened with `O_NOFOLLOW | O_DIRECTORY`, through `openat(...,
  O_NOFOLLOW)`, managed check-then-open on Windows),
- `SafeFileWriter` (temp file in the same folder, then rename; refuses a symlinked target or folder),

## The private folder

The folder next to the token file that holds the push and update files.

- `PrivateFolder` (the `0700` folder next to the token file: no-follow `0600` reads, atomic writes,
  `EnsureFolder`/`IsReady`, `PrivateFileException`),
- `UnixOwner` (`geteuid`, `lstat` uid via P/Invoke),
