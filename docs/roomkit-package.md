# The RoomKit package

How ControlRoom gets the `RoomKit` package and what the app takes from it.
Moved word for word from the Stack part of `CLAUDE.md` (#238), which keeps the pin rule and the first restore on a Mac.
`scripts/restore.sh` is in `docs/scripts.md`; which units are RoomKit's is in `docs/server-units.md`.

## Source and read credential

`nuget.config` clears inherited sources and maps `RoomKit` to the source `github` only and `*` to `nuget.org` only (no
credentials in the repo). Restore needs a read credential once per machine: a classic PAT with only `read:packages`,
stored as the env var `NuGetPackageSourceCredentials_github` (`Username=<user>;Password=<token>`, recommended) or as a
user-level NuGet source named `github`, never in the repo (README "RoomKit"); in CI the dotnet steps get
`GITHUB_TOKEN` that way.

## The app on RoomKit

"Its web files" are RoomKit's.

Its web files are static web assets at base path `/` (same URLs; a path in both the app's `wwwroot` and the package
fails the build; outside Development `RoomKitApp` loads them through the static web assets manifest).
`src/ControlRoom.Server` is the app on it: `ControlRoomApp` (`RoomKitOptions` with today's values,
`StateJsonJobFormat`, its endpoints), and `RoomKitApp.Run(args, options, Map, Module())` ends `Program.cs`
(`ControlRoomApp.Module()`, the one `FactoryModule` of both start paths). Since #153 RoomKit is a core (shell,
security, push with pluggable `IPushSource`s, updates; no job format, factory root or git) plus the opt-in
`FactoryModule` (factory root, backlog/job endpoints and web files, `BacklogWorktree`, the job/backlog push source,
`CaptureNote`); a core-only app answers 404 for the module's routes and files. ControlRoom uses RoomKit's public API
only (the package's `InternalsVisibleTo ControlRoom.Server.Tests` lets the tests reach internals).
