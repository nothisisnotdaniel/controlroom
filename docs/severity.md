# The severity pill

A security item shows its severity as a small coloured pill in the backlog list and in the story view (#188), so the
holes to approve first stand out.

## Source

- The level is the `severity` field RoomKit sends on every `/api/backlogs` row and on `/api/story`: `low`, `medium`,
  `high` or `critical`, else `null`. RoomKit reads it from the story's `Severity:` line, or from the item's JSON
  `severity` for a GitHub backlog, and only for a story whose category is `security`.
- By decision record 001 ControlRoom only shows the field: it never reads a story or runs job.py for it.
- Nothing in ControlRoom edits the level, and search results have none (`/api/search` sends no severity).

## Markup

`severityPill(value)` in `app.js` gives `span.severity-pill.severity-<level>` holding a visually-hidden `Severity: `
and the level as text, so colour is never the only sign. The class name is built only for a value in the fixed list
`Severities`; anything else gives no pill.

## Where it shows

- Backlog list (`renderNumberedLine`): title, category, severity, then the claim and waiting badges.
- Story view (`renderStoryArticle`): title, category, severity, status, position. `storyHeaderAnchor` finds the last of
  title, category and severity; the status chip and the position go after it, also when a live refresh carries them over.

## Colours

`room.css` holds the box style (the same as RoomKit's `.category-chip`), the story header margins and one pair per level
as `--severity-<level>-bg` and `--severity-<level>-fg`. Each pair has a contrast of at least 4.5:1.

| Level | Colour | Light (background, text) | Dark (background, text) |
|---|---|---|---|
| low | grey | `#e5e5ea`, `#3a3a3c` | `#3a3a3c`, `#e5e5ea` |
| medium | amber | `#fde68a`, `#713f12` | `#fbbf24`, `#1c1c1e` |
| high | red | `#dc2626`, `#ffffff` | `#dc2626`, `#ffffff` |
| critical | dark red | `#7f1d1d`, `#ffffff` | `#7f1d1d`, `#ffffff` |

By hand after a change to the pill, the list row or the story header: open
`tests/ControlRoom.Server.Tests/Browser/severity-pill.html` in a browser; `#result` must show `PASS`.
