"use strict";

// This week (#192): the weekly plan from /api/week (job.py's week JSON): goals with their status, tasks grouped by
// owner with their live state and story links, and release lines, with a week picker over every week that has a
// plan. Read-only. Fetched on every show of #week and on every week change, never on a timer and never from a
// RoomKit hook (the release lookup runs git in every listed project). Older answers are dropped through a request
// counter; a refresh keeps the chosen week and never replaces the picker while it has focus. Loaded after releases.js
// and before live.js and app.js; their functions (element, authFetch) are only called at run time. Every plan text is
// set with textContent; class names come only from the fixed maps below.

const WeekTexts = {
  loading: "Loading…",
  noCurrent: "No plan covers today.",
  noPlans: "No weekly plans yet.",
  noPlan: "No plan for that week.",
  failed: "This week is unavailable.",
  githubLoading: "Loading the backlog…",
  githubFailed: "Couldn't read this backlog from GitHub. It will try again shortly.",
  pickLabel: "Week",
  current: " (current)",
  dash: " – ",
  previous: "Previous week",
  next: "Next week",
  goals: "Goals",
  tasks: "Tasks",
  releases: "Releases",
  waitsFor: "waits for ",
  separator: ", ",
  version: "v",
  mergeOne: "1 merge",
  merges: " merges",
  since: " since ",
  noRelease: ", no release yet",
  goal: { open: "Open", reached: "Reached", dropped: "Dropped" },
  task: {
    done: "Done",
    running: "Running",
    waiting: "Waiting on a person",
    blocked: "Blocked",
    open: "Open",
    missing: "Missing item",
  },
  release: {
    released: "Released",
    blocked: "Blocked",
    "up-to-date": "Up to date",
    due: "Due",
    missing: "Unavailable",
  },
};

// The task groups, in the order they are shown; an empty group is left out.
const WeekOwners = [
  { key: "you", label: "You" },
  { key: "collaborator", label: "Collaborator" },
  { key: "factory", label: "Factory" },
];

const WeekRoute = "#week";
const WeekApi = "/api/week";
const WeekPattern = /^[0-9]{4}(0[1-9]|[1-4][0-9]|5[0-3])$/;
const WeekRefPattern = /^([A-Za-z0-9_][A-Za-z0-9_.-]*)#([0-9]{1,6})$/;
const WeekStatusClass = { goal: "week-goal-", task: "week-", release: "week-release-" };

let weekRequest = 0;
// The listed weeks of the last good answer ({week, from, to, current}), and the week shown (null when none is).
let weekList = [];
let weekShown = null;

// The week a #week hash names: {week: null} for #week (the current week), {week: "YYYYWW"} for #week/YYYYWW, else
// null (not a week route).
function parseWeekHash(hash) {
  if (hash === WeekRoute) {
    return { week: null };
  }
  if (!hash.startsWith(WeekRoute + "/")) {
    return null;
  }
  const week = hash.slice(WeekRoute.length + 1);
  return WeekPattern.test(week) ? { week: week } : null;
}

function weekHash(week) {
  return WeekRoute + "/" + week;
}

// A <Project>#<n> ref as a #story/<Project>/<n> link target, or null for anything else.
function weekStoryHash(ref) {
  const match = typeof ref === "string" ? WeekRefPattern.exec(ref) : null;
  if (match === null) {
    return null;
  }
  return "#story/" + encodeURIComponent(match[1]) + "/" + Number(match[2]);
}

function weekText(value) {
  return typeof value === "string" ? value : "";
}

// The listed weeks with every field checked; null when the list has another shape.
function readWeekList(value) {
  if (!Array.isArray(value)) {
    return null;
  }
  const weeks = [];
  for (const item of value) {
    if (!item || typeof item.week !== "string" || !WeekPattern.test(item.week)) {
      return null;
    }
    weeks.push({ week: item.week, from: weekText(item.from), to: weekText(item.to), current: item.current === true });
  }
  return weeks;
}

