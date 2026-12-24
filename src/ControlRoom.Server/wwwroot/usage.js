"use strict";

// Plan usage card on the Jobs board (#26): section#usage-card in main#board, between the update banner and the
// board's status line. It shows the last plan usage report PRWatch saved on this Mac (/api/usage): the 5-hour and
// weekly percent used, each reset time, and how old the report is. Read-only; no Claude call refreshes it. Fetched
// on every Jobs board show (app.js route calls showUsage) and, while the board is shown, on RoomKit's liveChecked
// hook at most once per UsageRefreshMs; never while the token view is shown. Older answers are dropped by a request
// counter. board.js never touches the card: its render replaces only #board-content. Loaded after week.js and
// before live.js and app.js; board.js' formatTime and formatDuration, token.js' authFetch and tokenViewShown and
// counts.js' roomKitHooks are loaded before it. Every text is fixed (UsageTexts) and set with textContent.

const UsageTexts = {
  title: "Plan usage",
  fiveHour: "5-hour: ",
  weekly: "Weekly: ",
  used: "% used",
  resets: " · resets ",
  noData: "no data",
  asOf: "As of ",
  ago: " ago",
  none: "No usage data yet",
  failed: "Usage unavailable.",
};

const UsageApi = "/api/usage";
const UsageRefreshMs = 60000;

let usageRequest = 0;
// Date.now() when the last /api/usage call started, or null before the first.
let usageFetchedAt = null;

// One window as { percent, resets } (resets a Date or null), or null for a missing or malformed window.
function readUsageWindow(value) {
  if (!value || typeof value !== "object") {
    return null;
  }
  const percent = value.percent;
  if (typeof percent !== "number" || !Number.isInteger(percent) || percent < 0 || percent > 100) {
    return null;
  }
  let resets = null;
  if (typeof value.resetsAt === "string") {
    const date = new Date(value.resetsAt);
    resets = Number.isNaN(date.getTime()) ? null : date;
  }
  return { percent: percent, resets: resets };
}

// The answer as "none" (no report yet), { fiveHour, sevenDay, ageSeconds }, or "failed" for any other shape.
function readUsage(data) {
  if (!data || typeof data !== "object" || !("usage" in data)) {
    return "failed";
  }
  const usage = data.usage;
  if (usage === null) {
    return "none";
  }
  if (typeof usage !== "object" || typeof usage.ageSeconds !== "number" || !Number.isInteger(usage.ageSeconds)
    || usage.ageSeconds < 0) {
    return "failed";
  }
  return {
    fiveHour: readUsageWindow(usage.fiveHour),
    sevenDay: readUsageWindow(usage.sevenDay),
    ageSeconds: usage.ageSeconds,
  };
}

// "5-hour: 34% used · resets <local time>", the reset part left out without a time, "5-hour: no data" for null.
function usageLine(label, window) {
  const line = document.createElement("p");
  line.className = "usage-line";
  if (window === null) {
    line.textContent = label + UsageTexts.noData;
    return line;
  }
  let text = label + window.percent + UsageTexts.used;
  if (window.resets !== null) {
    text += UsageTexts.resets + formatTime(window.resets, false);
  }
  line.textContent = text;
  return line;
}

function usageText(className, text) {
  const node = document.createElement("p");
  node.className = className;
  node.textContent = text;
  return node;
}

// Fills the card from one read answer: the two window lines and the age, the no-data text, or the failed text.
function renderUsage(state) {
  const card = document.getElementById("usage-card");
  document.getElementById("usage-title").textContent = UsageTexts.title;
  const body = document.getElementById("usage-body");
  if (state === "none") {
    body.replaceChildren(usageText("usage-none", UsageTexts.none));
  } else if (state === "failed") {
    body.replaceChildren(usageText("usage-failed", UsageTexts.failed));
  } else {
    body.replaceChildren(
      usageLine(UsageTexts.fiveHour, state.fiveHour),
      usageLine(UsageTexts.weekly, state.sevenDay),
      usageText("usage-age", UsageTexts.asOf + formatDuration(state.ageSeconds) + UsageTexts.ago));
  }
  card.hidden = false;
}

// One /api/usage call (never while the token view is shown); an older answer is dropped.
async function loadUsage() {
  if (tokenViewShown()) {
    return;
  }
  usageRequest += 1;
  const request = usageRequest;
  usageFetchedAt = Date.now();
  let state = "failed";
  try {
    const response = await authFetch(UsageApi, { cache: "no-store" });
    if (response.ok) {
      state = readUsage(await response.json());
    }
  } catch {
    state = "failed";
  }
  if (request !== usageRequest) {
    return;
  }
  renderUsage(state);
}

// Called by app.js each time the Jobs board is shown.
function showUsage() {
  loadUsage();
}

// Whether the Jobs board itself (not the job page or the token view) is shown.
function usageBoardShown() {
  return !tokenViewShown() && !document.getElementById("board").hidden;
}

// While the board is shown, a live check refreshes the card at most once per UsageRefreshMs. The hook does not wait
// for the call, so the board refresh is never held back.
roomKitHooks.on("liveChecked", () => {
  if (usageBoardShown() && (usageFetchedAt === null || Date.now() - usageFetchedAt >= UsageRefreshMs)) {
    loadUsage();
  }
  return undefined;
});
