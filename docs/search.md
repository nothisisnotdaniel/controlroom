# Search and the Backlogs picker

Search sits at the top of Backlogs and is RoomKit's `search.js` (#133). Since RoomKit 0.8.0 the search form has no
project select of its own: the host passes the project with `setRoomKitSearchProject(name)`, and every `/api/search`
request carries that name as `project`. A name of `""` (or none passed) searches every project and the factory backlog.

ControlRoom feeds it from the Backlogs Project picker (#222):

- `syncSearchProject()` in `app.js` passes `chosenBacklogProject()`, the project the picker shows (the stored choice
  while it is readable, else the first readable backlog), or `""` when no project is readable.
- It runs after `showProjects` renders the backlogs (page load and every new show), after a picker change, after
  `chooseBacklogProject` (a story link that sets the choice) and after the live refresh updates the picker.
- It passes the name only when it differs from the last one passed (`searchProjectPassed`), so a refresh or a new
  show that keeps the same project does not start another search.
- With an empty field and no mark or category filter, search sends nothing, whatever project was passed.

The picker has no All projects choice yet, so search always follows one project while one is readable; #214 adds
All projects, which will pass `""`.
