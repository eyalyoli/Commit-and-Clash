# Build, run, test, tooling

Run from repo root. This Mac: `dotnet` is not on PATH by default.

```sh
export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH   # dotnet 10.0.404 here
```

## 1. Makefile targets (verified on this repo, already built)

| Target | Does | Verified |
|--------|------|----------|
| `make` / `make all` | `dotnet build -c Release` (var `CONFIGURATION`, default Release) then `configure-system-libraries.sh` (only if `DEPENDENCIES=system`) and `fetch-geoip.sh`. Output to `bin/` | up-to-date build 0 warn/0 err |
| `make clean` | rm `./bin`, `./*/obj`, geoip zip | not run (would force rebuild) |
| `make check` | Debug clean+build with `-warnaserror`, then `utility.sh all --check-explicit-interfaces` and `--check-conditional-trait-interface-overrides`. Style/analyzer gate used by CI | not run |
| `make test` | `all`, then `--check-yaml` for ts-content, ts, d2k-content, d2k, cnc-content, cnc, ra-content, ra | exit 0, **1m30s** |
| `make tests` | Debug-build `OpenRA.Test`, then `dotnet test bin/OpenRA.Test.dll --test-adapter-path:.` (NUnit) | **35s**; 509 passed, 2 skipped (PngTest), 511 total |
| `make check-scripts` | `luac -p` on `mods/*/maps/**/*.lua` and `mods/*/scripts/*.lua` | needs `luac`; NOT installed here (`which luac` empty) |
| `make version VERSION=x` | rewrites `VERSION` and `{DEV_VERSION}` in `mods/*/mod.yaml` | not run (mutates files) |
| `make install*`, `install-man` | packaging/downstream install | not run |
| `make help` | prints usage | |

- CI order (`.github/workflows`): `make check`, `make tests`, `make check-scripts`, `make TREAT_WARNINGS_AS_ERRORS=true test`.
- Windows equivalents: `make.cmd`, `make.ps1`, `launch-game.cmd`, `utility.cmd`.
- Solution: `OpenRA.slnx`. Projects: `OpenRA.Game` (engine), `OpenRA.Mods.{Common,Cnc,D2k}`, `OpenRA.Launcher` (-> `bin/OpenRA.dll`), `OpenRA.Server` (-> `bin/OpenRA.Server.dll`), `OpenRA.Utility`, `OpenRA.Platforms.Default`, `OpenRA.Test`.
- Rebuild one project: `dotnet build OpenRA.Mods.Common -c Release -nologo` (or `make`).

## 2. launch-game.sh

```sh
./launch-game.sh Game.Mod=ra                       # no Game.Mod: zenity picker, else exits 1 with usage
./launch-game.sh Game.Mod=ra Graphics.Mode=Windowed
./launch-game.sh Game.Mod=ra Launch.Map=<map-uid-or-name>
```

- Script runs `dotnet bin/OpenRA.dll Engine.EngineDir=".." Engine.LaunchPath=... [Game.Mod=..] "$@"`. Any `Section.Field=value` arg overrides a setting (Settings.yaml unchanged unless saved by the game).
- Exit codes other than 0/1 -> crash dialog pointing to logs.

| Arg | Source | Meaning |
|-----|--------|---------|
| `Game.Mod=ra\|cnc\|d2k\|ts` | OpenRA.Game/Game.cs:371 | Mod id (also accepts a path) |
| `Engine.SupportDir=PATH` | Game.cs:350 | Override user support dir (logs, settings, maps, content) |
| `Engine.EngineDir=PATH` | Game.cs:346 | Set by the script to `..` |
| `Engine.ModSearchPaths=` | Game.cs:392 | Extra mod search dirs |
| `Launch.Map=` | Support/LaunchArguments.cs | Auto-start a map (skirmish) |
| `Launch.Connect=IP:PORT` | same | Join server on startup |
| `Launch.URI=openra://IP:PORT` | same | Same, URI form |
| `Launch.Replay=FILE` | same | Auto-play a replay |
| `Launch.Benchmark=PREFIX` | same | Dump cpu.csv/render.csv into Logs |
| `Graphics.Mode=Windowed\|Fullscreen\|PseudoFullscreen` | Settings.cs:240 | Default PseudoFullscreen |
| `Graphics.WindowedSize=W,H`, `Graphics.VSync=`, `Graphics.UIScale=`, `Graphics.CapFramerate=`, `Graphics.MaxFramerate=` | Settings.cs GraphicSettings | |
| `Debug.PerfText=True`, `Debug.PerfGraph=True` | Settings.cs:187 | FPS/tick overlay, profiling graph |
| `Debug.BotDebug=True`, `Debug.LuaDebug=True` | same | Bot / Lua debug messages in chat |
| `Debug.DisplayDeveloperSettings=True` | same | Show hidden dev settings in UI |
| `Debug.EnableSimulationPerfLogging=True`, `Debug.LongTickThresholdMs=` | same | `perf.log` for slow ticks |
| `Debug.SyncCheckUnsyncedCode=True`, `Debug.SyncCheckBotModuleCode=True` | same | Throw on desync-causing code |
| `Debug.CheckVersion=False`, `Debug.SendSystemInformation=False` | same | Disable network calls |
| `Player.Name=` | Settings.cs:309 | Nickname |
| `Server.ListenPort=`, `Server.Name=`, `Server.AdvertiseOnline=`, `Server.AdvertiseOnLocalNetwork=` | Settings.cs:92 | For games hosted from the client UI |

