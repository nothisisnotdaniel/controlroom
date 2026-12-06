# 185 Bump RoomKit: blocked-job badge on every server push and Drop on approved items

As someone who runs ControlRoom from the iPhone home screen, I want every push to carry the blocked job count as the app badge, so that the icon shows jobs that need me even while the app is closed.

Category: feature

## What

Once RoomKit has a public badge API for server pushes (RoomKit#12) and is released, bump the RoomKit PackageReference and set the needs-human job count as the badge on every push ControlRoom sends. Update the App badge section of ControlRoom CLAUDE.md.

## Why

Job 476 could only set the badge while the app is open, because RoomKit 0.2.0 has no public way to add badge to a push. Without this the badge goes stale while the app is closed.

## Notes

Proposed by job 476-blocked-jobs-badge.489646d30a9d4d00b22cb5f428b4004e (`factory/jobs/476-blocked-jobs-badge.489646d30a9d4d00b22cb5f428b4004e/`).

Backlog grooming 2026-12-06: #190 was merged into this item. Its story follows; do both.

### 190 Offer Drop on approved backlog items

As the backlog owner, I want a Drop button on approved items in ControlRoom's edit mode, so that I can remove a story I no longer want.

Category: feature

## What

Raise the RoomKit pin in both csproj files to the release that has RoomKit#15 (Drop on `- [ ]` items) and adjust ControlRoom's tests and the shell cache version as that bump needs. Check in the app that an approved item shows Drop in edit mode, asks for confirmation, and is removed with its story file in one commit, and that an item another line waits for is refused with RoomKit's message. Update the backlog editing part of CLAUDE.md.

## Why

RoomKit holds the drop logic; ControlRoom only gets it with the pin bump, so without this item the new Drop never reaches the app.

Backlog grooming 2026-12-06: both dependencies are done (RoomKit#12 job 479, RoomKit#15 job 493); one RoomKit pin bump delivers both.
