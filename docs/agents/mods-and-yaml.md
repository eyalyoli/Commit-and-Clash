# Mods and YAML (mods/)

Paths relative to repo root. MiniYAML: tab-indented, `Key: value`, no real YAML.

## 1. What each dir is

| Dir | Role |
|-----|------|
| `mods/all` | Hidden mod (`Hidden: true`); only `mod.yaml`. Loads all 3 assemblies. Used by `./utility.sh all ...` (lint checks, man page) |
| `mods/common` | Shared by every mod, not a playable mod: `chrome/*.yaml` (generic layouts), `fluent/*.ftl`, `hotkeys/*.yaml`, `scripts/utils.lua`, `metrics.yaml`, fonts |
| `mods/common-content` | Content-installer UI shared by `*-content` mods: `content.yaml`, `chrome.yaml`, `cursors.yaml`, `notifications.yaml`, `fluent/` |
| `mods/ra` | Red Alert (assemblies Common + Cnc) |
| `mods/ra-content` | Hidden installer mod for RA assets: `mod.yaml` (sources, `TestFiles: ^SupportDir\|Content/ra/v2/...`), `installer/`, `fluent/` |
| `mods/cnc`, `mods/d2k`, `mods/ts` | Tiberian Dawn, Dune 2000, Tiberian Sun; same layout as `ra` |
| `mods/{cnc,d2k,ts}-content` | Matching content installers |

- Mod ids for `Game.Mod=`: `ra cnc d2k ts` (`./utility.sh` also accepts `all`, `*-content`).
- Mod code: `OpenRA.Mods.Common` (shared traits), `OpenRA.Mods.Cnc`, `OpenRA.Mods.D2k` (RA loads Common+Cnc; see `Assemblies:`).
- `ts` has no assembly of its own: `Assemblies:` = Common + Cnc (mods/ts/mod.yaml:119).
- Version placeholder `{DEV_VERSION}` in every `mod.yaml`; `make version` rewrites it.

## 2. Anatomy of mods/ra

| Path | Purpose |
|------|---------|
| `mod.yaml` | Manifest (section table below) |
| `rules/*.yaml` | Actor definitions (traits). Listed in `Rules:` |
| `weapons/*.yaml` | Weapon + warhead + projectile defs (`ballistics, explosions, missiles, other, smallcaliber, superweapons`) |
| `sequences/*.yaml` | Sprite sequences (art) |
| `tilesets/*.yaml` | snow, interior, temperat, desert |
| `chrome.yaml` | Image-slice defs (`ra\|uibits/chrome.png`), not layout |
| `chrome/*.yaml` | RA-specific UI layouts: `ingame-player, ingame-observer, ingame-debug, gamesave-loading` |
| `fluent/*.ftl` | Localization: `ra, chrome, hotkeys, rules, campaign, lua` |
| `audio/` | `voices.yaml notifications.yaml music.yaml` |
| `cursors.yaml hotkeys.yaml metrics.yaml missions.yaml` | Cursor defs, default hotkeys, UI metrics, campaign list |
| `scripts/campaign.lua` | Lua shared by campaign maps |
| `maps/` | System maps (see section 6) |

### mod.yaml sections (mods/ra/mod.yaml, line numbers current)

| Section | Line | Notes |
|---------|------|-------|
| `Metadata` | 1 | Title/Version/WindowTitle are fluent keys (`mod-title`) |
| `FileSystem` | 10 | `ContentInstallerFileSystem`; `ContentInstallerMod: ra-content` |
| `MapFolders` | 69 | `ra\|maps: System`, `~^SupportDir\|maps/ra/{DEV_VERSION}: User` |
| `Rules` | 73 | Load order of `rules/*.yaml`; later files can override/remove earlier |
| `Sequences`, `TileSets`, `Cursors`, `Chrome` | 91-109 | |
| `Assemblies` | 112 | `OpenRA.Mods.Common.dll, OpenRA.Mods.Cnc.dll` |
| `ChromeLayout` | 114 | Many `common\|chrome/*.yaml` plus `ra\|chrome/*.yaml` |
| `FluentMessages` | 171 | Order: common then ra. Unused messages linted (`AllowUnusedFluentMessagesInExternalPackages`) |
| `Weapons`, `Voices`, `Notifications`, `Music`, `Hotkeys` | 184-210 | |
| `LoadScreen` | 212 | `LogoStripeLoadScreen` |
| `ServerTraits` | 217 | `LobbyCommands, SkirmishLogic, PlayerPinger, MasterServerPinger` |
| `ChromeMetrics`, `Fonts`, `Missions` | 223-261 | |
| `SupportsMapsFrom` | 269 | `ra` (other mods list sources they accept maps from) |
| `GameSpeeds` | 286 | see section 5 |

