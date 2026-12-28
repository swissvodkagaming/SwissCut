#!/bin/sh
set -eu
appdir="$(dirname "$(readlink -f "$0")")"
for tool in ffmpeg ffprobe; do
    command -v "$tool" >/dev/null || { echo "Install FFmpeg and ffprobe before using SwissCut." >&2; exit 1; }
done
exec /usr/bin/python3 -B "$appdir/studio.py" "$@"
