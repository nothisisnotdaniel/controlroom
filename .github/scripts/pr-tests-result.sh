#!/bin/sh
# Decides the one required check "PR tests" of .github/workflows/pull-request.yml from the results of its jobs.
# Usage: sh .github/scripts/pr-tests-result.sh <changes-result> <tests-output> <windows-result> <macos-result>
# The results are the needs.<job>.result values (success, failure, cancelled, skipped); tests-output is the
# changes job's output tests (true or false). It exits 0 only when
# - changes succeeded, tests is true and both test jobs succeeded (every part of both OSes passed), or
# - changes succeeded, tests is false and both test jobs were skipped (a PR with nothing to test).
# Anything else (a failed, cancelled or skipped job where a run was due, a test job that ran when none was due, an
# unknown value, a missing or extra argument) prints one fixed line on stderr and exits 1, so the check fails
# closed. The arguments are only compared, never printed or run.
set -u

LC_ALL=C
export LC_ALL

fail() {
  echo "$1" >&2
  exit 1
}

if [ "$#" -ne 4 ]; then
  fail "Usage: pr-tests-result.sh <changes-result> <tests-output> <windows-result> <macos-result>"
fi

changes="$1"
tests="$2"
windows="$3"
macos="$4"

known_result() {
  case "$1" in
    success | failure | cancelled | skipped) return 0 ;;
    *) return 1 ;;
  esac
}

known_result "$changes" || fail "The changes job has an unknown result"
known_result "$windows" || fail "The Windows tests have an unknown result"
known_result "$macos" || fail "The macOS tests have an unknown result"

if [ "$changes" != "success" ]; then
  fail "The changes job did not succeed"
fi

case "$tests" in
  true)
    [ "$windows" = "success" ] || fail "The Windows tests did not pass"
    [ "$macos" = "success" ] || fail "The macOS tests did not pass"
    echo "The tests passed on Windows and macOS"
    ;;
  false)
    [ "$windows" = "skipped" ] || fail "The Windows tests ran although no tests were due"
    [ "$macos" = "skipped" ] || fail "The macOS tests ran although no tests were due"
    echo "No tests were due: the pull request changes only the backlog or lessons"
    ;;
  *)
    fail "The changes job gave no tests output of true or false"
    ;;
esac
