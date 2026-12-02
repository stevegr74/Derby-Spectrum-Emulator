#!/usr/bin/env bash
set -euo pipefail

if [[ $# -eq 0 ]]; then
  set -- dotnet run --project Derby.Linux.Smoke -c Release
fi

audio_config=$(mktemp)
trap 'rm -f -- "$audio_config"' EXIT
printf '%s\n' 'pcm.default { type null }' > "$audio_config"

SDL_VIDEODRIVER=x11 SDL_AUDIODRIVER=alsa ALSA_CONFIG_PATH="$audio_config" \
  LIBGL_ALWAYS_SOFTWARE=1 xvfb-run -a "$@"