// The plan with only known statuses (an unknown one makes the whole plan unreadable), or null.
function readWeekPlan(plan) {
  if (!plan || !Array.isArray(plan.goals) || !Array.isArray(plan.tasks) || !Array.isArray(plan.releases)) {
    return null;
  }
  const goals = [];
  for (const goal of plan.goals) {
    if (!goal || !Object.hasOwn(WeekTexts.goal, goal.status)) {
      return null;
    }
    goals.push({ title: weekText(goal.title), status: goal.status, note: weekText(goal.note) });
  }
  const tasks = [];
  for (const task of plan.tasks) {
    if (!task || !Object.hasOwn(WeekTexts.task, task.status) || !WeekOwners.some((owner) => owner.key === task.owner)) {
      return null;
    }
    tasks.push({
      text: weekText(task.text),
      owner: task.owner,
      ref: weekText(task.ref),
      status: task.status,
      waitsFor: Array.isArray(task.waitsFor) ? task.waitsFor.filter((ref) => weekStoryHash(ref) !== null) : [],
    });
  }
  const releases = [];
  for (const release of plan.releases) {
    if (!release || !Object.hasOwn(WeekTexts.release, release.status)) {
      return null;
    }
    releases.push({
      project: weekText(release.project),
      version: weekText(release.version),
      lastTag: typeof release.lastTag === "string" ? release.lastTag : null,
      mergesSince: Number.isInteger(release.mergesSince) && release.mergesSince >= 0 ? release.mergesSince : null,
      status: release.status,
    });
  }
  return { goals: goals, tasks: tasks, releases: releases };
}

function weekViewShown() {
  return !document.getElementById("week").hidden;
}

// Builds the fixed parts once: the picker bar, a status line and the content.
function buildWeekView() {
  if (document.getElementById("week-status")) {
    return;
  }
  const bar = element("div", "week-bar");
  bar.id = "week-bar";
  bar.hidden = true;
  const status = element("p", "status week-status-line", WeekTexts.loading);
  status.id = "week-status";
  status.setAttribute("role", "status");
  const content = element("div", "week-content");
  content.id = "week-content";
  document.getElementById("week").replaceChildren(bar, status, content);
}

function showWeekStatus(text, className) {
  const status = document.getElementById("week-status");
  status.className = className + " week-status-line";
  status.textContent = text;
  status.hidden = text === "";
}

// The label of a listed week: "<from> – <to>", with " (current)" on the current one.
function weekLabel(entry) {
  return entry.from + WeekTexts.dash + entry.to + (entry.current ? WeekTexts.current : "");
}

// Today's local date as YYYY-MM-DD, only to aim the arrows when no week is shown.
function weekToday() {
  const now = new Date();
  return String(now.getFullYear()).padStart(4, "0") + "-" + String(now.getMonth() + 1).padStart(2, "0") + "-"
    + String(now.getDate()).padStart(2, "0");
}

// The neighbouring entries of the shown week: the one before and the one after in the list (null at an end). With no
// week shown, the last week before today and the first one after it.
function weekNeighbours(list, shown) {
  const index = list.findIndex((entry) => entry.week === shown);
  if (index >= 0) {
    return {
      previous: index > 0 ? list[index - 1].week : null,
      next: index < list.length - 1 ? list[index + 1].week : null,
    };
  }
  const today = weekToday();
  const before = list.filter((entry) => entry.to < today);
  const after = list.filter((entry) => entry.from > today);
  return {
    previous: before.length > 0 ? before[before.length - 1].week : null,
    next: after.length > 0 ? after[0].week : null,
  };
}

// The picker: button.week-prev, select#week-pick of every listed week, button.week-next.
function renderWeekPicker(list) {
  const previous = element("button", "week-arrow week-prev", "‹");
  previous.type = "button";
  previous.setAttribute("aria-label", WeekTexts.previous);
  previous.addEventListener("click", () => moveWeek(-1));
  const select = element("select", "week-pick");
  select.id = "week-pick";
  select.setAttribute("aria-label", WeekTexts.pickLabel);
  for (const entry of list) {
    const option = element("option", "", weekLabel(entry));
    option.value = entry.week;
    select.appendChild(option);
  }
  select.addEventListener("change", () => chooseWeek(select.value));
  const next = element("button", "week-arrow week-next", "›");
  next.type = "button";
  next.setAttribute("aria-label", WeekTexts.next);
  next.addEventListener("click", () => moveWeek(1));
  return [previous, select, next];
}

// Whether the picker shows exactly these weeks with these labels.
function weekPickerMatches(select, list) {
  if (select === null || select.options.length !== list.length) {
    return false;
  }
  return list.every((entry, index) => select.options[index].value === entry.week
    && select.options[index].textContent === weekLabel(entry));
}