- No single doc lists all args; they are reflected from `Settings.cs` (`[Desc]` attributes) and `LaunchArguments.cs`. `./utility.sh all --settings-docs` generates a markdown reference of every setting.
- Do not launch the GUI in agent sessions; verify with build/tests/utility only.

## 3. launch-dedicated.sh (headless server, loops/restarts forever)

```sh
Mod=ra Name="Dev LAN" ListenPort=1234 AdvertiseOnline=False AdvertiseOnLocalNetwork=True ./launch-dedicated.sh
```

| Env var | Default | Maps to |
|---------|---------|---------|
| `Name` | `Dedicated Server` | `Server.Name` |
| `Mod` | `ra` | `Game.Mod` |
| `Map` | empty | `Server.Map` |
| `ListenPort` | `1234` | `Server.ListenPort` |
| `AdvertiseOnline` | `True` | master server list (set False for local dev) |
| `AdvertiseOnLocalNetwork` | `True` | LAN beacon |
| `Password` | empty | `Server.Password` |
| `RecordReplays` | `False` | `Server.RecordReplays` |
| `RequireAuthentication`, `ProfileIDBlacklist`, `ProfileIDWhitelist` | False/empty | OpenRA forum profile gating |
| `EnableSingleplayer`, `EnableSyncReports`, `EnableGeoIP`, `EnableLintChecks`, `ShareAnonymizedIPs` | F/F/T/T/T | same-named `Server.*` |
| `FloodLimitJoinCooldown` | `5000` | ms |
| `SupportDir` | empty (ignored if empty) | `Engine.SupportDir` |

- Runs `dotnet bin/OpenRA.Server.dll` (separate from the client). Stop with Ctrl-C (loop is `while true; ... || :`; may need to kill the shell).
- Dedicated server logs: `<SupportDir>/Logs/server.log`.

## 4. utility.sh

`./utility.sh <mod> --<command> [args]` runs `bin/OpenRA.Utility.dll` (`ENGINE_DIR=..`). No args lists mods: `all cnc d2k ra ts` plus `*-content`. `./utility.sh ra` lists commands.

| Command | Use | Verified |
|---------|-----|----------|
| `--check-yaml [MAPFILE]` | Lint mod (or one map) rules/weapons/sequences/chrome/fluent | `ra`: exit 0, 37s; one map: 2s |
| `--check-explicit-interfaces`, `--check-conditional-trait-interface-overrides` | Code lints (run via `make check` with mod `all`) | via make |
| `--check-missing-sprites` | Tilesets/sequences vs sprite files | |
| `--docs [VERSION]` | Trait docs as JSON (stdout) | |
| `--weapon-docs`, `--sprite-sequence-docs`, `--settings-docs` | Other doc dumps | |
| `--lua-docs` | Lua API markdown (stdout) | |
| `--emmy-lua-api`, `--zbstudio-lua-api` | IDE Lua API stubs | |
| `--resolved-rules ACTOR [MAP]`, `--resolved-weapons W [MAP]`, `--resolved-sequences IMG [MAP]` | Show merged MiniYAML (case-sensitive) | `--resolved-rules DOG` ok |
| `--update-mod SOURCE [--apply]`, `--update-map MAP SOURCE [--apply]` | Run update rules after trait/format changes (dry run unless `--apply`) | |
| `--map (refresh\|unpack\|repack) [REGEX]`, `--map-hash`, `--map-rules`, `--resize-map` | Map maintenance | |
| `--extract-yaml-strings`, `--extract-chrome-strings` | Find unlocalized strings | |
| `--replay-metadata FILE` | Print replay header | |
| `--man-page` | troff man page | |
| `--register-mod`, `--unregister-mod`, `--clear-invalid-mod-registrations` | In-game mod switcher metadata (`<SupportDir>/ModMetadata`) | |
| `--import-ra-map`, `--import-td-map`, `--import-ts-map`, `--png`, `--shp`, `--remap`, `--extract` | Legacy asset import/convert tools | |

