#!/usr/bin/env bash
set -euo pipefail

event=${1:?event name required}
head=${2:-}
before=${3:-}

case "$event" in
  pull_request|workflow_dispatch)
    # Compare the tested PR merge with its base, or the selected commit with its parent.
    before="$head^1"
    ;;
  push) ;;
  *) echo true; exit ;;
esac

paths=(
  Derby.Core/Z80/
  ':(exclude)Derby.Core/Z80/Z80Instruction.cs'
  ':(exclude)Derby.Core/Z80/Z80InstructionDisassembler.cs'
)

if [[ -n "$head" && -n "$before" ]] &&
   git diff --quiet --no-ext-diff --no-renames "${before}^{commit}" "${head}^{commit}" -- "${paths[@]}"; then
  echo false
else
  # Missing history must not silently skip compliance for a CPU change.
  echo true
fi
