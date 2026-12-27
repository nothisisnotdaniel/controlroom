# Pull requests

The checks on every pull request and the code owner rule.
Moved word for word from the Pull requests part of `CLAUDE.md` (#238).
`release.yml`, whose test jobs these copy, is in `docs/release-workflow.md`.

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
