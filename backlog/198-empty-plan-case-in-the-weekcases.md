# 198 Empty plan case in the WeekCases data

As the maintainer, I want an empty plan file in the shared WeekCases data, so that the C# week code and job.py are checked to agree on it.

Category: test

## What

Add a WeekCases case with an empty weekly plan file and its expected result (the 502 that job.py week gives), and make the WeekCases test run it.

## Why

Code review nit from job 551 (#192): the parity cases have no empty-plan case, although WeekPlans.cs handles it on purpose.
