# 002 CLAUDE.md stays under 25 KB

Status: accepted
From: ControlRoom #239, 2026-12-27

## Context

Every agent of every job reads the whole CLAUDE.md. It grew to about 97 KB because the factory only reports files over its 25 KB limit and never stops a job.

## Decision

A ControlRoom test fails when CLAUDE.md is over 25 KB (25,600 bytes). CLAUDE.md holds the rules every agent needs, in short, and the Docs index; feature detail goes into docs/<topic>.md.
