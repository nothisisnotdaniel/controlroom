# 197 Tidy the week file checks

As the maintainer, I want the week code to read files only through SafeFileReader, so that it has no check-then-open pattern and no dead helper.

Category: tidy-up

## What

In src/ControlRoom.Server/WeekResolver.cs and WeekPlans.cs, drop the lstat check made before SafeFileReader.ReadBytes and let SafeFileReader refuse links and non-regular files itself. Remove the unused IsFile helper. Keep the fixed 502 answers and the existing tests green.

## Why

Review nits from job 551 (#192): an lstat then open by name is the pattern the factory lessons warn against, and IsFile has no callers left.
