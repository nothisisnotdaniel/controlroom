"use strict";

// Fixed texts: never show server or exception text.
const Texts = {
  unreachable: "Can't reach the server.",
  unreadable: "Can't read backlog.md. Reload to try again.",
  noWorktree: "The factory's develop worktree is missing. Run any job.py backlog command once to create it.",
  notDevelop: "The factory's develop folder is not its develop worktree. Move it away or set FACTORY_DEVELOP_DIR, then reload.",
  noTitle: "(no title)",
  noLines: "No backlog lines.",
  noProjects: "No projects found.",
  storyFailed: "Can't load this story.",
  storyNoGithubText: "This item has no story on GitHub.",
  githubLoading: "Loading the backlog…",
  githubFailed: "Couldn't read this backlog from GitHub. It will try again shortly.",
  loading: "Loading…",
  back: "Back",
  waiting: "Waiting",
  after: "After:",
  next: "Next:",
  nothingReady: "Nothing ready to run.",
  stopped: "The factory can't pick a next item until the missing items below are fixed.",
  spike: "Spike",
  waitsFor: "Waits for",
  missing: "No such item",
  pending: "Edits wait for the running job and go into develop after it.",
  project: "Project",
  allProjects: "All projects",
  position: "position ",
  storyPosition: "Position ",
  stopLine: "Auto stops here",
  stopsBefore: "Auto stops before #",
  claimOn: "In progress on ",
  claimAnother: "another machine",
  claimSince: " since ",
  claimChecked: " · checked ",
  claimMinAgo: " min ago",
  estimate: "Estimate: ",
  estimateFrom: "from ",
  estimateTo: " to ",
  minutes: " min",
  tokens: " tokens",
  job: " job",
  jobs: " jobs",
};

// The past jobs an estimate is based on (RoomKit's group names), as text after their count: for one job, for more.
// A group outside this map makes the estimate malformed.
const EstimateGroups = {
  "project+category": { one: "similar job in this project", many: "similar jobs in this project" },
  category: { one: "similar job", many: "similar jobs" },
  all: { one: "job", many: "jobs" },
};

const Groups = [
  { key: "open", label: "Open" },
  { key: "approval", label: "Waiting for approval" },
  { key: "user", label: "For you" },
  { key: "done", label: "Done", collapsed: true },
];

const Marks = { " ": "[ ]", "?": "[?]", h: "[h]", x: "[x]" };

// The nine story categories (job.py's order). Only a value from this list becomes a chip or a class name.
const Categories = ["feature", "bug", "security", "ux", "ui", "tidy-up", "test", "ci", "docs"];

// The four severities of a security story (#188, job.py's names). Only a value from this list becomes a pill or a
// class name.
const Severities = ["low", "medium", "high", "critical"];

// A backlog line's mark as the story's status (#125). Only a mark in this map becomes a status chip or a class name.
const StoryStatuses = {
  x: { key: "done", label: "Done" },
  "?": { key: "unapproved", label: "Unapproved" },
  " ": { key: "open", label: "Open" },
  h: { key: "user", label: "Your task" },
};

const StoryRoute = "#story/";

// The project shown on Backlogs, kept on this device: only a project name or "" (All projects), never the token.
const BacklogProjectKey = "controlroom-backlog-project";

// Each group's open or closed state per project, kept on this device as {"<project>":{"<group>":true|false}}
// (true is open): only project names and group keys, never the token or backlog text.
const BacklogGroupsKey = "controlroom-backlog-groups";

// Readable project names of the last backlogs answer, in response order (plus the factory when it has a reason, so
// its fixed text can be chosen and read).
let readableProjects = [];

// The factory's own backlog (#147): its section has no status or release line.
const FactoryName = "factory";

// The fixed text for an unreadable GitHub backlog (#193: still loading or a failed read), or null; never server text
// (the entry's error line is not shown). The factory's too, when its row says github (RoomKit 0.7.1, #211).
function githubReasonText(project) {
  if (!project || project.readable === true) {
    return null;
  }
  if (project.reason === "loading") {
    return Texts.githubLoading;
  }
  if (project.reason === "github_failed") {
    return Texts.githubFailed;
  }
  return null;
}

// The fixed text for an unreadable entry's reason (a GitHub backlog's, or the factory entry's), or null for any other
// value; never server text.
function reasonText(project) {
  const github = githubReasonText(project);
  if (github !== null) {
    return github;
  }
  if (!project || asText(project.name) !== FactoryName) {
    return null;
  }
  if (project.reason === "no_worktree") {
    return Texts.noWorktree;
  }
  if (project.reason === "not_develop") {
    return Texts.notDevelop;
  }
  return null;
}

// Set when the app itself opened the story view, so Back can go back in history.
let openedFromList = false;
let listScroll = 0;
let storyRequest = 0;

function element(tag, className, text) {
  const node = document.createElement(tag);
  if (className) {
    node.className = className;
  }
  if (text !== undefined) {
    node.textContent = text;
  }
  return node;
}

function asText(value) {
  return typeof value === "string" ? value : "";
}

function titleText(value) {
  return asText(value).trim() !== "" ? asText(value) : Texts.noTitle;
}

function titleElement(value) {
  const title = element("strong", "title", titleText(value));
  if (asText(value).trim() === "") {
    title.classList.add("title-empty");
  }
  return title;
}

function asList(value) {
  return Array.isArray(value) ? value : [];
}

function asNumber(value) {
  return Number.isInteger(value) && value >= 0 ? value : null;
}

function storyHash(project, number) {
  return StoryRoute + encodeURIComponent(project) + "/" + number;
}

function parseStoryHash(hash) {
  if (!hash.startsWith(StoryRoute)) {
    return null;
  }
  const parts = hash.slice(StoryRoute.length).split("/");
  if (parts.length !== 2 || !/^[0-9]{1,9}$/.test(parts[1])) {
    return null;
  }
  let project;
  try {
    project = decodeURIComponent(parts[0]);
  } catch {
    return null;
  }
  if (project === "") {
    return null;
  }
  return { project: project, number: parts[1] };
}

function openStory(project, number) {
  openedFromList = true;
  location.hash = storyHash(project, number);
}

function renderDependencies(projectName, after) {
  const line = element("span", "after");
  line.appendChild(element("span", "after-label", Texts.after));
  for (const dependency of after) {
    const number = asNumber(dependency && dependency.number);
    if (number === null) {
      continue;
    }
    const target = asText(dependency.project) || projectName;
    const label = (asText(dependency.project) ? dependency.project : "") + "#" + number;
    const link = element("a", "dependency", label);
    link.href = storyHash(target, number);
    line.appendChild(link);
  }
  return line;
}

// A story's category as a chip (span.category-chip.category-<name>, the name as text), or null for no category or
// a value outside the fixed list.
function categoryChip(value) {
  if (typeof value !== "string" || !Categories.includes(value)) {
    return null;
  }
  const chip = document.createElement("span");
  chip.className = "category-chip category-" + value;
  chip.textContent = value;
  return chip;
}

