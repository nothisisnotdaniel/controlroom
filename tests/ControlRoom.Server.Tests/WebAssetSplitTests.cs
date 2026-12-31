using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Hosting;

namespace ControlRoom.Server.Tests;

/// <summary>The web files split between ControlRoom's and RoomKit's <c>wwwroot</c> (386): every path develop
/// served is still served at its URL with the same bytes and headers, in Development and Production, and the only
/// changed files differ by the lines moved to <c>room.js</c>.</summary>
public sealed class WebAssetSplitTests
{
    private static readonly string[] AppFiles =
    [
        "index.html", "manifest.webmanifest", "icons/apple-touch-icon.png", "icons/icon-192.png", "icons/icon-512.png",
        "app.js", "board.js", "act.js", "status.js", "releases.js", "week.js", "usage.js", "room.js", "room.css",
    ];

    private static readonly string[] KitFiles =
    [
        "app.css", "sw.js", "token.js", "push.js", "edit.js", "counts.js", "search.js", "capture.js", "history.js",
        "doctor.js", "live.js",
    ];

    // Each moved line, by the RoomKit file it came from; it is in room.js verbatim.
    private static readonly Dictionary<string, string[]> MovedLines = new(StringComparer.Ordinal)
    {
        ["token.js"] = ["const TokenKey = \"controlroom-token\";"],
        ["capture.js"] = ["const CaptureProjectKey = \"controlroom-capture-project\";"],
        ["history.js"] = ["const HistoryProjectKey = \"controlroom-history-project\";"],
        ["push.js"] =
        [
            "  homeScreen: \"To get notifications on iPhone, add Control Room to the Home Screen and open it from there.\",",
            "  denied: \"Notifications are blocked for Control Room. Allow them in Settings, then check again.\",",
        ],
        ["sw.js"] = ["const CacheName = \"controlroom-shell-\" + CacheVersion;", "  updated: \"ControlRoom updated\","],
    };

    // Edits made after the split, each as (text now, text on develop then): the factory backlog section (402).
    // #407: job ids may end in "." plus 32 lower-case hex characters.
    private const string JobPatternNow = "{1,80}(\\.[0-9a-f]{32})?$/;";

    private const string JobPatternDevelop = "{1,80}$/;";

