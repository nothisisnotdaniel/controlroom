# 202 Read the week plan through RoomKit's WeekPlanReader

Category: tidy-up

## What

Replace ControlRoom's own week code (WeekResolver.cs, WeekPlans.cs) with RoomKit's shared WeekPlanReader (job 554), as PlayRoom already does, bumping the RoomKit pin as needed. Keep the This week page behaviour and its tests.

## Why

Two copies of the week code drift apart: ControlRoom's lacks job 564's linked-folder fix. Replaces the dropped nits #197 (tidy the week file checks) and #198 (empty plan WeekCases case), which only touched the old copy.

## Notes

Proposed by backlog grooming on 2026-12-06.