// A security story's severity as a pill (span.severity-pill.severity-<level>, a visually-hidden "Severity: " and the
// level as text), or null for no severity or a value outside the fixed list.
function severityPill(value) {
  if (typeof value !== "string" || !Severities.includes(value)) {
    return null;
  }
  const pill = element("span", "severity-pill severity-" + value);
  pill.appendChild(element("span", "visually-hidden", "Severity: "));
  pill.append(value);
  return pill;
}

// Other machines' item claims per project (from /api/backlogs, set by renderProject): { items: Map(number -> claim),
// stale, checked (ms or null) }. Only numbers and text values; never used as a path or HTML.
const projectClaims = new Map();

function readClaims(project) {
  const items = new Map();
  for (const claim of asList(project && project.claims)) {
    const item = asNumber(claim && claim.item);
    if (item !== null && !items.has(item)) {
      items.set(item, claim);
    }
  }
  const checked = typeof (project && project.claimsChecked) === "string" ? Date.parse(project.claimsChecked) : NaN;
  return { items: items, stale: project && project.claimsStale === true, checked: Number.isNaN(checked) ? null : checked };
}

// "In progress on <machine> since <local time>" (another machine when it is unknown, no since part without a valid
// time), plus " · checked <n> min ago" while the claims are stale; built only with textContent.
function claimBadge(projectName, number) {
  const claims = projectClaims.get(projectName);
  const claim = claims ? claims.items.get(number) : undefined;
  if (!claim) {
    return null;
  }
  const machine = asText(claim.machine).trim();
  let text = Texts.claimOn + (machine !== "" ? machine : Texts.claimAnother);
  const claimed = typeof claim.claimed === "string" ? new Date(claim.claimed) : null;
  if (claimed !== null && !Number.isNaN(claimed.getTime())) {
    text += Texts.claimSince + claimed.toLocaleString([], {
      month: "short", day: "numeric", hour: "2-digit", minute: "2-digit",
    });
  }
  if (claims.stale && claims.checked !== null) {
    text += Texts.claimChecked + Math.max(0, Math.floor((Date.now() - claims.checked) / 60000)) + Texts.claimMinAgo;
  }
  const badge = document.createElement("span");
  badge.className = "claim-badge";
  badge.textContent = text;
  return badge;
}

// The estimates of the open and approval items per project name: Map(number -> estimate), set from every /api/backlogs
// answer (fetchBacklogs), because RoomKit's own lookup of a story's line does not pass them on. estimateRequest numbers
// the requests and estimatesFrom is the one the kept estimates came from, so a late answer never replaces a newer one.
let keptEstimates = new Map();
let estimateRequest = 0;
let estimatesFrom = 0;

// The { p25, median, p75 } of an estimate, or null unless all three are whole numbers, 0 or more, in that order.
function readEstimateRange(value) {
  if (!isObject(value)) {
    return null;
  }
  const { p25, median, p75 } = value;
  if (![p25, median, p75].every(Number.isInteger) || p25 < 0 || p25 > median || median > p75) {
    return null;
  }
  return { p25: p25, median: median, p75: p75 };
}

// An item's estimate from /api/backlogs as { group, jobs, runtime, tokens }, or null for a missing or malformed one
// (docs/estimates.md). tokens is null when no past job recorded any.
function readEstimate(value) {
  if (!isObject(value) || typeof value.group !== "string" || !Object.hasOwn(EstimateGroups, value.group)
    || !Number.isInteger(value.jobs) || value.jobs < 1) {
    return null;
  }
  const runtime = readEstimateRange(value.runtime);
  const tokens = value.tokens === null ? null : readEstimateRange(value.tokens);
  if (runtime === null || (tokens === null && value.tokens !== null)) {
    return null;
  }
  return { group: value.group, jobs: value.jobs, runtime: runtime, tokens: tokens };
}

function keepEstimates(data, request) {
  if (request < estimatesFrom) {
    return;
  }
  const kept = new Map();
  for (const project of asList(data && data.projects)) {
    const items = new Map();
    for (const entry of [...asList(project && project.open), ...asList(project && project.approval)]) {
      const number = asNumber(entry && entry.number);
      const estimate = readEstimate(entry && entry.estimate);
      if (number !== null && estimate !== null) {
        items.set(number, estimate);
      }
    }
    kept.set(asText(project && project.name), items);
  }
  keptEstimates = kept;
  estimatesFrom = request;
}

// Seconds as whole minutes, at least 1; always minutes, also for long jobs.
function minutesText(seconds) {
  return String(Math.max(1, Math.round(seconds / 60)));
}

// Tokens as "17.4M" (from 999,500 up, no trailing .0) or "850k" (at least 1k).
function tokensText(tokens) {
  return tokens >= 999500
    ? String(Math.round(tokens / 100000) / 10) + "M"
    : String(Math.max(1, Math.round(tokens / 1000))) + "k";
}

// "25 to 50", or one number when both ends read the same.
function rangeText(range, format) {
  const low = format(range.p25);
  const high = format(range.p75);
  return low === high ? low : low + Texts.estimateTo + high;
}

// A row's short line: "~35 min · ~6M tokens · 12 jobs", without the token part when tokens is null. A hidden
// "Estimate: " comes first, for screen readers.
function estimateLine(estimate) {
  const parts = ["~" + minutesText(estimate.runtime.median) + Texts.minutes];
  if (estimate.tokens !== null) {
    parts.push("~" + tokensText(estimate.tokens.median) + Texts.tokens);
  }
  parts.push(estimate.jobs + (estimate.jobs === 1 ? Texts.job : Texts.jobs));
  const line = element("span", "estimate");
  line.appendChild(element("span", "visually-hidden", Texts.estimate));
  line.append(parts.join(" · "));
  return line;
}

// The story page's line: "Estimate: 25 to 50 min · 4M to 8M tokens · from 12 similar jobs in this project".
function storyEstimate(estimate) {
  const parts = [rangeText(estimate.runtime, minutesText) + Texts.minutes];
  if (estimate.tokens !== null) {
    parts.push(rangeText(estimate.tokens, tokensText) + Texts.tokens);
  }
  const group = EstimateGroups[estimate.group];
  parts.push(Texts.estimateFrom + estimate.jobs + " " + (estimate.jobs === 1 ? group.one : group.many));
  return element("p", "story-estimate", Texts.estimate + parts.join(" · "));
}

// Sets, replaces or removes the estimate line of a story article from the kept estimates. It goes under the header
// chips, so the list names each of them, last first; chips placed later go before it, because they anchor on those.
function placeStoryEstimate(article, target) {
  const old = article.querySelector(":scope > .story-estimate");
  if (old !== null) {
    old.remove();
  }
  const items = keptEstimates.get(target.project);
  const estimate = items ? items.get(Number(target.number)) : undefined;
  if (estimate === undefined) {
    return;
  }
  for (const part of [".story-position", ".status-chip", ".severity-pill", ".category-chip", ".story-title"]) {
    const anchor = article.querySelector(":scope > " + part);
    if (anchor !== null) {
      anchor.after(storyEstimate(estimate));
      return;
    }
  }
}