// Shows the picker for the list and the shown week. A picker with the same weeks is updated in place; a changed list
// replaces it, except while it has focus (then only its value and arrows are updated, as far as they still fit).
function applyWeekPicker(list, shown) {
  const bar = document.getElementById("week-bar");
  if (list.length === 0) {
    if (!bar.contains(document.activeElement)) {
      bar.replaceChildren();
      bar.hidden = true;
    }
    return;
  }
  let select = bar.querySelector("#week-pick");
  if (!weekPickerMatches(select, list) && !bar.contains(document.activeElement)) {
    bar.replaceChildren(...renderWeekPicker(list));
    select = bar.querySelector("#week-pick");
  }
  bar.hidden = false;
  if (select === null) {
    return;
  }
  const index = Array.from(select.options).findIndex((option) => option.value === shown);
  select.selectedIndex = index;
  const neighbours = weekNeighbours(list, shown);
  bar.querySelector("button.week-prev").disabled = neighbours.previous === null;
  bar.querySelector("button.week-next").disabled = neighbours.next === null;
}

// An arrow: the neighbouring listed week.
function moveWeek(step) {
  const neighbours = weekNeighbours(weekList, weekShown);
  const target = step < 0 ? neighbours.previous : neighbours.next;
  if (target !== null) {
    chooseWeek(target);
  }
}

// Choosing a week sets #week/<YYYYWW> as a new history entry (bookmarkable, Back works) and loads it.
function chooseWeek(week) {
  if (!WeekPattern.test(week)) {
    return;
  }
  if (location.hash !== weekHash(week)) {
    history.pushState(null, "", weekHash(week));
  }
  loadWeek(week);
}

function renderWeekSection(className, title, items) {
  const section = element("section", "week-section " + className);
  const id = className + "-title";
  section.setAttribute("aria-labelledby", id);
  const heading = element("h2", "week-heading", title);
  heading.id = id;
  section.append(heading, ...items);
  return section;
}

function renderWeekGoal(goal) {
  const row = element("li", "week-goal");
  row.appendChild(element("span", "week-goal-title", goal.title));
  row.appendChild(element("span", "week-chip " + WeekStatusClass.goal + goal.status, WeekTexts.goal[goal.status]));
  if (goal.note !== "") {
    row.appendChild(element("p", "week-note", goal.note));
  }
  return row;
}

function renderWeekTask(task) {
  const row = element("li", task.status === "done" ? "week-task week-done" : "week-task");
  row.appendChild(element("span", "week-chip week-status " + WeekStatusClass.task + task.status,
    WeekTexts.task[task.status]));
  const target = weekStoryHash(task.ref);
  if (target !== null) {
    const link = element("a", "week-task-text", task.text);
    link.href = target;
    row.appendChild(link);
  } else {
    row.appendChild(element("span", "week-task-text", task.text));
  }
  if (task.waitsFor.length > 0) {
    const waits = element("span", "week-waits", WeekTexts.waitsFor);
    task.waitsFor.forEach((ref, index) => {
      if (index > 0) {
        waits.appendChild(document.createTextNode(WeekTexts.separator));
      }
      const link = element("a", "week-wait", ref);
      link.href = weekStoryHash(ref);
      waits.appendChild(link);
    });
    row.appendChild(waits);
  }
  return row;
}

// The tasks of one owner: not-done tasks in the file's order, then the done ones.
function weekGroupTasks(tasks, owner) {
  const own = tasks.filter((task) => task.owner === owner);
  return own.filter((task) => task.status !== "done").concat(own.filter((task) => task.status === "done"));
}

function renderWeekGroups(tasks) {
  const groups = [];
  for (const owner of WeekOwners) {
    const own = weekGroupTasks(tasks, owner.key);
    if (own.length === 0) {
      continue;
    }
    const group = element("div", "week-group week-group-" + owner.key);
    const list = element("ul", "lines week-list");
    list.append(...own.map(renderWeekTask));
    group.append(element("h3", "week-group-title", owner.label), list);
    groups.push(group);
  }
  return groups;
}

// "N merges since <lastTag>", "1 merge since …", "N merges, no release yet", or "" when mergesSince is null.
function weekMergesText(release) {
  if (release.mergesSince === null) {
    return "";
  }
  const count = release.mergesSince === 1 ? WeekTexts.mergeOne : String(release.mergesSince) + WeekTexts.merges;
  return release.lastTag === null ? count + WeekTexts.noRelease : count + WeekTexts.since + release.lastTag;
}