    private static readonly Dictionary<string, (string Now, string Develop)[]> LaterEdits = new(StringComparer.Ordinal)
    {
        ["app.js"] =
        [
            // #243: the Backlogs picker sits in the search box, under Mark and Category.
            ("// Replaces the backlog under the search box and updates the picker inside it (#243); "
                    + "the box (#133) is never removed or\n"
                + "// moved, so its field keeps text and focus.\n"
                + "function show(nodes) {\n",
                "// Replaces the backlog under the search box and the picker above it (none by "
                    + "default); the box (#133) is never removed\n"
                + "// or moved, so its field keeps text and focus.\n"
                + "function show(nodes, picker = null) {\n"),
            ("  box.after(...nodes);\n"
                + "  updateBacklogPicker();\n"
                + "}\n",
                "  if (picker !== null) {\n"
                + "    box.before(picker);\n"
                + "  }\n"
                + "  box.after(...nodes);\n"
                + "}\n"),
            ("// The picker sits in the search box on its own line right after the search form, so "
                    + "under Mark and Category and above\n"
                + "// the search status and results (#243). It is there while a section shows and a "
                    + "project is readable. Called on every\n"
                + "// show, live refresh and route to Backlogs: search.js builds its form on the "
                    + "first show of Backlogs, which can come\n"
                + "// after the backlogs were loaded, and replaces the whole box then. Its options "
                    + "are rebuilt only when the names changed,\n"
                + "// and never while the select has focus (the next refresh tries again).\n"
                + "function updateBacklogPicker() {\n"
                + "  const box = backlogSearchBox();\n"
                + "  const picker = box.querySelector(\":scope > .backlog-picker\");\n"
                + "  if (readableProjects.length === 0 || document.querySelector(\"#backlogs > "
                    + "section.project\") === null) {\n"
                + "    if (picker !== null) {\n"
                + "      picker.remove();\n"
                + "    }\n"
                + "    return;\n"
                + "  }\n"
                + "  if (picker === null) {\n"
                + "    const form = box.querySelector(\":scope > .search-form\");\n"
                + "    if (form !== null) {\n"
                + "      form.after(renderBacklogPicker());\n"
                + "    }\n"
                + "    return;\n"
                + "  }\n",
                "// After a live refresh: the picker follows the readable list. Its options are "
                    + "rebuilt only when the names changed,\n"
                + "// and never while the select has focus (the next refresh tries again).\n"
                + "function updateBacklogPicker(main) {\n"
                + "  const picker = main.querySelector(\":scope > div.backlog-picker\");\n"
                + "  if (readableProjects.length === 0) {\n"
                + "    if (picker !== null) {\n"
                + "      picker.remove();\n"
                + "    }\n"
                + "    return;\n"
                + "  }\n"
                + "  if (picker === null) {\n"
                + "    backlogSearchBox().before(renderBacklogPicker());\n"
                + "    return;\n"
                + "  }\n"),
            ("// Every section below the search box, with the picker (when a project is readable) "
                    + "in it; renderProject hides the\n"
                + "// sections the choice leaves out.\n",
                "// The picker (when a project is readable) above the search box and every section "
                    + "below it; renderProject hides those\n"
                + "// the choice leaves out.\n"),
            ("  show(sections);\n"
                + "  applyBacklogChoice();\n",
                "  show(sections, readableProjects.length > 0 ? renderBacklogPicker() : null);\n"),
            ("    updateBacklogPicker();\n",
                "    updateBacklogPicker(main);\n"),
            ("  showSearch();\n"
                + "  updateBacklogPicker();\n"
                + "  if (fromSearch) {\n",
                "  showSearch();\n"
                + "  if (fromSearch) {\n"),
            // #232: "from 1 job" for every kind, and the row's hidden "Estimate: ".
            ("  all: { one: \"job\", many: \"jobs\" },\n",
                "  all: { one: \"all job\", many: \"all jobs\" },\n"),
            ("// A row's short line: \"~35 min · ~6M tokens · 12 jobs\", without the token part when tokens is null."
                + " A hidden\n// \"Estimate: \" comes first, for screen readers.\nfunction estimateLine(estimate) {",
                "// A row's short line: \"~35 min · ~6M tokens · 12 jobs\", without the token part when tokens is null."
                + "\nfunction estimateLine(estimate) {"),
            ("  const line = element(\"span\", \"estimate\");\n"
                + "  line.appendChild(element(\"span\", \"visually-hidden\", Texts.estimate));\n"
                + "  line.append(parts.join(\" · \"));\n  return line;\n",
                "  return element(\"span\", \"estimate\", parts.join(\" · \"));\n"),
            // #1036: the Project drop-down on the Jobs page instead of the pills.
            ("\n// The backlogs response, whose estimates are kept (keepEstimates); throws on a network error or an error status.\n// Its project names go to the Jobs page's Project drop-down (board.js).\nasync function fetchBacklogs() {\n  estimateRequest += 1;\n",
                "\n// The backlogs response, whose estimates are kept (keepEstimates); throws on a network error or an error status.\nasync function fetchBacklogs() {\n  estimateRequest += 1;\n"),
            ("  const data = await response.json();\n  keepEstimates(data, request);\n  keepBoardProjects(data, request);\n  return data;\n}\n",
                "  const data = await response.json();\n  keepEstimates(data, request);\n  return data;\n}\n"),
            // #214: All projects in the Backlogs picker, which now sits above the search box (last change first).
            ("    } else {\n      backlogSearchBox()",
                "    } else if (picker !== null) {\n      picker.after(next);\n    } else {\n      backlogSearchBox()"),
            ("  const wanted =",
                "  const picker = main.querySelector(\":scope > div.backlog-picker\");\n  const wanted ="),
            ("  show(sections, readableProjects.length > 0 ? renderBacklogPicker() : null);\n",
                "  show(readableProjects.length > 0 ? [renderBacklogPicker(), ...sections] : sections);\n"),
            ("// The picker (when a project is readable) above the search box and every section below it; renderProject hides those\n// the choice leaves out.\n",
                "// The picker (when a project is readable) and every section; renderProject hides all but the chosen one.\n"),
            ("  const names = Array.from(select.options, (option) => option.value).slice(1); // without All projects\n",
                "  const names = Array.from(select.options, (option) => option.value);\n"),
            ("    backlogSearchBox().before(renderBacklogPicker());\n",
                "    backlogSearchBox().after(renderBacklogPicker());\n"),
            ("const project = chosenBacklogProject();",
                "const project = chosenBacklogProject() ?? \"\";"),
            ("uses the project the Backlogs picker shows; \"\" (All projects) searches every\n// project. Passed",
                "uses the project the Backlogs picker shows; \"\" (no readable project) means all\n// projects. Passed"),
            ("// A story link into another readable project makes it the choice (route()); unknown names change nothing, and All\n// projects stays All projects.\nfunction chooseBacklogProject(name) {\n  if (chosenBacklogProject() === \"\" || !readableProjects.includes(name)) {\n",
                "// A story link into another readable project makes it the choice (route()); unknown names change nothing.\nfunction chooseBacklogProject(name) {\n  if (!readableProjects.includes(name)) {\n"),
            ("if (select !== null && select.value !== chosen &&",
                "if (select !== null && chosen !== null && select.value !== chosen &&"),
            ("// The stored project when it is readable, else \"\" for All projects (#214): chosen, nothing stored or an unknown name.\n// The fallback is not stored.\nfunction chosenBacklogProject() {\n  const stored = storedBacklogProject();\n  if (stored !== null && readableProjects.includes(stored)) {\n    return stored;\n  }\n  return \"\";\n}\n\n// All projects shows every section, an unreadable project's too; a single project only its own.\nfunction backlogSectionHidden(name) {\n  const chosen = chosenBacklogProject();\n  return chosen !== \"\" && name !== chosen;\n}\n\n// All projects first, then the readable projects.\nfunction fillBacklogPicker(select) {\n  const options = [\"\", ...readableProjects].map((name) => {\n    const option = document.createElement(\"option\");\n    option.value = name;\n    option.textContent = name === \"\" ? Texts.allProjects : name;\n    return option;\n  });\n",
                "// The stored project when it is readable, else the first readable one (not stored); null when none is readable.\nfunction chosenBacklogProject() {\n  const stored = storedBacklogProject();\n  if (stored !== null && readableProjects.includes(stored)) {\n    return stored;\n  }\n  return readableProjects.length > 0 ? readableProjects[0] : null;\n}\n\n// Only the chosen project's section is shown; with no readable project every section is.\nfunction backlogSectionHidden(name) {\n  const chosen = chosenBacklogProject();\n  return chosen !== null && name !== chosen;\n}\n\nfunction fillBacklogPicker(select) {\n  const options = readableProjects.map((name) => {\n    const option = document.createElement(\"option\");\n    option.value = name;\n    option.textContent = name;\n    return option;\n  });\n"),
            ("  if (picker !== null) {\n    box.before(picker);\n  }\n  box.after(...nodes);\n}\n",
                "  box.after(...nodes);\n}\n"),
            ("// Replaces the backlog under the search box and the picker above it (none by default); the box (#133) is never removed\n// or moved, so its field keeps text and focus.\nfunction show(nodes, picker = null) {\n",
                "// Replaces the backlog under the search box; the box (#133) stays the first child, so its field keeps text and focus.\nfunction show(nodes) {\n"),
            ("// The project shown on Backlogs, kept on this device: only a project name or \"\" (All projects), never the token.\n",
                "// The project shown on Backlogs, kept on this device: only a project name, never the token.\n"),
            ("  project: \"Project\",\n  allProjects: \"All projects\",\n",
                "  project: \"Project\",\n"),
            // #1030: the backlog items' factory estimates (docs/estimates.md).
            ("  estimate: \"Estimate: \",\n  estimateFrom: \"from \",\n  estimateTo: \" to \",\n  minutes: \" min\",\n  tokens: \" tokens\",\n  job: \" job\",\n  jobs: \" jobs\",\n};\n\n// The past jobs an estimate is based on (RoomKit's group names), as text after their count: for one job, for more.\n// A group outside this map makes the estimate malformed.\nconst EstimateGroups = {\n  \"project+category\": { one: \"similar job in this project\", many: \"similar jobs in this project\" },\n  category: { one: \"similar job\", many: \"similar jobs\" },\n  all: { one: \"all job\", many: \"all jobs\" },\n",
                ""),
            ("// The estimates of the open and approval items per project name: Map(number -> estimate), set from every /api/backlogs\n// answer (fetchBacklogs), because RoomKit's own lookup of a story's line does not pass them on. estimateRequest numbers\n// the requests and estimatesFrom is the one the kept estimates came from, so a late answer never replaces a newer one.\nlet keptEstimates = new Map();\nlet estimateRequest = 0;\nlet estimatesFrom = 0;\n\n// The { p25, median, p75 } of an estimate, or null unless all three are whole numbers, 0 or more, in that order.\nfunction readEstimateRange(value) {\n  if (!isObject(value)) {\n    return null;\n  }\n  const { p25, median, p75 } = value;\n  if (![p25, median, p75].every(Number.isInteger) || p25 < 0 || p25 > median || median > p75) {\n    return null;\n  }\n  return { p25: p25, median: median, p75: p75 };\n}\n\n// An item's estimate from /api/backlogs as { group, jobs, runtime, tokens }, or null for a missing or malformed one\n// (docs/estimates.md). tokens is null when no past job recorded any.\nfunction readEstimate(value) {\n  if (!isObject(value) || typeof value.group !== \"string\" || !Object.hasOwn(EstimateGroups, value.group)\n    || !Number.isInteger(value.jobs) || value.jobs < 1) {\n    return null;\n  }\n  const runtime = readEstimateRange(value.runtime);\n  const tokens = value.tokens === null ? null : readEstimateRange(value.tokens);\n  if (runtime === null || (tokens === null && value.tokens !== null)) {\n    return null;\n  }\n  return { group: value.group, jobs: value.jobs, runtime: runtime, tokens: tokens };\n}\n\nfunction keepEstimates(data, request) {\n  if (request < estimatesFrom) {\n    return;\n  }\n  const kept = new Map();\n  for (const project of asList(data && data.projects)) {\n    const items = new Map();\n    for (const entry of [...asList(project && project.open), ...asList(project && project.approval)]) {\n      const number = asNumber(entry && entry.number);\n      const estimate = readEstimate(entry && entry.estimate);\n      if (number !== null && estimate !== null) {\n        items.set(number, estimate);\n      }\n    }\n    kept.set(asText(project && project.name), items);\n  }\n  keptEstimates = kept;\n  estimatesFrom = request;\n}\n\n// Seconds as whole minutes, at least 1; always minutes, also for long jobs.\nfunction minutesText(seconds) {\n  return String(Math.max(1, Math.round(seconds / 60)));\n}\n\n// Tokens as \"17.4M\" (from 999,500 up, no trailing .0) or \"850k\" (at least 1k).\nfunction tokensText(tokens) {\n  return tokens >= 999500\n    ? String(Math.round(tokens / 100000) / 10) + \"M\"\n    : String(Math.max(1, Math.round(tokens / 1000))) + \"k\";\n}\n\n// \"25 to 50\", or one number when both ends read the same.\nfunction rangeText(range, format) {\n  const low = format(range.p25);\n  const high = format(range.p75);\n  return low === high ? low : low + Texts.estimateTo + high;\n}\n\n// A row's short line: \"~35 min · ~6M tokens · 12 jobs\", without the token part when tokens is null.\nfunction estimateLine(estimate) {\n  const parts = [\"~\" + minutesText(estimate.runtime.median) + Texts.minutes];\n  if (estimate.tokens !== null) {\n    parts.push(\"~\" + tokensText(estimate.tokens.median) + Texts.tokens);\n  }\n  parts.push(estimate.jobs + (estimate.jobs === 1 ? Texts.job : Texts.jobs));\n  return element(\"span\", \"estimate\", parts.join(\" · \"));\n}\n\n// The story page's line: \"Estimate: 25 to 50 min · 4M to 8M tokens · from 12 similar jobs in this project\".\nfunction storyEstimate(estimate) {\n  const parts = [rangeText(estimate.runtime, minutesText) + Texts.minutes];\n  if (estimate.tokens !== null) {\n    parts.push(rangeText(estimate.tokens, tokensText) + Texts.tokens);\n  }\n  const group = EstimateGroups[estimate.group];\n  parts.push(Texts.estimateFrom + estimate.jobs + \" \" + (estimate.jobs === 1 ? group.one : group.many));\n  return element(\"p\", \"story-estimate\", Texts.estimate + parts.join(\" · \"));\n}\n\n// Sets, replaces or removes the estimate line of a story article from the kept estimates. It goes under the header\n// chips, so the list names each of them, last first; chips placed later go before it, because they anchor on those.\nfunction placeStoryEstimate(article, target) {\n  const old = article.querySelector(\":scope > .story-estimate\");\n  if (old !== null) {\n    old.remove();\n  }\n  const items = keptEstimates.get(target.project);\n  const estimate = items ? items.get(Number(target.number)) : undefined;\n  if (estimate === undefined) {\n    return;\n  }\n  for (const part of [\".story-position\", \".status-chip\", \".severity-pill\", \".category-chip\", \".story-title\"]) {\n    const anchor = article.querySelector(\":scope > \" + part);\n    if (anchor !== null) {\n      anchor.after(storyEstimate(estimate));\n      return;\n    }\n  }\n}\n\n// Reads the backlogs again for the shown story's estimate; the hidden list is not refreshed while a story is open. An\n// answer for a story no longer shown changes no line. Returns false when it should be tried again: the request failed\n// (the line stays as it is), or a form replaced the story meanwhile.\nasync function updateStoryEstimate(target) {\n  const request = storyRequest;\n  try {\n    await fetchBacklogs();\n  } catch {\n    return false;\n  }\n  if (request !== storyRequest || currentView !== \"story\") {\n    return true;\n  }\n  const article = document.querySelector(\"#story .story\");\n  if (article === null) {\n    return false;\n  }\n  placeStoryEstimate(article, target);\n  return true;\n}\n\n",
                ""),
            ("  const estimate = readEstimate(entry.estimate);\n  if (estimate !== null) {\n    item.appendChild(estimateLine(estimate));\n  }\n",
                ""),
            ("  const estimates = [...asList(project.open), ...asList(project.approval)]\n    .map((entry) => [asNumber(entry && entry.number), readEstimate(entry && entry.estimate)]);\n  return JSON.stringify(\n    [project.next || null, project.stopped === true, asList(project.blocked), stop, claims, estimates]);\n",
                "  return JSON.stringify([project.next || null, project.stopped === true, asList(project.blocked), stop, claims]);\n"),
            ("// The backlogs response, whose estimates are kept (keepEstimates); throws on a network error or an error status.\n",
                "// The backlogs response; throws on a network error or an error status.\n"),
            ("  estimateRequest += 1;\n  const request = estimateRequest;\n",
                ""),
            ("  const data = await response.json();\n  keepEstimates(data, request);\n  return data;\n",
                "  return response.json();\n"),
            ("  await updateStoryEstimate(target);\n",
                ""),
            ("// Shows a loaded story (a 200 of /api/story): the article with the kept estimate, Edit story and Add note, then the\n// status chip, position and decision buttons. loadStory and a retry of a waiting page (#922) both render through\n// here, so they match.\n",
                "// Shows a loaded story (a 200 of /api/story): the article, Edit story and Add note, then the status chip, position\n// and decision buttons. loadStory and a retry of a waiting page (#922) both render through here, so they match.\n"),
            ("  const article = renderStoryArticle(data);\n  placeStoryEstimate(article, target);\n",
                "  const article = renderStoryArticle(data);\n"),
            ("  showLoadedStory(target, data, focusTitle);\n  return updateStoryEstimate(target);\n",
                "  showLoadedStory(target, data, focusTitle);\n  return true;\n"),
            ("// backlog loads the story (retryStory, #922). Returns false when it should be tried again (form open, or the story's\n// or the estimate's request failed).\n",
                "// backlog loads the story (retryStory, #922). Returns false when it should be tried again (form open or request\n// failed).\n"),
            ("  placeStoryEstimate(article, target);\n",
                ""),
            ("  return updateStoryEstimate(target);\n",
                "  return true;\n"),
            // #188: the severity pill of a security item in the list and the story view.
            ("\"ci\", \"docs\"];\n\n// The four severities of a security story (#188, job.py's names). Only a value from this list becomes a pill or a\n// class name.\nconst Severities = [\"low\", \"medium\", \"high\", \"critical\"];\n\n",
                "\"ci\", \"docs\"];\n\n"),
            ("  chip.textContent = value;\n  return chip;\n}\n\n// A security story's severity as a pill (span.severity-pill.severity-<level>, a visually-hidden \"Severity: \" and the\n// level as text), or null for no severity or a value outside the fixed list.\nfunction severityPill(value) {\n  if (typeof value !== \"string\" || !Severities.includes(value)) {\n    return null;\n  }\n  const pill = element(\"span\", \"severity-pill severity-\" + value);\n  pill.appendChild(element(\"span\", \"visually-hidden\", \"Severity: \"));\n  pill.append(value);\n  return pill;\n}\n\n",
                "  chip.textContent = value;\n  return chip;\n}\n\n"),
            ("// The last of the title, the category chip and the severity pill at the start of a story header; the status chip and\n// the position go after it.\nfunction storyHeaderAnchor(title) {\n  let anchor = title;\n  for (const name of [\"category-chip\", \"severity-pill\"]) {\n    const next = anchor.nextElementSibling;\n    if (next !== null && next.classList.contains(name)) {\n      anchor = next;\n    }\n  }\n  return anchor;\n}\n\n// Puts a status chip in a story header: after the title, or after the category chip and severity pill right under it.\n",
                "// Puts a status chip in a story header: after the title, or after the category chip right under it.\n"),
            ("  storyHeaderAnchor(title).after(chip);\n",
                "  const next = title.nextElementSibling;\n  const anchor = next !== null && next.classList.contains(\"category-chip\") ? next : title;\n  anchor.after(chip);\n"),
            ("  storyHeaderAnchor(title).after(node);\n",
                "  const next = title.nextElementSibling;\n  const anchor = next !== null && next.classList.contains(\"category-chip\") ? next : title;\n  anchor.after(node);\n"),
            ("right after the status chip, or after the severity pill, the category chip or\n// the title when there is no status chip.\n",
                "right after the status chip, or after the category chip or the title when\n// there is no status chip.\n"),
            ("    head.appendChild(chip);\n  }\n  const severity = severityPill(entry.severity);\n  if (severity !== null) {\n    head.appendChild(severity);\n  }\n",
                "    head.appendChild(chip);\n  }\n"),
            ("    article.appendChild(chip);\n  }\n  const severity = severityPill(data && data.severity);\n  if (severity !== null) {\n    article.appendChild(severity);\n  }\n",
                "    article.appendChild(chip);\n  }\n"),
            // #222: search follows the Backlogs picker (setRoomKitSearchProject, RoomKit 0.8.0).
            ("    applyBacklogChoice();\n    syncSearchProject();\n  });\n",
                "    applyBacklogChoice();\n  });\n"),
            ("  applyBacklogChoice();\n  syncSearchProject();\n}\n\n// Search (RoomKit's search.js) uses the project the Backlogs picker shows; \"\" (no readable project) means all\n// projects. Passed only when it changed, so a live refresh or a new show does not search again for nothing.\nlet searchProjectPassed = null;\n\nfunction syncSearchProject() {\n  const project = chosenBacklogProject() ?? \"\";\n  if (project === searchProjectPassed) {\n    return;\n  }\n  searchProjectPassed = project;\n  setRoomKitSearchProject(project);\n}\n",
                "  applyBacklogChoice();\n}\n"),
            ("  show(readableProjects.length > 0 ? [renderBacklogPicker(), ...sections] : sections);\n  syncSearchProject();\n}\n",
                "  show(readableProjects.length > 0 ? [renderBacklogPicker(), ...sections] : sections);\n}\n"),
            ("    applyBacklogChoice();\n    syncSearchProject();\n  }\n",
                "    applyBacklogChoice();\n  }\n"),
            // #922: the story page retries a GitHub loading or failed text on the next live check.
            ("    const failure = new Error(\"status\");\n    failure.status = response.status;\n    throw failure;\n",
                "    throw new Error(\"status\");\n"),
            ("// Set on the error text of a story page that waits for its GitHub backlog (#922: 503 loading or github_failed), so\n// the next live check (refreshStory) loads the story again. Never a new text.\nconst StoryRetryAttribute = \"data-story-retry\";\n\n// True for a story error that only waits for the GitHub backlog to be read (loading, or a failed read retried).\nfunction storyWaitsForBacklog(error) {\n  return error instanceof GithubStoryError\n    && (error.reason === \"loading\" || error.reason === \"github_failed\");\n}\n\n// True for a story error that is a 404: the item has no story on GitHub, or no story at all.\nfunction storyNotFound(error) {\n  return error instanceof GithubStoryError ? error.reason === \"github_backlog\" : error.status === 404;\n}\n\n",
                ""),
            ("      const text = element(\"p\", \"error\", storyErrorText(error));\n      if (storyWaitsForBacklog(error)) {\n        text.setAttribute(StoryRetryAttribute, \"\");\n      }\n      showStoryContent([text]);\n",
                "      showStoryContent([element(\"p\", \"error\", storyErrorText(error))]);\n"),
            ("  // Move focus into the story so keyboard and screen-reader users don't stay on the hidden list.\n  showLoadedStory(target, data, true);\n}\n\n// Shows a loaded story (a 200 of /api/story): the article, Edit story and Add note, then the status chip, position\n// and decision buttons. loadStory and a retry of a waiting page (#922) both render through here, so they match.\nfunction showLoadedStory(target, data, focusTitle) {\n",
                ""),
            ("  if (focusTitle) {\n    title.focus({ preventScroll: true });\n  }\n",
                "  // Move focus into the story so keyboard and screen-reader users don't stay on the hidden list.\n  title.focus({ preventScroll: true });\n"),
            ("}\n\n// A story page that waits for its GitHub backlog (#922, the data-story-retry text): one fetch on a live check. A 200\n// shows the story as loadStory does, a 404 its fixed text (and the page stops waiting); anything else keeps the text\n// as it is and returns false, so the next live check tries again. Any other page without a story is left alone.\nasync function retryStory(target) {\n  const waiting = document.querySelector(\"#story p.error[\" + StoryRetryAttribute + \"]\");\n  if (waiting === null) {\n    return true;\n  }\n  const request = storyRequest;\n  let data;\n  try {\n    data = await fetchStory(target);\n  } catch (error) {\n    if (request !== storyRequest || currentView !== \"story\" || !waiting.isConnected) {\n      return true;\n    }\n    if (storyNotFound(error)) {\n      waiting.removeAttribute(StoryRetryAttribute);\n      waiting.textContent = storyErrorText(error);\n      return true;\n    }\n    return false;\n  }\n  if (request !== storyRequest || currentView !== \"story\" || !waiting.isConnected) {\n    return true;\n  }\n  // Focus moves to the title only from the page itself (the Back button loadStory focused) or from nowhere.\n  const active = document.activeElement;\n  const focusTitle = active === null || active === document.body\n    || document.getElementById(\"story\").contains(active);\n  showLoadedStory(target, data, focusTitle);\n  return true;\n",
                ""),
            ("// focus kept on the same element. Left alone while the Edit story form is open. A page that waits for its GitHub\n// backlog loads the story (retryStory, #922). Returns false when it should be tried again (form open or request\n// failed).\n",
                "// focus kept on the same element. Left alone while the Edit story form is open. Returns false when it should be\n// tried again (form open or request failed).\n"),
            ("    return retryStory(target);\n",
                "    return true;\n"),
            ("  noWorktree: \"The factory's develop worktree is missing. Run any job.py backlog command once to create it.\",\n  notDevelop: \"The factory's develop folder is not its develop worktree. Move it away or set FACTORY_DEVELOP_DIR, then reload.\",\n",
                ""),
            ("// Readable project names of the last backlogs answer, in response order (plus the factory when it has a reason, so\n// its fixed text can be chosen and read).\n",
                "// Readable project names of the last backlogs answer, in response order.\n"),
            // #193, #627, #211: GitHub backlogs (reason texts, the factory's too, and the GitHub story texts).
            ("  storyNoGithubText: \"This item has no story on GitHub.\",\n  githubLoading: \"Loading the backlog…\",\n  githubFailed: \"Couldn't read this backlog from GitHub. It will try again shortly.\",\n",
                ""),
            ("// The fixed text for an unreadable GitHub backlog (#193: still loading or a failed read), or null; never server text\n// (the entry's error line is not shown). The factory's too, when its row says github (RoomKit 0.7.1, #211).\nfunction githubReasonText(project) {\n  if (!project || project.readable === true) {\n    return null;\n  }\n  if (project.reason === \"loading\") {\n    return Texts.githubLoading;\n  }\n  if (project.reason === \"github_failed\") {\n    return Texts.githubFailed;\n  }\n  return null;\n}\n\n// The fixed text for an unreadable entry's reason (a GitHub backlog's, or the factory entry's), or null for any other\n// value; never server text.\nfunction reasonText(project) {\n  const github = githubReasonText(project);\n  if (github !== null) {\n    return github;\n  }\n",
                "// The fixed text for the factory entry's reason, or null for any other value; never server text.\nfunction reasonText(project) {\n"),
            ("// Thrown by fetchStory for a GitHub backlog's story that has a fixed text (#193, #627): its reason is\n// \"github_backlog\" (404: the item has no story on GitHub), \"loading\" or \"github_failed\" (503: the backlog is not read).\nclass GithubStoryError extends Error {\n  constructor(reason) {\n    super(reason);\n    this.reason = reason;\n  }\n}\n\n// The fixed reasons of a story error status, by status.\nconst GithubStoryReasons = { 404: [\"github_backlog\"], 503: [\"loading\", \"github_failed\"] };\n\n// The story response; throws on a network error or an error status (GithubStoryError for a GitHub reason).\nasync function fetchStory(target) {\n",
                "// The story response; throws on a network error or an error status.\nasync function fetchStory(target) {\n"),
            ("  if (!response.ok) {\n    const reasons = Object.hasOwn(GithubStoryReasons, response.status) ? GithubStoryReasons[response.status] : [];\n    const reason = reasons.length > 0 ? await storyErrorReason(response) : null;\n    if (reason !== null && reasons.includes(reason)) {\n      throw new GithubStoryError(reason);\n    }\n    throw new Error(\"status\");\n",
                "  if (!response.ok) {\n    throw new Error(\"status\");\n"),
            ("\n// The reason of a story error body, or null when it has none or can't be read.\nasync function storyErrorReason(response) {\n  try {\n    const body = await response.json();\n    return body && typeof body.reason === \"string\" ? body.reason : null;\n  } catch {\n    return null;\n  }\n}\n\n// The fixed text for a story that failed to load; never the server's message.\nfunction storyErrorText(error) {\n  if (!(error instanceof GithubStoryError)) {\n    return Texts.storyFailed;\n  }\n  if (error.reason === \"github_backlog\") {\n    return Texts.storyNoGithubText;\n  }\n  if (error.reason === \"loading\") {\n    return Texts.githubLoading;\n  }\n  if (error.reason === \"github_failed\") {\n    return Texts.githubFailed;\n  }\n  return Texts.storyFailed;\n}\n",
                ""),
            ("  } catch (error) {\n    if (request === storyRequest) {\n      showStoryContent([element(\"p\", \"error\", storyErrorText(error))]);\n",
                "  } catch {\n    if (request === storyRequest) {\n      showStoryContent([element(\"p\", \"error\", Texts.storyFailed)]);\n"),
            ("// The factory's own backlog (#147): its section has no status or release line.\nconst FactoryName = \"factory\";\n\n// The fixed text for the factory entry's reason, or null for any other value; never server text.\nfunction reasonText(project) {\n  if (!project || asText(project.name) !== FactoryName) {\n    return null;\n  }\n  if (project.reason === \"no_worktree\") {\n    return Texts.noWorktree;\n  }\n  if (project.reason === \"not_develop\") {\n    return Texts.notDevelop;\n  }\n  return null;\n}\n\n",
                ""),
            ("    const reason = reasonText(project);\n    if (reason !== null) {\n      section.appendChild(element(\"p\", \"error\", reason));\n      return section;\n    }\n",
                ""),
            ("  if (name !== FactoryName) {\n    section.appendChild(statusLine(name));\n    section.appendChild(releaseBlock(name));\n  }\n",
                "  section.appendChild(statusLine(name));\n  section.appendChild(releaseBlock(name));\n"),
            ("  return projects\n    .filter((project) => (project && project.readable === true) || reasonText(project) !== null)\n    .map((project) => asText(project.name));\n",
                "  return projects.filter((project) => project && project.readable === true).map((project) => asText(project.name));\n"),
            // #409: other machines' item claims.
            ("  claimOn: \"In progress on \",\n  claimAnother: \"another machine\",\n  claimSince: \" since \",\n  claimChecked: \" · checked \",\n  claimMinAgo: \" min ago\",\n",
                ""),
            ("// Other machines' item claims per project (from /api/backlogs, set by renderProject): { items: Map(number -> claim),\n// stale, checked (ms or null) }. Only numbers and text values; never used as a path or HTML.\nconst projectClaims = new Map();\n\nfunction readClaims(project) {\n  const items = new Map();\n  for (const claim of asList(project && project.claims)) {\n    const item = asNumber(claim && claim.item);\n    if (item !== null && !items.has(item)) {\n      items.set(item, claim);\n    }\n  }\n  const checked = typeof (project && project.claimsChecked) === \"string\" ? Date.parse(project.claimsChecked) : NaN;\n  return { items: items, stale: project && project.claimsStale === true, checked: Number.isNaN(checked) ? null : checked };\n}\n\n// \"In progress on <machine> since <local time>\" (another machine when it is unknown, no since part without a valid\n// time), plus \" · checked <n> min ago\" while the claims are stale; built only with textContent.\nfunction claimBadge(projectName, number) {\n  const claims = projectClaims.get(projectName);\n  const claim = claims ? claims.items.get(number) : undefined;\n  if (!claim) {\n    return null;\n  }\n  const machine = asText(claim.machine).trim();\n  let text = Texts.claimOn + (machine !== \"\" ? machine : Texts.claimAnother);\n  const claimed = typeof claim.claimed === \"string\" ? new Date(claim.claimed) : null;\n  if (claimed !== null && !Number.isNaN(claimed.getTime())) {\n    text += Texts.claimSince + claimed.toLocaleString([], {\n      month: \"short\", day: \"numeric\", hour: \"2-digit\", minute: \"2-digit\",\n    });\n  }\n  if (claims.stale && claims.checked !== null) {\n    text += Texts.claimChecked + Math.max(0, Math.floor((Date.now() - claims.checked) / 60000)) + Texts.claimMinAgo;\n  }\n  const badge = document.createElement(\"span\");\n  badge.className = \"claim-badge\";\n  badge.textContent = text;\n  return badge;\n}\n\n",
                ""),
            ("  const claim = claimBadge(projectName, number);\n  if (claim !== null) {\n    head.appendChild(claim);\n  }\n",
                ""),
            ("  // Other machines' claims too; the checked time only while stale (the badge shows its age then).\n  const stale = project.claimsStale === true;\n  const claims = [asList(project.claims), stale, stale ? project.claimsChecked || null : null];\n  return JSON.stringify([project.next || null, project.stopped === true, asList(project.blocked), stop, claims]);\n",
                "  return JSON.stringify([project.next || null, project.stopped === true, asList(project.blocked), stop]);\n"),
            ("  projectClaims.set(name, readClaims(project));\n",
                ""),
            // #472: the RoomKit 0.2.0 host hooks for the open job page and the decision check; #476: the app badge.
            ("\n// The app badge (#476): the number of blocked (needs-human) jobs over every project, the same count as the Jobs\n// tab's #blocked-count badge, capped at 999 (setRoomKitBadge's limit); null while the counts are unknown.\nfunction appBadgeCount(jobs) {\n  const counts = countJobs(jobs);\n  if (counts === null) {\n    return null;\n  }\n  return Math.min(counts.blocked, 999);\n}\n\n// RoomKit host hooks, registered at load time (after counts.js and live.js): every counts read of the board is checked\n// against the open job page (board.js), and each live check verifies an open decision (act.js) before the shown\n// views refresh; its promise holds that refresh until the check has started. A second counts hook sets the app badge to\n// the blocked count through RoomKit's setRoomKitBadge (push.js), which clears it at 0.\nroomKitHooks.on(\"jobCounts\", (jobs) => {\n  refreshOpenJob(jobs);\n});\nroomKitHooks.on(\"jobCounts\", (jobs) => {\n  const count = appBadgeCount(jobs);\n  if (count !== null) {\n    return setRoomKitBadge(count);\n  }\n  return undefined;\n});\nroomKitHooks.on(\"liveChecked\", ({ jobsChanged, recovered, firstCheck }) =>\n  recheckPendingCancel(jobsChanged || recovered || firstCheck, { includeForm: firstCheck }));\n\n// After Save: show the current view again and reload its data, the backlogs and the counts on the Backlogs and Jobs\n",
                "\n// After Save: show the current view again and reload its data, the backlogs and the counts on the Backlogs and Jobs\n"),
            // #475: History and Health behind the More button, and the #health alias.
            ("const TabForView = { job: \"board\", story: \"backlogs\" };\n// This week, History and Health are behind the More button (#475): while one is shown, the button and its menu link\n// are marked.\nconst MoreViews = new Set([\"week\", \"history\", \"doctor\"]);\n// Another name for Health: it opens the Health view and becomes #doctor in place.\nconst HealthRoute = \"#health\";\n",
                "const TabForView = { job: \"board\", story: \"backlogs\" };\n"),
            ("  if (hash === HealthRoute) {\n    return \"doctor\";\n  }\n",
                ""),
            ("// The More menu (#475): plain links above the tab bar that #tab-more shows and hides (a disclosure, not role=\"menu\").\nfunction moreMenuOpen() {\n  return !document.getElementById(\"tab-more-menu\").hidden;\n}\n\nfunction openMoreMenu() {\n  document.getElementById(\"tab-more-menu\").hidden = false;\n  document.getElementById(\"tab-more\").setAttribute(\"aria-expanded\", \"true\");\n}\n\nfunction closeMoreMenu() {\n  document.getElementById(\"tab-more-menu\").hidden = true;\n  document.getElementById(\"tab-more\").setAttribute(\"aria-expanded\", \"false\");\n}\n\nfunction toggleMoreMenu() {\n  if (moreMenuOpen()) {\n    closeMoreMenu();\n  } else {\n    openMoreMenu();\n  }\n}\n\n// The button toggles the menu; choosing a link, a tap or click outside the button and the menu, and Escape close it.\n// Escape moves focus back to the button.\nfunction setUpMoreMenu() {\n  const button = document.getElementById(\"tab-more\");\n  const menu = document.getElementById(\"tab-more-menu\");\n  button.addEventListener(\"click\", toggleMoreMenu);\n  for (const link of menu.querySelectorAll(\"a\")) {\n    link.addEventListener(\"click\", closeMoreMenu);\n  }\n  document.addEventListener(\"pointerdown\", (event) => {\n    if (moreMenuOpen() && !button.contains(event.target) && !menu.contains(event.target)) {\n      closeMoreMenu();\n    }\n  });\n  document.addEventListener(\"keydown\", (event) => {\n    if (event.key === \"Escape\" && moreMenuOpen()) {\n      closeMoreMenu();\n      button.focus();\n    }\n  });\n}\n\n",
                ""),
            ("function showView(name) {\n  // Every view change closes the More menu, so it never stays open over a new view or the token view.\n  closeMoreMenu();\n",
                "function showView(name) {\n"),
            ("  // This week, History and Health: the More button and the matching menu link carry the mark, and no other link does.\n  const more = MoreViews.has(current);\n  const button = document.getElementById(\"tab-more\");\n  if (more) {\n    button.setAttribute(\"aria-current\", \"page\");\n  } else {\n    button.removeAttribute(\"aria-current\");\n  }\n  for (const link of document.querySelectorAll(\"#tab-more-menu a\")) {\n    if (more && link.dataset.view === current) {\n      link.setAttribute(\"aria-current\", \"page\");\n    } else {\n      link.removeAttribute(\"aria-current\");\n    }\n  }\n",
                ""),
            ("  // #health becomes #doctor in place (no new history entry).\n  if (location.hash === HealthRoute) {\n    history.replaceState(null, \"\", DoctorRoute);\n  }\n",
                ""),
            ("setUpMoreMenu();\nwindow.addEventListener(\"hashchange\", route);\n",
                "window.addEventListener(\"hashchange\", route);\n"),
            // #192: the This week view.
            ("const Views = [\"backlogs\", \"board\", \"capture\", \"history\", \"doctor\", \"week\", \"job\", \"story\"];\nconst ViewTitles = {\n  backlogs: \"Backlogs\",\n  board: \"Jobs\",\n  capture: \"Capture\",\n  history: \"History\",\n  doctor: \"Health\",\n  week: \"This week\",\n};\n",
                "const Views = [\"backlogs\", \"board\", \"capture\", \"history\", \"doctor\", \"job\", \"story\"];\nconst ViewTitles = { backlogs: \"Backlogs\", board: \"Jobs\", capture: \"Capture\", history: \"History\", doctor: \"Health\" };\n"),
            ("  // #week opens the current week, #week/<YYYYWW> that week (week.js).\n  if (parseWeekHash(hash) !== null) {\n    return \"week\";\n  }\n",
                ""),
            ("  if (next === \"week\") {\n    showWeek();\n    return;\n  }\n",
                ""),
            // #855: a story opened from the list leaves the stored backlog choice alone.
            ("if (target !== null && !openedFromList) {\n      chooseBacklogProject(target.project);",
                "if (target !== null) {\n      chooseBacklogProject(target.project);"),
            // #26: the board loads the plan usage card (usage.js).
            ("    showBoard();\n    showUsage();\n    return;\n", "    showBoard();\n    return;\n"),
        ],
        ["edit.js"] =
        [
            // RoomKit 0.9.0 (#236): Drop on a [h] row and story; the texts it ships (applied first, back to 0.8.0).
            ("// Backlog editing: per-project edit mode (approve, drop a [?], [ ] or [h] line, move by drag "
                + "or arrow keys, to top,\n"
                + "// edit title, add with an optional category, the auto stop line), the story editor, Add note, "
                + "the story's Category\n"
                + "// select, Approve and Drop of a [?] story, and Done and Drop of a [h] story. Every change is "
                + "one POST to\n"
                + "// /api/backlog/change through authFetch with the version the view loaded. The notices are "
                + "fixed texts; the only server\n"
                + "// text shown is a refusal's message string (job.py's cleaned last stderr line for a GitHub "
                + "backlog), capped and set\n"
                + "// through textContent. Uses element() and the views' reload functions from app.js at call "
                + "time.\n",
                "// Backlog editing: per-project edit mode (approve, drop a [?] or [ ] line, move by drag or "
                    + "arrow keys, to top, edit\n"
                    + "// title, add with an optional category, the auto stop line), the story editor, Add note, the "
                    + "story's Category select\n"
                    + "// and Done of a [h] story. Every change is one POST to /api/backlog/change through authFetch "
                    + "with the version the view\n"
                    + "// loaded. The notices are fixed texts; the only server text shown is a refusal's message "
                    + "string (job.py's cleaned last\n"
                    + "// stderr line for a GitHub backlog), capped and set through textContent. Uses element() and "
                    + "the views' reload functions\n"
                    + "// from app.js at call time.\n"),
            ("  confirmDropUser: \"Drop this task? It is removed from the backlog and not marked as done.\",\n",
                ""),
            ("\n"
                + "// The confirm text of Drop in the edit row, by the line's mark; a mark that is not here has no "
                + "Drop.\n"
                + "const DropQuestions = new Map([\n"
                + "  [\"?\", EditTexts.confirmDrop],\n"
                + "  [\" \", EditTexts.confirmDropApproved],\n"
                + "  [\"h\", EditTexts.confirmDropUser],\n"
                + "]);\n",
                ""),
            ("  const question = DropQuestions.get(mark);\n"
                + "  if (question !== undefined) {\n",
                "  if (mark === \"?\" || mark === \" \") {\n"
                    + "    const question = mark === \"?\" ? EditTexts.confirmDrop : EditTexts.confirmDropApproved;\n"),
            ("// Shows or hides the story bar buttons, so Edit story and Add note are never open at once and "
                + "Approve, Done and either\n"
                + "// Drop are never tapped while one of them is open.\n",
                "// Shows or hides the story bar buttons, so Edit story and Add note are never open at once and "
                    + "Approve, Drop and Done\n"
                    + "// are never tapped while one of them is open.\n"),
            ("    + \"#story .story-drop-button, #story .story-done-button, #story "
                + ".story-drop-user-button\")) {\n",
                "    + \"#story .story-drop-button, #story .story-done-button\")) {\n"),
            ("// line, and Done and its own Drop only while it is a [h] line. Called after the story is shown "
                + "and after a live\n"
                + "// refresh: buttons that should stay are kept as they are (focus stays on them).\n",
                "// line, and Done only while it is a [h] line. Called after the story is shown and after a live "
                    + "refresh: buttons that\n"
                    + "// should stay are kept as they are (focus stays on them).\n"),
            ("    decideStory(target, number, \"approve\", \"approval\");\n",
                "    decideStory(target, number, \"approve\");\n"),
            ("      decideStory(target, number, \"drop\", \"approval\");\n",
                "      decideStory(target, number, \"drop\");\n"),
            ("// Sends approve or drop with the version and line of the item as the server sees it at the "
                + "tap, through sendChange;\n"
                + "// nothing is sent when the item is no longer in the group (approval or user) its button was "
                + "shown for. After either\n"
                + "// one succeeds the view closes (#128); a failed one stays on the story with its error.\n"
                + "async function decideStory(target, number, action, group) {\n",
                "// Sends approve or drop with the version and line of the item as the server sees it at the "
                    + "tap, through sendChange.\n"
                    + "// After either one succeeds the view closes (#128); a failed one stays on the story with its "
                    + "error.\n"
                    + "async function decideStory(target, number, action) {\n"),
            ("  if (found === null || found.group !== group) {\n",
                "  if (found === null || found.group !== \"approval\") {\n"),
            ("// Done and Drop in the story bar only while the item's line is a [h] line (group user), after "
                + "Edit story, Add note and\n"
                + "// the Category select; shown buttons are kept as they are (focus stays on them), else removed. "
                + "This Drop has its own\n"
                + "// class, so the Drop of a [?] line, with its other confirm text, is never kept in its place.\n"
                + "function showStoryDone(bar, target, number, found) {\n"
                + "  const shown = bar.querySelectorAll(\".story-done-button, .story-drop-user-button\");\n"
                + "  if (found === null || found.group !== \"user\") {\n"
                + "    for (const button of shown) {\n"
                + "      button.remove();\n",
                "// Done in the story bar only while the item's line is a [h] line (group user), after Edit "
                    + "story, Add note and the\n"
                    + "// Category select; a shown button is kept as it is (focus stays on it), else removed.\n"
                    + "function showStoryDone(bar, target, number, found) {\n"
                    + "  const old = bar.querySelector(\".story-done-button\");\n"
                    + "  if (found === null || found.group !== \"user\") {\n"
                    + "    if (old !== null) {\n"
                    + "      old.remove();\n"),
            ("  if (shown.length === 0) {\n"
                + "    bar.append(storyDoneButton(target, number), storyDropUserButton(target, number));\n"
                + "  }\n"
                + "}\n"
                + "\n"
                + "// The Drop button of a [h] story, named for screen readers by number; hidden while Edit story "
                + "or Add note is open.\n"
                + "function storyDropUserButton(target, number) {\n"
                + "  const drop = editButton(EditTexts.drop, \"edit-danger story-drop-user-button\", () => {\n"
                + "    if (confirm(EditTexts.confirmDropUser)) {\n"
                + "      decideStory(target, number, \"drop\", \"user\");\n"
                + "    }\n"
                + "  });\n"
                + "  drop.setAttribute(\"aria-label\", EditTexts.drop + \" #\" + number);\n"
                + "  drop.hidden = storyFormOpen();\n"
                + "  return drop;\n",
                "  if (old === null) {\n"
                    + "    bar.appendChild(storyDoneButton(target, number));\n"
                    + "  }\n"),
            // RoomKit 0.5.0 (#193): refusal messages, waited_on, the GitHub codes and dropping an approved line.
            // RoomKit 0.7.0 (#669): an optional category on add, and no github_backlog refusal.
            ("\n// Backlog editing: per-project edit mode (approve, drop a [?] or [ ] line, move by drag or arrow keys, to top, edit\n// title, add with an optional category, the auto stop line), the story editor, Add note, the story's Category select\n// and Done of a [h] story. Every change is one POST to /api/backlog/change through authFetch with the version the view\n// loaded. The notices are fixed texts; the only server text shown is a refusal's message string (job.py's cleaned last\n// stderr line for a GitHub backlog), capped and set through textContent. Uses element() and the views' reload functions\n// from app.js at call time.\n",
                "\n// Backlog editing: per-project edit mode (approve, drop, move by drag or arrow keys, to top, edit title, add, the auto\n// stop line), the story editor, Add note, the story's Category select and Done of a [h] story. Every change\n// is one POST to /api/backlog/change through authFetch with the version the view loaded. Only fixed texts are shown;\n// server text never is. Uses element() and the views' reload functions from app.js at call time.\n"),
            ("  confirmDrop: \"Drop this proposal? Its line and story file are removed in one commit.\",\n  confirmDropApproved: \"Drop this approved item? Its line and story file are removed in one commit.\",\n",
                "  confirmDrop: \"Drop this proposal? Its line and story file are removed in one commit.\",\n"),
            ("  stop_line: \"This backlog has more than one stop line, or one with other text. Fix backlog.md first.\",\n  waited_on: \"Another item waits for this one (after:). Change or drop that item first. Nothing was changed.\",\n  refused: \"The change was refused. Nothing was changed.\",\n  github_failed: \"The GitHub backlog could not be changed or read. Reload to see whether the change was saved.\",\n  githubReadFailed: \"Saved on GitHub, but the backlog could not be read again. Reload it.\",\n",
                "  stop_line: \"This backlog has more than one stop line, or one with other text. Fix backlog.md first.\",\n"),
            ("};\n\n// Most characters of a server message shown after the fixed text.\nconst MaxChangeMessage = 300;\n\n// The fixed text for a refusal, followed by its message when data.message is a non-empty string (cut to\n// MaxChangeMessage characters).\nfunction withMessage(text, data) {\n  const message = data && typeof data.message === \"string\" ? data.message.trim().slice(0, MaxChangeMessage) : \"\";\n  return message.length > 0 ? text + \" \" + message : text;\n}\n\n// The waited_on notice that names the waiting items: fixed text plus the numbers of data.waiting that are positive\n// integers (anything else is ignored). Without one it is the fixed waited_on text.\nfunction waitedOnText(data) {\n  const waiting = data && Array.isArray(data.waiting) ? data.waiting : [];\n  const numbers = [];\n  for (const value of waiting) {\n    if (Number.isSafeInteger(value) && value > 0 && !numbers.includes(value)) {\n      numbers.push(value);\n    }\n  }\n  if (numbers.length === 0) {\n    return ChangeErrors.waited_on;\n  }\n  const names = numbers.map((number) => \"#\" + number).join(\", \");\n  return numbers.length === 1\n    ? \"Item \" + names + \" waits for this one (after:). Change or drop \" + names + \" first. Nothing was changed.\"\n    : \"Items \" + names + \" wait for this one (after:). Change or drop them first. Nothing was changed.\";\n}\n",
                "};\n"),
            ("      showEditNotice(ChangeErrors.push_failed, true);\n    } else if (data.warning === \"github_failed\") {\n      showEditNotice(ChangeErrors.githubReadFailed, true);\n",
                "      showEditNotice(ChangeErrors.push_failed, true);\n"),
            ("  const code = data && typeof data.error === \"string\" ? data.error : \"\";\n  if (code === \"waited_on\") {\n    showEditNotice(waitedOnText(data), true);\n    return false;\n  }\n  showEditNotice(withMessage(\n    Object.prototype.hasOwnProperty.call(ChangeErrors, code) ? ChangeErrors[code] : ChangeErrors.failed, data), true);\n",
                "  const code = data && typeof data.error === \"string\" ? data.error : \"\";\n  showEditNotice(Object.prototype.hasOwnProperty.call(ChangeErrors, code) ? ChangeErrors[code] : ChangeErrors.failed,\n    true);\n"),
            ("    row.appendChild(named(editButton(EditTexts.approve, \"edit-primary\", () => send({ action: \"approve\" }))));\n  }\n  if (mark === \"?\" || mark === \" \") {\n    const question = mark === \"?\" ? EditTexts.confirmDrop : EditTexts.confirmDropApproved;\n",
                "    row.appendChild(named(editButton(EditTexts.approve, \"edit-primary\", () => send({ action: \"approve\" }))));\n"),
            ("    row.appendChild(named(editButton(EditTexts.drop, \"edit-danger\", () => {\n      if (confirm(question)) {\n",
                "    row.appendChild(named(editButton(EditTexts.drop, \"edit-danger\", () => {\n      if (confirm(EditTexts.confirmDrop)) {\n"),
            ("  no_worktree: \"The factory's develop worktree is missing. Nothing was changed.\",\n",
                ""),
            ("  // Every category but security, which a new item never starts with; \"No category\" first and chosen.\n  const category = element(\"select\", \"edit-input\");\n  const none = element(\"option\", null, EditTexts.noCategory);\n  none.value = \"\";\n  none.selected = true;\n  category.appendChild(none);\n  for (const name of Categories.filter((name) => name !== \"security\")) {\n    const option = element(\"option\", null, name);\n    option.value = name;\n    category.appendChild(option);\n  }\n  const add = ",
                "  const add = "),
            ("    labelled(EditTexts.whyLabel, why),\n    labelled(EditTexts.category, category),\n",
                "    labelled(EditTexts.whyLabel, why),\n"),
            ("    const change = {\n      project: projectName,\n      version: version,\n      action: \"add\",\n      where: where.value,\n      title: title.value,\n      what: what.value,\n      why: why.value,\n    };\n    if (category.value !== \"\") {\n      change.category = category.value;\n    }\n    changeAndReload(change);\n",
                "    changeAndReload({\n      project: projectName,\n      version: version,\n      action: \"add\",\n      where: where.value,\n      title: title.value,\n      what: what.value,\n      why: why.value,\n    });\n"),
        ],
        ["board.js"] =
        [
            // #1036: the Project drop-down on the Jobs page instead of the pills.
            ("  unreachable: \"Can't reach the server.\",\n  noJobs: \"No jobs yet.\",\n  noProjectJobs: \"No jobs for this project.\",\n  loading: \"Loading…\",\n  jobFailed: \"Can't load this job.\",\n",
                "  unreachable: \"Can't reach the server.\",\n  noJobs: \"No jobs yet.\",\n  loading: \"Loading…\",\n  jobFailed: \"Can't load this job.\",\n"),
            ("let boardPolling = false;\nlet mergedOpen = false;\n// The stored choice, and the project the board is filtered by: the choice when the drop-down lists it, else \"\" (All\n// projects).\nlet selectedProject = readSavedProject();\nlet shownProject = \"\";\n// The project names of the last good /api/backlogs answer (null before the first) and the number of its request.\nlet listedProjects = null;\nlet listedProjectsFrom = 0;\n\n// Set when a card on the board opened the job page, so Back can go back in history.\n",
                "let boardPolling = false;\nlet mergedOpen = false;\nlet selectedProject = readSavedProject();\n\n// Set when a card on the board opened the job page, so Back can go back in history.\n"),
            ("}\n\n// The options after All projects: the names of the last good /api/backlogs answer, in its order; until the first one,\n// the projects of the loaded jobs and the stored project.\nfunction projectNames() {\n  if (listedProjects !== null) {\n    return listedProjects;\n  }\n  const names = new Set();\n  for (const job of boardJobs) {\n",
                "}\n\nfunction projectNames() {\n  const names = new Set();\n  for (const job of boardJobs) {\n"),
            ("    }\n  }\n  const sorted = [...names].sort();\n  return selectedProject && !names.has(selectedProject) ? [...sorted, selectedProject] : sorted;\n}\n\n// Called by app.js with every /api/backlogs answer (fetchBacklogs) and its request number: a late answer never\n// replaces a newer one, and one without a project list changes nothing.\nfunction keepBoardProjects(data, request) {\n  if (request < listedProjectsFrom || !Array.isArray(data?.projects)) {\n    return;\n  }\n  listedProjects = data.projects.map((project) => asText(project && project.name)).filter((name) => name !== \"\");\n  listedProjectsFrom = request;\n  applyBoardProjects();\n}\n\n// Brings the Project select up to date and returns true when that changed the filter. The select itself is never\n// replaced, its options only when the names changed, and nothing changes while it has focus (it may be open): its blur\n// listener runs this again. A chosen name that is not in the list shows All projects, without storing that.\nfunction syncBoardPicker() {\n  const select = document.getElementById(\"board-project\");\n  if (document.activeElement === select) {\n    return false;\n  }\n  const names = [\"\", ...projectNames()];\n  if (JSON.stringify(Array.from(select.options, (option) => option.value)) !== JSON.stringify(names)) {\n    select.replaceChildren(...names.map((name) => {\n      const option = document.createElement(\"option\");\n      option.value = name;\n      option.textContent = name === \"\" ? BoardTexts.allProjects : name;\n      return option;\n    }));\n  }\n  const project = names.includes(selectedProject) ? selectedProject : \"\";\n  select.value = project;\n  const changed = project !== shownProject;\n  shownProject = project;\n  return changed;\n}\n\n// The cards are rebuilt only when the filter changed, so a card pressed while the select loses focus still opens.\nfunction applyBoardProjects() {\n  if (syncBoardPicker()) {\n    renderBoard();\n  }\n}\n\nfunction chooseBoardProject(name) {\n  selectedProject = name;\n  shownProject = name;\n  saveProject(name);\n  renderBoard();\n}\n\n// The hand fixtures without the drop-down load this file too, so a missing select is fine here.\nconst boardProjectSelect = document.getElementById(\"board-project\");\nboardProjectSelect?.addEventListener(\"change\", () => chooseBoardProject(boardProjectSelect.value));\nboardProjectSelect?.addEventListener(\"blur\", applyBoardProjects);\n\nfunction renderBoard() {\n  syncBoardPicker();\n  if (boardText === null) {\n    return; // no board answer yet: Loading… stays\n  }\n  const shown = shownProject ? boardJobs.filter((job) => job.project === shownProject) : boardJobs;\n  const stuck = shown.filter((job) => job.stage === \"needs-human\");\n  const nodes = stuck.length > 0 ? [renderStuck(stuck)] : [];\n  if (boardJobs.length === 0) {\n    nodes.push(element(\"p\", \"empty\", BoardTexts.noJobs));\n  } else if (shown.length === 0) {\n    nodes.push(element(\"p\", \"empty\", BoardTexts.noProjectJobs));\n  } else {\n    const stages = element(\"div\", \"stages\");\n",
                "    }\n  }\n  return [...names].sort();\n}\n\nfunction renderFilter(names) {\n  const filter = document.getElementById(\"board-filter\");\n  filter.hidden = names.length < 2;\n  const buttons = [];\n  for (const name of [\"\", ...names]) {\n    const button = element(\"button\", \"filter-button\", name || BoardTexts.allProjects);\n    button.type = \"button\";\n    button.setAttribute(\"aria-pressed\", name === selectedProject ? \"true\" : \"false\");\n    button.addEventListener(\"click\", () => {\n      selectedProject = name;\n      saveProject(name);\n      renderBoard();\n    });\n    buttons.push(button);\n  }\n  filter.replaceChildren(...buttons);\n}\n\nfunction renderBoard() {\n  const names = projectNames();\n  if (selectedProject && !names.includes(selectedProject)) {\n    selectedProject = \"\";\n  }\n  renderFilter(names);\n  const shown = selectedProject ? boardJobs.filter((job) => job.project === selectedProject) : boardJobs;\n  const stuck = shown.filter((job) => job.stage === \"needs-human\");\n  const nodes = stuck.length > 0 ? [renderStuck(stuck)] : [];\n  if (boardJobs.length === 0) {\n    nodes.push(element(\"p\", \"empty\", BoardTexts.noJobs));\n  } else {\n    const stages = element(\"div\", \"stages\");\n"),
            ("  openedFromBoard = false;\n  leaveJob();\n  applyBoardProjects();\n  window.scrollTo(0, boardScroll);\n  pollBoard();\n",
                "  openedFromBoard = false;\n  leaveJob();\n  window.scrollTo(0, boardScroll);\n  pollBoard();\n"),
            // #31: a card chip reads "<reviewer> · <state>" in lower case.
            ("// On the card a chip reads \"<reviewer> · <state>\" in lower case, so pending, pass, changes and unknown values differ\n// without colour; on the job page it reads \"<reviewer> <value>\" as the value is.\nfunction chipText(key, value, visible) {\n  return visible ? key + \" \" + value : key + \" · \" + String(value).toLowerCase();\n",
                "// On the card a chip shows only its reviewer (the value is in title); on the job page it also shows the value.\nfunction chipText(key, value, visible) {\n  return visible ? key + \" \" + value : key;\n"),
            // #472: the open job page follows every board answer, with one bounded detail GET per board entry.
            ("  pollBoard();\n  await opening.loaded;\n  opening.loaded = null;\n}\n",
                "  pollBoard();\n}\n"),
            ("  window.scrollTo(0, 0);\n  const opening = { needsCheck: false };\n  openingJob = opening;\n  opening.loaded = loadJob(id, false);\n",
                "  window.scrollTo(0, 0);\n  loadJob(id, false);\n"),
            ("\nasync function showJob(id) {\n",
                "\nfunction showJob(id) {\n"),
            ("  const title = renderJobPage(data);\n  if (conflict !== undefined) {\n    observeDecisionBoard(conflict);\n  }\n  if ((conflict !== undefined || (!refresh && openingJob?.needsCheck)) && typeof recheckPendingCancel === \"function\") {\n    recheckPendingCancel(true, { includeForm: true });\n  }\n",
                "  const title = renderJobPage(data);\n"),
            ("  }\n  jobRequest = null;\n  // These snapshots overlapped this GET. A disagreement in either delivery order needs a new read.\n  const conflict = typeof boardMatchesDecision === \"function\" ?\n    request.boards.find(entry => !boardMatchesDecision(entry, data?.job, data?.request)) : undefined;\n  if (refresh && conflict !== undefined && document.getElementById(\"act\")) {\n    recheckPendingCancel(true, { includeForm: true });\n    return;\n  }\n  if (refresh && jobDecisionHeld(data?.job, data?.request ?? null)) {\n",
                "  }\n  if (refresh && jobDecisionHeld()) {\n"),
            ("  } catch {\n    if (request === jobRequest) {\n      jobRequest = null;\n      if (typeof decisionDetailFailed === \"function\") {\n        decisionDetailFailed();\n      }\n      if (!refresh) {\n        showJobContent([element(\"p\", \"error\", BoardTexts.jobFailed)]);\n        document.querySelector(\"#job .back\").focus({ preventScroll: true });\n      }\n",
                "  } catch {\n    if (request === jobRequest && !refresh) {\n      showJobContent([element(\"p\", \"error\", BoardTexts.jobFailed)]);\n      document.querySelector(\"#job .back\").focus({ preventScroll: true });\n"),
            ("  try {\n    const response = await authFetch(\"/api/job?id=\" + encodeURIComponent(id),\n      { cache: \"no-store\", signal: AbortSignal.timeout(JobDetailTimeout) });\n",
                "  try {\n    const response = await authFetch(\"/api/job?id=\" + encodeURIComponent(id), { cache: \"no-store\" });\n"),
            ("  if (id === \"\") {\n    jobRequest = null;\n",
                "  if (id === \"\") {\n"),
            ("    openJobRecord = null;\n    jobRefreshHeld = false;\n",
                "    openJobRecord = null;\n"),
            ("\nasync function loadJob(id, refresh, entryText = null) {\n  if (refresh && openingJob?.loaded && openJobEntry === null) {\n    openingJob.needsCheck = true;\n    return;\n  }\n  if (refresh && openingJob) {\n    openingJob.needsCheck = false;\n  }\n  const request = { boards: [], entry: entryText };\n  jobRequest = request;\n",
                "\nasync function loadJob(id, refresh) {\n  jobRequest += 1;\n  const request = jobRequest;\n"),
            ("  openJobId = null;\n  openingJob = null;\n",
                "  openJobId = null;\n"),
            ("function leaveJob() {\n  jobRequest = null;\n",
                "function leaveJob() {\n  jobRequest += 1;\n"),
            ("// refresh never rebuilds the page then.\nfunction jobDecisionHeld(job, request) {\n  return typeof jobDecisionBusy === \"function\" && jobDecisionBusy(job, request);\n",
                "// refresh never rebuilds the page then.\nfunction jobDecisionHeld() {\n  return typeof jobDecisionBusy === \"function\" && jobDecisionBusy();\n"),
            ("    }\n    // A detail GET slower than the poll still applies: no new one for the board entry it was started for.\n    const entryText = JSON.stringify(entry);\n    if (jobRequest !== null && jobRequest.entry === entryText) {\n      return;\n    }\n    loadJob(openJobId, true, entryText);\n",
                "    }\n    loadJob(openJobId, true);\n"),
            ("    if (jobDecisionHeld()) {\n      if (conflict) {\n        // The held refresh must also supersede a detail that was already in flight.\n        jobRequest = null;\n      }\n",
                "    if (jobDecisionHeld()) {\n"),
            ("  }\n  const entry = jobs.find(job => job?.id === openJobId) ?? null;\n  jobRequest?.boards.push(entry);\n  if (openJobEntry === null) {\n    return;\n  }\n  const conflict = typeof observeDecisionBoard === \"function\" && observeDecisionBoard(entry);\n  if (conflict || (entry && JSON.stringify(entry) !== openJobEntry)) {\n",
                "  }\n  const entry = boardJobs.find((job) => job.id === openJobId);\n  if (entry && openJobEntry !== null && JSON.stringify(entry) !== openJobEntry) {\n"),
            ("\n// Every board read can contradict a detail or POST, even when the board itself has identical bytes.\nfunction refreshOpenJob(jobs) {\n  if (openJobId === null || document.getElementById(\"job\").hidden || !Array.isArray(jobs)) {\n",
                "\n// Reloads the open job page when its entry on the board has changed.\nfunction refreshOpenJob() {\n  if (openJobId === null || document.getElementById(\"job\").hidden) {\n"),
            ("    renderBoard();\n    return true;\n",
                "    renderBoard();\n    refreshOpenJob();\n    return true;\n"),
            ("    loadUpdate();\n    refreshOpenJob(data?.jobs);\n",
                "    loadUpdate();\n"),
            ("let openJobRecord = null;\nlet jobRequest = null;\n",
                "let openJobRecord = null;\nlet jobRequest = 0;\n"),
            ("let openJobId = null;\nlet openingJob = null;\n",
                "let openJobId = null;\n"),
            ("const PollInterval = 5000;\nconst JobDetailTimeout = 10000;\n",
                "const PollInterval = 5000;\n"),
            ("const JobIdPattern = /^[0-9]{1,6}-[a-z0-9-]" + JobPatternNow,
                "const JobIdPattern = /^[0-9]{1,6}-[a-z0-9-]" + JobPatternDevelop),
            // #477: the updater's last check line under the interval select.
            ("  lastChecked: \"Last checked \",\n  notChecked: \"Not checked yet\",\n",
                ""),
            ("data.updateInterval : null,\n      data && typeof data.lastCheck === \"string\" && LastCheckPattern.test(data.lastCheck) ? data.lastCheck : null);\n",
                "data.updateInterval : null);\n"),
            ("\n// The updater's last check as RoomKit sends it (UTC, whole seconds); anything else counts as not checked.\n"
                + "const LastCheckPattern = /^\\d{4}-\\d\\d-\\d\\dT\\d\\d:\\d\\d:\\d\\dZ$/;\n",
                ""),
            (" Under it one muted line\n// says when the updater last checked (lastCheck, a RoomKit UTC time or null), in the device's time zone.\n"
                + "function renderUpdateInterval(current, channel, interval, lastCheck) {\n",
                "\nfunction renderUpdateInterval(current, channel, interval) {\n"),
            ("  const checkedAt = lastCheck === null ? null : new Date(lastCheck);\n"
                + "  const lastLine = element(\"p\", \"auto-update-text update-last-check\");\n"
                + "  lastLine.textContent = checkedAt === null || Number.isNaN(checkedAt.getTime())\n"
                + "    ? BoardTexts.notChecked\n    : BoardTexts.lastChecked + formatTime(checkedAt, false);\n"
                + "  box.append(label, lastLine, note);\n",
                "  box.append(label, note);\n"),
            // #901: the job page's status line mirrors the board's.
            ("    status.textContent = connectionLost() ? LiveTexts.lost : BoardTexts.unreachable;\n  }\n  copyBoardStatus();\n}\n\n// The job page's status line (#job-status) reads the same as the board's: its class and text are copied from\n// #board-status, so it uses the board's texts and nothing else writes it. Does nothing while no job page is built.\nfunction copyBoardStatus() {\n  const line = document.getElementById(\"job-status\");\n  if (!line) {\n    return;\n  }\n  const status = document.getElementById(\"board-status\");\n  line.className = status.className;\n  line.textContent = status.textContent;\n}\n",
                "    status.textContent = connectionLost() ? LiveTexts.lost : BoardTexts.unreachable;\n  }\n}\n"),
            ("  // The board's status line, under the Back bar: it keeps the last poll's state through every rebuild.\n  const status = element(\"p\", \"live-status\");\n  status.id = \"job-status\";\n",
                ""),
            ("  main.replaceChildren(bar, status, ...nodes, footer);\n  copyBoardStatus();\n",
                "  main.replaceChildren(bar, ...nodes, footer);\n"),
        ],
        // #224: the project status line without its git part (docs/project-status.md).
        ["status.js"] =
        [
            ("// plan) with the last CI result the factory recorded and its time, from /api/status. Read-only. Fetched when the\n// Backlogs view is shown and, while shown, when live.js sees a changed jobs or backlog fingerprint (never on a timer\n// of its own, never while hidden). A refresh replaces only the status lines; a line with focus inside is left alone\n// and tried again on the next check. Loaded after doctor.js and before live.js and app.js; their functions (element,\n// asText, authFetch) are only called at run time. Every text is fixed and set with textContent; the CI link is used\n// only when the server kept it as an https://github.com/ URL.",
                "// plan) with the last CI result the factory recorded and how many commits develop has that main does not, from\n// /api/status. Read-only. Fetched when the Backlogs view is shown and, while shown, when live.js sees a changed jobs\n// or backlog fingerprint (never on a timer of its own, never while hidden). A refresh replaces only the status lines;\n// a line with focus inside is left alone and tried again on the next check. Loaded after doctor.js and before\n// live.js and app.js; their functions (element, asText, authFetch) are only called at run time. Every text is fixed\n// and set with textContent; the CI link is used only when the server kept it as an https://github.com/ URL."),
            ("  none: \"No CI recorded\",\n",
                "  none: \"No CI recorded\",\n  aheadOne: \"1 commit on develop not on main\",\n  aheadMany: \" commits on develop not on main\",\n  level: \"develop is level with main\",\n  gitUnknown: \"Git status unavailable\",\n"),
            ("a Map of project name -> { ci }.",
                "a Map of project name -> { ci, ahead }."),
            ("function statusLocalTime(",
                "// The fixed develop/main text: singular for 1, level for 0, unavailable for null.\nfunction statusAheadText(ahead) {\n  if (typeof ahead !== \"number\" || !Number.isInteger(ahead) || ahead < 0) {\n    return StatusTexts.gitUnknown;\n  }\n  if (ahead === 0) {\n    return StatusTexts.level;\n  }\n  if (ahead === 1) {\n    return StatusTexts.aheadOne;\n  }\n  return String(ahead) + StatusTexts.aheadMany;\n}\n\nfunction statusLocalTime("),
            ("as a Map of name -> { ci }, or",
                "as a Map of name -> { ci, ahead }, or"),
            ("{ ci: ci }",
                "{ ci: ci, ahead: typeof item.ahead === \"number\" ? item.ahead : null }"),
            ("the failed text, or the CI part and its time.",
                "the failed text, or the CI part and the git part."),
            ("|| { ci: null };",
                "|| { ci: null, ahead: null };"),
            ("  line.replaceChildren(...parts);",
                "  parts.push(element(\"span\", \"status-ahead\", statusAheadText(status.ahead)));\n  line.replaceChildren(...parts);"),
        ],
        ["releases.js"] = [("const ReleaseJobPattern = /^[0-9]{1,6}-[a-z0-9-]" + JobPatternNow,
            "const ReleaseJobPattern = /^[0-9]{1,6}-[a-z0-9-]" + JobPatternDevelop)],
        // #409: other machines' item claims.
        ["app.css"] =
        [
            // RoomKit 0.8.0: the text it ships (applied first, back to the 0.7.1 text).
            ("\n/* Search: at the top of the Backlogs (#133), a labelled field and two filters above one card list of results; long\n   titles wrap. While a query is entered the results stand in place of the backlog. The form's own margin is the\n",
                "\n/* Search: at the top of the Backlogs (#133), a labelled field and three filters above one card list of results; long\n   titles wrap. While a query is entered the results stand in place of the backlog. The form's own margin is the\n"),
            ("\n/* Two filters (Mark and Category) share a row at iPhone width and wrap below each other when it is too narrow. */\n.search-filter {\n",
                "\n/* Three filters: two share a row at iPhone width and the third wraps below, so no label is cut off. */\n.search-filter {\n"),
            // #405: the unused backlog heading selector.
            ("\n.group summary {\n  font-size: 0.85rem;\n",
                "\n.group h3,\n.group summary {\n  font-size: 0.85rem;\n"),
            ("  /* Another machine's claim on a backlog item (factory#54). */\n  --claim-bg: #ccfbf1;\n  --claim-fg: #115e59;\n",
                ""),
            ("    --claim-bg: #134e4a;\n    --claim-fg: #99f6e4;\n",
                ""),
            ("\n/* Another machine's claim on a numbered row, after the category chip. Its text is long, so it wraps inside the row\n   on a narrow screen instead of pushing the row wider. */\n.claim-badge {\n  display: inline-block;\n  max-width: 100%;\n  font-size: 0.8rem;\n  font-weight: 600;\n  line-height: 1.4;\n  padding: 0 6px;\n  border-radius: 6px;\n  margin: 2px 0 0 6px;\n  vertical-align: 1px;\n  white-space: normal;\n  overflow-wrap: anywhere;\n  background: var(--claim-bg);\n  color: var(--claim-fg);\n}\n",
                ""),
        ],
        // #409: other machines' item claims.
        ["live.js"] =
        [
            // RoomKit 0.8.0: the text it ships (applied first, back to the 0.7.1 text).
            ("// the history (history.js), the health view (doctor.js), the project status lines (status.js) and the release blocks\n// (releases.js) while shown. A failed check shows one fixed connection notice. Loaded after releases.js and before\n// app.js; the functions of the other scripts are only called at run time. Fingerprints are compared, never shown;\n// only fixed texts are rendered, with textContent. After every successful check the host hooks run (counts.js):\n// \"liveChecked\" while the board views are shown, then \"backlogChecked\" on every view, with the projects whose backlog\n// changed.\n\nconst LiveTexts = {\n  lost: \"Connection lost. Reconnecting…\",\n",
                "// the history (history.js), the health view (doctor.js), the project status lines (status.js) and the release blocks\n// (releases.js) while shown. A failed check shows one fixed connection notice. Loaded after releases.js and before\n// app.js; the functions of the other scripts are only called at run time. Fingerprints are compared, never shown;\n// only fixed texts are rendered, with textContent.\n\nconst LiveTexts = {\n  lost: \"Connection lost. Reconnecting…\",\n"),
            ("    }\n  }\n  return false;\n}\n\n// The names of the projects whose backlog fingerprint differs between the two answers, or that are in only one of\n// them (the rule noteChanges uses), each once and sorted; [] for the first check (no previous answer).\nfunction changedBacklogs(previous, next) {\n  if (previous === null) {\n    return [];\n  }\n  const names = new Set([...next.projects.keys(), ...previous.projects.keys()]);\n  const changed = [];\n  for (const name of names) {\n    const before = previous.projects.get(name);\n    const after = next.projects.get(name);\n    if (!before || !after || before.backlog !== after.backlog) {\n      changed.push(name);\n    }\n  }\n  return changed.sort();\n}\n\n// Marks what changed since the last check. The first check is the baseline; after a lost connection everything\n",
                "    }\n  }\n  return false;\n}\n\n// Marks what changed since the last check. The first check is the baseline; after a lost connection everything\n"),
            ("        firstCheck: previous === null,\n      });\n    }\n    // The \"backlogChecked\" host hooks run on every view, after the \"liveChecked\" ones and before the views refresh.\n    // After a lost connection the answer is compared with the last good one.\n    const changedProjects = changedBacklogs(previous, next);\n    await runRoomKitHooks(\"backlogChecked\", {\n      backlogChanged: changedProjects.length > 0,\n      changedProjects: changedProjects,\n      firstCheck: previous === null,\n    });\n    await refreshShownViews();\n  } finally {\n    livePending = false;\n",
                "        firstCheck: previous === null,\n      });\n    }\n    await refreshShownViews();\n  } finally {\n    livePending = false;\n"),
            ("// The response as { jobs, projects: Map(name -> { backlog, stories, claims }) }, or null when it has another shape.\n// claims (other machines' item claims) is \"\" when the server sends none.\n",
                "// The response as { jobs, projects: Map(name -> { backlog, stories }) }, or null when it has another shape.\n"),
            ("    if (!value || typeof value.backlog !== \"string\" || typeof value.stories !== \"string\"\n      || (value.claims !== undefined && typeof value.claims !== \"string\")) {\n      return null;\n    }\n    projects.set(name, { backlog: value.backlog, stories: value.stories, claims: value.claims || \"\" });\n",
                "    if (!value || typeof value.backlog !== \"string\" || typeof value.stories !== \"string\") {\n      return null;\n    }\n    projects.set(name, { backlog: value.backlog, stories: value.stories });\n"),
            ("    // Another machine's claims changed: the section is fetched again, like a changed backlog.\n    if (!backlogChanged && before.claims !== after.claims) {\n      staleBacklogs.add(name);\n    }\n",
                ""),
            // RoomKit 0.2.0: the "liveChecked" host hooks.
            ("    noteChanges(next, recovered);\n    // The \"liveChecked\" host hooks (counts.js) run while the board views are shown, before the views refresh.\n    if (boardViewsVisible()) {\n      await runRoomKitHooks(\"liveChecked\", {\n        jobsChanged: previous !== null && previous.jobs !== next.jobs,\n        recovered: recovered,\n        firstCheck: previous === null,\n      });\n    }\n",
                "    noteChanges(next, recovered);\n"),
            ("      return;\n    }\n    const previous = liveLast;\n",
                "      return;\n    }\n"),
        ],
        // RoomKit 0.2.0: the host hook registry and the "jobCounts" hooks.
        ["counts.js"] =
        [
            // RoomKit 0.8.0: the text it ships (applied first, back to the 0.7.1 text).
            ("// the board answer's jobs), \"liveChecked\" after each live check while the board views are shown (live.js, given\n// { jobsChanged, recovered, firstCheck }) and \"backlogChecked\" after each live check on every view (live.js, given\n// { backlogChanged, changedProjects, firstCheck }). A name's hooks run in registration order, each awaited; one that\n// throws or rejects is written to console.error and the next one runs. The registry is frozen and its list is closed\n// over, so no script can replace or reach it; runRoomKitHooks is only for counts.js and live.js.\nconst HostHookNames = Object.freeze([\"jobCounts\", \"liveChecked\", \"backlogChecked\"]);\n\n",
                "// the board answer's jobs), \"liveChecked\" after each live check while the board views are shown (live.js, given\n// { jobsChanged, recovered, firstCheck }). A name's hooks run in registration order, each awaited; one that throws\n// or rejects is written to console.error and the next one runs. The registry is frozen and its list is closed over,\n// so no script can replace or reach it; runRoomKitHooks is only for counts.js and live.js.\nconst HostHookNames = Object.freeze([\"jobCounts\", \"liveChecked\"]);\n\n"),
            ("    jobCounts = counts;\n    showJobCounts();\n    await runRoomKitHooks(\"jobCounts\", jobs);\n",
                "    jobCounts = counts;\n    showJobCounts();\n"),
            ("    const data = JSON.parse(await fetchBoard());\n    jobs = data && data.jobs;\n    counts = countJobs(jobs);\n",
                "    const data = JSON.parse(await fetchBoard());\n    counts = countJobs(data && data.jobs);\n"),
            ("  const request = jobCountsRequest;\n  let counts;\n  let jobs;\n",
                "  const request = jobCountsRequest;\n  let counts;\n"),
            ("// Fetches the board once for the counts; an older answer than the last request is dropped. Returns false when it\n// failed, so the live check tries again. After new counts are set, the \"jobCounts\" host hooks get the answer's jobs.\n",
                "// Fetches the board once for the counts; an older answer than the last request is dropped. Returns false when it\n// failed, so the live check tries again.\n"),
            ("// every board answer it reads.\n\n// Host hooks (RoomKit #5): a host app's script, loaded after this one, registers its own code with\n// roomKitHooks.on(name, fn) for one of HostHookNames: \"jobCounts\" runs after loadJobCounts has set new counts (given\n// the board answer's jobs), \"liveChecked\" after each live check while the board views are shown (live.js, given\n// { jobsChanged, recovered, firstCheck }). A name's hooks run in registration order, each awaited; one that throws\n// or rejects is written to console.error and the next one runs. The registry is frozen and its list is closed over,\n// so no script can replace or reach it; runRoomKitHooks is only for counts.js and live.js.\nconst HostHookNames = Object.freeze([\"jobCounts\", \"liveChecked\"]);\n\nconst [roomKitHooks, runRoomKitHooks] = (() => {\n  const hooks = new Map(HostHookNames.map((name) => [name, []]));\n\n  function on(name, fn) {\n    if (typeof name !== \"string\" || !hooks.has(name)) {\n      throw new TypeError(\"roomKitHooks.on: unknown hook name\");\n    }\n    if (typeof fn !== \"function\") {\n      throw new TypeError(\"roomKitHooks.on: the hook is not a function\");\n    }\n    hooks.get(name).push(fn);\n  }\n\n  async function run(name, argument) {\n    for (const fn of [...hooks.get(name)]) {\n      try {\n        await fn(argument);\n      } catch (error) {\n        console.error(\"roomKitHooks: a \" + name + \" hook failed\", error);\n      }\n    }\n  }\n\n  return [Object.freeze({ on: on }), run];\n})();\n",
                "// every board answer it reads.\n"),
        ],
        // RoomKit 0.8.0: search.js takes its project from the host (setRoomKitSearchProject), with no project select.
        ["search.js"] =
        [
            ("\n// Search at the top of the Backlogs view (#133): finds any backlog item across all projects and the factory through\n// /api/search by number (#12, Times#12), by words in the title or rest, or by words in its story (searched on the\n// server; story text never comes to the page), with a mark and a category filter. The project is the host's: it\n// passes it with setRoomKitSearchProject (all projects until it does). One request per field or filter change, no\n// timer; an answer for an older request is dropped. The form is built once into #backlog-search and kept, so Back\n// from a story finds the same text, filters and results. While a query (field text, mark or category) is entered,\n// #backlogs gets the class \"searching\" and only the search box shows, so the results stand in place of the backlog;\n// with an empty field and no mark or category the backlog shows again as it was (a passed project alone is no\n// query).\n// Loaded after tasks.js and before live.js and app.js; their functions (element, titleText, storyHash, openStory,\n",
                "\n// Search at the top of the Backlogs view (#133): finds any backlog item across all projects through /api/search by\n// number (#12, Times#12), by words in the title or rest, or by words in its story (searched on the server; story\n// text never comes to the page), with a mark, a project and a category filter. One request per field or filter\n// change, no timer; an answer for an older request is dropped. The form is built once into #backlog-search and\n// kept, so Back from a story finds the same text, filters and results. While a query (field text or a filter) is\n// entered, #backlogs gets the class \"searching\" and only the search box shows, so the results stand in place of\n// the backlog; with an empty field and no filter the backlog shows again as it was.\n// Loaded after tasks.js and before live.js and app.js; their functions (element, titleText, storyHash, openStory,\n"),
            ("  markLabel: \"Mark\",\n  categoryLabel: \"Category\",\n",
                "  markLabel: \"Mark\",\n  projectLabel: \"Project\",\n  categoryLabel: \"Category\",\n"),
            ("  allMarks: \"All marks\",\n  hint: \"Type a number, title or word.\",\n",
                "  allMarks: \"All marks\",\n  allProjects: \"All projects\",\n  hint: \"Type a number, title or word.\",\n"),
            ("  failed: \"Can't search right now.\",\n  stale: \"Results may be out of date.\",\n  unreadable: \": backlog can't be read.\",\n",
                "  failed: \"Can't search right now.\",\n  unreadable: \": backlog can't be read.\",\n"),
            ("let searchStale = false;\n// The project the host passed (setRoomKitSearchProject), or \"\" for all projects.\nlet searchProjectName = \"\";\n\n",
                "let searchStale = false;\nlet searchProjectsFilled = false;\n\n"),
            ("  return document.getElementById(\"search-mark\");\n}\n",
                "  return document.getElementById(\"search-mark\");\n}\n\nfunction searchProject() {\n  return document.getElementById(\"search-project\");\n}\n"),
            ("  mark.addEventListener(\"change\", () => runSearch(true));\n  const category = element(\"select\", \"search-select\");\n",
                "  mark.addEventListener(\"change\", () => runSearch(true));\n  const project = element(\"select\", \"search-select\");\n  project.id = \"search-project\";\n  project.appendChild(searchOption(\"\", SearchTexts.allProjects));\n  project.addEventListener(\"change\", () => runSearch(true));\n  const category = element(\"select\", \"search-select\");\n"),
            ("  markBox.append(searchLabel(SearchTexts.markLabel, \"search-mark\"), mark);\n  const categoryBox = element(\"div\", \"search-filter\");\n  categoryBox.append(searchLabel(SearchTexts.categoryLabel, \"search-category\"), category);\n  filters.append(markBox, categoryBox);\n  form.appendChild(filters);\n",
                "  markBox.append(searchLabel(SearchTexts.markLabel, \"search-mark\"), mark);\n  const projectBox = element(\"div\", \"search-filter\");\n  projectBox.append(searchLabel(SearchTexts.projectLabel, \"search-project\"), project);\n  const categoryBox = element(\"div\", \"search-filter\");\n  categoryBox.append(searchLabel(SearchTexts.categoryLabel, \"search-category\"), category);\n  filters.append(markBox, projectBox, categoryBox);\n  form.appendChild(filters);\n"),
            ("  document.getElementById(\"search-results\").replaceChildren(...nodes);\n}\n",
                "  document.getElementById(\"search-results\").replaceChildren(...nodes);\n}\n\n// The project filter gets the names of the first answer once; a chosen project stays chosen.\nfunction fillSearchProjects(names) {\n  if (searchProjectsFilled) {\n    return;\n  }\n  searchProjectsFilled = true;\n  const select = searchProject();\n  for (const name of names) {\n    select.appendChild(searchOption(name, name));\n  }\n}\n"),
            ("\n// One request for the current field, filters and passed project. With an empty field and no mark or category\n// nothing is sent and the backlog shows, whatever project was passed. A newer request (or the hint) makes an older\n// answer count for nothing. Searching… is shown only for a change the user made (progress), not for a live re-run.\n// A failed run the user started shows the fixed error in place of the results; a failed live re-run keeps the\n// results and shows the fixed stale note in the status line, which the next good run clears. Returns false when it\n// failed.\nasync function runSearch(progress) {\n",
                "\n// One request for the current field and filters. With an empty field and no filter nothing is sent and the hint is\n// shown. A newer request (or the hint) makes an older answer count for nothing. Searching… is shown only for a change\n// the user made (progress), not for a live re-run. Returns false when it failed.\nasync function runSearch(progress) {\n"),
            ("  const mark = searchMark().value;\n  const project = searchProjectName;\n  const category = searchCategory().value;\n  if (text === \"\" && mark === \"\" && category === \"\") {\n    showSearchStatus(\"\");\n",
                "  const mark = searchMark().value;\n  const project = searchProject().value;\n  const category = searchCategory().value;\n  if (text === \"\" && mark === \"\" && project === \"\" && category === \"\") {\n    showSearchStatus(\"\");\n"),
            ("  } catch {\n    // Only the newest request speaks. A failed live re-run keeps the results shown and notes they may be out of date;\n    // live.js tries again on its next check.\n    if (request === searchRequest && progress) {\n",
                "  } catch {\n    // A failed live re-run keeps the results shown; live.js tries again on its next check.\n    if (request === searchRequest && progress) {\n"),
            ("      showSearchResults([element(\"p\", \"error\", SearchTexts.failed)]);\n    } else if (request === searchRequest) {\n      showSearchStatus(SearchTexts.stale);\n    }\n",
                "      showSearchResults([element(\"p\", \"error\", SearchTexts.failed)]);\n    }\n"),
            ("  }\n  const scroll = window.scrollY;\n",
                "  }\n  fillSearchProjects(result.projects);\n  const scroll = window.scrollY;\n"),
            ("\n// Called by the host app with its project choice: a non-empty string searches only that project (\"factory\" too),\n// \"\", null or undefined all projects; any other value changes nothing. It may be called before the view is built\n// (the value is kept). When a query is entered, it searches again at once (with Searching…). Returns the search's\n// promise (true when it did not fail), or a promise of true when nothing was searched.\nfunction setRoomKitSearchProject(name) {\n  if (name === \"\" || name === null || name === undefined) {\n    searchProjectName = \"\";\n  } else if (typeof name === \"string\") {\n    searchProjectName = name;\n  } else {\n    return Promise.resolve(true);\n  }\n  if (searchField() === null) {\n    return Promise.resolve(true);\n  }\n  if (searchField().value.trim() === \"\" && searchMark().value === \"\" && searchCategory().value === \"\") {\n    return Promise.resolve(true);\n  }\n  return runSearch(true);\n}\n\n// Called by app.js for the old #search link: the field gets focus, the page stays at the top.\n",
                "\n// Called by app.js for the old #search link: the field gets focus, the page stays at the top.\n"),
        ],
        // RoomKit 0.8.0: token.js keeps the token in memory without storage and shows the bad_host text;
        // SimpleFiles_LoseOnlyTheirMovedLine applies it to the develop copy.
        ["token.js"] =
        [
            ("\n// The access token: kept in localStorage on this device, or, when localStorage is not usable (private mode), in\n// memoryToken for the open page only. It is sent only as an Authorization: Bearer header on API calls (never in a\n// URL). Without a token, or when the server refuses it, the token view replaces the data views.\n\n",
                "\n// The access token: kept in localStorage on this device, sent only as an Authorization: Bearer header on API\n// calls (never in a URL). Without a token, or when the server refuses it, the token view replaces the data views.\n\n"),
            ("  refused: \"The token was refused. Enter the current token.\",\n  badHost: \"This server doesn't accept this address yet. Set its tailnet name on the server, restart it, then reload.\",\n};\n",
                "  refused: \"The token was refused. Enter the current token.\",\n};\n"),
            ("\n// The token of the open page when localStorage refused it; never written anywhere else.\nlet memoryToken = \"\";\n\n// The stored token, else the one kept in memory (also when localStorage throws on read).\nfunction readToken() {\n  try {\n    const stored = localStorage.getItem(TokenKey);\n    if (stored) {\n      return stored;\n    }\n  } catch {\n    // Storage off (private mode): fall back to the token kept in memory.\n  }\n  return memoryToken;\n}\n\n// Stores the token in localStorage and drops any token kept in memory. When localStorage throws (private mode), the\n// token is kept in memoryToken instead, so it works until the page is closed.\nfunction storeToken(token) {\n  try {\n    localStorage.setItem(TokenKey, token);\n    memoryToken = \"\";\n  } catch {\n    memoryToken = token;\n  }\n",
                "\nfunction readToken() {\n  try {\n    return localStorage.getItem(TokenKey) || \"\";\n  } catch {\n    return \"\";\n  }\n"),
            ("\n// Clears the token kept in memory, then removes the stored one; a localStorage that throws has nothing stored.\nfunction forgetToken() {\n  memoryToken = \"\";\n  try {\n",
                "\nfunction storeToken(token) {\n  try {\n    localStorage.setItem(TokenKey, token);\n  } catch {\n    // Storage off (private mode): the token works until the page is closed only.\n  }\n}\n\nfunction forgetToken() {\n  try {\n"),
            ("  } catch {\n    // Storage off: nothing was stored.\n  }\n",
                "  } catch {\n    // Nothing stored.\n  }\n"),
            ("\n// Shows the fixed text for a request refused because of its address (421 bad_host) in one p#host-refused, created\n// once as the first child of body. The token view and the stored token stay as they are.\nfunction showHostRefused() {\n  let note = document.getElementById(\"host-refused\");\n  if (!note) {\n    note = document.createElement(\"p\");\n    note.id = \"host-refused\";\n    note.className = \"error\";\n    note.setAttribute(\"role\", \"alert\");\n    document.body.insertBefore(note, document.body.firstChild);\n  }\n  note.textContent = TokenTexts.badHost;\n  note.hidden = false;\n}\n\n// True when a 421 answer's JSON body is {\"error\":\"bad_host\"}; reads a clone, so the answer itself stays unread.\nasync function isBadHost(response) {\n  try {\n    const body = await response.clone().json();\n    return body !== null && typeof body === \"object\" && body.error === \"bad_host\";\n  } catch {\n    return false;\n  }\n}\n\n// fetch for /api/ paths with the stored token as a Bearer header. With no token, or on 401, the stored token is\n// removed, the token view is shown and the call fails, so callers keep their own fixed error handling. On a 421\n// bad_host refusal the fixed address text is shown and the call fails; any other 421 is returned as it is.\nasync function authFetch(path, options) {\n",
                "\n// fetch for /api/ paths with the stored token as a Bearer header. With no token, or on 401, the stored token is\n// removed, the token view is shown and the call fails, so callers keep their own fixed error handling.\nasync function authFetch(path, options) {\n"),
            ("  }\n  if (response.status === 421 && await isBadHost(response)) {\n    showHostRefused();\n    throw new Error(\"bad_host\");\n  }\n  return response;\n",
                "  }\n  return response;\n"),
        ],
        // RoomKit 0.2.0: setRoomKitBadge; push.js is checked against its develop copy, so Push_ReplacesItsTwoTextsWithTheAppTexts applies it.
        ["push.js"] =
        [
            ("    await pushJson(\"/api/push/settings\", { notifyUpdate: on });\n  });\n}\n\n// Sets the app icon's badge to count (a whole number 1..999) or clears it (0) through the Badging API, for a host app\n// while it is open. Any other value does nothing. Resolves to true when a Badging call was made and settled, else\n// false (invalid value, no Badging API, or the call failed); never throws or rejects.\nasync function setRoomKitBadge(count) {\n  if (!Number.isInteger(count) || count < 0 || count > 999) {\n    return false;\n  }\n  try {\n    if (count === 0) {\n      if (typeof navigator.clearAppBadge !== \"function\") {\n        return false;\n      }\n      await navigator.clearAppBadge();\n    } else {\n      if (typeof navigator.setAppBadge !== \"function\") {\n        return false;\n      }\n      await navigator.setAppBadge(count);\n    }\n    return true;\n  } catch {\n    return false;\n  }\n}\n\n",
                "    await pushJson(\"/api/push/settings\", { notifyUpdate: on });\n  });\n}\n\n"),
        ],
    };

