# This week

The This week view and its endpoint.
Moved word for word from the Layout part of `CLAUDE.md` (#237).
What the reader may read is the rule "This week (#192, #202…)" under Safety rules in `CLAUDE.md`.

- `WeekEndpoint` (#192, #202, `GET|HEAD /api/week`, `no-store`: RoomKit's `WeekPlanReader` wired as PlayRoom does it:
  `TryReadQuery` (`?week=<YYYYWW>`, the only query parameter, once, matching `^[0-9]{4}(0[1-9]|[1-4][0-9]|5[0-3])$`,
  else `400 invalid` before anything is read), `Reader(root, config)` (`FACTORY_PLANS_DIR`, `FACTORY_DEVELOP_DIR`,
  `WeekJobFiles`), `Today` (the injected `TimeProvider`'s local date), then `Answer(week, today, github.Snapshot())`,
  sent as `Results.Json(answer.Response)` or RoomKit's fixed error body with its status; the plans list, then the plan
  of the `current:true` week or the asked one (a week not in the list `404 no_plan`); `tests/.../WeekCases/` holds
  job.py's own output for the parity tests); `{weeks:[{week,from,to,current}], week, plan}` with `week`/`plan` `null`
  when no listed week is current; the plan holds only `week{from,to}`, `file`, `goals[{title,status,note}]`,
  `tasks[{text,owner,ref?,after?,status,waitsFor[],item?{title,mark}}]` and
  `releases[{project,version?,after?,lastTag,mergesSince,status}]`, every status from its fixed set and every ref
  `<Project>#<n>`; a missing plans folder, doubled week, broken plan, unreadable backlog or any exception gives `502
  week_failed`),
- `week.js` (#192: the This week view `main#week`, `#week` for the current week and `#week/<YYYYWW>` for another, both
  opened from the More menu's `This week` link; one `/api/week` call per show or week change, never on a timer or a
  RoomKit hook, older answers dropped by a request counter; a bar with `button.week-prev`, `select#week-pick` (every
  listed week, `<from> – <to>`, ` (current)` on the current one) and `button.week-next`, the arrows disabled at the
  ends, a choice pushes `#week/<YYYYWW>`; the picker is never replaced while it has focus; sections Goals (title,
  status chip, note), Tasks in groups You, Collaborator, Factory (not-done tasks first, done ones last and muted; a
  `<Project>#<n>` ref links `#story/<Project>/<n>`, `waits for` links) and Releases (project, `v<version>`, status
  chip, `N merges since <tag>` / `N merges, no release yet`), empty ones left out; `No plan covers today.`, `No weekly
  plans yet.`, `No plan for that week.` (404) or `This week is unavailable.`; fixed texts in `WeekTexts`; by hand
  after a change, `Browser/week-page.html` must show `PASS`),
