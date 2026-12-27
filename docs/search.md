# Search and the Backlogs picker

Search sits at the top of Backlogs and is RoomKit's `search.js` (#133). Since RoomKit 0.8.0 the search form has no
project select of its own: the host passes the project with `setRoomKitSearchProject(name)`, and every `/api/search`
request carries that name as `project`. A name of `""` (or none passed) searches every project and the factory backlog.

ControlRoom feeds it from the Backlogs Project picker (#222, #214), the one project filter of the page:

- The first option is All projects (value `""`), then the readable projects and the factory. All projects shows every
  section, an unreadable project's with its error text too; a single project shows only its own section.
- The choice is kept in `localStorage` under `controlroom-backlog-project`: a project name, or `""` for All projects.
  With nothing stored, or a name that is not in the list, the picker shows All projects and stores nothing.
- `syncSearchProject()` in `app.js` passes `chosenBacklogProject()`: the project the picker shows, or `""` for All
  projects (also when no project is readable, where there is no picker and every section shows).
- It runs after `showProjects` renders the backlogs (page load and every new show), after a picker change, after
  `chooseBacklogProject` (a story link that sets the choice) and after the live refresh updates the picker.
- It passes the name only when it differs from the last one passed (`searchProjectPassed`), so a refresh or a new
  show that keeps the same choice does not start another search.
- With an empty field and no mark or category filter, search sends nothing, whatever project was passed.

## Story links

With a single project chosen, a story link into another readable project makes that project the choice. With All
projects shown, chosen or by fallback, a story link changes and stores nothing. A story opened from the list or the
results never changes the choice.

## Where the picker sits

The picker is directly before `#backlog-search` in `#backlogs`, so it is above the field and the results; the sections
come after the box. The box is never removed or moved, so the field keeps its text and focus. While a search is active
RoomKit's `app.css` hides every other child of `#backlogs`; a rule in `room.css` keeps the picker shown, with a
`:not(#backlog-search)` in its selector so it wins over RoomKit's. Changing the picker then searches again with the same
text and filters.

## Check by hand

After a change to the picker, open `tests/ControlRoom.Server.Tests/Browser/backlog-picker.html` in a browser: `#result`
must show `PASS`.