    // #411: the service worker's edits after the split, each as (text now, text on develop then).
    private static readonly (string Now, string Develop)[] ServiceWorkerEdits =
    [
        ("// app's fixed text instead of old data. Shell files load network-first: the cache answers only when the network\n// fails, so an update reaches the app on its next load. A new worker takes over at once and drops every older\n// cache. Bump CacheVersion in room.js whenever a shell file changes.\n",
            "// app's fixed text instead of old data. Bump the version when the shell list changes.\n"),
        ("  event.waitUntil(caches.open(CacheName)\n    .then((cache) => cache.addAll(Shell.map((path) => new Request(path, { cache: \"no-cache\" }))))\n    .then(() => self.skipWaiting()));\n",
            "  event.waitUntil(caches.open(CacheName).then((cache) => cache.addAll(Shell)));\n"),
        ("      Promise.all(names.filter((name) => name !== CacheName).map((name) => caches.delete(name))))\n      .then(() => self.clients.claim()));\n",
            "      Promise.all(names.filter((name) => name !== CacheName).map((name) => caches.delete(name)))));\n"),
        ("async function networkFirst(event) {\n  // One entry per shell path: the key is the bare pathname, so a query string never adds an entry.\n  const key = new URL(event.request.url).pathname;\n  const cache = await caches.open(CacheName);\n  let response;\n  try {\n    response = await fetch(event.request, { cache: \"no-cache\" });\n  } catch {\n    // No network answer (offline or unreachable): the cached copy, else a network error.\n    const cached = await cache.match(key);\n    return cached || Response.error();\n  }\n  if (response.ok) {\n    try {\n      await cache.put(key, response.clone());\n    } catch {\n      // A full or unavailable cache keeps the old copy; the network answer is still returned.\n    }\n  }\n  return response;\n}\n",
            "async function staleWhileRevalidate(event) {\n  // One entry per shell path: the key is the bare pathname, so a query string never adds an entry.\n  const key = new URL(event.request.url).pathname;\n  const cache = await caches.open(CacheName);\n  const cached = await cache.match(key);\n  const network = fetch(event.request).then(async (response) => {\n    if (response.ok) {\n      await cache.put(key, response.clone());\n    }\n    return response;\n  });\n  if (cached) {\n    event.waitUntil(network.catch(() => undefined));\n    return cached;\n  }\n  return network;\n}\n"),
        ("  event.respondWith(networkFirst(event));\n", "  event.respondWith(staleWhileRevalidate(event));\n"),
        // RoomKit 0.2.0: the push payload's badge.
        ("self.addEventListener(\"push\", (event) => {\n  const data = readPushData(event);\n  const note = pushNotification(data);\n  event.waitUntil(Promise.all([\n    updatePushBadge(pushBadge(data)),\n    self.registration.showNotification(note.title, note.options),\n  ]));\n",
            "self.addEventListener(\"push\", (event) => {\n  const note = pushNotification(readPushData(event));\n  event.waitUntil(self.registration.showNotification(note.title, note.options));\n"),
        ("  };\n}\n\n// The payload's badge when it is a whole number 0..999, else null (the badge stays as it is).\nfunction pushBadge(data) {\n  const badge = data.badge;\n  return Number.isInteger(badge) && badge >= 0 && badge <= 999 ? badge : null;\n}\n\n// Sets (1..999) or clears (0) the app icon's badge through the Badging API. Never rejects: a missing or failing API\n// leaves the badge as it is and the notification is shown either way.\nasync function updatePushBadge(badge) {\n  if (badge === null) {\n    return;\n  }\n  try {\n    if (badge === 0) {\n      if (typeof navigator.clearAppBadge === \"function\") {\n        await navigator.clearAppBadge();\n      }\n    } else if (typeof navigator.setAppBadge === \"function\") {\n      await navigator.setAppBadge(badge);\n    }\n  } catch {\n    // No badge on this device: the notification still counts.\n  }\n}\n\n",
            "  };\n}\n\n"),
        ("\n// Push: the payload holds only kind, project, job, stage, version, previous, reason, count and badge. The title comes from this fixed table,\n// never from the payload; the body is built from the payload's names. badge (a whole number 0..999, separate from\n// count) only sets the app icon's badge, 0 clears it, and any other value leaves it as it is. Nothing is fetched here.\n",
            "\n// Push: the payload holds only kind, project, job, stage, version, previous, reason and count. The title comes from this fixed table,\n// never from the payload; the body is built from the payload's names. Nothing is fetched here.\n"),
        // RoomKit 0.8.0: a 421 answer is never cached and falls back to the cached shell.
            ("// app's fixed text instead of old data. Shell files load network-first: the cache answers only when the network\n// fails or refuses the address (421, never cached), so an update reaches the app on its next load and a phone that\n// had the app can show its fixed text for a refused address. A new worker takes over at once and drops every older\n// cache. Bump CacheVersion in room.js whenever a shell file changes.\n",
                "// app's fixed text instead of old data. Shell files load network-first: the cache answers only when the network\n// fails, so an update reaches the app on its next load. A new worker takes over at once and drops every older\n// cache. Bump CacheVersion in room.js whenever a shell file changes.\n"),
            ("    return cached || Response.error();\n  }\n  if (response.status === 421) {\n    // The server refused this address: the cached shell when there is one, so the app can say what to do.\n    const cached = await cache.match(key);\n    return cached || response;\n  }\n",
                "    return cached || Response.error();\n  }\n"),
    ];