// Reads the backlogs again for the shown story's estimate; the hidden list is not refreshed while a story is open. An
// answer for a story no longer shown changes no line. Returns false when it should be tried again: the request failed
// (the line stays as it is), or a form replaced the story meanwhile.
async function updateStoryEstimate(target) {
  const request = storyRequest;
  try {
    await fetchBacklogs();
  } catch {
    return false;
  }
  if (request !== storyRequest || currentView !== "story") {
    return true;
  }
  const article = document.querySelector("#story .story");
  if (article === null) {
    return false;
  }
  placeStoryEstimate(article, target);
  return true;
}

// A story's status as a chip (span.status-chip.status-<key>, a visually-hidden "Status: " and the label as text),
// or null for a mark outside the fixed map.
function statusChip(mark) {
  if (typeof mark !== "string" || !Object.hasOwn(StoryStatuses, mark)) {
    return null;
  }
  const status = StoryStatuses[mark];
  const chip = element("span", "status-chip status-" + status.key);
  chip.appendChild(element("span", "visually-hidden", "Status: "));
  chip.append(status.label);
  return chip;
}

// The last of the title, the category chip and the severity pill at the start of a story header; the status chip and
// the position go after it.
function storyHeaderAnchor(title) {
  let anchor = title;
  for (const name of ["category-chip", "severity-pill"]) {
    const next = anchor.nextElementSibling;
    if (next !== null && next.classList.contains(name)) {
      anchor = next;
    }
  }
  return anchor;
}

// Puts a status chip in a story header: after the title, or after the category chip and severity pill right under it.
function placeStatusChip(article, chip) {
  const title = article.querySelector(":scope > .story-title");
  if (title === null) {
    return;
  }
  storyHeaderAnchor(title).after(chip);
}

// The status chip of the shown story, from its backlog line's mark (edit.js's showStoryDecision); no chip when mark
// is null (the line can't be found).
function showStoryStatus(mark) {
  const article = document.querySelector("#story .story");
  if (article === null) {
    return;
  }
  const old = article.querySelector(":scope > .status-chip");
  if (old !== null) {
    old.remove();
  }
  const chip = mark === null ? null : statusChip(mark);
  if (chip !== null) {
    placeStatusChip(article, chip);
  }
}

// A story's place in its backlog group (#126) as text: "Position N", or null for anything but a whole number >= 1.
function storyPosition(position) {
  if (!Number.isInteger(position) || position < 1) {
    return null;
  }
  return element("span", "story-position", Texts.storyPosition + String(position));
}

// Puts the position in a story header right after the status chip, or after the severity pill, the category chip or
// the title when there is no status chip.
function placeStoryPosition(article, node) {
  const status = article.querySelector(":scope > .status-chip");
  if (status !== null) {
    status.after(node);
    return;
  }
  const title = article.querySelector(":scope > .story-title");
  if (title === null) {
    return;
  }
  storyHeaderAnchor(title).after(node);
}

// The position of the shown story, from the same /api/backlogs lookup as the status chip (edit.js's
// showStoryDecision); none when position is null (the line can't be found).
function showStoryPosition(position) {
  const article = document.querySelector("#story .story");
  if (article === null) {
    return;
  }
  const old = article.querySelector(":scope > .story-position");
  if (old !== null) {
    old.remove();
  }
  const node = position === null ? null : storyPosition(position);
  if (node !== null) {
    placeStoryPosition(article, node);
  }
}

// The 1-based place of a line in its group; a screen reader hears "position N", the eye sees only the digit.
function positionElement(position) {
  const node = element("span", "position");
  node.appendChild(element("span", "visually-hidden", Texts.position));
  node.append(String(position));
  return node;
}

function renderNumberedLine(projectName, version, entry, number, position) {
  const item = element("li", "numbered");
  const head = element("a", "head");
  head.href = storyHash(projectName, number);
  head.appendChild(positionElement(position));
  head.appendChild(element("span", "mark", Marks[asText(entry.mark)] || Marks[" "]));
  head.appendChild(element("span", "number", "#" + number));
  head.appendChild(titleElement(entry.title));
  const chip = categoryChip(entry.category);
  if (chip !== null) {
    head.appendChild(chip);
  }
  const severity = severityPill(entry.severity);
  if (severity !== null) {
    head.appendChild(severity);
  }
  const claim = claimBadge(projectName, number);
  if (claim !== null) {
    head.appendChild(claim);
  }
  if (entry.waiting === true) {
    head.appendChild(element("span", "badge badge-waiting", Texts.waiting));
  }
  item.appendChild(head);
  const estimate = readEstimate(entry.estimate);
  if (estimate !== null) {
    item.appendChild(estimateLine(estimate));
  }
  const after = asList(entry.after);
  if (after.length > 0) {
    item.appendChild(renderDependencies(projectName, after));
  }
  const rest = asText(entry.rest);
  if (rest !== "") {
    item.appendChild(element("span", "rest", rest));
  }
  appendEditRow(item, projectName, version, entry);
  // The whole row opens the story; the head and dependency links navigate on their own.
  item.addEventListener("click", (event) => {
    if (event.target instanceof Element && event.target.closest("a")) {
      openedFromList = true;
      return;
    }
    openStory(projectName, number);
  });
  return item;
}

// The edit row (edit.js) of a line that is not done, and the drag handle (edit.js) at the start of a [ ] or [?]
// line; both shown only while the project is in edit mode.
function appendEditRow(item, projectName, version, entry) {
  const handle = dragHandle(projectName, version, entry);
  if (handle !== null) {
    item.prepend(...handle);
  }
  const row = editRow(projectName, version, entry);
  if (row !== null) {
    item.appendChild(row);
  }
}

function renderLines(projectName, version, entries) {
  const list = element("ul", "lines");
  let position = 0;
  for (const entry of entries) {
    position += 1;
    const number = asNumber(entry && entry.number);
    if (number !== null) {
      list.appendChild(renderNumberedLine(projectName, version, entry, number, position));
      continue;
    }
    const item = element("li");
    item.appendChild(positionElement(position));
    item.appendChild(titleElement(entry && entry.title));
    const rest = asText(entry && entry.rest);
    if (rest !== "") {
      item.appendChild(element("span", "rest", rest));
    }
    appendEditRow(item, projectName, version, entry);
    list.appendChild(item);
  }
  return list;
}

function renderGroup(projectName, version, group, entries) {
  const heading = group.label + " (" + entries.length + ")";
  const details = element("details", "group");
  details.appendChild(element("summary", null, heading));
  details.appendChild(renderLines(projectName, version, entries));
  foldGroup(details, projectName, group.key);
  return details;
}

// The auto stop line as a divider of the Open list: a fixed text, no position number (the rows keep theirs). The
// separator role is on the label, so the edit controls next to it (edit.js) stay reachable for screen readers.
function renderStopLine(projectName, version, line) {
  const item = element("li", "stop-line");
  item.dataset.line = String(line);
  const label = element("span", "stop-line-label", Texts.stopLine);
  label.setAttribute("role", "separator");
  label.setAttribute("aria-label", Texts.stopLine);
  item.appendChild(label);
  appendStopEdit(item, projectName, version, line);
  return item;
}

