# Release blocks on Backlogs

The release info per project: its endpoint and its script.
Moved word for word from the Layout part of `CLAUDE.md` (#237).

- `ReleasesEndpoint` (`GET|HEAD /api/releases`: `{projects:[{name, available, release, commits, log, suggested,
  bump}]}` in `ProjectFinder` order, `no-store`, any query parameter `400 invalid`; `release` `{tag, date}` the
  highest-SemVer strict `vX.Y.Z` tag (`date` its creator date, UTC) or `null`; `commits` the count since it (all of
  develop without one); `log` the newest 50 first-parent rows `{sha (7 hex), subject (no control or bidi control
  chars, at most 200), job (id of an exact `factory: merge <id>` with a `JobReader.IdPattern` id, not `backlog`, else
  `null`)}`; `bump` over every merged job of the log (up to 1000): `minor` when any is `feature` or has no category
  found (state title `#N …`, backlog item N through `BacklogSource`, its story's `Category:`), else `patch`, `null`
  without merged jobs; `suggested` `X.(Y+1).0` / `X.Y.(Z+1)` from the tag (`0.0.0` without), never major; no repo of
  its own, no `develop` or a failed git call gives `available:false` and nulls),
- `releases.js` (a `div.project-release` block per readable project on Backlogs, directly after `div.project-status`:
  `Last release <tag> · <local date>` / `No release yet`, `N commits on develop since <tag>` / `1 commit …` / `Nothing
  on develop since <tag>` (without a tag `N commits on develop`), `Next release: v<x> (new features)|(fixes only)` /
  `No merged jobs to release`, the fixed `/factory release still checks for breaking changes`, and a closed
  `details.release-log` `Commits (k)` (left out when the log is empty) with each row's sha and subject as text, a row
  with a `job` linking `#job/<id>`; `Release info unavailable` for `available:false`, only `Releases unavailable.` for
  a failed call; fetched on every Backlogs show and, while shown, after a changed `jobs` or `backlog` fingerprint,
  older answers dropped by a request counter; a refresh replaces only the blocks, never one with focus, and keeps an
  open commit list open (`releaseOpen`); fixed texts in `ReleaseTexts`),
