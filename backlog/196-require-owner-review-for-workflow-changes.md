# 196 Require owner review for workflow changes with CODEOWNERS

As the owner of ControlRoom, I want every change under .github/ to need my review, so that a pull request cannot quietly change the workflows or the PR tests result script.

Category: security
Severity: low

## What

Add a CODEOWNERS file that names the repository owner for .github/ (workflows and scripts). Mention it in CLAUDE.md next to the pull-request workflow.

## Why

The PR tests workflow (#194) runs the pull request's own copy of .github/scripts/pr-tests-result.sh and pull-request.yml, so a PR author can make PR tests green by editing them. They gain no rights (no token, no secrets), but a green check is no proof against a hostile author. Owner review of .github/ is the control (security review of job 523).

## Notes

CODEOWNERS only enforces review if branch protection requires code-owner review; changing GitHub settings is the user's step, not the job's.