// Puts the divider before the first Open row whose line is after the stop line, else at the end of the list. Without
// a stop line, the edit controls that add one (edit.js): Stop after this on every [ ] row and Add stop line.
function placeStopLine(details, projectName, version, stopLine, entries) {
  const list = details.querySelector(":scope > .lines");
  const rows = [...list.children];
  if (stopLine !== null) {
    const below = entries.findIndex((entry) => {
      const line = asNumber(entry && entry.line);
      return line !== null && line > stopLine;
    });
    list.insertBefore(renderStopLine(projectName, version, stopLine), below < 0 ? null : rows[below]);
    return;
  }
  entries.forEach((entry, index) => appendStopAfter(rows[index], projectName, version, entry));
  const add = addStopButton(projectName, version, entries);
  if (add !== null) {
    details.appendChild(add);
  }
}

// Without a stored state only Done (collapsed in Groups) starts closed; the plan's Waiting group starts open.
function groupDefaultOpen(key) {
  const group = Groups.find((entry) => entry.key === key);
  return !(group && group.collapsed === true);
}

function isObject(value) {
  return typeof value === "object" && value !== null && !Array.isArray(value);
}

// The stored states as an object without a prototype; a failed read, invalid JSON or a non-object counts as
// nothing stored.
function storedGroupStates() {
  let states;
  try {
    states = JSON.parse(localStorage.getItem(BacklogGroupsKey));
  } catch {
    return Object.create(null);
  }
  return Object.assign(Object.create(null), isObject(states) ? states : {});
}

// The stored state of one project's group (own properties only, booleans only), else the default.
function groupOpen(projectName, key) {
  const states = storedGroupStates();
  const project = Object.hasOwn(states, projectName) ? states[projectName] : null;
  const open = isObject(project) && Object.hasOwn(project, key) ? project[key] : null;
  return typeof open === "boolean" ? open : groupDefaultOpen(key);
}

// Stores one project's group state and keeps every other stored entry.
function storeGroupOpen(projectName, key, open) {
  const states = storedGroupStates();
  const old = Object.hasOwn(states, projectName) ? states[projectName] : null;
  const project = Object.assign(Object.create(null), isObject(old) ? old : {});
  project[key] = open;
  states[projectName] = project;
  try {
    localStorage.setItem(BacklogGroupsKey, JSON.stringify(states));
  } catch {
    // Private mode or storage off: the group still folds for this page.
  }
}

// Names the group, opens or closes it from the stored state (else the default) and stores each change by the user.
function foldGroup(details, projectName, key) {
  details.dataset.group = key;
  details.open = groupOpen(projectName, key);
  details.addEventListener("toggle", () => {
    if (details.open !== groupOpen(projectName, key)) {
      storeGroupOpen(projectName, key, details.open);
    }
  });
}

// A link "#N Title" to a story; the title is set as text.
function planItemLink(projectName, number, title) {
  const link = element("a", "plan-item");
  link.href = storyHash(projectName, number);
  link.appendChild(element("span", "number", "#" + number));
  link.appendChild(titleElement(title));
  return link;
}

// "Waits for" and one link per unmet dependency; a missing one is plain text with the fixed warning.
function renderWaitsFor(projectName, after) {
  const line = element("span", "after");
  line.appendChild(element("span", "after-label", Texts.waitsFor));
  for (const dependency of after) {
    const number = asNumber(dependency && dependency.number);
    if (number === null) {
      continue;
    }
    const target = asText(dependency.project) || projectName;
    const label = (target === projectName ? "" : target) + "#" + number;
    if (dependency.missing === true) {
      line.appendChild(element("span", "dependency-missing", label));
      line.appendChild(element("span", "missing", Texts.missing));
      continue;
    }
    const link = element("a", "dependency", label);
    link.href = storyHash(target, number);
    line.appendChild(link);
  }
  return line;
}

// What /factory next would take now, and the open items that wait (BacklogPlan on the server).
function renderPlan(projectName, project) {
  const plan = element("div", "plan");
  const next = element("p", "next");
  const item = project.next;
  const number = asNumber(item && item.number);
  if (project.stopped === true) {
    next.classList.add("next-stopped");
    next.textContent = Texts.stopped;
  } else if (number !== null) {
    next.appendChild(element("span", "next-label", Texts.next));
    next.appendChild(planItemLink(projectName, number, item.title));
    if (item.spike === true) {
      next.appendChild(element("span", "badge badge-spike", Texts.spike));
    }
    // Auto (/factory auto) takes no item below the stop line, so it stops before this one.
    if (item.belowStop === true) {
      next.appendChild(element("span", "next-stop", Texts.stopsBefore + number));
    }
  } else {
    next.textContent = Texts.nothingReady;
  }
  plan.appendChild(next);
  const blocked = asList(project.blocked).filter((entry) => asNumber(entry && entry.number) !== null);
  if (blocked.length > 0) {
    const group = element("details", "group waiting-group");
    group.appendChild(element("summary", null, Texts.waiting + " (" + blocked.length + ")"));
    const list = element("ul", "lines");
    let position = 0;
    for (const entry of blocked) {
      position += 1;
      const row = element("li");
      row.appendChild(positionElement(position));
      row.appendChild(planItemLink(projectName, entry.number, entry.title));
      row.appendChild(renderWaitsFor(projectName, asList(entry.after)));
      list.appendChild(row);
    }
    group.appendChild(list);
    foldGroup(group, projectName, "waiting");
    plan.appendChild(group);
  }
  return plan;
}

// The plan as one string: a section whose signature changed is replaced on a live refresh, even when only another
// project's backlog changed.
function planSignature(project) {
  if (!project || project.readable !== true) {
    return "";
  }
  const stop = asNumber(project.stopLine);
  // Other machines' claims too; the checked time only while stale (the badge shows its age then).
  const stale = project.claimsStale === true;
  const claims = [asList(project.claims), stale, stale ? project.claimsChecked || null : null];
  const estimates = [...asList(project.open), ...asList(project.approval)]
    .map((entry) => [asNumber(entry && entry.number), readEstimate(entry && entry.estimate)]);
  return JSON.stringify(
    [project.next || null, project.stopped === true, asList(project.blocked), stop, claims, estimates]);
}

function renderProject(project) {
  const section = element("section", "project");
  const name = asText(project && project.name);
  section.dataset.project = name;
  section.dataset.plan = planSignature(project);
  projectClaims.set(name, readClaims(project));
  section.hidden = backlogSectionHidden(name);
  const version = asText(project && project.version);
  const head = element("div", "project-head");
  head.appendChild(element("h2", null, asText(project && project.name)));
  section.appendChild(head);
  // Edits go to the backlog branch while a job runs; a fixed text, never git output.
  if (project && project.pending === true) {
    section.appendChild(element("p", "backlog-pending", Texts.pending));
  }
  if (!project || project.readable !== true) {
    const reason = reasonText(project);
    if (reason !== null) {
      section.appendChild(element("p", "error", reason));
      return section;
    }
    section.appendChild(element("p", "error", Texts.unreadable));
    return section;
  }
  if (version !== "") {
    head.appendChild(editToggle(name, section));
  }
  if (name !== FactoryName) {
    section.appendChild(statusLine(name));
    section.appendChild(releaseBlock(name));
  }
  section.appendChild(renderPlan(name, project));
  let shown = 0;
  const stopLine = asNumber(project.stopLine);
  for (const group of Groups) {
    const entries = asList(project[group.key]);
    const open = group.key === "open";
    if (entries.length > 0 || (open && stopLine !== null)) {
      section.appendChild(renderGroup(name, version, group, entries));
      if (open) {
        placeStopLine(section.lastElementChild, name, version, stopLine, entries);
      }
      shown += 1;
    }
  }
  if (shown === 0) {
    section.appendChild(element("p", "empty", Texts.noLines));
  }
  const add = addForm(name, version);
  if (add !== null) {
    section.appendChild(add);
  }
  return section;
}

