#!/usr/bin/env bash
set -euo pipefail

event=${1:?event name required}
head=${2:-}
before=${3:-}

case "$event" in
  workflow_dispatch)
    echo true
    exit
    ;;
  pull_request)
    # Test the merged tree against its first parent, the base it will build on.
    before="$head^1"
    ;;
  push) ;;
  *) echo true; exit ;;
esac

paths=(
  Derby.Linux/ Derby.Linux.Smoke/ Derby.Core/ Derby.Desktop/ ROMs/ test-assets/snapshots/
  .github/workflows/ .github/scripts/ scripts/ build/
  .gitattributes global.json
  ':(glob)*.sln' ':(glob)*.slnx'
  ':(glob)**/*.csproj' ':(glob)**/*.props' ':(glob)**/*.targets'
  ':(icase,glob)**/nuget.config' ':(glob)**/.editorconfig'
)

if [[ -n "$head" && -n "$before" ]] &&
   git diff --quiet --no-ext-diff --no-renames "${before}^{commit}" "${head}^{commit}" -- "${paths[@]}"; then
  echo false
else
  # A missing base (for example after a force-push) must not skip coverage.
  echo true
fi
