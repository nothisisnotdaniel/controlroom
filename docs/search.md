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

The picker is inside `#backlog-search`, directly after RoomKit's `form.search-form` (#243): on its own full-width line
under Mark and Category, above the search status and the results. The sections come after the box. The box and its form
are never removed or moved, so the field keeps its text and focus. While a search is active RoomKit's `app.css` hides
every child of `#backlogs` but the box, so the picker stays shown in the same place. Changing it then searches again
with the same text and filters.

`updateBacklogPicker()` in `app.js` places it, on every `show`, live refresh and route to Backlogs. The route call
is needed because RoomKit builds the form on the first show of Backlogs and replaces the whole box then; when the app
opens on another view, the backlogs are loaded before that. There is no picker while no project section shows (a failed
load, no projects) or no project is readable.

## Check by hand

After a change to the picker, open `tests/ControlRoom.Server.Tests/Browser/backlog-picker.html` in a browser: `#result`
must show `PASS`.

## Endpoint and script

- `SearchEndpoint` (`GET /api/search?q=&mark=&project=&category=`: `{items, total, projects, unreadable}`, items
  `{project, number, mark, title, rest, story, match, category}`, `no-store`; `#N`/`Name#N` (name ignoring case), else
  every word (ordinal, ignore case) in title or rest, else in the story through `StoryReader.Read` (read only for an
  item that passes the filters and missed on title, for the `category` filter, or for a returned item's category; at
  most once per item); `mark` (`open|approval|task|done`), `project` (exact name) and `category` (one of the nine)
  filters; order number, title, story, filter, each by project then file line; at most 100 items; a repeated
  parameter, unknown mark, category or project, or `q` over 200 chars gives `400 {"error":"invalid"}`),
- `search.js` (search at the top of Backlogs (#133), read-only: the form (field `Search backlogs`, mark and category
  selects; the project is the Backlogs picker's (`docs/search.md`)) is built once into `div#backlog-search` and kept,
  so Back finds it as it was; while the field or a filter is set `#backlogs` has the class `searching` and CSS hides
  every child but the box, which holds the picker (results in place of the backlog), cleared it shows the backlog
  again; one `/api/search` per change through `authFetch`, older answers dropped by a request counter, nothing sent
  with an empty field and no filter; only the results are replaced; fixed texts in `SearchTexts`),