## 5. OpenRA.Test (NUnit 4, net10.0)

- Sources: `OpenRA.Test/OpenRA.Game/*Test*.cs` (MiniYaml, FieldLoader, Order, Fluent, coords, ...), `OpenRA.Test/OpenRA.Mods.Common/*.cs`. Namespace `OpenRA.Test`.
- Build once, then run the dll (this is what CI/`make tests` does; `dotnet test` on the csproj also works but rebuilds):

```sh
dotnet build OpenRA.Test/OpenRA.Test.csproj -c Debug --nologo -p:TargetPlatform=osx-arm64   # see Makefile TARGETPLATFORM; make tests does this
dotnet test bin/OpenRA.Test.dll --test-adapter-path:.                                      # all: 511 tests, <1s run
dotnet test bin/OpenRA.Test.dll --test-adapter-path:. --filter "FullyQualifiedName~MiniYamlTest"   # verified: 40 passed, 0.9s
dotnet test bin/OpenRA.Test.dll --test-adapter-path:. --filter "Name=SomeTestMethod"
dotnet test bin/OpenRA.Test.dll --test-adapter-path:. --list-tests
```

- Filter forms: `FullyQualifiedName~Substring`, `Name=Exact`, `ClassName=OpenRA.Test.MiniYamlTest`.
- `make tests` rebuilds in Debug into `bin/`, replacing a Release build of the test dll.

## 6. Logs and support dir (macOS)

Support dir: `~/Library/Application Support/OpenRA/` (OpenRA.Game/Platform.cs:152). Override with `Engine.SupportDir=`. If `<repo>/Support/` exists it is used instead (repo has none).

| Path | Content |
|------|---------|
| `Logs/client.log`, `server.log`, `debug.log`, `graphics.log`, `sound.log`, `nat.log`, `geoip.log`, `perf.log`, `utility.log`, `install.log` | Verified present |
| `Logs/exception-<UTC time>.log` | Crash dumps (one exists from a prior run) |
| `settings.yaml` (lowercase; created on first game run, absent now) | Saved settings (Game.cs:332) |
| `Content/<mod>/...` | Installed original game assets (e.g. `Content/ra/v2/*.mix`) |
| `maps/<mod>/<version>/` | User maps |
| `Replays/<mod>/<version>/` | Replays (ReplayRecorder.cs:48) |
| `ModMetadata/` | Mod switcher entries (`ra-{DEV_VERSION}.yaml`) |

```sh
tail -f ~/Library/Application\ Support/OpenRA/Logs/client.log
ls -t ~/Library/Application\ Support/OpenRA/Logs/exception-*.log | head -1
```

- Other OS: Linux `${XDG_CONFIG_HOME:-~/.config}/openra`, Windows `%APPDATA%\OpenRA`.
- Logs are per support dir; the launcher's crash dialog prints the path.

## 7. Two local clients on one Mac (LAN test)

- Separate support dirs avoid log/settings clashes; share content via symlink so no re-install:

```sh
mkdir -p /tmp/ora2 && ln -s ~/Library/Application\ Support/OpenRA/Content /tmp/ora2/Content
# client A (host): uses default dir
./launch-game.sh Game.Mod=ra Graphics.Mode=Windowed Player.Name=A Server.AdvertiseOnline=False
# client B (join): own dir, own name, own window
./launch-game.sh Game.Mod=ra Graphics.Mode=Windowed Engine.SupportDir=/tmp/ora2 Player.Name=B Launch.Connect=127.0.0.1:1234
```

- Host from client A via UI (Multiplayer > Host, port = `Server.ListenPort`, default 1234). Client B joins with `Launch.Connect`.
- Alternative: dedicated server + two clients: `AdvertiseOnline=False ./launch-dedicated.sh`, then both clients `Launch.Connect=127.0.0.1:1234` (B with its own `Engine.SupportDir`).
- To host from both: give a different `Server.ListenPort=` per client.
- Not run here (GUI); `Engine.SupportDir` and `Launch.Connect` are verified in source only.
