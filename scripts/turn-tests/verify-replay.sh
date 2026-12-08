#!/usr/bin/env bash
# Determinism check: re-simulates a replay and compares sync hashes against the recorded ones.
# Usage: scripts/turn-tests/verify-replay.sh [ticks=1400] [replay=latest]
# Exit code: 0 = in sync, 1 = desync or crash, 2 = watchdog timeout.
set -uo pipefail

TICKS=${1:-1400}
REPLAYS="$HOME/Library/Application Support/OpenRA/Replays/ra"
REPLAY=${2:-$(ls -t "$REPLAYS"/*/*.orarep | head -1)}
TIMEOUT_SECS=${TIMEOUT_SECS:-300}

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
LOGS="$HOME/Library/Application Support/OpenRA/Logs"
export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH

echo "replay: $REPLAY"
START_MARKER=$(mktemp)
cd "$ROOT"
./launch-game.sh Game.Mod=ra Graphics.Mode=Windowed Sound.Mute=True \
	Launch.Replay="$REPLAY" Launch.ExitAfterTicks="$TICKS" > /dev/null 2>&1 &
PID=$!

SECS=0
while kill -0 "$PID" 2>/dev/null; do
	if [ "$SECS" -ge "$TIMEOUT_SECS" ]; then
		echo "TIMEOUT after ${TIMEOUT_SECS}s; killing game"
		pkill -P "$PID"; kill "$PID" 2>/dev/null
		exit 2
	fi
	sleep 1; SECS=$((SECS + 1))
done

echo "replay exited after ${SECS}s"
NEW_EXC=$(find "$LOGS" -name 'exception-*.log' -newer "$START_MARKER" | head -1)
NEW_SYNC=$(find "$LOGS" -name 'syncreport-*.log' -newer "$START_MARKER" | head -1)
rm -f "$START_MARKER"
[ -n "$NEW_EXC" ] && { echo "CRASH: $NEW_EXC"; head -12 "$NEW_EXC"; exit 1; }
if [ -n "$NEW_SYNC" ] || grep -q "\[desync\]" "$LOGS/debug.log"; then
	echo "DESYNC"; grep -h "\[desync\]" "$LOGS/debug.log"; exit 1
fi
grep -h "ExitAfterTicks" "$LOGS/debug.log" | tail -1
echo "IN SYNC"
