#!/bin/sh
# Restores ControlRoom's packages (RoomKit from GitHub Packages) with the GitHub Packages token set for this one
# `dotnet restore` only, so no shell or other process ever inherits it. macOS only (it needs the Keychain).
#   scripts/restore.sh [<dotnet restore argument> ...]
# Run it once before the first `dotnet build` or `dotnet test` on a Mac, and again after a RoomKit version bump:
# once the pinned RoomKit is in ~/.nuget/packages, build and test restore from there without any token. It works in
# shells that do not read your shell profile (for example the factory's agents).
# The token (a classic PAT with only read:packages) comes from the login Keychain: a generic password with service
# roomkit-nuget and account $USER (or `id -un` when USER is empty). Add it once with
#   security add-generic-password -s roomkit-nuget -a "$USER" -w
# (it asks for the token). macOS may ask whether `security` may read the item; choose "Allow".
# The script first looks the item up without -w (that never prompts), then reads the token with -w. The token must
# be 1-255 of A-Z a-z 0-9 _, so it cannot change the credential string. The script sets the variable
# NuGetPackageSourceCredentials_github only in the environment of `dotnet restore` (run in the repo root) and never
# prints or logs the token, nor passes it to any other command. A value of that variable already in your
# environment is ignored (with a warning) and is not passed on to `security`.
# The restore runs with --disable-build-servers -nodeReuse:false, so no MSBuild node or build server that holds
# the token in its environment stays alive after it.
# Arguments that would point the restore at another NuGet config or feed are refused before the Keychain is read:
# --configfile, --source and -s in any form and letter case (spaced, =, :, joined such as -sx), response files
# (@file) and the RestoreConfigFile, RestoreSources and RestoreAdditionalProjectSources properties. Every other
# argument is passed on to `dotnet restore` unchanged.
# Run it only in a checkout you trust (never in a pull request's worktree): `dotnet restore` sends the token to the
# `github` source of the repo's nuget.config.
# Exit codes: 1 a refused argument, no `security` on PATH, no Keychain item, or the Keychain did not hand out the
# token (prompt denied or cancelled), 2 the token is refused, else dotnet's.

set -u
SERVICE="roomkit-nuget"

cd "$(dirname "$0")/.." || exit 1

for arg in "$@"; do
    if ! lower=$(printf '%s' "$arg" | LC_ALL=C tr '[:upper:]' '[:lower:]'); then
        lower="--source" # no lower-cased copy: refuse rather than pass an unchecked argument on
    fi
    case $lower in
        --configfile | --configfile=* | --configfile:* | --source | --source=* | --source:* | -s | -s=* | -s:* | -s?* \
            | @* | *restoreconfigfile* | *restoresources* | *restoreadditionalprojectsources*)
            echo "scripts/restore.sh refuses --configfile, --source, -s, response files and restore source properties: the token may only go to the github source of nuget.config." >&2
            exit 1
            ;;
    esac
done

if [ -n "${NuGetPackageSourceCredentials_github:-}" ]; then
    echo "NuGetPackageSourceCredentials_github is set in this shell; it is ignored, the Keychain token is used instead." >&2
fi
unset NuGetPackageSourceCredentials_github

if ! command -v security >/dev/null 2>&1; then
    echo "scripts/restore.sh needs the macOS Keychain (no security command found)." >&2
    exit 1
fi

account=${USER:-}
if [ -z "$account" ]; then
    account=$(id -un 2>/dev/null) || account=""
fi
if [ -z "$account" ]; then
    echo "No user name for the Keychain account (USER is empty and id -un failed)." >&2
    exit 1
fi

if ! security find-generic-password -s "$SERVICE" -a "$account" >/dev/null 2>&1; then
    echo "No Keychain item $SERVICE for account $account: add it with security add-generic-password -s $SERVICE -a $account -w" >&2
    exit 1
fi

if ! token=$(security find-generic-password -s "$SERVICE" -a "$account" -w 2>/dev/null); then
    echo "The Keychain did not hand out the token (prompt denied or cancelled)." >&2
    exit 1
fi

case $token in
    '' | *[!ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789_]*)
        echo "The token is refused." >&2
        exit 2
        ;;
esac
if [ ${#token} -gt 255 ]; then
    echo "The token is refused." >&2
    exit 2
fi

NuGetPackageSourceCredentials_github="Username=nothisisnotdaniel;Password=$token" dotnet restore --disable-build-servers -nodeReuse:false "$@"
