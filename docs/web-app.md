# Web app shell

The parts of the web app that every view shares: the app values, the page, the styles, the token, the routing and the
service worker.
Moved word for word from the Layout part of `CLAUDE.md` (#237).

## App values

"The script order below" is in `docs/live-changes.md`, at `live.js`.

- `wwwroot/room.js` (ControlRoom): the app values the RoomKit scripts read as globals, loaded as the first `<script>`
  of `index.html` and by `sw.js` through `importScripts("/room.js")`: `TokenKey`, `CaptureProjectKey`,
  `HistoryProjectKey`, `PushAppTexts` (`homeScreen`, `denied`), `CacheVersion` (`v50`), `CacheName`, `Shell` (the
  shell list, with `/room.js` and `/room.css`), `PushAppTitles` (`updated`), `PushFallbackTitle`, `PushDefaultTag` and
  `PushUpdatePrefix`. The script order below starts with `room.js`.

## Page, styles and token

- `wwwroot/` (`index.html` (the header holds only `h1#top-title`; the sections are a bottom tab bar of four items,
  Jobs, Backlogs, Capture and a More button (#475) whose menu holds This week (#192), History and Health (no Search
  tab: search is at the top of Backlogs, #133; no Inbox or Tasks tab, #135) `nav.nav.tab-bar` after `p.live-notice`,
  each link an inline `svg.tab-icon` (`aria-hidden`, paths only) over a `span.tab-label`, the last item
  `button.tab-more#tab-more` (`aria-expanded`, `aria-controls="tab-more-menu"`, a three-dot icon, label `More`), and
  directly after `</nav>` the `div.tab-more-menu#tab-more-menu` (starts `hidden`, plain links `#history` History and
  `#doctor` Health, no `role="menu"`); the Jobs link holds the two count badges
  `span.nav-count.nav-count-running#running-count` and `span.nav-count.nav-count-blocked#blocked-count` (#138); the
  Backlogs link holds the two count badges `span.nav-count.nav-count-tasks#tasks-count` and
  `span.nav-count.nav-count-approval#approval-count`),
- `app.css` (the bar is fixed to the bottom on every width, one row of four, the tasks badge on the icon's left and
  the approval badge on its right, each its own `--count-tasks-*`/`--count-approval-*` colour pair in light and dark;
  on Jobs the running badge (teal, `--count-running-*`) on the left and the blocked badge (red, `--count-blocked-*`)
  on the right, the four backgrounds distinct, each pair at least 4.5:1, `--tab-bar-height` plus the home indicator
  inset reserved as body bottom padding, the edit notice above it),
- `token.js` (stored token under `controlroom-token`, `authFetch` for every `/api/` call, the token view, which hides
  the header and the tab bar),

## Routing in `app.js`

The other parts of `app.js` (the `factory` section, backlogs and story) are in `docs/backlog-page.md`.

- routing (`showView` first closes the More menu (`closeMoreMenu`), shows the tab bar on every view but the token view
  and sets `aria-current` on one tab, `job` on Jobs and `story` on Backlogs, and for `MoreViews` (`history`, `doctor`)
  on `#tab-more` and the matching menu link instead; `setUpMoreMenu` (once at load): the button toggles the menu
  (`aria-expanded`), a menu link, a `pointerdown` outside the button and menu, and Escape (focus back on the button)
  close it; `#health` routes to Health, replaced by `#doctor` with `history.replaceState`; `#search` routes to
  Backlogs, replaced by `#backlogs` with `history.replaceState`, scrolled to the top with the search field focused;
  every Backlogs show calls `showSearch`, then `updateBacklogPicker`; `show`, the picker and a new section never move
  `#backlog-search`: the picker sits inside it after the search form (`docs/search.md`), the sections after it),

## Service worker, manifest and icons

- `sw.js` (service worker: caches only the fixed app shell, never `/api/`; network-first (`fetch` with `cache:
  "no-cache"`, only ok answers stored under the bare pathname, the cached copy only when the fetch rejects, else
  `Response.error()`); install pre-caches with `no-cache` requests and calls `skipWaiting()`, activate deletes every
  other cache, then `clients.claim()`; bump `CacheVersion` in `room.js` whenever a shell file changes and append
  `<version> <sha256>` to `tests/ControlRoom.Server.Tests/shell-cache.ledger` (`ShellCacheLedgerTests` hashes the
  served shell); `push` shows a notification from fixed titles, `notificationclick` opens `#job/<id>`, `#backlogs` or
  `#jobs`; `/health` is never cached),
- `manifest.webmanifest`, `icons/` (opaque RGB PNGs, 180/192/512 px)).
