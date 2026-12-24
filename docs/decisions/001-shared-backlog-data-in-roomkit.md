# 001 Shared backlog data goes to RoomKit first

Status: accepted
From: ControlRoom #188, 2026-12-24

## Context

ControlRoom #188 (severity), #185 (push badge) and #176 (estimates) need backlog or job data that RoomKit parses or sends; RoomKit owns the backlog parser, the APIs, the push sender and the C# copy of job.py next.

## Decision

A feature that adds backlog or job data (parser fields, estimates, push defaults) lands in RoomKit first; ControlRoom only shows it after a RoomKit bump, and never parses stories or runs job.py for it itself.
