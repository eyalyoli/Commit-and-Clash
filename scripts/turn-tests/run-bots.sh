#!/usr/bin/env bash
# Unattended bot-vs-bot run: the local player spectates two bots, the game exits after N world ticks.
# Usage: scripts/turn-tests/run-bots.sh [ticks=1500] [map=ore-lord.oramap] [extra lobby commands, ';'-separated]
# Exit code: 0 = game exited cleanly, 1 = crash (exception log written), 2 = watchdog timeout.
set -uo pipefail

TICKS=${1:-1500}
MAP=${2:-ore-lord.oramap}
EXTRA=${3:-}
TIMEOUT_SECS=${TIMEOUT_SECS:-300}

ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
LOGS="$HOME/Library/Application Support/OpenRA/Logs"
export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH

# Setup Time off so turn-mode runs reach turns at once (the lobby default is 1 min); extra commands can set it again
COMMANDS="spectate;slot_bot Multi0 0 normal;slot_bot Multi1 0 normal;option setuptime 0"
[ -n "$EXTRA" ] && COMMANDS="$COMMANDS;$EXTRA"

START_MARKER=$(mktemp)
cd "$ROOT"
./launch-game.sh Game.Mod=ra Graphics.Mode=Windowed \
	Launch.Map="$MAP" Launch.Commands="$COMMANDS" Launch.ExitAfterTicks="$TICKS" &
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

echo "game exited after ${SECS}s"
NEW_EXC=$(find "$LOGS" -name 'exception-*.log' -newer "$START_MARKER" | head -1)
rm -f "$START_MARKER"
if [ -n "$NEW_EXC" ]; then
	echo "CRASH: $NEW_EXC"; head -12 "$NEW_EXC"
	exit 1
fi
grep -h -A8 "ExitAfterTicks" "$LOGS/debug.log" | tail -12; grep -h "\[turns\]" "$LOGS/debug.log" | tail -40
exit 0
