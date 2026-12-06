# 201 Say in README that restore.sh runs without build servers

Category: docs

## What

README.md (the restore.sh paragraph near line 240) says the token is set only for that one `dotnet restore`. Add that the restore runs with `--disable-build-servers -nodeReuse:false`, so no MSBuild node or build server that holds the token outlives it, as CLAUDE.md already says.

## Why

Job 566 security review (round 2 nit): the restore line gained those flags in the PR review, but the spec and README still describe the plain `dotnet restore`; readers should know why no process keeps the token.

## Notes

Proposed by job 566-restore-keychain-token (review-security round 2, nit 1).
