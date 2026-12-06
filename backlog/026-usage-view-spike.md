# 026 Usage view from the factory's plan-usage source

As the user, I want to know whether ControlRoom can show my remaining weekly Claude usage, so that I can decide on the phone whether to start a run.

Category: feature

## What

Find out where this Mac has reliable usage data for my Claude plan (local Claude Code files, a documented command or API, or nothing), what it contains (used share, reset time, per model), how fresh it is and whether reading it is allowed and safe. Write `findings.md` with what works and one suggested backlog item for a Usage view, or why it can't be done.

## Why

Starting a run near the weekly limit wastes it on a half-finished job. Where the usage data comes from is unclear, so it needs finding out before anyone builds a view.

## Notes

Backlog grooming 2026-12-06: no spike needed: the factory usage guard and PRWatch (ClaudeReviewRunner.cs, TokenBrake.cs) already read the five-hour and weekly windows. Build the view on that source.
