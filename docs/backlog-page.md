# Backlogs, story and Capture pages

The web scripts of the Backlogs, story and Capture views.
Moved word for word from the Layout part of `CLAUDE.md` (#237).

## `app.js`

Its routing is in `docs/web-app.md`.

- `app.js` (the `factory` section (#147): `reasonText` gives the fixed `noWorktree`/`notDevelop` text, the picker
  lists it then too, no status or release line; `githubReasonText` gives the GitHub loading/failed text for every
  project, the factory's too (#211);
- backlogs (each readable project's `div.plan` between the head and the groups: `Next:` item with a `Spike` badge and
  `span.next-stop` `Auto stops before #N` when `next.belowStop`, `Nothing ready to run.` or the fixed stopped text,
  and a `Waiting (k)` group with `Waits for` links, a missing one as text plus `No such item`; the plan's signature
  (with `stopLine`) in `data-plan`, and a live refresh also replaces a section whose signature changed; a `Project`
  select (`div.backlog-picker`, `select#backlog-project`, its place in `docs/search.md`, `All projects` (`""`) first,
  then the readable projects)
  shows every section or only the chosen one, the choice in `controlroom-backlog-project` (falls back to All projects
  without storing it), kept on a live refresh and, unless it is All projects, set by a story link into a readable
  project; every group (Open, Waiting for approval, For you, Done and Waiting) folds as a `details.group` named in
  `data-group`, only Done closed by default, each state per project in `controlroom-backlog-groups` and copied by name
  on a live refresh; every row of every group starts with its 1-based place in that group (`positionElement`:
  `span.position` with a `span.visually-hidden` `position ` for screen readers); the stop line is `li.stop-line`
  (`data-line`, a `span.stop-line-label` `Auto stops here` with `role="separator"`, no position) in the Open list
  before the first row whose line is after it, else at the end, and Open shows with only the divider when it has no
  rows (`renderStopLine`, `placeStopLine`); a numbered row with a category shows `categoryChip`
  (`span.category-chip.category-<name>`, text only, class only from the fixed `Categories` list) after the title, then
  the severity pill (`docs/severity.md`), then `claimBadge` (#409: `span.claim-badge`, text only, `In progress on
  <machine> since <local time>` (`another machine` without one, no time without a valid one) plus ` · checked <n> min
  ago` while stale; the claims are in the plan signature)),
- story (the same chip under the title, then the severity pill (`docs/severity.md`), then a status chip (#125,
  `statusChip`: `span.status-chip.status-<key>` from the fixed `StoryStatuses` map, `[x]` Done, `[?]` Unapproved, `[
  ]` Open, `[h]` Your task, same box style as the category chip, a colour pair per status in light and dark) placed by
  `showStoryStatus` from the mark that edit.js's `showStoryDecision` looks up with `findStoryEntry` (all four groups
  of `/api/backlogs`; `findStoryLine` is its not-done part), none when the line can't be found, carried over on a live
  refresh), then the backlog position (#126, `storyPosition`: `span.story-position` `Position N`, muted text, N the
  item's 1-based index in its `/api/backlogs` group, the same number the list shows) placed by `showStoryPosition`
  after the status chip from the same `findStoryEntry` lookup (`position`), none when the line can't be found, carried
  over on a live refresh)),

## `edit.js`

- `edit.js` (per-project edit mode; a `button.drag-handle` (`≡`, `Move #N`, arrow-key hint) at the start of every `[
  ]` and `[?]` row, prepended by `appendEditRow`: pointer events only (captured on the handle, the only element with
  `touch-action: none`), a `.drop-indicator` among the rows of the row's own list, auto-scroll in the 48 px edges by
  `requestAnimationFrame`, one `place` per drop or ArrowUp/ArrowDown, Escape and `pointercancel` send nothing, focus
  back on the handle after a key move; `dragBusy` holds back live.js's section refresh; the stop line divider gets the
  same kind of handle (`Move stop line`, `place.stop`) and is one of the Open rows while an item is dragged (its
  `data-line` is a `place` target); its drag or arrow key sends one `stop_move` (`sendStopMove`, focus back on its
  handle); `Remove stop line` after a confirm; without a stop line every `[ ]` row's edit row has `Stop after this`
  and the Open group `Add stop line` (after its first `[ ]` row), all through `sendChange`; the Add form, Edit story
  and Add note (`add-note-button` in the story bar; only one of the two forms open at a time), Approve and Drop in the
  story bar of a `[?]` item only (`story-approve-button`, `story-drop-button`, group `approval` from `/api/backlogs`;
  a `Category` select (`label.story-category`, `select.story-category-select`, a disabled `No category` option only
  without one) while the item is not done, sending `action:"category"` through `sendChange`; version and line looked
  up again at the tap, through `sendChange`, Drop after a confirm; after either succeeds the view goes
  `history.back()` or to `#backlogs` (#128, #135, `leaveDecidedStory`) keeping the notice for that route
  (`routeEditNotice`); Done in the story bar of a `[h]` item only (#134, `story-done-button`, group `user`, after the
  Category select, `action:"done"` through `sendChange` with the line looked up again at the tap, then
  `leaveDecidedStory`, no confirm); Drop next to Done in the story bar of a `[h]` item (#236, `story-drop-user-button`,
  sent like the other Drop but only while the item is still in group `user`), which removes the task without marking it
  done; in edit mode Drop on every `[ ]`, `[?]` and `[h]` row, Approve on `[?]` rows only; each mark's Drop has its own
  confirm text, for `[h]` "Drop this task? It is removed from the backlog and not marked as done."; every committed
  `sendChange` refetches the Backlogs counts; hidden while a story form is open), fixed texts per error code),

## `counts.js`

- `counts.js` (#135: the two badges on the Backlogs tab icon, the `[h]` count (`user`) and the `[?]` count
  (`approval`) summed over readable projects of one `/api/backlogs` answer (`fetchBacklogs`), older answers dropped by
  a request counter; each hidden at 0 or unknown (failed load), else the number (`aria-hidden`) plus a
  `span.visually-hidden` `, N task(s)` / `, N unapproved`; fixed texts in `CountTexts`; fetched at page load, after a
  token is saved, after every committed change and on a live backlog change; `#inbox` and `#tasks` route to Backlogs,
  replaced by `#backlogs` with `history.replaceState`, scrolled to the top; #138: the two badges on the Jobs tab icon,
  `countJobs` over every job of one `/api/board` answer (`fetchBoard`, ignoring the board's project filter): `running`
  stages in `RunningStages`, `blocked` `needs-human`, `null` without a `jobs` array; `jobCounts` `null` while unknown,
  its own request counter, `, N running` / `, N blocked` through `showCountBadge`; fetched at page load and after a
  token is saved),

## `capture.js`

- `capture.js` (the `#capture` view behind the Capture tab (#135; header title `Capture`), scrolled to the top: a
  `Project` select of readable projects from `/api/backlogs` on every show (last used one in `localStorage`
  `controlroom-capture-project`), the `Idea` textarea (`maxlength` 2000) and Save (off while blank or `changeBusy`);
  Save fetches the version, sends `action:"capture"` through `sendChange`, then clears the text and shows the fixed
  saved text (`sendChange` refreshes the counts); fixed texts in `CaptureTexts`),
