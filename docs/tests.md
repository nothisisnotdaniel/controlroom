# Tests

The test classes, fixtures and fakes.
Moved word for word from the Layout part of `CLAUDE.md` (#237).
The test command and the rules for test classes are under Test command in `CLAUDE.md`.

- `RepoCopy` copies `src/`, `nuget.config` and the root files to a temp folder for `dotnet publish` tests (restore
  there uses the global packages folder the test run's own restore filled); `tests/ControlRoom.Server.Tests/Develop/`
  holds develop's web file hashes and the develop copies of the files that lost lines to `room.js`
  (`WebAssetSplitTests`).
- `tests/ControlRoom.Server.Tests/`: one test class per unit or concern (`LaunchAgentScriptTests` runs the script with
  fake `launchctl`/`dotnet`/`curl`/`codesign` in a temp `HOME`, runs every `install --release` from its own copy of
  the scripts (`ScriptFixtures.BuildReleaseTree`, so the real `signing-cert.sha1` is never read) and builds release
  tarballs with `/usr/bin/tar`; `UpdaterScriptTests` (with its parts `UpdaterSelfUpdateTests.cs` and
  `UpdaterIntervalTests.cs`) runs `updater.sh` with fake `launchctl` (its `print` of the updater label answers `runs =
  N` and is logged apart)/`curl`/`sleep`/`mv`/`codesign` and a fake `date` (`+%s` prints a fixed epoch from a test
  file, every other call goes to `/bin/date`); `ScriptFixtures.UpdaterPlist` is the expected updater plist for both;
  `ScriptFixtures` holds the fake `codesign` and a `PATH` folder without it; `ReleaseWorkflowTests` reads
  `release.yml` as text and runs `.github/scripts/signing-cert.sh`; `PullRequestWorkflowTests` reads
  `pull-request.yml` as text and compares its test jobs with release.yml's (both use the shared YAML helpers in
  `WorkflowYaml`); `PrTestsResultScriptTests` runs `pr-tests-result.sh` (`CiScript.RunWithError`); `CodeOwnersTests`
  reads `.github/CODEOWNERS` and checks its one rule; `TestFilterScriptTests` runs `.github/scripts/test-filter.sh` on
  temp lists; `TestPartsGuardTests` runs it on the committed `.github/test-part-1.txt`; `SigningKeychainScriptTests`
  runs `signing-keychain.sh` with a fake `security` first on `PATH`; `RestoreScriptTests` runs a temp copy of
  `scripts/restore.sh` with fake `security` and `dotnet` first on `PATH`); `TempFactoryRoot` (`InitGit`, which writes
  its settings straight into `.git/config`, `AddBareRemote` and `Git` for a real local repo), `TempTokenFolder` and
  `ServerFactory` (own temp token file; `FactoryDevelopDir` (set before the host starts; default
  `<root>-factory-develop`, so no test sees a real one); `PrwatchStatusFile` (default a missing file under the root,
  so no test reads PRWatch's real `status.json`); clients send `Host: 127.0.0.1:8100`; optional tailnet name;
  `CreateTokenClient()` for API calls; `Push` fake push service, `Update` fake GitHub (`FakeUpdateHandler`),
  `CurrentVersion` (default `dev`), `JobPy` fake job.py runner (`FakeJobPy`), `Time` fixed clock whose timers fire
  only on `Advance` (it records their due time and period; `Zone` sets its `LocalTimeZone`, default UTC), `Logs`) are
  the shared fixtures; `PushFakes` holds `FakeTime`, `FakePushHandler`, `FakeUpdateHandler`, `PushReceiver` (test-side
  decrypt) and `LogCapture`.

## The size of `CLAUDE.md`

Every agent of every job reads the whole `CLAUDE.md`, so `DocsLayoutTests` fails when it is over 25 KB (25,600 bytes,
decision record 002, #239) and checks that each safety rule there is one short bullet that names its docs file. When
the size test fails, move detail into `docs/<topic>.md`; don't raise the limit.
