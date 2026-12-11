#!/usr/bin/env bash
set -euo pipefail

api="repos/$GITHUB_REPOSITORY/actions"
last=""
# Only an analysis on one of the last four ancestors can defer this push.
# Include the current SHA to handle a repeated push of the same revision.
runs=$(gh api "$api/workflows/mutation-tests.yml/runs?branch=main&event=push&per_page=100" \
  --jq '.workflow_runs[] | [.id, .head_sha] | @tsv')

while read -r run sha; do
  [[ -n "$run" && "$run" != "$GITHUB_RUN_ID" ]] || continue
  git merge-base --is-ancestor "$sha" "$GITHUB_SHA" 2>/dev/null || continue
  count=$(git rev-list --count "$sha..$GITHUB_SHA")
  if (( count >= 5 )); then
    break
  fi

  # A skipped matrix does not reset the counter. Count failed analyses too.
  started=$(gh api "$api/runs/$run/jobs" --jq \
    '[.jobs[] | select((.name | startswith("Stryker.NET (")) and .conclusion != "skipped" and .conclusion != "cancelled")] | length')
  if (( started > 0 )); then
    last=$sha
    break
  fi
done <<< "$runs"

if [[ -n "$last" ]]; then
  echo "$count/5 new commits since $last. Skipping mutation tests."
  echo "due=false" >> "$GITHUB_OUTPUT"
else
  echo "No recent automatic analysis. Running mutation tests."
  echo "due=true" >> "$GITHUB_OUTPUT"
fi