    private static readonly string[] KitGlobals =
        ["TokenKey", "CaptureProjectKey", "HistoryProjectKey", "CacheVersion", "CacheName", "Shell"];

    [Fact]
    public void Folders_HoldEveryDevelopPathInExactlyOneOfThem()
    {
        string[] app = Listing(AppFolder());
        string[] kit = Listing(KitFolder());

        Assert.Equal(AppFiles.Order(StringComparer.Ordinal), app);
        Assert.Equal(KitFiles.Order(StringComparer.Ordinal), kit);
        Assert.Empty(app.Intersect(kit, StringComparer.Ordinal));
        string[] develop = [.. DevelopHashes().Keys.Order(StringComparer.Ordinal)];
        // room.js, room.css, week.js (#192) and usage.js (#26) are app files that develop never had, so they have no
        // develop hash.
        Assert.Equal(develop, app.Concat(kit)
            .Where(path => path is not ("room.js" or "room.css" or "week.js" or "usage.js"))
            .Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task EveryPath_IsServedWithItsBytesTypeAndCacheHeader(string environment)
    {
        using TempFactoryRoot root = new();
        using ServerFactory server = new(root.Path);
        using Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> factory =
            server.WithWebHostBuilder(builder => builder.UseEnvironment(environment));
        HttpClient client = factory.CreateClient();
        client.BaseAddress = new Uri("http://127.0.0.1:8100/");

        foreach ((string folder, string[] files) in new[] { (AppFolder(), AppFiles), (KitFolder(), KitFiles) })
        {
            foreach (string path in files)
            {
                using HttpResponseMessage response = await client.GetAsync("/" + path);
                Assert.True(response.StatusCode == System.Net.HttpStatusCode.OK, path + " gave " + response.StatusCode);
                Assert.Equal(ContentType(path), response.Content.Headers.ContentType?.ToString());
                Assert.Equal(path == "sw.js" ? "no-cache" : null, response.Headers.CacheControl?.ToString());
                byte[] body = await response.Content.ReadAsByteArrayAsync();
                Assert.Equal(File.ReadAllBytes(Path.Combine(folder, path)), body);
            }
        }
    }

    [Fact]
    public void UnchangedFiles_AreByteIdenticalToDevelop()
    {
        string[] changed = ["sw.js", "token.js", "push.js", "capture.js", "history.js", "index.html"];
        // #206 replaced the icons with the graphite dial; IconTests checks the new ones.
        string[] replaced = ["icons/apple-touch-icon.png", "icons/icon-192.png", "icons/icon-512.png"];
        foreach ((string path, string hash) in DevelopHashes())
        {
            if (replaced.Contains(path))
            {
                continue;
            }

            if (changed.Contains(path))
            {
                Assert.Equal(hash, Sha256(File.ReadAllBytes(Path.Combine(DevelopFolder(), path + ".develop"))));
                continue;
            }

            string folder = AppFiles.Contains(path) ? AppFolder() : KitFolder();
            byte[] bytes = File.ReadAllBytes(Path.Combine(folder, path));
            if (path == "board.js")
            {
                // The Windows install hint (its text in BoardTexts since #154) is the only addition since the asset split.
                const string WindowsHint = """
                      if (command.startsWith(".\\launch-agent.ps1 ")) {
                        text.append(BoardTexts.windowsUpdateHint);
                      }
                    """;
                const string WindowsHintText = """
                      windowsUpdateHint: " Open PowerShell in the extracted release folder, run Set-ExecutionPolicy -Scope Process RemoteSigned"
                        + " first, then run this command.",
                    """;
                string script = Encoding.UTF8.GetString(bytes);
                Assert.Contains(WindowsHint, script, StringComparison.Ordinal);
                Assert.Contains(WindowsHintText, script, StringComparison.Ordinal);
                script = script.Replace(WindowsHint + "\n", "", StringComparison.Ordinal);
                bytes = Encoding.UTF8.GetBytes(script.Replace(WindowsHintText + "\n", "", StringComparison.Ordinal));
            }

            if (LaterEdits.TryGetValue(path, out (string Now, string Develop)[]? edits))
            {
                string script = Encoding.UTF8.GetString(bytes);
                foreach ((string now, string develop) in edits)
                {
                    Assert.Contains(now, script, StringComparison.Ordinal);
                    script = script.Replace(now, develop, StringComparison.Ordinal);
                }

                bytes = Encoding.UTF8.GetBytes(script);
            }

            Assert.True(hash == Sha256(bytes), path + " changed");
        }
    }

    [Theory]
    [InlineData("token.js")]
    [InlineData("capture.js")]
    [InlineData("history.js")]
    public void SimpleFiles_LoseOnlyTheirMovedLine(string file)
    {
        List<string> develop = Lines(Path.Combine(DevelopFolder(), file + ".develop"));
        Assert.True(develop.Remove(MovedLines[file][0]));
        string script = string.Join('\n', develop);
        if (LaterEdits.TryGetValue(file, out (string Now, string Develop)[]? edits))
        {
            foreach ((string now, string before) in edits)
            {
                Assert.Contains(before, script, StringComparison.Ordinal);
                script = script.Replace(before, now, StringComparison.Ordinal);
            }
        }

        Assert.Equal(script.Split('\n').ToList(), Lines(Path.Combine(KitFolder(), file)));
    }

    [Fact]
    public void Push_ReplacesItsTwoTextsWithTheAppTexts()
    {
        List<string> develop = Lines(Path.Combine(DevelopFolder(), "push.js.develop"));
        int home = develop.IndexOf(MovedLines["push.js"][0]);
        Assert.True(home >= 0);
        develop[home] = "  ...PushAppTexts,";
        Assert.True(develop.Remove(MovedLines["push.js"][1]));
        string script = string.Join('\n', develop);
        foreach ((string now, string before) in LaterEdits["push.js"])
        {
            Assert.Contains(before, script, StringComparison.Ordinal);
            script = script.Replace(before, now, StringComparison.Ordinal);
        }

        Assert.Equal(script.Split('\n').ToList(), Lines(Path.Combine(KitFolder(), "push.js")));
    }

    [Fact]
    public void ServiceWorker_LosesOnlyTheMovedLinesAndReadsTheirNames()
    {
        List<string> develop = Lines(Path.Combine(DevelopFolder(), "sw.js.develop"));
        List<string> room = Lines(Path.Combine(AppFolder(), "room.js"));
        int start = develop.FindIndex(line => line.StartsWith("const CacheVersion = ", StringComparison.Ordinal));
        int end = develop.IndexOf("];", start);
        Assert.True(start >= 0 && end > start);
        // The shell list block moved, with "/room.js" added and the version raised.
        List<string> block = develop.GetRange(start, end - start + 1);
        block[0] = "const CacheVersion = \"v50\";";
        block.Insert(block.IndexOf("  \"/token.js\",") + 1, "  \"/room.js\",");
        block.Insert(block.IndexOf("  \"/app.css\",") + 1, "  \"/room.css\",");
        // #192: the This week script.
        block.Insert(block.IndexOf("  \"/releases.js\",") + 1, "  \"/week.js\",");
        // #26: the plan usage card's script.
        block.Insert(block.IndexOf("  \"/week.js\",") + 1, "  \"/usage.js\",");
        int roomStart = room.IndexOf("const CacheVersion = \"v50\";");
        Assert.Equal(block, room.GetRange(roomStart, block.Count));
        develop.RemoveRange(start, end - start + 1);

        int updated = develop.IndexOf(MovedLines["sw.js"][1]);
        develop[updated] = "  ...PushAppTitles,";
        int fallback = develop.FindIndex(line => line.StartsWith("const PushFallbackTitle = ", StringComparison.Ordinal));
        Assert.Contains(develop[fallback], room);
        develop.RemoveAt(fallback);

        for (int i = 0; i < develop.Count; i++)
        {
            develop[i] = develop[i]
                .Replace("let tag = \"controlroom\";", "let tag = PushDefaultTag;", StringComparison.Ordinal)
                .Replace("const PushJobPattern = /^[0-9]{1,6}-[a-z0-9-]" + JobPatternDevelop,
                    "const PushJobPattern = /^[0-9]{1,6}-[a-z0-9-]" + JobPatternNow, StringComparison.Ordinal)
                .Replace("\"ControlRoom \" + version", "PushUpdatePrefix + version", StringComparison.Ordinal)
                .Replace("The old version didn't come back. Check the Mac.",
                    "The old version didn't restart. Check the computer running the server.", StringComparison.Ordinal);
        }

        develop.Insert(0, "importScripts(\"/room.js\");");
        // #411: network-first fetch, a no-cache install that takes over at once, and claiming clients on activate.
        string script = string.Join('\n', develop);
        foreach ((string now, string before) in ServiceWorkerEdits)
        {
            Assert.Contains(before, script, StringComparison.Ordinal);
            script = script.Replace(before, now, StringComparison.Ordinal);
        }

        Assert.Equal(script.Split('\n').ToList(), Lines(Path.Combine(KitFolder(), "sw.js")));
    }

    // #26: the plan usage card on the board, which develop never had.
    private static readonly string[] UsageCard =
    [
        "    <section class=\"usage-card\" id=\"usage-card\" aria-labelledby=\"usage-title\" hidden>",
        "      <h2 class=\"usage-title\" id=\"usage-title\">Plan usage</h2>",
        "      <div class=\"usage-body\" id=\"usage-body\"></div>",
        "    </section>",
    ];

    // #1036: the Project drop-down on the board.
    private static readonly string[] BoardPicker =
    [
        "      <div class=\"backlog-picker\" id=\"board-filter\">",
        "        <label for=\"board-project\">Project</label>",
        "        <select id=\"board-project\"></select>",
        "      </div>",
    ];

    // #475: the nav's last item and the More menu now, and the two tabs develop had in their place.
    private const string MoreTabs = """
            <button type="button" class="tab-more" id="tab-more" aria-expanded="false" aria-controls="tab-more-menu">
              <svg class="tab-icon" aria-hidden="true" focusable="false" viewBox="0 0 24 24"><path d="M5 12h.01M12 12h.01M19 12h.01"/></svg>
              <span class="tab-label">More</span>
            </button>
          </nav>
          <div class="tab-more-menu" id="tab-more-menu" hidden>
            <a href="#week" data-view="week">This week</a>
            <a href="#history" data-view="history">History</a>
            <a href="#doctor" data-view="doctor">Health</a>
          </div>
        """;

    private const string HistoryAndHealthTabs = """
            <a href="#history" data-view="history">
              <svg class="tab-icon" aria-hidden="true" focusable="false" viewBox="0 0 24 24"><path d="M12 3a9 9 0 1 0 0 18a9 9 0 1 0 0-18zM12 7v5l3 2"/></svg>
              <span class="tab-label">History</span>
            </a>
            <a href="#doctor" data-view="doctor">
              <svg class="tab-icon" aria-hidden="true" focusable="false" viewBox="0 0 24 24"><path d="M22 12h-4l-3 9L9 3l-3 9H2"/></svg>
              <span class="tab-label">Health</span>
            </a>
          </nav>
        """;

    [Fact]
    public void Index_GainsOnlyTheRoomScriptAsItsFirstScript()
    {
        List<string> develop = Lines(Path.Combine(DevelopFolder(), "index.html.develop"));
        List<string> index = Lines(Path.Combine(AppFolder(), "index.html"));
        const string Room = "  <script src=\"/room.js\" defer></script>";

        Assert.Equal(index.FindIndex(line => line.Contains("<script", StringComparison.Ordinal)), index.IndexOf(Room));
        Assert.Equal(index.IndexOf(Room) + 1, index.IndexOf("  <script src=\"/token.js\" defer></script>"));
        index.Remove(Room);
        Assert.True(index.Remove("  <link rel=\"stylesheet\" href=\"/room.css\">"));
        Assert.True(index.Remove("""      <p class="token-help">On Windows, open PowerShell in the server folder and run <code>.\controlroom.exe token</code>.</p>"""));
        // #475: the History and Health tabs moved behind the More button, into the menu after the nav.
        string page = string.Join('\n', index);
        Assert.Contains(MoreTabs, page, StringComparison.Ordinal);
        index = [.. page.Replace(MoreTabs, HistoryAndHealthTabs, StringComparison.Ordinal).Split('\n')];
        // #192: the This week script and view.
        Assert.True(index.Remove("  <script src=\"/week.js\" defer></script>"));
        Assert.True(index.Remove("  <main id=\"week\" hidden></main>"));
        // #26: the plan usage card's script and its section on the board.
        Assert.True(index.Remove("  <script src=\"/usage.js\" defer></script>"));
        int card = index.IndexOf(UsageCard[0]);
        Assert.True(card >= 0);
        Assert.Equal(UsageCard, index.GetRange(card, UsageCard.Length));
        index.RemoveRange(card, UsageCard.Length);
        // #1036: the Project drop-down in the place of the project pills.
        int picker = index.IndexOf(BoardPicker[0]);
        Assert.True(picker >= 0);
        Assert.Equal(BoardPicker, index.GetRange(picker, BoardPicker.Length));
        index.RemoveRange(picker, BoardPicker.Length);
        index.Insert(picker, "      <div class=\"filter\" id=\"board-filter\" role=\"group\" aria-label=\"Filter by project\" hidden></div>");
        Assert.Equal(develop, index);
    }

    [Fact]
    public void RoomScript_HoldsEveryMovedLineAndNoKitFileDeclaresTheGlobals()
    {
        List<string> room = Lines(Path.Combine(AppFolder(), "room.js"));
        foreach (string line in MovedLines.Values.SelectMany(lines => lines))
        {
            Assert.Contains(line, room);
        }

        Assert.Contains("const PushDefaultTag = \"controlroom\";", room);
        Assert.Contains("const PushUpdatePrefix = \"ControlRoom \";", room);
        foreach (string file in KitFiles)
        {
            string text = File.ReadAllText(Path.Combine(KitFolder(), file));
            foreach (string name in KitGlobals)
            {
                Assert.DoesNotContain("const " + name + " ", text, StringComparison.Ordinal);
                Assert.DoesNotContain("let " + name + " ", text, StringComparison.Ordinal);
            }
        }

        string sw = File.ReadAllText(Path.Combine(KitFolder(), "sw.js"));
        Assert.StartsWith("importScripts(\"/room.js\");\n", sw, StringComparison.Ordinal);
        Assert.DoesNotContain("\"/index.html\"", sw, StringComparison.Ordinal);
    }

    private static string ContentType(string path)
    {
        return Path.GetExtension(path) switch
        {
            ".html" => "text/html",
            ".css" => "text/css",
            ".js" => "text/javascript",
            ".png" => "image/png",
            ".webmanifest" => "application/manifest+json",
            _ => throw new ArgumentException(path),
        };
    }

    private static List<string> Lines(string path)
    {
        return [.. File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')];
    }

    private static string[] Listing(string folder)
    {
        return [.. Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(folder, file).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)];
    }

    private static Dictionary<string, string> DevelopHashes()
    {
        Dictionary<string, string> hashes = new(StringComparer.Ordinal);
        foreach (string line in File.ReadAllLines(Path.Combine(DevelopFolder(), "wwwroot.sha256")))
        {
            hashes.Add(line[66..], line[..64]);
        }

        return hashes;
    }

    private static string Sha256(byte[] bytes)
    {
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    private static string AppFolder() => Path.Combine(AccessTokenTests.SourceFolder(), "wwwroot");

    // RoomKit's web files, from the restored package (they are no longer in this repo).
    private static string KitFolder() => RoomKitPackage.WebAssets();

    private static string DevelopFolder() =>
        Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(AccessTokenTests.SourceFolder())!)!,
            "tests", "ControlRoom.Server.Tests", "Develop");
}