## 3. Rules YAML idioms (mods/ra/rules)

| Idiom | Meaning | Example (verified) |
|-------|---------|--------------------|
| `^Name:` | Abstract template, never spawns | `^BaseWorld` (world.yaml:1), `^ExistsInWorld`, `^GainsExperience` (defaults.yaml) |
| `Inherits: ^X` | Copy all traits from template | `DOG: Inherits: ^Soldier` (infantry.yaml:2) |
| `Inherits@TAG: ^X` | Extra tagged inherits (multiple allowed) | `Inherits@AUTOTARGET: ^AutoTargetGroundAssaultMove` |
| `Trait@SUFFIX:` | Several instances of one trait | `Armament@PRIMARY`, `WithInfantryBody@PARACHUTE` |
| `-Trait:` | Remove inherited trait (suffix must match: `-Trait@SUFFIX`) | `-RepairsBridges:` in maps/allies-03a/rules.yaml; `-ConquestVictoryConditions:` in campaign-rules.yaml |
| `Trait:` redefinition | Overrides only listed fields, keeps others | `World: MapOptions:` overridden in campaign-rules.yaml |
| `Actor.Name:` | Variant actor sharing a base | `TRAN.Extraction: Inherits: TRAN` (map rules) |
| `Key: ~value` | Tilde prefix in prerequisites = hidden/sub prerequisite | `Prerequisites: ~kenn, ~techlevel.infonly` |

- Text shown to players is fluent keys (`Description: actor-dog.description`), defined in `mods/ra/fluent/rules.ftl`.
- Trait docs: `./utility.sh ra --docs > traits.json`; resolved result of merging: `./utility.sh ra --resolved-rules E1`.
- Per-file role: `world.yaml` (World, EditorWorld, lobby options), `player.yaml` (Player: build queues, lobby checkboxes, shroud), `defaults.yaml` (all `^` templates), `infantry/vehicles/structures/aircraft/ships/civilian/decoration/husks/fakes.yaml` (actors), `ai.yaml` (bots), `palettes.yaml`, `campaign-*.yaml` + `coop-missions-rules.yaml` (rule overlays loaded by mission maps), `map-generators.yaml`.

## 4. Lobby options in YAML (where defaults live)

| Option | File:line | Fields to change |
|--------|-----------|------------------|
| Game speed / tech level / short game dropdown+checkbox order | `rules/world.yaml:224` `World: MapOptions:` | `ShortGameCheckboxEnabled`, `TechLevel`, `GameSpeed` (defaults), `*Locked`, `*Visible`, `*DisplayOrder` (OpenRA.Mods.Common/Traits/World/MapOptions.cs) |
| Time limit dropdown + warnings | `rules/world.yaml:281` `TimeLimitManager:` | `TimeLimitDisplayOrder`, `TimeLimitWarnings` |
| Starting units (MCV only / light / heavy) | `rules/world.yaml` `StartingUnits@mcvonly` etc. | `Class`, `Factions`, `BaseActor`, `SupportActors` |
| Build radius checkboxes | `rules/world.yaml` `MapBuildRadius:` | |
| Crates | `rules/world.yaml:177` `CrateSpawner:` | |
| Developer mode, Fog (`Shroud`) checkboxes | `rules/player.yaml:120-124` | `CheckboxDisplayOrder`, `FogCheckboxDisplayOrder` |
| Kill bounties / redeployable MCV / reusable engineers | `rules/player.yaml:125-145` `LobbyPrerequisiteCheckbox@GLOBALBOUNTY` etc. | `Enabled`(default), `Locked`, `Visible`, `DisplayOrder`, `Prerequisites` |
| Campaign overrides (lock/hide options) | `rules/campaign-rules.yaml` | e.g. `FogCheckboxVisible: False` |