// Replaces the backlog under the search box and updates the picker inside it (#243); the box (#133) is never removed or
// moved, so its field keeps text and focus.
function show(nodes) {
  const box = backlogSearchBox();
  for (const child of [...document.getElementById("backlogs").children]) {
    if (child !== box) {
      child.remove();
    }
  }
  box.after(...nodes);
  updateBacklogPicker();
}

// The stored choice; a failed read counts as nothing stored.
function storedBacklogProject() {
  try {
    return localStorage.getItem(BacklogProjectKey);
  } catch {
    return null;
  }
}

function storeBacklogProject(name) {
  try {
    localStorage.setItem(BacklogProjectKey, name);
  } catch {
    // Private mode or storage off: the picker still works for this page.
  }
}

function readableNames(projects) {
  return projects
    .filter((project) => (project && project.readable === true) || reasonText(project) !== null)
    .map((project) => asText(project.name));
}

// The stored project when it is readable, else "" for All projects (#214): chosen, nothing stored or an unknown name.
// The fallback is not stored.
function chosenBacklogProject() {
  const stored = storedBacklogProject();
  if (stored !== null && readableProjects.includes(stored)) {
    return stored;
  }
  return "";
}

// All projects shows every section, an unreadable project's too; a single project only its own.
function backlogSectionHidden(name) {
  const chosen = chosenBacklogProject();
  return chosen !== "" && name !== chosen;
}

// All projects first, then the readable projects.
function fillBacklogPicker(select) {
  const options = ["", ...readableProjects].map((name) => {
    const option = document.createElement("option");
    option.value = name;
    option.textContent = name === "" ? Texts.allProjects : name;
    return option;
  });
  select.replaceChildren(...options);
  select.value = chosenBacklogProject();
}

function renderBacklogPicker() {
  const picker = element("div", "backlog-picker");
  const label = element("label", null, Texts.project);
  label.htmlFor = "backlog-project";
  const select = document.createElement("select");
  select.id = "backlog-project";
  fillBacklogPicker(select);
  select.addEventListener("change", () => {
    storeBacklogProject(select.value);
    applyBacklogChoice();
    syncSearchProject();
  });
  picker.append(label, select);
  return picker;
}

// Sets the select and the hidden state of the existing sections from the choice, without a new fetch.
function applyBacklogChoice() {
  const chosen = chosenBacklogProject();
  const select = document.getElementById("backlog-project");
  if (select !== null && select.value !== chosen && document.activeElement !== select) {
    select.value = chosen;
  }
  for (const section of document.querySelectorAll("#backlogs > section.project")) {
    section.hidden = backlogSectionHidden(section.dataset.project);
  }
}

// A story link into another readable project makes it the choice (route()); unknown names change nothing, and All
// projects stays All projects.
function chooseBacklogProject(name) {
  if (chosenBacklogProject() === "" || !readableProjects.includes(name)) {
    return;
  }
  storeBacklogProject(name);
  applyBacklogChoice();
  syncSearchProject();
}

// Search (RoomKit's search.js) uses the project the Backlogs picker shows; "" (All projects) searches every
// project. Passed only when it changed, so a live refresh or a new show does not search again for nothing.
let searchProjectPassed = null;

function syncSearchProject() {
  const project = chosenBacklogProject();
  if (project === searchProjectPassed) {
    return;
  }
  searchProjectPassed = project;
  setRoomKitSearchProject(project);
}

// The picker sits in the search box on its own line right after the search form, so under Mark and Category and above
// the search status and results (#243). It is there while a section shows and a project is readable. Called on every
// show, live refresh and route to Backlogs: search.js builds its form on the first show of Backlogs, which can come
// after the backlogs were loaded, and replaces the whole box then. Its options are rebuilt only when the names changed,
// and never while the select has focus (the next refresh tries again).
function updateBacklogPicker() {
  const box = backlogSearchBox();
  const picker = box.querySelector(":scope > .backlog-picker");
  if (readableProjects.length === 0 || document.querySelector("#backlogs > section.project") === null) {
    if (picker !== null) {
      picker.remove();
    }
    return;
  }
  if (picker === null) {
    const form = box.querySelector(":scope > .search-form");
    if (form !== null) {
      form.after(renderBacklogPicker());
    }
    return;
  }
  const select = picker.querySelector("select");
  if (document.activeElement === select) {
    return;
  }
  const names = Array.from(select.options, (option) => option.value).slice(1); // without All projects
  if (JSON.stringify(names) !== JSON.stringify(readableProjects)) {
    fillBacklogPicker(select);
  }
}

// Every section below the search box, with the picker (when a project is readable) in it; renderProject hides the
// sections the choice leaves out.
function showProjects(projects) {
  readableProjects = readableNames(projects);
  const sections = projects.map(renderProject);
  show(sections);
  applyBacklogChoice();
  syncSearchProject();
}

// The backlogs response, whose estimates are kept (keepEstimates); throws on a network error or an error status.
// Its project names go to the Jobs page's Project drop-down (board.js).
async function fetchBacklogs() {
  estimateRequest += 1;
  const request = estimateRequest;
  const response = await authFetch("/api/backlogs", { cache: "no-store" });
  if (!response.ok) {
    throw new Error("status");
  }
  const data = await response.json();
  keepEstimates(data, request);
  keepBoardProjects(data, request);
  return data;
}

async function load() {
  let data;
  try {
    data = await fetchBacklogs();
  } catch {
    show([element("p", "error", Texts.unreachable)]);
    return;
  }
  const projects = asList(data && data.projects);
  if (projects.length === 0) {
    show([element("p", "empty", Texts.noProjects)]);
    return;
  }
  showProjects(projects);
}

