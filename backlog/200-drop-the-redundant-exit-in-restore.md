# 200 restore.sh tidy-up: drop the redundant exit, say in README it runs without build servers

Category: tidy-up

## What

scripts/restore.sh ends with `exit $?` after its last command. Remove it: the script already exits with the status of its last command. Behaviour and RestoreScriptTests stay unchanged.

## Why

Job 566 code review (round 2 nit): the line is redundant and suggests the exit code needs special handling when it does not.

## Notes

Proposed by job 566-restore-keychain-token (review-code round 2, nit 1).

Backlog grooming 2026-12-06: #201 was merged into this item. Its story follows; do both.

### 201 Say in README that restore.sh runs without build servers

Category: docs

## What

README.md (the restore.sh paragraph near line 240) says the token is set only for that one `dotnet restore`. Add that the restore runs with `--disable-build-servers -nodeReuse:false`, so no MSBuild node or build server that holds the token outlives it, as CLAUDE.md already says.

## Why

Job 566 security review (round 2 nit): the restore line gained those flags in the PR review, but the spec and README still describe the plain `dotnet restore`; readers should know why no process keeps the token.

## Notes

Proposed by job 566-restore-keychain-token (review-security round 2, nit 1).
