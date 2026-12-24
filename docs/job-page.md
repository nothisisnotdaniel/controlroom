# Job page status line

Since #901 the job page (`main#job`, `#job/<id>`) shows the board's status line too, so a stale job page is never
read without knowing.

- **Where:** one `p#job-status` with class `live-status`, directly after the top `div.story-bar` (the Back bar) and
  before the page content. `showJobContent` (`board.js`) builds it on every build of the page: the loading text, the
  error text and the loaded job, and every rebuild (a live refresh, a record tab).
- **What it reads:** exactly what the board's `#board-status` reads. `copyBoardStatus()` copies `className` and
  `textContent` from `#board-status` to `#job-status`; it does nothing while there is no job page line. No other code
  writes the job page line, and it has no texts of its own: `Live · <time>` (`BoardTexts.live`, class `live-status`)
  after a good board poll, `Can't reach the server.` (`BoardTexts.unreachable`, class `live-status error`) after a
  failed one, or RoomKit's `LiveTexts.lost` (`Connection lost. Reconnecting…`) when `setBoardStatus(false)` runs while
  `connectionLost()` is true.
- **When it changes:** at the end of every `setBoardStatus` (both branches; called by `pollBoard` after each board
  read and by RoomKit's `live.js` on a recovered connection), and on every `showJobContent`, which copies the board's
  current line at once so a rebuilt page never shows a blank line. While RoomKit's `live.js` sees the connection lost
  it writes `Connection lost. Reconnecting…` only into `#board-status` (and shows the header notice on the job page);
  the job line picks that text up at the next `setBoardStatus` or rebuild.
- **Look and access:** RoomKit's `app.css` classes `live-status` / `live-status error` only, no CSS of its own. Like the
  board's line it is not a live region (no `role` or `aria-live`).
- **Check by hand:** `tests/ControlRoom.Server.Tests/Browser/job-status.html` (loads only `board.js` with stand-ins)
  must show `PASS`; `JobStatusWebAppTests` checks the code as text.
