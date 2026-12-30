# Job page: status line, endpoints and decision section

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

## Endpoints and the decision section

- `JobEndpoint` (`GET /api/job?id=`: a job and its records from a fixed list, `agents` (the job's `Agents`), and
  `request`: `null`, the parsed `human.json` or `{"action":"unreadable"}` for a bad, symlinked or oversized file, read
  only through `SafeFileReader`),
  - The page shows one read-only tab per record that exists, in this order: `spec`, `delta` (`delta.md`), `spec check`
    (`spec-review.md`), `amendment` (`amendment.md`), `task`, `findings`, `build`, each round's reviews (`R1 security`,
    …), `feedback`, `decision`. A missing file has no tab; a linked or too large one (over 1 MiB) has a tab that says
    `Can't read this record.`
- `JobAction` (the `human.json` schema: `Parse` (exact keys, at most 4 KiB), `Render`, no-follow `Read`),
- `JobActEndpoint` (`POST /api/job/act`),
- `act.js` (the "Your decision" section under the state section of a `needs-human` job page only: Approve (after a
  confirm), Rework with a note box (no `maxlength`) and Send (off while blank); `actNoteState` counts the note with
  `for…of` over scalars, turns each `\p{White_Space}` run into one space and trims the ends, and Send posts exactly
  that cleaned text (the server takes 1,000 scalars, 1,001 is `400 invalid`); over 1,000 the draft is kept, the
  textarea gets `aria-invalid="true"`, Send is off, the live hint (`role="status"`) changes to `Shorten your note to
  1,000 characters or fewer.` only when the note crosses the limit, and `#act-note-over` (not a live region) shows `N
  over`; back at 1,000 or fewer the hint, Send and the attribute return; during a send the note is `readOnly` and the
  buttons are off, a failed send restores the editable draft with the fixed error text; with a pending request the
  fixed `Waiting for the next /factory session for <project>: <Approve|Rework> sent <local time>` text, the note as
  text and Cancel request (`Request cancelled.`; `409 not_pending` brings the form back with `ActErrors.not_pending`);
  while a detail check holds the buttons (`aria-disabled`) `act-status` adds `Checking the current request…`, after a
  failed check `Could not check the request. Retrying.` (error style); when the answer keeps a request other than the
  Approve or Rework just sent it shows `Another request replaced yours.`; the states (form, sending, pending,
  checking, check-failed) are in the `// Decision states:` comment; fixed texts in `ActTexts`, per error code in
  `ActErrors`; `jobDecisionBusy` (a send in flight, or the note box has text or focus) keeps a live refresh from
  rebuilding it; Cancel sends only `id`, `round` and `action`, so a Cancel from another tab made before this page
  polls can still delete a replacement request (not covered). `board.js` keeps the open job page in step: `pollBoard`
  calls `refreshOpenJob(data?.jobs)` before its unchanged-text early return, `refreshOpenJob` starts no second detail
  GET for the board entry one is in flight for, and the detail GET has `signal: AbortSignal.timeout(JobDetailTimeout)`
  (`JobDetailTimeout` 10000 ms). `app.js` hooks it into RoomKit 0.2.0 without replacing a RoomKit global:
  `roomKitHooks.on("jobCounts", …)` passes the board's `jobs` to `refreshOpenJob`, and `roomKitHooks.on("liveChecked",
  …)` returns `recheckPendingCancel(jobsChanged || recovered || firstCheck, { includeForm: firstCheck })`. `room.css`
  (linked after `app.css`, in the shell) styles the More button like a `.tab-bar a` (no button chrome, `var(--link)`
  when current, focus outline, 44 px) and the menu (`position: fixed` above the bar and home indicator, `z-index` 4,
  theme colours only, `[hidden]` `display: none`; RoomKit's `app.css` styles only `.tab-bar a`), the invalid note
  (`border-color: var(--error)`), the read-only note (muted) and the over-limit hint (keeps `act-hint` 0.85rem, error
  colour). After any change to the decision code in `act.js` or `board.js`, run the hand fixture
  `tests/ControlRoom.Server.Tests/Browser/rework-submission.html`: open the file in a browser and wait until `#result`
  no longer shows `Running` (it must show `PASS`); it loads only `board.js` and `act.js` and calls the hook functions
  as `app.js` registers them, with stand-ins for the RoomKit scripts),

## What a decision may write

Moved word for word from the Safety rules part of `CLAUDE.md` (#239).
The other writes in the factory root are in `docs/backlog-writes.md`.

- `POST /api/job/act` (body `{"id","action","round","note"?}`, at most 8 KiB, exact fields; `action` `approve`,
  `rework` (with `note`, cleaned like a backlog note) or `cancel`) asks the next `/factory` session for the project to
  approve or rework a `needs-human` job; the server itself runs nothing (no git, no `claude`). Under one lock
  (`JobActLock`) it matches `id` exactly against `JobReader.ListFolders` (never joined into a path; else
  `404 {"error":"not found"}`), reads `state.json` again (`409 not_waiting` unless `needs-human`, `409 changed` unless
  `round` matches), then writes `human.json` through `SafeFileWriter` or deletes it (no-follow). A request is pending
  while `human.json` is a regular file (`lstat`): `approve`/`rework` then give `409 pending`, `cancel` without a file
  `409 not_pending`; a symlinked (even dangling) or non-file `human.json` gives `500 write_failed` and is left as it
  is; a bad body `400 invalid` (a non-JSON `Content-Type` `415 invalid`). The file is exactly
  `{"action":"approve","round":R,"requested":"YYYY-MM-DDTHH:MM:SSZ"}` or
  `{"action":"rework","round":R,"note":"…","requested":"…"}` (UTF-8, one line break, at most 4 KiB; `R` the state's
  `round` (0 when missing), `requested` UTC from `TimeProvider`), not committed; the factory (`job.py human`) drops a
  stale one. The note is the user's own text and is never passed to a shell.
