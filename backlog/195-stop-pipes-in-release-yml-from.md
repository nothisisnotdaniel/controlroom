# 195 Stop pipes in release.yml from hiding a failed git tag or release listing

As the owner of ControlRoom, I want release.yml to stop when git or gh fails, so that a release never gets a version computed from missing tags and the prune never works from half a listing.

Category: security
Severity: low

## What

In .github/workflows/release.yml, the Version step reads `git tag --list 'v*'` into a variable first, for both events, and fails when git fails, with or without output; having no tags at all still works. The 'Prune old prereleases' step reads the whole `gh release list` output first and fails before any delete when the listing fails. Add tests for a git that fails with and without output and for a listing that fails after printing tags.

## Why

`git tag --list | sh ...` hides git's exit status, so a failing git looks like a repository without tags. In the prune step, pipefail only reports the failed listing after the loop may already have deleted releases. PRWatch had the same two weaknesses and fixed them in its job 509, round 2 (PRWatch commit 13292f2).

## Notes

From job 509 (PRWatch#59): review-security 1 and 2, review-code 2. The user approved this item.
