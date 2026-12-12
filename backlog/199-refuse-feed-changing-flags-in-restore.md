# 199 Refuse feed-changing flags in restore.sh

As the ControlRoom owner, I want scripts/restore.sh to refuse --configfile and --source, so that the Keychain token can never be sent to a feed other than the github one.

Category: security
Severity: low

## What

scripts/restore.sh passes its own arguments to dotnet restore. Make it exit 1 with a clear message when they include --configfile, --source or -s (in any form, such as --source=x), and add tests in RestoreScriptTests for each refused form and for an allowed argument still passing through.

## Why

Job 566 security review (nit, low): with those flags, or a checkout whose nuget.config points the github source elsewhere, dotnet restore would send the read:packages token there. Today only a header comment says to run it in a trusted checkout; refusing the flags removes one way to leak it by mistake.

## Notes

Proposed by job 566-restore-keychain-token (review-security round 1, nit 1).
