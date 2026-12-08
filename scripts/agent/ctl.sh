#!/usr/bin/env bash
# Agent control API client. Game must run with Launch.AgentPort (see launch.sh).
#   ctl.sh state [all]                 game state JSON (all=1: every actor, not just mine)
#   ctl.sh shot [me|<id>|x,y|none]     screenshot centered on my base (default), a unit, or a cell; prints PNG path
#   ctl.sh camera <me|id> | <x> <y>    move the camera
#   ctl.sh order '<json>'              raw order, e.g. '{"actor":123,"order":"Move","cell":[40,22]}'
#   ctl.sh move <id> <x> <y>           move a unit (order API)
#   ctl.sh deploy <id>                 DeployTransform (e.g. MCV)
#   ctl.sh build <item>                StartProduction on my queues (e.g. powr)
#   ctl.sh place <item> <x> <y>        PlaceBuilding at cell (finished item)
#   ctl.sh select <id> [id...]         replace selection
#   ctl.sh click <WIDGET_ID>           click a UI button, e.g. END_TURN
#   ctl.sh clickcell <x> <y> [right]   real mouse click on a map cell (centers the view)
#   ctl.sh clickxy <x> <y> [right]     real mouse click at UI coordinates
#   ctl.sh chat '/endturn'             run a chat command
#   ctl.sh quit                        stop the game
set -uo pipefail
PORT=${AGENT_PORT:-5555}
API="http://127.0.0.1:$PORT"
get() { curl -s -m 15 "$API$1"; echo; }
post() { curl -s -m 15 -X POST -d "$2" "$API$1"; echo; }

cmd=${1:-}; shift || true
case "$cmd" in
	state) [ "${1:-}" = all ] && get "/state?all=1" || get /state ;;
	shot)
		t=${1:-me}
		case "$t" in none) get /screenshot ;; *,*) get "/screenshot?cell=$t" ;; *) get "/screenshot?center=$t" ;; esac ;;
	camera) [ $# -ge 2 ] && post /camera "{\"cell\":[$1,$2]}" || post /camera "{\"center\":\"$1\"}" ;;
	order) post /order "$1" ;;
	move) post /order "{\"actor\":$1,\"order\":\"Move\",\"cell\":[$2,$3]}" ;;
	deploy) post /order "{\"actor\":$1,\"order\":\"DeployTransform\"}" ;;
	build) post /order "{\"actor\":\"player\",\"order\":\"StartProduction\",\"targetString\":\"$1\",\"extraData\":1}" ;;
	place)
		PA=$(curl -s -m 5 "$API/state" | python3 -c 'import json,sys; print(json.load(sys.stdin)["playerActor"])')
		post /order "{\"actor\":\"player\",\"order\":\"PlaceBuilding\",\"targetString\":\"$1\",\"cell\":[$2,$3],\"extraData\":$PA,\"extraLocation\":[0,0]}" ;;
	select) ids=$(IFS=,; echo "$*"); post /select "{\"actors\":[$ids]}" ;;
	click) post /click "{\"widget\":\"$1\"}" ;;
	clickcell) post /click "{\"cell\":[$1,$2],\"button\":\"${3:-left}\"}" ;;
	clickxy) post /click "{\"x\":$1,\"y\":$2,\"button\":\"${3:-left}\"}" ;;
	chat) post /chat "{\"text\":\"$1\"}" ;;
	quit)
		# Clean exit first (finalizes the replay); kill only if the API is down or the game hangs
		post /quit "{}" >/dev/null
		for _ in $(seq 1 10); do pgrep -f "bin/OpenRA.dll" >/dev/null || { echo stopped; exit 0; }; sleep 1; done
		pkill -f "bin/OpenRA.dll" && echo "killed (replay not finalized)" ;;
	*) sed -n '2,18p' "$0"; exit 1 ;;
esac
