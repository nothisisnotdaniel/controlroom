# The Project drop-down on the Jobs page

One native select, `select#board-project` with a visible `Project` label, filters the Stuck section and the stages
(#1036). It sits in `.board-bar` next to the status line, uses RoomKit's `.backlog-picker` styles and is always shown.
At widths up to 480px it has its own line under the status line.
The code is in `board.js`.

## What it lists

- All projects (value `""`) first, then the name of every entry of the last good `/api/backlogs` answer, in its order
  (the factory last), whether or not the project has jobs or a readable backlog.
- There is no request for it: `fetchBacklogs` in `app.js` hands every answer to `keepBoardProjects(data, request)`. A
  late answer never replaces a newer one; a failed one, or one without a project list, keeps the last list.
- Until the first good answer it lists the projects of the loaded jobs (sorted) and the stored project.
- A job whose project folder is gone has no option of its own; it shows under All projects.

## The choice

- Kept in `localStorage` under `controlroom.project`: a project name, or `""` for All projects. It is separate from the
  Backlogs choice (`controlroom-backlog-project`).
- A stored name that is not in the known list shows All projects; nothing is stored for that.
- Choosing an option stores it and renders the board again without a fetch.
- A chosen project without jobs shows only `No jobs for this project.`; a board without any job shows `No jobs yet.`.
  Neither shows before the first board answer.
- The Jobs tab badges and the app badge count every project, whatever is chosen.

## Live refresh

The select is never replaced, and its options are rebuilt only when the names changed. While it has focus (it may be
open) a new list is held: options, value and filter stay, and the cards still refresh. The list is applied when the
select loses focus. The cards are then rebuilt only if the filter changed, so the press that took the focus still opens
its card.

## Check by hand

After a change to the drop-down or to `fetchBacklogs`, open
`tests/ControlRoom.Server.Tests/Browser/board-picker.html` in a browser and wait until `#result` no longer shows
`Running`: it must show `PASS`. A fixture that loads `app.js` without `board.js` needs a stand-in for
`keepBoardProjects`.
