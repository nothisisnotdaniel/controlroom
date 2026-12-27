# Scripts

Start at login and the scripts in `scripts/`.
Moved word for word from the Stack and Layout parts of `CLAUDE.md` (#238).
What the scripts may read and call is in the last section; the scripts in `.github/` are in `docs/release-workflow.md`.

## Start at login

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

## The scripts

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

## What the scripts may read and call

Moved word for word from the Safety rules part of `CLAUDE.md` (#239).
"The release list `GET` above" is in the outbound calls rule in `docs/server-safety.md`.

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
