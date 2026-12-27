# Health

`GET /health`, the doctor report and the Health view.
Moved word for word from the Layout part of `CLAUDE.md` (#237).

- `HealthEndpoint` (`GET /health`),
- `DoctorCheck` (the health report like `job.py doctor`, read-only: `stuck` active jobs
  (`spike|spec|build|review|approve`) over 24 h since `Updated` or without it, `{id, project, stage, hours}`, `null`
  first then oldest, ties by id; `uncommitted` job ids from `git status` in the factory root (ids by
  `JobReader.IdPattern`, no dot names; no `.git` or a failed call adds `factory` to `unreadable`); `mergedBranches`
  `{project, branch}`: `factory/<id>` branches in `git branch --merged develop` (else `main`, by `rev-parse --verify
  --quiet refs/heads/develop`) whose job is `done`; `stories` `{project, number, problem, line}` with `no_story`,
  `duplicate`, `missing` (target `backlog/NNN-slug.md`, `lstat` no regular file; a symlinked `backlog/` counts as
  missing), `bad_link` (any other target, never resolved) and `orphan` (`line` the file name), titles at most 80
  chars, story files never opened; a project with an unreadable `backlog.md` or a failed git call is only named in
  `unreadable`),
- `DoctorEndpoint` (`GET|HEAD /api/doctor`: `{stuck, uncommitted, mergedBranches, stories, unreadable}`, `no-store`,
  no parameters),
- `doctor.js` (the `#doctor` view, nav `Health` with no count, read-only: one section per non-empty list (`Stuck
  jobs`, `Uncommitted job records`, `Merged leftover branches`, `Story problems`), each with the fixed text of what
  `/factory doctor` would do; stuck jobs link `#job/<id>` with `<stage>, <n> h` or `no update time`, numbered story
  problems link `#story/<project>/<n>`; only `All healthy.` when every list is empty, `Could not check: <names>`;
  fetched on every show, never on a timer; fixed texts in `DoctorTexts`),