- Checkbox label/description keys (`checkbox-kill-bounties.label`) live in `mods/common/fluent/` or `mods/ra/fluent/rules.ftl`.
- Maps can override any default in their own `rules.yaml` (section 6).
- Lobby UI itself: `mods/common/chrome/lobby*.yaml`; server side: `ServerTraits` -> `LobbyCommands` in OpenRA.Mods.Common.

## 5. Game speeds

- Defined only in each `mod.yaml` under `GameSpeeds:` (`ra:286, cnc:255, d2k:252, ts:281`). Not in rules.
- RA: `DefaultSpeed: default`; speeds `slowest/slower/default/fast/faster/fastest` with `Timestep` (ms per tick: 80/50/40/35/30/20) and `OrderLatency` (2/3/3/4/4/6).
- `default` = Timestep 40 = 25 ticks/s. Name keys `options-game-speed.*`.
- Dropdown placement: `MapOptions.GameSpeedDropdownDisplayOrder` (world.yaml).

## 6. Maps (mods/ra/maps)

| Form | Example | Contents |
|------|---------|----------|
| Folder (unpacked, editable) | `maps/allies-01/` | `map.yaml`, `map.bin`, `map.png`, `rules.yaml`, `weapons.yaml`, `*.lua`, `map.ftl` |
| `.oramap` (zip) | `maps/crossfire.oramap` | same files packed; pack/unpack: `./utility.sh ra --map unpack\|repack REGEX` |

- `map.yaml`: `MapFormat: 12`, `RequiresMod`, `Title`, `Tileset`, `MapSize`, `Bounds`, `Visibility` (e.g. `MissionSelector`), `Categories`, `Players:`, `Actors:`, then `Rules:`/`Weapons:` file refs.
- Rule overlays: `Rules: ra|rules/campaign-rules.yaml, ..., rules.yaml` (allies-01 map.yaml:448); `Weapons: weapons.yaml`.
- Inline `World:` block in map.yaml can add traits: `LuaScript: Scripts: campaign.lua, utils.lua, allies01.lua` and `MissionData: Briefing/BackgroundVideo/...`.
- `map.bin` = binary terrain/resources (never hand-edit; use the editor). `map.ftl` = map strings (e.g. `briefing`).
- Lua: map scripts in the map dir; shared `mods/ra/scripts/campaign.lua`, `mods/common/scripts/utils.lua`. Syntax check: `make check-scripts` (needs `luac`, absent on this Mac, verified).
- Lua API docs: `./utility.sh ra --lua-docs`.
- Validate one map: `./utility.sh ra --check-yaml mods/ra/maps/allies-01`.

## 7. Verified commands

```sh
export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH
./utility.sh ra --check-yaml           # exit 0, ~37s wall (also tests all maps)
./utility.sh ra --resolved-rules DOG   # merged rules for one actor
./utility.sh ra --resolved-weapons ZSU-23
./utility.sh ra --check-yaml mods/ra/maps/allies-01   # one map, ~2s
./utility.sh ra --docs > /tmp/traits.json
```

## 8. Gotchas

- Tabs only; a space-indented line breaks MiniYAML.
- `-Trait` only removes what an earlier layer defined; order in `Rules:` matters.
- New fluent key must be listed in a file under `FluentMessages:` and used, else lint fails.
- New mod file must be added to the manifest section (`Rules:`, `Weapons:` ...) or it is ignored.
- Changing a trait field name requires an update rule: `./utility.sh ra --update-mod SOURCE` (see `OpenRA.Mods.Common/UpdateRules`).
