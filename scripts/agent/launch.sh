#!/usr/bin/env bash
# Launch a game as a player vs a bot with the agent control API on, and wait until the API answers.
# Usage: scripts/agent/launch.sh [map=ore-lord.oramap] [extra lobby cmds, ';'-separated]   (env: AGENT_PORT=5555)
# Stop: scripts/agent/ctl.sh quit
set -uo pipefail
MAP=${1:-ore-lord.oramap}
EXTRA=${2:-option turnbased True}
PORT=${AGENT_PORT:-5555}
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH

COMMANDS="slot_bot Multi1 0 normal"
[ -n "$EXTRA" ] && COMMANDS="$COMMANDS;$EXTRA"

cd "$ROOT"
nohup ./launch-game.sh Game.Mod=ra Graphics.Mode=Windowed Sound.Mute=True Launch.AgentPort="$PORT" \
	Launch.Map="$MAP" Launch.Commands="$COMMANDS" > "${TMPDIR:-/tmp}/openra-agent-game.log" 2>&1 &
echo "game pid $!"

for _ in $(seq 1 90); do
	if curl -s -m 2 "http://127.0.0.1:$PORT/state" | grep -q '"tick"'; then
		echo "API ready on :$PORT"; exit 0
	fi
	sleep 1
done
echo "API did not come up; see ${TMPDIR:-/tmp}/openra-agent-game.log"; exit 1
