# Plan: simultaneous turns (WeGo) — v1

**Status:** phases 0–2 done, phase 3 built and awaiting manual UI test (2026-12-08). End Turn is available as chat command `/endturn` until the UI lands. Interim: bot orders issued during Execution are held to the next Execution (phase 5 replaces this with a planning pass). **Base:** branch `turn-based` @ `playtest-20261026`, RA mod.

## Rules (decided)
| # | Rule |
|---|------|
| 1 | Turn = **Planning** (world paused, everyone issues orders) → **Execution** (N sec of normal RTS sim) → Planning … The game starts in Planning. |
| 2 | **Nothing a player orders takes effect until every required player has pressed End Turn.** All orders from the turn then apply together on the first Execution tick. |
| 3 | During Execution **no orders are accepted** from humans or bots. Units still auto-target and return fire. |
| 4 | **Bots follow the same rules.** They plan during Planning, their orders are held like everyone's, they auto-submit, and they can't act during Execution. |
| 5 | Lobby options (host decides): Turn-based on/off (default off) · Turn length 5/10/15/20/30s (default 10) · Planning time limit None/30/60/90/120s (default None). When the limit expires, everyone is auto-submitted. |
| 6 | Players who disconnect, are defeated or are spectating never block a turn. |
| 7 | **Setup Time** (host option, None/1/2/3/5 min, default 1 min): the game starts as normal real-time play for that long, then switches to turns. Every player is told the length at game start, sees a countdown, and gets warnings at 30s and 10s. |

## Why it fits the engine (verified)
| # | Fact | Where |
|---|------|-------|
| 1 | Pause is already a lockstep order, applied on the same net frame on every client | `World.cs:399`, `UnitOrders.cs:217` |
| 2 | While paused, net frames keep flowing, orders still arrive, and `World.Tick` is still called; only `WorldTick++` and actor/trait ticks stop | `World.cs:440`, `OrderManager.TryTick` |
| 3 | Every world order passes through `IValidateOrder` in lockstep, so it can hold (defer) orders deterministically | `TraitsInterfaces.cs:151`, `UnitOrders.ResolveOrder` |
| 4 | Disconnect hook runs in lockstep | `World.cs:549` → `INotifyPlayerDisconnected` |
| 5 | Lobby options are trait-declared (`ILobbyOptions`) | `docs/agents/network-and-lobby.md` |
| 6 | Bot logic is unsynced, runs only on the host, and acts **only** by issuing orders | `ModularBot.cs:64-104` |

## Components
| # | Piece | Where | What |
|---|-------|-------|------|
| 1 | Engine hooks | `OpenRA.Game/World.cs`, `Network/UnitOrders.cs` | (a) Public synced pause setter for TurnManager. (b) Ignore manual `PauseGame` while turn mode is on (hotkey, menu and `/pause` all use this order). (c) A "paused tick" interface called from `World.Tick` while paused, so the planning timer can count net frames deterministically. (d) Planning alert: `IPlatformWindow.RequestAttention` / `Renderer.RequestAttention` (window flash) and the `GameSettings.TurnAlert` setting (`Graphics/PlatformInterfaces.cs`, `Renderer.cs`, `Settings.cs`). |
| 2 | `TurnManager` world trait | `OpenRA.Mods.Common/Traits/World/TurnManager.cs` | Lobby options, phase + turn number, execution tick counter, planning deadline (in net frames), set of players still to submit |
| 3 | Order gate | `IValidateOrder` on TurnManager | Planning: store each unit order in a synced list and return false (held). Execution start: resolve the held orders in arrival order. Execution: return false (blocked). Special orders (chat, EndTurn, etc.) pass through. |
| 4 | `EndTurn` order + player trait | `OpenRA.Mods.Common/Traits/Player/TurnParticipant.cs` | Subject = the player actor. Resolving it marks the player as submitted; when none are left → Execution. |
| 5 | Bot turns | `ModularBot.cs` + `INotifyTurnPlanning` (host only) | Bots think during Execution as usual; their orders wait on the host and are sent, repeats dropped, with the bot's `EndTurn` when Planning starts |
| 6 | UI | `Widgets/Logic/Ingame/TurnStatusLogic.cs` + chrome YAML + `fluent/*.ftl` | End Turn button + hotkey, phase label, execution countdown, planning countdown (if limit set), "waiting for: …". Commands are disabled during Execution. |
| 7 | Planned-orders overlay | `OpenRA.Mods.Common/Traits/Render/` (modelled on `DrawLineToTarget.cs:46`) | During Planning, draws move/attack lines for the **local player's** held orders only. Other players' held orders are never rendered. Render-only (unsynced). |
| 8 | YAML wiring | `mods/ra/rules/world.yaml`, `player.yaml`, chrome | Register traits and lobby option labels |
| 9 | Edge-scroll stop (windowed play) | `IPlatformWindow.IsPointerOverWindow`, `Renderer.PointerOverWindow`, `GameSettings.ViewportEdgeScrollMargin` default 10 px (`OpenRA.Game`), `ViewportControllerWidget.cs` | Edge scrolling stops while the pointer is outside the game window, so moving to another app or screen no longer scrolls forever. The edge margin is 10 px (was 5) so it is easier to hit in a window |

