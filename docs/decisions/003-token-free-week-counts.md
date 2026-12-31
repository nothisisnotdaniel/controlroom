# 003 Only weekly counts are readable without the token

Status: accepted
From: ControlRoom #246, 2026-12-31

## Context

The iPhone widget needs this week's counts, and the access token must not go into a widget because it opens all of ControlRoom.

## Decision

GET and HEAD /week-counts.json answer without the token, with counts and dates only, also in errors. All other factory data keeps needing the token. Any further exception needs its own decision from the owner.