function renderWeekRelease(release) {
  const row = element("li", "week-release");
  row.appendChild(element("span", "week-release-project", release.project));
  if (release.version !== "") {
    row.appendChild(element("span", "week-release-version", WeekTexts.version + release.version));
  }
  row.appendChild(element("span", "week-chip " + WeekStatusClass.release + release.status,
    WeekTexts.release[release.status]));
  const merges = weekMergesText(release);
  if (merges !== "") {
    row.appendChild(element("span", "week-merges", merges));
  }
  return row;
}

// The sections in order: Goals, Tasks (You, Collaborator, Factory), Releases; an empty section is left out.
function renderWeekPlan(plan) {
  const sections = [];
  if (plan.goals.length > 0) {
    const list = element("ul", "lines week-list");
    list.append(...plan.goals.map(renderWeekGoal));
    sections.push(renderWeekSection("week-goals", WeekTexts.goals, [list]));
  }
  if (plan.tasks.length > 0) {
    sections.push(renderWeekSection("week-tasks", WeekTexts.tasks, renderWeekGroups(plan.tasks)));
  }
  if (plan.releases.length > 0) {
    const list = element("ul", "lines week-list");
    list.append(...plan.releases.map(renderWeekRelease));
    sections.push(renderWeekSection("week-releases", WeekTexts.releases, [list]));
  }
  return sections;
}

// The reason of a week_failed body (#627: "loading" or "github_failed" when only a GitHub backlog is not read), or
// null when it has none or can't be read.
async function weekErrorReason(response) {
  try {
    const body = await response.json();
    return body && body.error === "week_failed" && typeof body.reason === "string" ? body.reason : null;
  } catch {
    return null;
  }
}

// The fixed text for a week that can't be shown; never server text.
function weekFailedText(status, reason) {
  if (status === 404) {
    return WeekTexts.noPlan;
  }
  if (reason === "loading") {
    return WeekTexts.githubLoading;
  }
  if (reason === "github_failed") {
    return WeekTexts.githubFailed;
  }
  return WeekTexts.failed;
}

// The status style for that text: "empty" for no plan, "status" while a GitHub backlog loads, else "error".
function weekFailedClass(status, reason) {
  if (status === 404) {
    return "empty";
  }
  return reason === "loading" ? "status" : "error";
}

// One /api/week call for the week (null: the current one); an older answer is dropped. Returns false when it failed.
async function loadWeek(week) {
  weekRequest += 1;
  const request = weekRequest;
  buildWeekView();
  if (document.getElementById("week-content").childElementCount === 0) {
    showWeekStatus(WeekTexts.loading, "status");
  }
  let status = 0;
  let reason = null;
  let data = null;
  try {
    const response = await authFetch(week === null ? WeekApi : WeekApi + "?week=" + week, { cache: "no-store" });
    status = response.status;
    if (response.ok) {
      data = await response.json();
    } else if (status === 502) {
      reason = await weekErrorReason(response);
    }
  } catch {
    data = null;
  }
  if (request !== weekRequest) {
    return true;
  }
  const list = data === null ? null : readWeekList(data.weeks);
  const plan = data === null || data.plan === null ? null : readWeekPlan(data.plan);
  const content = document.getElementById("week-content");
  if (list === null || (data.plan !== null && plan === null)) {
    weekShown = week;
    applyWeekPicker(weekList, weekShown);
    content.replaceChildren();
    showWeekStatus(weekFailedText(status, reason), weekFailedClass(status, reason));
    return false;
  }
  weekList = list;
  weekShown = plan === null ? null : weekText(data.week);
  applyWeekPicker(weekList, weekShown);
  if (plan === null) {
    content.replaceChildren();
    showWeekStatus(list.length === 0 ? WeekTexts.noPlans : WeekTexts.noCurrent, "empty");
    return true;
  }
  const scroll = window.scrollY;
  content.replaceChildren(...renderWeekPlan(plan));
  showWeekStatus("", "status");
  if (weekViewShown()) {
    window.scrollTo(0, scroll);
  }
  return true;
}

// Called by app.js each time #week or #week/<YYYYWW> is shown.
function showWeek() {
  const target = parseWeekHash(location.hash);
  loadWeek(target === null ? null : target.week);
}