// Live refresh (live.js): only the sections of the named projects, and those whose plan signature changed, are
// replaced, each in place, so scroll, edit mode and every group's open or closed state stay. A section with an open
// Add or title form, or with focus inside, is left alone; its name is returned so the next check tries again. A
// failed request returns every name.
async function refreshBacklogs(names) {
  let data;
  try {
    data = await fetchBacklogs();
  } catch {
    return names;
  }
  const main = document.getElementById("backlogs");
  const projects = asList(data && data.projects);
  readableProjects = readableNames(projects);
  const sections = new Map();
  for (const section of main.querySelectorAll(":scope > section.project")) {
    sections.set(section.dataset.project, section);
  }
  const scroll = window.scrollY;
  if (sections.size === 0) {
    // The list shows a fixed text (loading, error or no projects): show it whole.
    if (projects.length === 0) {
      show([element("p", "empty", Texts.noProjects)]);
    } else {
      showProjects(projects);
    }
    restoreListScroll(main, scroll);
    return [];
  }
  const wanted = new Set(names);
  const left = [];
  const listed = new Set();
  let previous = null;
  for (const project of projects) {
    const name = asText(project && project.name);
    listed.add(name);
    const old = sections.get(name);
    const changed = wanted.has(name) || (old !== undefined && old.dataset.plan !== planSignature(project));
    if (old && (!changed || sectionBusy(old))) {
      if (changed) {
        left.push(name);
      }
      previous = old;
      continue;
    }
    const next = renderProject(project);
    if (old) {
      keepOpenGroups(old, next);
      old.replaceWith(next);
    } else if (previous) {
      previous.after(next);
    } else {
      backlogSearchBox().after(next);
    }
    previous = next;
  }
  for (const [name, old] of sections) {
    if (!listed.has(name) && wanted.has(name)) {
      if (sectionBusy(old)) {
        left.push(name);
      } else {
        old.remove();
      }
    }
  }
  if (main.querySelector(":scope > section.project") === null) {
    show([element("p", "empty", Texts.noProjects)]);
  } else {
    updateBacklogPicker();
    applyBacklogChoice();
    syncSearchProject();
  }
  restoreListScroll(main, scroll);
  return left;
}

function restoreListScroll(main, scroll) {
  if (!main.hidden) {
    window.scrollTo(0, scroll);
  }
}

// True while the user works in the section: an open title or Add form, or focus inside it.
function sectionBusy(section) {
  return section.querySelector(".edit-title-form") !== null
    || section.querySelector("details.edit-add[open]") !== null
    || section.contains(document.activeElement);
}

// Each group of the new section keeps the open state of the old section's group with the same name, even when
// storage fails; a group that newly appears keeps its stored state or default.
function keepOpenGroups(old, next) {
  const before = new Map();
  for (const group of old.querySelectorAll("details.group")) {
    before.set(group.dataset.group, group.open);
  }
  for (const group of next.querySelectorAll("details.group")) {
    if (before.has(group.dataset.group)) {
      group.open = before.get(group.dataset.group);
    }
  }
}

// Story view: blocks come as plain texts and are built with createElement/textContent only.

function renderInlines(parent, inlines) {
  for (const inline of asList(inlines)) {
    const text = asText(inline && inline.text);
    const kind = asText(inline && inline.kind);
    if (kind === "code") {
      parent.appendChild(element("code", null, text));
    } else if (kind === "strong") {
      parent.appendChild(element("strong", null, text));
    } else if (kind === "em") {
      parent.appendChild(element("em", null, text));
    } else {
      parent.appendChild(element("span", null, text));
    }
  }
  return parent;
}

// A table scrolls sideways inside its own box so a wide one never widens the page.
function renderTable(block) {
  const wrap = element("div", "story-table");
  const table = element("table");
  const head = element("thead");
  const headRow = element("tr");
  for (const cell of asList(block.header)) {
    headRow.appendChild(renderInlines(element("th"), cell));
  }
  head.appendChild(headRow);
  table.appendChild(head);
  const body = element("tbody");
  for (const row of asList(block.rows)) {
    const line = element("tr");
    for (const cell of asList(row)) {
      line.appendChild(renderInlines(element("td"), cell));
    }
    body.appendChild(line);
  }
  table.appendChild(body);
  wrap.appendChild(table);
  return wrap;
}

function renderBlock(block) {
  const kind = asText(block && block.kind);
  if (kind === "heading") {
    const level = Math.min(Math.max(asNumber(block.level) || 1, 1), 3);
    return renderInlines(element("h" + (level + 1), "story-heading"), block.inlines);
  }
  if (kind === "list") {
    const list = element(block.ordered === true ? "ol" : "ul", "story-list");
    for (const item of asList(block.items)) {
      list.appendChild(renderInlines(element("li"), item));
    }
    return list;
  }
  if (kind === "code") {
    const pre = element("pre", "story-code");
    pre.appendChild(element("code", null, asText(block.text)));
    return pre;
  }
  if (kind === "table") {
    return renderTable(block);
  }
  return renderInlines(element("p"), block && block.inlines);
}

function backButton() {
  const button = element("button", "back", Texts.back);
  button.type = "button";
  button.addEventListener("click", goBack);
  return button;
}

function goBack() {
  if (openedFromList) {
    history.back();
    return;
  }
  history.replaceState(null, "", location.pathname + location.search);
  route();
}

function showStoryContent(nodes, extra) {
  const main = document.getElementById("story");
  const bar = element("div", "story-bar");
  bar.appendChild(backButton());
  for (const node of extra || []) {
    bar.appendChild(node);
  }
  const footer = element("div", "story-footer");
  footer.appendChild(backButton());
  main.replaceChildren(bar, ...nodes, footer);
}

// Thrown by fetchStory for a GitHub backlog's story that has a fixed text (#193, #627): its reason is
// "github_backlog" (404: the item has no story on GitHub), "loading" or "github_failed" (503: the backlog is not read).
class GithubStoryError extends Error {
  constructor(reason) {
    super(reason);
    this.reason = reason;
  }
}

// The fixed reasons of a story error status, by status.
const GithubStoryReasons = { 404: ["github_backlog"], 503: ["loading", "github_failed"] };

// The story response; throws on a network error or an error status (GithubStoryError for a GitHub reason).
async function fetchStory(target) {
  const response = await authFetch(
    "/api/story?project=" + encodeURIComponent(target.project) + "&number=" + encodeURIComponent(target.number),
    { cache: "no-store" });
  if (!response.ok) {
    const reasons = Object.hasOwn(GithubStoryReasons, response.status) ? GithubStoryReasons[response.status] : [];
    const reason = reasons.length > 0 ? await storyErrorReason(response) : null;
    if (reason !== null && reasons.includes(reason)) {
      throw new GithubStoryError(reason);
    }
    const failure = new Error("status");
    failure.status = response.status;
    throw failure;
  }
  return response.json();
}

// The reason of a story error body, or null when it has none or can't be read.
async function storyErrorReason(response) {
  try {
    const body = await response.json();
    return body && typeof body.reason === "string" ? body.reason : null;
  } catch {
    return null;
  }
}

// The fixed text for a story that failed to load; never the server's message.
function storyErrorText(error) {
  if (!(error instanceof GithubStoryError)) {
    return Texts.storyFailed;
  }
  if (error.reason === "github_backlog") {
    return Texts.storyNoGithubText;
  }
  if (error.reason === "loading") {
    return Texts.githubLoading;
  }
  if (error.reason === "github_failed") {
    return Texts.githubFailed;
  }
  return Texts.storyFailed;
}

// Set on the error text of a story page that waits for its GitHub backlog (#922: 503 loading or github_failed), so
// the next live check (refreshStory) loads the story again. Never a new text.
const StoryRetryAttribute = "data-story-retry";

// True for a story error that only waits for the GitHub backlog to be read (loading, or a failed read retried).
function storyWaitsForBacklog(error) {
  return error instanceof GithubStoryError
    && (error.reason === "loading" || error.reason === "github_failed");
}

// True for a story error that is a 404: the item has no story on GitHub, or no story at all.
function storyNotFound(error) {
  return error instanceof GithubStoryError ? error.reason === "github_backlog" : error.status === 404;
}

