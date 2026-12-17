# Commit & Clash — turn-based OpenRA fork (agent entry point)

Public fork of OpenRA (C#/.NET 10, ~240k LOC) for a **simultaneous-turns (WeGo) LAN** mode.
Work branch: `turn-based`, cut from tag `playtest-20261026`. Upstream `bleed` HEAD (2026-10-15) crashed
on RA rules load (`v2rl: Chronoshiftable requires Mobile`), so don't rebase onto `bleed` blindly.
Remotes: `origin` = github.com/eyalyoli/Commit-and-Clash (our fork, public; push here), `upstream` = OpenRA/OpenRA (never push).

## Setup (every shell)
```sh
export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH DOTNET_CLI_TELEMETRY_OPTOUT=1
```
.NET 10 SDK lives in `~/.dotnet` (user-local install, not Homebrew).

## Commands
| # | Task | Command | Time |
|---|------|---------|------|
| 1 | Build (osx-arm64) | `make` | ~25s |
| 2 | Run RA, windowed | `./launch-game.sh Game.Mod=ra Graphics.Mode=Windowed` | — |
| 3 | Unit tests | `make tests` | ~35s |
| 4 | Full check (YAML lint + tests) | `make test` | ~90s |
| 5 | One test class | see `docs/agents/build-run-test.md` §5 | — |
| 6 | Two clients on one Mac | see `docs/agents/build-run-test.md` §7 | — |
| 7 | Unattended bot-vs-bot (spectating) | `scripts/turn-tests/run-bots.sh [ticks] [map] ["lobby cmds"]`, e.g. `... 1500 ore-lord.oramap "option turnbased True"` (Setup Time is off unless the commands set `setuptime`) | ~80s |
| 8 | Determinism check of the latest replay | `scripts/turn-tests/verify-replay.sh [ticks]` → `IN SYNC` / `DESYNC` | ~80s |

Logs: `~/Library/Application Support/OpenRA/Logs/` (`exception-*.log` on crash; turn phases log as `[turns]`, desyncs as `[desync]` in `debug.log`). Harness runs pop a game window for their duration; spectator view shows the whole map by design. RA game content is already installed.

## Driving the game yourself (agent control API)
Launch you-vs-bot with the API on, then send commands. Commands go through the same path as real UI input.
```sh
scripts/agent/launch.sh                       # ore-lord, turn mode on, API on 127.0.0.1:5555
scripts/agent/ctl.sh state                    # JSON: phase/turn, players, my actors (ids, cells), production
scripts/agent/ctl.sh shot [me|<id>|x,y]       # centered screenshot → PNG path (Read it to look)
scripts/agent/ctl.sh select <id>; scripts/agent/ctl.sh clickcell <x> <y> right   # real mouse order
scripts/agent/ctl.sh click END_TURN           # click a UI button by widget id
scripts/agent/ctl.sh quit
```
- Default mouse style: **left = select, right = command**.
- Automated sessions (agent or `ExitAfterTicks`) mute audio, disable edge-scroll and suppress planning alerts (sound and window flash) **in memory only**. Never pass settings such as `Sound.Mute=True` on the command line: CLI settings are saved to the user's `settings.yaml`.
- Screenshots are Retina (2× pixels); click coordinates are UI units (1024×768).

## Read the doc for the area you touch (don't scan the code)
| # | Doc | Covers |
|---|-----|--------|
| 1 | `docs/agents/engine-core.md` | Game loop, World/Actor tick, trait system (YAML→`*Info`), determinism rules, coords, widgets base |
| 2 | `docs/agents/network-and-lobby.md` | Lockstep OrderManager, server relay, order types, **pause path**, lobby options (how to add), LAN discovery, saves/replays |
| 3 | `docs/agents/mods-common.md` | Order→Activity flow, production/economy, AI bots, conditions, victory/timers, ingame UI ↔ chrome YAML |
| 4 | `docs/agents/mods-and-yaml.md` | `mods/*` layout, `mod.yaml` sections, rules YAML idioms (`^Abstract`, `Inherits`, `-Trait`, `@suffix`), game speeds, maps |
| 5 | `docs/agents/build-run-test.md` | Make targets, launch args, dedicated server, utility.sh, tests, support dir |
| 6 | `docs/plans/simultaneous-turns.md` | The turn-based design, phases, open decisions |

## Golden rules
1. **Determinism:** all gameplay state changes happen in synced code (trait `Tick`, `ResolveOrder`, frame-end tasks). Use `World.SharedRandom` and never wall-clock time. UI and local-only code runs via `Sync.RunUnsynced`. Breaking this desyncs LAN games. Details are in engine-core.md.
2. **Gameplay changes go in `OpenRA.Mods.Common` + YAML.** Touch `OpenRA.Game` only for the minimal hooks listed in the plan.
3. Order names are free strings, so a new order (e.g. `EndTurn`) needs no protocol change. Bump `ProtocolVersion.Orders` (`OpenRA.Game/Server/ProtocolVersion.cs`) only when the packet or order encoding changes. Every LAN player must run the same build.
4. Each new trait needs its YAML entry in `mods/ra/rules/*.yaml` (world or player), or it never runs.
5. After a change, run `make` and then `make test`. YAML lint catches missing trait requirements.
