<p align="center"><img src="packaging/artwork/ra_512x512.png" alt="Commit &amp; Clash logo" width="256"></p>

# Commit & Clash

**Turn-based Red Alert for the agentic coding era.** Plan your moves while your AI agent works, then watch them clash.

Commit & Clash is a fork of [OpenRA](https://github.com/OpenRA/OpenRA) that turns the classic real-time strategy game into **simultaneous turns** (often called "WeGo"). Every player plans at the same time, everyone presses **End Turn**, and then all orders play out together for a few seconds.

## Why we made it

We love Red Alert and the Command & Conquer games of that era. They are some of the best strategy games ever made.

Then came agentic coding. You give Claude a task and you wait: a minute here, five minutes there. Filling that gap with other work means constant context switching, and over a day it leaves you physically and mentally drained. Some people call it **AI fry** or **brain fry**. The usual fillers (social media, another task) make it worse.

We chose to fill the wait with something different: an old, nostalgic game that's fun and social but doesn't take much thinking. When we found OpenRA, a faithful open-source remake of these classics, we were thrilled. Real-time play doesn't mix with coding, though, because the game punishes you for looking away. So we made it turn-based: the game waits for you, you play a turn while your agent works, and you go back to your code when it's done.

## How a turn works

| # | Phase | What happens |
|---|-------|--------------|
| 1 | **Setup** (optional) | A few minutes of normal real-time play to build your base, with a countdown on screen |
| 2 | **Planning** | The game is paused. Give orders: move, attack, build, place. You see your own planned orders, and dimmed lines for units still carrying out your orders from earlier turns; your opponents' stay hidden |
| 3 | **End Turn** | When every player has ended their turn, all orders are applied at once |
| 4 | **Execution** | The game runs for a few seconds. Input is locked; watch your plan play out |

- **Host options in the lobby:** turn length (5–30 s), planning time limit (none to 2 min), Setup Time (none to 5 min, default 1 min).
- **When the planning time runs out**, anyone who hasn't ended their turn is ended automatically, and the orders they planned still run.
- **Disconnected, defeated and spectating players** never hold up a turn.
- **Units engage on their own:** ground units and ships that would start on Defend start on Attack Anything instead, like the AI's. Idle units go after enemies within 6 cells of where you last sent them, including buildings, then walk back there. Defenses, medics and mechanics stay on Defend. You can still change a unit's stance.
- **AI bots** play by the same rules.

Works for local games against the AI, LAN and online multiplayer.

## Play

Requirements: the [.NET 10 SDK](https://dotnet.microsoft.com/download) (macOS, Linux or Windows).

```sh
make                                              # build
./launch-game.sh Game.Mod=ra                      # run Commit & Clash
```

In the lobby, tick **Turn-Based** and set Turn Length, Planning Time and Setup Time. The original Red Alert game files are downloaded or installed by the game's content installer on first launch.

More detail: [INSTALL.md](INSTALL.md) and the design notes in [docs/plans/simultaneous-turns.md](docs/plans/simultaneous-turns.md).

## Built on OpenRA

Commit & Clash would not exist without [OpenRA](https://www.openra.net), the libre/free engine that recreates early Westwood classics. All credit for the engine, the mods and the remakes goes to the OpenRA developers and contributors. This fork adds the turn-based mode on top of OpenRA `playtest-20261026`.

- OpenRA website: [https://www.openra.net](https://www.openra.net)
- OpenRA repository: [https://github.com/OpenRA/OpenRA](https://github.com/OpenRA/OpenRA)

Command & Conquer and Red Alert are trademarks of Electronic Arts. EA has not endorsed and does not support this product.

## License

Copyright (c) OpenRA Developers and Contributors.
Commit & Clash changes are under the same license.

This is free software, made available to you under the terms of the GNU General Public License as published by the Free Software Foundation, either version 3 of the License, or (at your option) any later version. For more information, see [COPYING](COPYING).