async function loadStory(target) {
  storyRequest += 1;
  const request = storyRequest;
  showStoryContent([element("p", "status", Texts.loading)]);
  let data;
  try {
    data = await fetchStory(target);
  } catch (error) {
    if (request === storyRequest) {
      const text = element("p", "error", storyErrorText(error));
      if (storyWaitsForBacklog(error)) {
        text.setAttribute(StoryRetryAttribute, "");
      }
      showStoryContent([text]);
      document.querySelector("#story .back").focus({ preventScroll: true });
    }
    return;
  }
  if (request !== storyRequest) {
    return;
  }
  // Move focus into the story so keyboard and screen-reader users don't stay on the hidden list.
  showLoadedStory(target, data, true);
  await updateStoryEstimate(target);
}

// Shows a loaded story (a 200 of /api/story): the article with the kept estimate, Edit story and Add note, then the
// status chip, position and decision buttons. loadStory and a retry of a waiting page (#922) both render through
// here, so they match.
function showLoadedStory(target, data, focusTitle) {
  const article = renderStoryArticle(data);
  placeStoryEstimate(article, target);
  const title = article.querySelector(".story-title");
  showStoryContent([article], [
    storyEditButton(target, data, () => loadStory(target)),
    storyNoteButton(target, data, () => loadStory(target)),
  ]);
  if (focusTitle) {
    title.focus({ preventScroll: true });
  }
  showStoryDecision(target, data);
}

// A story page that waits for its GitHub backlog (#922, the data-story-retry text): one fetch on a live check. A 200
// shows the story as loadStory does, a 404 its fixed text (and the page stops waiting); anything else keeps the text
// as it is and returns false, so the next live check tries again. Any other page without a story is left alone.
async function retryStory(target) {
  const waiting = document.querySelector("#story p.error[" + StoryRetryAttribute + "]");
  if (waiting === null) {
    return true;
  }
  const request = storyRequest;
  let data;
  try {
    data = await fetchStory(target);
  } catch (error) {
    if (request !== storyRequest || currentView !== "story" || !waiting.isConnected) {
      return true;
    }
    if (storyNotFound(error)) {
      waiting.removeAttribute(StoryRetryAttribute);
      waiting.textContent = storyErrorText(error);
      return true;
    }
    return false;
  }
  if (request !== storyRequest || currentView !== "story" || !waiting.isConnected) {
    return true;
  }
  // Focus moves to the title only from the page itself (the Back button loadStory focused) or from nowhere.
  const active = document.activeElement;
  const focusTitle = active === null || active === document.body
    || document.getElementById("story").contains(active);
  showLoadedStory(target, data, focusTitle);
  return updateStoryEstimate(target);
}

function renderStoryArticle(data) {
  const heading = asText(data && data.project) + " #" + asNumber(data && data.number) + " " + asText(data && data.title);
  const article = element("article", "story");
  const title = element("h1", "story-title", heading);
  title.tabIndex = -1;
  article.appendChild(title);
  const chip = categoryChip(data && data.category);
  if (chip !== null) {
    article.appendChild(chip);
  }
  const severity = severityPill(data && data.severity);
  if (severity !== null) {
    article.appendChild(severity);
  }
  for (const block of asList(data && data.blocks)) {
    article.appendChild(renderBlock(block));
  }
  return article;
}

// The project of the story on screen, or null when no story is shown.
function openStoryProject() {
  const target = parseStoryHash(location.hash);
  return currentView === "story" && target !== null ? target.project : null;
}

// Live refresh (live.js): the open story is rendered again in place, with no Loading… text, the same scroll and
// focus kept on the same element. Left alone while the Edit story form is open. A page that waits for its GitHub
// backlog loads the story (retryStory, #922). Returns false when it should be tried again (form open, or the story's
// or the estimate's request failed).
async function refreshStory() {
  const target = parseStoryHash(location.hash);
  const editing = () => document.querySelector("#story .edit-story-form") !== null
    || document.querySelector("#story .add-note-form") !== null;
  if (currentView !== "story" || target === null) {
    return true;
  }
  if (editing()) {
    return false;
  }
  const old = document.querySelector("#story .story");
  if (old === null) {
    return retryStory(target);
  }
  const request = storyRequest;
  let data;
  try {
    data = await fetchStory(target);
  } catch {
    return false;
  }
  if (request !== storyRequest || !old.isConnected) {
    return true;
  }
  if (editing()) {
    return false;
  }
  const scroll = window.scrollY;
  const article = renderStoryArticle(data);
  const focusedTitle = old.contains(document.activeElement);
  const status = old.querySelector(":scope > .status-chip");
  if (status !== null) {
    placeStatusChip(article, status);
  }
  const position = old.querySelector(":scope > .story-position");
  if (position !== null) {
    placeStoryPosition(article, position);
  }
  placeStoryEstimate(article, target);
  old.replaceWith(article);
  const reload = () => loadStory(target);
  for (const [selector, make] of [[".edit-story-button", storyEditButton], [".add-note-button", storyNoteButton]]) {
    const button = document.querySelector("#story " + selector);
    if (button !== null) {
      const focusedButton = button === document.activeElement;
      const next = make(target, data, reload);
      button.replaceWith(next);
      if (focusedButton) {
        next.focus({ preventScroll: true });
      }
    }
  }
  if (focusedTitle) {
    article.querySelector(".story-title").focus({ preventScroll: true });
  }
  showStoryDecision(target, data);
  window.scrollTo(0, scroll);
  return updateStoryEstimate(target);
}

const Views = ["backlogs", "board", "capture", "history", "doctor", "week", "job", "story"];
const ViewTitles = {
  backlogs: "Backlogs",
  board: "Jobs",
  capture: "Capture",
  history: "History",
  doctor: "Health",
  week: "This week",
};
const BacklogsRoute = "#backlogs";
// The old Inbox and Tasks tabs (#135): their items are in the backlog now, so bookmarks open the Backlogs.
const InboxRoute = "#inbox";
const TasksRoute = "#tasks";
// A page without its own tab marks the tab it belongs to: a job is on the Jobs board, a story in a backlog.
const TabForView = { job: "board", story: "backlogs" };
// This week, History and Health are behind the More button (#475): while one is shown, the button and its menu link
// are marked.
const MoreViews = new Set(["week", "history", "doctor"]);
// Another name for Health: it opens the Health view and becomes #doctor in place.
const HealthRoute = "#health";
let currentView = null;

function viewFor(hash) {
  if (parseStoryHash(hash)) {
    return "story";
  }
  if (parseJobHash(hash) !== null) {
    return "job";
  }
  // #week opens the current week, #week/<YYYYWW> that week (week.js).
  if (parseWeekHash(hash) !== null) {
    return "week";
  }
  // The old Search tab: the search field is now at the top of the Backlogs, so bookmarks open the Backlogs.
  if (hash === SearchRoute) {
    return "backlogs";
  }
  // The old Inbox and Tasks tabs: their items are in the backlog, so bookmarks open the Backlogs too.
  if (hash === InboxRoute || hash === TasksRoute) {
    return "backlogs";
  }
  if (hash === CaptureRoute) {
    return "capture";
  }
  if (hash === HistoryRoute) {
    return "history";
  }
  if (hash === DoctorRoute) {
    return "doctor";
  }
  if (hash === HealthRoute) {
    return "doctor";
  }
  return hash === BoardRoute ? "board" : "backlogs";
}