## Phases (each = `make` + `make test` + manual LAN test with 2 clients on one Mac)
| # | Phase | Done when |
|---|-------|-----------|
| 0 | Test harness: `Launch.Commands` (lobby commands, `;`-separated, sent on auto-start) + `Launch.ExitAfterTicks` (quit after N world ticks). Scripts in `scripts/turn-tests/`: bot-vs-bot single process, and host+spectator two-process run to catch desyncs | ✅ `run-bots.sh` + `verify-replay.sh` (replay re-sim compares sync hashes) |
| 1 | Engine hooks (a, b) + TurnManager with fixed 10s turns and auto-resume | ✅ 10s execution / 3s auto-planning, 6 turns at exactly 250-tick steps; replay IN SYNC; turn mode off unchanged |
| 2 | Order gate (hold/block) + `EndTurn` + submit rules (disconnect/defeat) | ✅ Bot orders held → released at Execution start (46/46, 17/19 …); replay IN SYNC; a human who hasn't ended turn blocks Execution. `/endturn` path needs a manual test |
| 3 | UI + lobby options (on/off, turn length) + planned-orders overlay | 🔶 Built: status panel (`mods/ra/chrome/ingame-turns.yaml`, `TurnStatusLogic.cs`), turn length lobby dropdown (5s → 125-tick turns verified), own-orders overlay; replay IN SYNC. Needs a manual UI test |
| 4 | Planning time limit (engine hook c + lobby option) | ✅ "Planning Time" lobby dropdown (No limit/30/60/90/120s); countdown in the turn panel; at the deadline everyone left is auto-submitted and **the orders they planned so far still run**; replay IN SYNC |
| 4b | Setup Time (real-time opening) | ✅ "Setup Time" lobby dropdown; new `Setup` phase with no gate and no pause, bots play in real time; chat announcement at start, 30s/10s warnings, "Setup is over" at the switch; panel shows "SETUP - real-time play / Turns start in mm:ss". Tested at 1 min: deploy + build were instant, the bot built a base, turn 1 planning started at tick 1501; replay IN SYNC |
| 5 | Bot planning pass | ✅ Bots keep thinking during Execution, but `ModularBot` holds their orders on the host; at Planning start (frame end) it sends each distinct order once, then the bot's `EndTurn`. Bots are now required submitters (shown Ready/Planning in the panel); every order during Execution is blocked. Bot-vs-bot in turn mode develops like real time (9/16 vs 7/19 actors at tick 3000; before: one item spammed, e.g. 8× Power Plant). Replays IN SYNC |
| 6 | Polish: phase-change sounds, replay check | A replay of a turn game plays back correctly |

## Things to know
1. **Your own planned orders show as lines during Planning (component 7). Opponents' don't.** Every client holds every player's orders, since lockstep needs that, so hiding is a UI rule, not real secrecy. A modified client could reveal them. That's acceptable for LAN with friends.
2. Re-ordering the same unit during Planning: the later order wins, because orders apply in sequence and a non-queued order replaces earlier ones. Shift-queued orders stack as usual.
3. Orders from different players at the start of Execution apply in client order. In practice this only matters for things like two buildings placed on the same cell.
4. **Bots (phase 5):** a test run showed bot modules repeat an order until they see it take effect (13× deploy, 8× Power Plant per turn), because under turns that takes up to a whole turn. So bots think during Execution as usual, and repeated orders are dropped when their turn is sent. Bots decide on what they saw during the last Execution, which is no fresher than what humans see while planning.
5. **Later (not planned yet):** a general game-start countdown for every multiplayer game type, not only turn mode. First check what OpenRA already does at game start.
6. Out of scope for v1: game saves (OpenRA already limits saves to one human), campaign/Lua missions, TD/D2k/TS mods.
