# 154 Windows scripts polish: update hint, updater errors, launch-agent status and CLAUDE.md network calls

As a Windows user, I want the update hint to give me every step, so that the command runs in a fresh PowerShell session.

Category: ux

## What

In `src/ControlRoom.Server/wwwroot/board.js` (around line 667) the Windows update hint says to run the command in PowerShell from the extracted folder. Add the `Set-ExecutionPolicy -Scope Process RemoteSigned` step first, as the README says (or point to the README). Move the string into `BoardTexts` like the texts around it.

## Why

A fresh PowerShell session refuses to run the script without that step, so the hint as it stands fails. Found in the review of PR #3.

## Notes

From PR #3 review, nit 1.

Backlog grooming 2026-12-06: #155 was merged into this item. Its story follows; do both.

### 155 CLAUDE.md covers the PowerShell scripts' network calls

As a reviewer, I want CLAUDE.md to list every outbound call the scripts make, so that I can check new changes against it.

Category: docs

## What

Extend the Scripts and outbound-call rules in `CLAUDE.md` to cover `scripts/launch-agent.ps1` and `scripts/updater.ps1`. `updater.ps1` reads `releases?per_page=100&page=N` (up to 10 pages) on both channels and follows up to 6 redirects to `github.com` (same path only), `release-assets.githubusercontent.com` and `objects.githubusercontent.com`, using `HttpWebRequest` with the system proxy.

## Why

The rule lists only the shell scripts, so the Windows updater's network access is undocumented and reviews can't check it. Found in the review of PR #3.

## Notes

From PR #3 review, nit 2.

Backlog grooming 2026-12-06: #157 was merged into this item. Its story follows; do both.

### 157 Windows updater errors say what to do next

As a Windows user, I want each updater error to tell me what to try, so that I can fix a failed update myself.

Category: ux

## What

In `scripts/updater.ps1`, give messages like `ZIP digest refused.`, `Release verification failed.`, `Download failed.` and `Invalid response.` a short next step, for example "Check the network and run the install again". Keep tokens and URLs with secrets out of the messages.

## Why

The current messages name the failure but not the way out. Found in the review of PR #3.

## Notes

From PR #3 review, nit 4.

Backlog grooming 2026-12-06: #158 was merged into this item. Its story follows; do both.

### 158 Readable status output from launch-agent.ps1

As a Windows user, I want the agent status in plain words, so that I can tell at a glance whether ControlRoom runs.

Category: ux

## What

`Get-RoomStatus` in `scripts/launch-agent.ps1` prints `Installed=True Running=False`. Print a short sentence instead, and when it isn't running, a hint to check Task Scheduler.

## Why

The output reads like data, not like a message for a person. Found in the review of PR #3.

## Notes

From PR #3 review, nit 5.