// The More menu (#475): plain links above the tab bar that #tab-more shows and hides (a disclosure, not role="menu").
function moreMenuOpen() {
  return !document.getElementById("tab-more-menu").hidden;
}

function openMoreMenu() {
  document.getElementById("tab-more-menu").hidden = false;
  document.getElementById("tab-more").setAttribute("aria-expanded", "true");
}

function closeMoreMenu() {
  document.getElementById("tab-more-menu").hidden = true;
  document.getElementById("tab-more").setAttribute("aria-expanded", "false");
}

function toggleMoreMenu() {
  if (moreMenuOpen()) {
    closeMoreMenu();
  } else {
    openMoreMenu();
  }
}

// The button toggles the menu; choosing a link, a tap or click outside the button and the menu, and Escape close it.
// Escape moves focus back to the button.
function setUpMoreMenu() {
  const button = document.getElementById("tab-more");
  const menu = document.getElementById("tab-more-menu");
  button.addEventListener("click", toggleMoreMenu);
  for (const link of menu.querySelectorAll("a")) {
    link.addEventListener("click", closeMoreMenu);
  }
  document.addEventListener("pointerdown", (event) => {
    if (moreMenuOpen() && !button.contains(event.target) && !menu.contains(event.target)) {
      closeMoreMenu();
    }
  });
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape" && moreMenuOpen()) {
      closeMoreMenu();
      button.focus();
    }
  });
}

function showView(name) {
  // Every view change closes the More menu, so it never stays open over a new view or the token view.
  closeMoreMenu();
  // While the token view is shown, no data view or header is.
  const blocked = tokenViewShown();
  for (const view of Views) {
    document.getElementById(view).hidden = blocked || view !== name;
  }
  // The wide board view widens the header too, so the title lines up with the board's left edge.
  document.body.classList.toggle("view-board", !blocked && name === "board");
  const top = document.getElementById("top");
  top.hidden = blocked || !(name in ViewTitles);
  if (!top.hidden) {
    document.getElementById("top-title").textContent = ViewTitles[name];
  }
  // The bottom tab bar is on every view, the job and story pages too; only the token view hides it.
  document.querySelector(".tab-bar").hidden = blocked;
  const current = TabForView[name] || name;
  for (const link of document.querySelectorAll(".tab-bar a")) {
    if (link.dataset.view === current) {
      link.setAttribute("aria-current", "page");
    } else {
      link.removeAttribute("aria-current");
    }
  }
  // This week, History and Health: the More button and the matching menu link carry the mark, and no other link does.
  const more = MoreViews.has(current);
  const button = document.getElementById("tab-more");
  if (more) {
    button.setAttribute("aria-current", "page");
  } else {
    button.removeAttribute("aria-current");
  }
  for (const link of document.querySelectorAll("#tab-more-menu a")) {
    if (more && link.dataset.view === current) {
      link.setAttribute("aria-current", "page");
    } else {
      link.removeAttribute("aria-current");
    }
  }
}

function route() {
  const next = viewFor(location.hash);
  // #search becomes #backlogs in place, with the search field at the top focused.
  const fromSearch = location.hash === SearchRoute;
  if (fromSearch) {
    history.replaceState(null, "", BacklogsRoute);
  }
  // #inbox and #tasks become #backlogs in place too (no new history entry), scrolled to the top.
  const fromOldTab = location.hash === InboxRoute || location.hash === TasksRoute;
  if (fromOldTab) {
    history.replaceState(null, "", BacklogsRoute);
  }
  // #health becomes #doctor in place (no new history entry).
  if (location.hash === HealthRoute) {
    history.replaceState(null, "", DoctorRoute);
  }
  // Keep the scroll position of the list being left, so Back returns to it.
  if (currentView === "backlogs" && next !== "backlogs") {
    listScroll = window.scrollY;
  }
  if (currentView === "board" && next !== "board") {
    rememberBoardScroll();
  }
  currentView = next;
  routeEditNotice();
  if (next !== "story") {
    storyRequest += 1;
    openedFromList = false;
    document.getElementById("story").replaceChildren();
  }
  if (next !== "job") {
    leaveJob();
  }
  showView(next);
  liveRouteChanged();
  if (next === "story") {
    window.scrollTo(0, 0);
    const target = parseStoryHash(location.hash);
    if (target !== null && !openedFromList) {
      chooseBacklogProject(target.project);
    }
    loadStory(target);
    return;
  }
  if (next === "job") {
    showJob(parseJobHash(location.hash));
    return;
  }
  if (next === "board") {
    showBoard();
    showUsage();
    return;
  }
  if (next === "capture") {
    showCapture();
    window.scrollTo(0, 0);
    return;
  }
  if (next === "history") {
    showHistory();
    return;
  }
  if (next === "doctor") {
    showDoctor();
    return;
  }
  if (next === "week") {
    showWeek();
    return;
  }
  if (fromOldTab) {
    listScroll = 0;
  }
  showStatus();
  showReleases();
  showSearch();
  updateBacklogPicker();
  if (fromSearch) {
    window.scrollTo(0, 0);
    focusSearch();
    return;
  }
  window.scrollTo(0, listScroll);
}

function registerServiceWorker() {
  if (!("serviceWorker" in navigator)) {
    return;
  }
  // A failed registration only means no fast start; show nothing.
  navigator.serviceWorker.register("/sw.js").catch(() => undefined);
}

// The app badge (#476): the number of blocked (needs-human) jobs over every project, the same count as the Jobs
// tab's #blocked-count badge, capped at 999 (setRoomKitBadge's limit); null while the counts are unknown.
function appBadgeCount(jobs) {
  const counts = countJobs(jobs);
  if (counts === null) {
    return null;
  }
  return Math.min(counts.blocked, 999);
}

// RoomKit host hooks, registered at load time (after counts.js and live.js): every counts read of the board is checked
// against the open job page (board.js), and each live check verifies an open decision (act.js) before the shown
// views refresh; its promise holds that refresh until the check has started. A second counts hook sets the app badge to
// the blocked count through RoomKit's setRoomKitBadge (push.js), which clears it at 0.
roomKitHooks.on("jobCounts", (jobs) => {
  refreshOpenJob(jobs);
});
roomKitHooks.on("jobCounts", (jobs) => {
  const count = appBadgeCount(jobs);
  if (count !== null) {
    return setRoomKitBadge(count);
  }
  return undefined;
});
roomKitHooks.on("liveChecked", ({ jobsChanged, recovered, firstCheck }) =>
  recheckPendingCancel(jobsChanged || recovered || firstCheck, { includeForm: firstCheck }));

// After Save: show the current view again and reload its data, the backlogs and the counts on the Backlogs and Jobs
// tabs.
onTokenSaved(() => {
  route();
  load();
  loadBacklogCounts();
  loadJobCounts();
});
if (!hasToken()) {
  showTokenView(false);
}
setUpMoreMenu();
window.addEventListener("hashchange", route);
route();
load();
loadBacklogCounts();
loadJobCounts();
startLiveChecks();
registerServiceWorker();
