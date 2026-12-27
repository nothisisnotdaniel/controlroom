# Release workflow

How `.github/workflows/release.yml` tests, builds and publishes a release, and the scripts in `.github/scripts/`.
Moved word for word from the Releases, Windows releases and Layout parts of `CLAUDE.md` (#238).
The pull request checks are in `docs/pull-requests.md`; the release blocks on Backlogs are in `docs/releases.md`.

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
- **Windows releases:** CI tests the same release commit on `windows-latest` and macOS, each OS in two parallel
  parts (`windows-tests`, `macos-tests`); the `windows` job runs after `windows-tests` and in parallel with `macos`. The Windows ZIP contains
  the self-contained single-file `controlroom.exe`, both PowerShell scripts and `wwwroot`. CI runs the extracted
  executable and checks its version, health and served asset bytes, then reports the ZIP's SHA-256 (`zip_sha256`),
  which the `release` job checks before the common checksums and attestation.
  The Windows installer registers two limited, interactive tasks for the current SID. The updater verifies the ZIP,
  checks the configured interval and job stages, and swaps the whole server directory. It checks the task PID,
  listener and health version before writing the marker and result. See the Windows section in `README.md`.

## Files

- `.github/workflows/pull-request.yml` and `.github/scripts/pr-tests-result.sh` (the `PR tests` check);
  `.github/workflows/release.yml` and `.github/scripts/release-version.sh` (title `release vX.Y.Z` to `X.Y.Z`;
  existing tags on stdin), `.github/scripts/develop-version.sh` (run number to the next `-develop.<run>`
  version; tags on stdin), `.github/scripts/old-prereleases.sh` (version to the `-develop` tags at or below
  it; tags on stdin) and `.github/scripts/signing-cert.sh` (prints the fingerprint from `signing-cert.sha1`,
  nothing when it is missing, exit 1 when invalid), `.github/scripts/signing-keychain.sh` (`add|remove <keychain>`
  on the `security list-keychains -d user` search list, keeping the others in order; `check <keychain> <sha1>`
  through `find-identity -p codesigning` without `-v`; never prints `security`'s output, no password argument; exit 1
  on a `security` failure, 2 on wrong usage); `.github/signing/entitlements.plist`.

## Signing rule

Moved word for word from the Safety rules part of `CLAUDE.md` (#239).
"Both scripts" are `launch-agent.sh` and `updater.sh` (`docs/scripts.md`).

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
