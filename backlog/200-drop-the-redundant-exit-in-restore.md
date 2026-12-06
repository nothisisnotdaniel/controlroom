# 200 Drop the redundant exit in restore.sh

Category: tidy-up

## What

scripts/restore.sh ends with `exit $?` after its last command. Remove it: the script already exits with the status of its last command. Behaviour and RestoreScriptTests stay unchanged.

## Why

Job 566 code review (round 2 nit): the line is redundant and suggests the exit code needs special handling when it does not.

## Notes

Proposed by job 566-restore-keychain-token (review-code round 2, nit 1).
