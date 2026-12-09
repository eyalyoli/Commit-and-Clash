# OpenRA.Mods.Common (+ Cnc, D2k) agent index

All paths relative to repo root. Line numbers verified at time of writing; re-grep if drifted.

## Purpose

- `OpenRA.Mods.Common/` = the shared gameplay library: ~500 trait files, activities, orders, widgets, bots, Lua API, lint, update rules, utility commands. All 4 mods (ra, cnc, d2k, ts) load it via `Assemblies:` in `mods/*/mod.yaml` (e.g. `mods/ra/mod.yaml:112`).
- Engine contracts (Actor, Order, Activity, IIssueOrder, IResolveOrder, IBot, World) live in `OpenRA.Game/`, not here. Common-specific interfaces: `OpenRA.Mods.Common/TraitsInterfaces.cs`.
- Traits are YAML-driven: a `FooInfo : TraitInfo` class (fields = YAML keys, `[Desc]` = docs) plus `Foo` runtime class. Rules in `mods/<mod>/rules/*.yaml`.

## Folder map (`OpenRA.Mods.Common/`)

| # | folder | what lives there |
|---|--------|------------------|
| 1 | `Activities/` | Unit behaviours queued on an actor (Attack, Hunt, Enter, Transform, Sell, Resupply, FindAndDeliverResources, HarvestResource, MoveToDock, GenericDockSequence...) |
| 2 | `Activities/Move/` | `Move.cs`, `MoveAdjacentTo.cs`, `AttackMoveActivity.cs`, `Follow.cs`, `Drag.cs`, `MoveCooldownHelper.cs` |
| 3 | `Activities/Air/` | `Fly*`, `Land`, `TakeOff`, `ReturnToBase`, `FallToEarth` |
| 4 | `Traits/` (root, ~110 files) | Core unit/building traits: `Mobile.cs`, `Harvester.cs`, `DockHost.cs`, `DockClientManager.cs`, `Production.cs`, `CashTrickler.cs`, `AttackMove.cs`, `Transforms.cs`, `Sellable.cs`, `Cloak`, `Health`, `Armament` etc. |
| 5 | `Traits/Attack/` | `AttackBase.cs` (abstract), `AttackFollow`, `AttackFrontal`, `AttackOmni`, `AttackTurreted`, `AttackCharges`, `AttackGarrisoned` |
| 6 | `Traits/Air/` | `Aircraft.cs`, `AttackAircraft`, `AttackBomber`, `FallsToEarth` |
| 7 | `Traits/Buildings/` | `Building.cs`, `Refinery.cs`, `RallyPoint`, `Exit`, `Bridge*`, `LineBuild*`, `PrimaryBuilding`, `RepairableBuilding`, place-building previews, `TransformsInto*` |
| 8 | `Traits/Player/` | Player-actor traits: `PlayerResources`, `ProductionQueue` family, `MissionObjectives`, `ConquestVictoryConditions`, `StrategicVictoryConditions`, `ModularBot`, `DummyBot`, `PlaceBuilding`, `TechTree`, `DeveloperMode`, `PlayerStatistics` |
| 9 | `Traits/World/` | World-actor traits: `Locomotor`, `PathFinder`, `ResourceLayer`, `ActorMap`, `Selection`, `ControlGroups`, `TimeLimitManager`, `LuaScript`-adjacent (`SpawnMapActors`), `LoadWidgetAtGameStart`, `ValidateOrder`, map generators, overlays |
| 10 | `Traits/BotModules/` | AI modules (see AI section); `BotModuleLogic/` (BaseBuilderQueueManager, MinelayerBotModule, SupportPowerDecision), `Squads/` (Squad, StateMachine, States/GroundStates.cs) |
| 11 | `Traits/Conditions/` | `ConditionalTrait.cs`, `PausableConditionalTrait.cs`, `GrantCondition*.cs`, `ExternalCondition.cs`, `ToggleConditionOnOrder`, `SpreadsCondition` |
| 12 | `Traits/Multipliers/` | `SpeedMultiplier`, `DamageMultiplier`, `FirepowerMultiplier`, `ProductionCost/TimeMultiplier`, `Handicap*`, `RangeMultiplier`, `CashTricklerMultiplier`... (condition-gated stat modifiers) |
| 13 | `Traits/Render/` | ~83 files: `RenderSprites`, `WithSpriteBody`, `With*Animation/Overlay/Decoration`, `*Bar`, selection decorations |
| 14 | `Traits/Sound/` | `VoiceAnnouncement`, `AmbientSound`, `DeathSounds`, `ActorLostNotification`, `AnnounceOnKill/Seen`... |
| 15 | `Traits/SupportPowers/` | `SupportPower.cs`, `SupportPowerManager.cs`, `AirstrikePower`, `NukePower`, `ParatroopersPower`, `SpawnActorPower`... |
| 16 | `Traits/Crates/`, `Power/`, `Radar/`, `Palettes/`, `PaletteEffects/`, `Infantry/`, `Modifiers/` | Crates + crate actions; power grid (`Power.cs`, `Player/PowerManager`); radar; palette traits; misc |
| 17 | `Orders/` | `UnitOrderGenerator.cs` (default input mode), `OrderGenerator.cs` (base), `PlaceBuildingOrderGenerator`, `GuardOrderGenerator`, `RepairOrderGenerator`, `GlobalButtonOrderGenerator`, `UnitOrderTargeter.cs` (base for targeters), `DeployOrderTargeter`, `EnterAlliedActorTargeter` |
| 18 | `Pathfinder/` | A*: `PathSearch.cs`, `HierarchicalPathFinder.cs`, `Grid.cs`, `*PathGraph.cs`, `CellInfo*`. Entry trait: `Traits/World/PathFinder.cs` (`FindPathToTargetCell(s)`, `PathExistsForLocomotor`) |
| 19 | `Projectiles/` | `Bullet`, `Missile`, `InstantHit`, `LaserZap`, `Railgun`, `AreaBeam`, `GravityBomb`, `NukeLaunch` |
| 20 | `Warheads/` | `Warhead.cs` base, `DamageWarhead`, `SpreadDamageWarhead`, `CreateEffectWarhead`, `GrantExternalConditionWarhead`, `ChangeOwnerWarhead`, `CreateResourceWarhead`, `LeaveSmudgeWarhead`... |
| 21 | `Scripting/` | Lua API. `LuaScript.cs` (trait wrapper; `OpenRA.Game/Scripting/ScriptContext.cs` is the engine), `Global/*Global.cs` (Map, Actor, Player, Trigger, Media, Reinforcements, UserInterface, Utils, DateTime, Camera, Beacon, Radar, Lighting, Angle, Color, Coordinate), `Properties/*Properties.cs` (per-trait Lua methods on actors/players, e.g. `MobileProperties.cs`, `ProductionProperties.cs`, `MissionObjectiveProperties.cs`, `HarvesterProperties.cs`), `ScriptTriggers.cs` (trigger types `OnIdle`, `OnDamaged`, `OnKilled`, `OnProduction`...) |
| 22 | `Widgets/` | ~60 widget classes (`ButtonWidget`, `ProductionPaletteWidget`, `RadarWidget`, `SupportPowersWidget`, `WorldInteractionControllerWidget`, `ViewportControllerWidget`, `Observer*IconsWidget`, `MenuButtonWidget`, `LogicTickerWidget`...) |
| 23 | `Widgets/Logic/` | `ChromeLogic` subclasses bound from chrome YAML via `Logic:`: top-level menus (`MainMenuLogic`, `ServerListLogic`, `MapChooserLogic`, `ReplayBrowserLogic`, `MusicPlayerLogic`...) |
| 24 | `Widgets/Logic/Ingame/` | In-game chrome logic (54 files; see Ingame UI section). `Hotkeys/` = global/world hotkey handlers |
| 25 | `Widgets/Logic/Lobby/`, `Settings/`, `Editor/`, `Installation/` | Lobby, settings panels, map editor UI, content installer UI |
| 26 | `Lint/` | `CheckXxx : ILintPass` classes run by `OpenRA.Utility <mod> --check-yaml` (`UtilityCommands/CheckYaml.cs:23`): `CheckConditions`, `CheckTraitPrerequisites`, `CheckUnknownTraitFields`, `CheckChromeLogic`, `CheckSyncAnnotations`, `CheckSequences`, `CheckPalettes`, `CheckLuaScript`... |
| 27 | `UpdateRules/` | YAML migration framework: `UpdateRule.cs`, `UpdatePath.cs` (ordered list of rule sets), `Rules/<date>/*.cs`. Run by `UtilityCommands/UpdateModCommand.cs` / `UpdateMapCommand.cs` |
| 28 | `UtilityCommands/` | `OpenRA.Utility` subcommands: `OutputResolvedRulesCommand`, `CheckYaml.cs`, `ExtractFilesCommand`, `ExtractMapRules`, `ReplayMetadataCommand`, `CreateManPage`, `Documentation/` (trait/Lua docs generators) |
| 29 | `ServerTraits/` | Server-side traits (`LobbyCommands`, `MasterServerPinger`...); covered in another index |
| 30 | `Commands/`, `Effects/`, `EditorBrushes/`, `FileFormats/`, `FileSystem/`, `Graphics/`, `HitShapes/`, `Installer/`, `LoadScreens/`, `MapGenerator/`, `AudioLoaders/`, `SpriteLoaders/`, `Terrain/` | Chat commands (`DevCommands`, `HelpCommand`), world effects, editor brushes, file/sprite/audio loaders, graphics helpers (sequences), hit shapes, installer actions, load screens, procedural map generation |

## Order -> Activity flow (move / attack)

1. Input: `Widgets/WorldInteractionControllerWidget.cs:185` `ApplyOrders` calls `world.OrderGenerator.Order(...)` (`:192`), then `world.IssueOrder(o)` (`:209`).
2. Default generator `Orders/UnitOrderGenerator.cs:21`. `OrderInner` (`:66`) maps each selected actor through `OrderForUnit` -> `IIssueOrder.IssueOrder(actor, targeter, target, queued)` (`:83`; `queued` = Shift held). Targeters come from `IIssueOrder.Orders` (`:182`).
3. `Mobile`: `IIssueOrder.Orders` yields `MoveOrderTargeter` (`Traits/Mobile.cs:919`); `IssueOrder` returns `new Order("Move", self, target, queued)` (`:929`).
4. `AttackBase`: `IIssueOrder.Orders` yields `AttackOrderTargeter` (`Traits/Attack/AttackBase.cs:176`; class `:419`); `IssueOrder` returns `new Order(order.OrderID, ...)` (`:190`). Order ids are `attackOrderName` / `forceAttackOrderName` fields.
5. `World.IssueOrder` (`OpenRA.Game/World.cs:151`) -> `OrderManager.IssueOrder` (`OpenRA.Game/Network/OrderManager.cs:132`) -> network/lockstep -> `OrderManager.ProcessOrders` (`:234`) -> `UnitOrders.ProcessOrder` (`OpenRA.Game/Network/UnitOrders.cs:48`).
6. Default branch resolves each subject (grouped orders fan out, `UnitOrders.cs:405-410`); `ResolveOrder` (`:417`) checks `world.OrderValidators` (`Traits/World/ValidateOrder.cs`) then `Actor.ResolveOrder` (`OpenRA.Game/Actor.cs:446`) which calls every `IResolveOrder` trait on the actor.
7. `Mobile.IResolveOrder.ResolveOrder` (`Traits/Mobile.cs:937`): for `"Move"` -> `self.QueueActivity(order.Queued, WrapMove(new Move(self, cell, WDist.FromCells(8), ...)))` (`:951`). `"Stop"` -> `self.CancelActivity()`; `"Scatter"` -> `Nudge`.
8. `AttackBase.IResolveOrder.ResolveOrder` (`AttackBase.cs:198`) -> `AttackTarget(...)` (`:387`) -> abstract `GetAttackActivity` (`:230`; impls `AttackFollow.cs:162` -> `AttackActivity`, `AttackFrontal.cs:42`, `AttackOmni.cs:29`) -> `self.QueueActivity(queued, activity)` (`:396`) -> `OnResolveAttackOrder` hook.
9. Activity runtime: `Actor.QueueActivity(bool queued, Activity)` (`OpenRA.Game/Actor.cs:351`); `Actor.Tick` runs `ActivityUtils.RunActivity` (`:272`). Base class `OpenRA.Game/Activities/Activity.cs:49` (`Tick` `:166`, `QueueChild` `:220`, `Cancel` `:198`).
10. `Activities/Move/Move.cs:22` ctors at `:57/:76/:103` (path via `PathFinder` trait; moves are `MoveFirstHalf`/`MoveSecondHalf` parts `:547/:634`). `AttackFollow.AttackActivity` (`AttackFollow.cs:231`, `Tick` `:290`) queues `move.MoveWithinRange(...)` (`:427`) when out of range.
11. Other order handlers follow the same pattern: `AttackMove` (`Traits/AttackMove.cs:56`, orders `"AttackMove"`/`"AssaultMove"` -> `AttackMoveActivity`), `Harvester` (`"Harvest"`), `DockClientManager` (`"Dock"`/`"ForceDock"`), `PlaceBuilding` (`"PlaceBuilding"`), `ProductionQueue` (`"StartProduction"`...), `MissionObjectives` (surrender).
- Rule: gameplay state changes happen only inside `ResolveOrder`/`Tick` (deterministic lockstep). UI/bots must go through `Order`.

## Production & economy

| # | thing | file:line | note |
|---|-------|-----------|------|
| 1 | `ProductionQueue` (player-actor trait, base) | `Traits/Player/ProductionQueue.cs:136` | `BuildableItems()` `:308`, `CanQueue` `:404`, `ResolveOrder` `:447` (cases `StartProduction`, `PauseProduction`, `CancelProduction` `:455/:531/:535`), `BeginProduction` `:621`, `EndProduction` `:613`, virtual `BuildUnit` `:682`; `ProductionItem` `:718` ticks cost via `PlayerResources` |
| 2 | `ClassicProductionQueue` | `Traits/Player/ClassicProductionQueue.cs:38` | per-building queue; `BuildUnit` `:98` finds `Production` traits whose `Produces` contains queue `Type`, calls `Produce` (`:127`) |
| 3 | Variants | `ClassicParallelProductionQueue.cs:42`, `ParallelProductionQueue.cs:21`, `BulkProductionQueue.cs:51` | |
| 4 | `Production` (building-side spawner) | `Traits/Production.cs:33` | `Produce` `:118` picks `Exit`, spawns actor; subclasses `ProductionFromMapEdge`, `ProductionParadrop`, `ProductionBulkAirDrop`; `RallyPointInit` `:151` |
| 5 | Order helpers | `OpenRA.Game/Network/Order.cs:314,319` | `Order.StartProduction`, `Order.PauseProduction`, `Order.CancelProduction` |
| 6 | Building placement | `Traits/Player/PlaceBuilding.cs:49` (resolves `PlaceBuilding`), `Orders/PlaceBuildingOrderGenerator.cs` (cursor/preview mode) | |
| 7 | `PlayerResources` (cash + resources) | `Traits/Player/PlayerResources.cs:81` | `Cash` `:101`, `Resources` `:104`, `ResourceCapacity` `:107`, `GiveResources` `:134`, `TakeResources` `:159`, `GiveCash` `:168`, `TakeCash` `:220`, `ChangeCash` `:114` |
| 8 | `Harvester` (dock client) | `Traits/Harvester.cs:91` | orders `"Harvest"` `:244/:258`; queues `FindAndDeliverResources` (`Activities/FindAndDeliverResources.cs:21`) -> `HarvestResource` + `MoveToDock` (`Activities/MoveToDock.cs:21`) |
| 9 | Docking | `Traits/DockHost.cs:51` (host, `Type: Unload` in `mods/ra/rules/structures.yaml:1297`), `Traits/DockClientManager.cs:60` (client, `"Dock"` order `:200`), `Activities/GenericDockSequence.cs:23` | |
| 10 | `Refinery` | `Traits/Buildings/Refinery.cs:21` | `IAcceptResources.AcceptResources` `:55` -> `PlayerResources.GiveResources` `:74`; requires an `IDockHost` |
| 11 | `StoresPlayerResources` | `Traits/StoresPlayerResources.cs:26` | silo capacity (adds to `ResourceCapacity`) |
| 12 | `CashTrickler` | `Traits/CashTrickler.cs:48` | `Tick` `:77` every `Interval`; `ModifyCash` `:92`; scaled by `ICashTricklerModifier` (`Multipliers/CashTricklerMultiplier.cs`) |
| 13 | `DeliversCash` / `AcceptsDeliveredCash` | `Traits/DeliversCash.cs:49`, `Traits/AcceptsDeliveredCash.cs:33` | cash-delivery unit (spy-style) |
| 14 | Resource layer | `Traits/World/ResourceLayer.cs`, `ResourceRenderer.cs` | resource cells; harvesters search via `ResourceClaimLayer` |

## AI bots

- Bot = `ModularBot` on the Player actor (`Traits/Player/ModularBot.cs:43` class, `:22` info). Declared in `mods/ra/rules/ai.yaml:1-12` (`ModularBot@RushAI`, `Type: rush`...), with modules attached to the same Player actor.
- Activation: `OpenRA.Game/Player.cs:219-223` finds `IBot` whose `Info.Type == BotType` and calls `Activate` (`ModularBot.cs:66`; skipped in replays).
- **How bots issue orders: `bot.QueueOrder(Order)`** (`IBot.QueueOrder`, `OpenRA.Game/Traits/TraitsInterfaces.cs:414-420`; impl `ModularBot.cs:81` enqueues). `ModularBot.Tick` (`:86`) runs all `IBotTick.BotTick(bot)` modules inside `Sync.RunUnsynced`, then drains `ceil(pending / MinOrderQuotientPerTick)` (default 5) via `world.IssueOrder` (`:103`). So bot orders take the same path as player orders (steps 5-8 above) and are recorded in replays.
- Bot module interfaces (`OpenRA.Mods.Common/TraitsInterfaces.cs`): `IBotEnabled` `:606`, `IBotTick` `:609`, `IBotRespondToAttack` `:612`, `IBotPositionsUpdated` `:615`, `IBotNotifyIdleBaseUnits` `:622`, `IBotRequestUnitProduction` `:628`, `IBotRequestPauseUnitProduction` `:635`, `IBotBaseExpansion`, `IBotSuggestRefineryProduction`.
- Modules (`Traits/BotModules/`): `BaseBuilderBotModule` (+`BotModuleLogic/BaseBuilderQueueManager.cs`: `Order.StartProduction` `:170`, place building order `:229`), `UnitBuilderBotModule` (`BotTick` `:87`), `SquadManagerBotModule` (+`Squads/States/GroundStates.cs:109` queues grouped `"AttackMove"` with `groupedActors:`), `HarvesterBotModule` (`BotTick` `:144`; `"Harvest"` `:298`, `"Dock"` `:462`), `McvManagerBotModule`, `McvExpansionManagerBotModule`, `CaptureManagerBotModule`, `SupportPowerBotModule`, `BuildingRepairBotModule` (`"RepairBuilding"`), `PowerDownBotManager`, `ResourceMapBotModule`, `MinelayerBotModule`.
- **Add a bot module:** (1) new `Traits/BotModules/FooBotModule.cs` with `FooBotModuleInfo : ConditionalTraitInfo` + `FooBotModule : ConditionalTrait<FooBotModuleInfo>, IBotTick`; implement `void IBotTick.BotTick(IBot bot)` and call `bot.QueueOrder(new Order("Move", actor, Target.FromCell(world, cell), false))`; template: `BuildingRepairBotModule.cs` (smallest). (2) Add `FooBotModule@name:` under `Player:` in `mods/*/rules/ai.yaml`; gate per-bot with `RequiresCondition: enable-xxx-ai` (conditions granted by `GrantConditionOnBotOwner`, `Traits/Conditions/GrantConditionOnBotOwner.cs`). (3) Order strings must match an existing `IResolveOrder` handler.
- Bots must not mutate world state in `BotTick`; read-only queries + `QueueOrder` only (comment in `ModularBot.Activate`; `DummyBot.cs` is the no-op bot).

## Conditions

| # | thing | file:line | note |
|---|-------|-----------|------|
| 1 | Actor condition store | `OpenRA.Game/Actor.cs:583` `GrantCondition(string)` -> int token; `:599` `RevokeCondition(token)`; `:610` `TokenValid` | counts per name; triggers observers |
| 2 | `ConditionalTraitInfo` / `ConditionalTrait<T>` | `Traits/Conditions/ConditionalTrait.cs:19,41` | YAML `RequiresCondition:` (boolean expr, `:23`); `IsTraitDisabled` `:52`; hooks `TraitEnabled`/`TraitDisabled` `:89-90`; re-eval in `RequiredConditionsChanged` `:71` |
| 3 | `PausableConditionalTrait<T>` | `Traits/Conditions/PausableConditionalTrait.cs:39` | adds `PauseOnCondition:` `:23`, `IsTraitPaused` `:41`, hooks `TraitPaused/TraitResumed` |
| 4 | `GrantCondition` (static) | `Traits/Conditions/GrantCondition.cs:30` | grants `Condition` while enabled |
| 5 | `GrantConditionOn*` | same dir (Deploy, Health, Movement, Attack, Prerequisite, Faction, DamageState, Terrain, Layer, PowerState, Production, Dock...) | `[GrantedConditionReference]` marks granted names for lint |
| 6 | `ExternalCondition` | `Traits/Conditions/ExternalCondition.cs:41` | accepts conditions granted by other actors/warheads (`TryGrantCondition`/`TryRevokeCondition` `:152`); used by `Warheads/GrantExternalConditionWarhead.cs`, `Traits/SupportPowers/GrantExternalConditionPower.cs` |
| 7 | Multipliers | `Traits/Multipliers/*.cs` (e.g. `SpeedMultiplier.cs:24` implements `ISpeedModifier`) | `ConditionalTraitInfo`; many instances stack |
| 8 | Lint | `Lint/CheckConditions.cs` | unknown / ungranted condition names fail `--check-yaml` |
- To make a trait condition-aware: derive `ConditionalTraitInfo`/`PausableConditionalTraitInfo`, and check `IsTraitDisabled` / `IsTraitPaused` in every public behaviour (see `Mobile.cs:919` `if (!IsTraitDisabled)`).

## Victory / timers

| # | thing | file:line | note |
|---|-------|-----------|------|
| 1 | `MissionObjectives` | `Traits/Player/MissionObjectives.cs:75` (info `:39`) | `Add` `:115`, `MarkCompleted` `:127`, `MarkFailed` `:146`, `ForceDefeat` `:251`, `ObjectiveAdded` event `:258`, `ResolveOrder` `:260` (surrender); calls `INotifyWinStateChanged` (`TraitsInterfaces.cs:584`) and `CheckIfGameIsOver`; `GameOverDelay` `:52`; `ObjectivesPanel` `:271` |
| 2 | `ConquestVictoryConditions` | `Traits/Player/ConquestVictoryConditions.cs:34` | `Tick` `:55`: fail own objective when `HasNoRequiredUnits`; complete when all non-allied players Lost; `NotifyTimerExpired` `:79` ranks teams by `PlayerStatistics.Experience` |
| 3 | `StrategicVictoryConditions` | `Traits/Player/StrategicVictoryConditions.cs` | hold strategic points; UI `Widgets/StrategicProgressWidget.cs` |
| 4 | `TimeLimitManager` | `Traits/World/TimeLimitManager.cs:106` (info `:26`) | lobby option `timelimit` (`:99`); `TimeLimit` minutes x60xticks `:131`; `Tick` `:148` computes `ticksRemaining`, calls `INotifyTimeLimit.NotifyTimerExpired` (`TraitsInterfaces.cs:780`) on world + players `:158-162` |
| 5 | Game speed | `OpenRA.Game/GameSpeed.cs:17,30`; `mods/ra/mod.yaml:286` `GameSpeeds:` (`Timestep` ms/tick, `OrderLatency`) | `World.Timestep` (`OpenRA.Game/World.cs`); speed selected in lobby (lobby option), replay speed via `World.ReplayTimestep` |
| 6 | Pause | `World.SetPauseState` `OpenRA.Game/World.cs:399` (issues `PauseGame` order; `Paused` `:388`, `PredictedPaused` `:389`) | UI: `Widgets/Logic/Ingame/Hotkeys/PauseHotkeyLogic.cs:36`; menu panels pause single-human games in `MenuButtonsChromeLogic.OpenMenuPanel` (`:84-110`, `button.Pause`) |
| 7 | Game timer widget | `Widgets/Logic/Ingame/GameTimerLogic.cs:20` | labels `GAME_TIMER`, `GAME_TIMER_STATUS`; shows `timeLimit - WorldTick` countdown (`:60`), blinking "paused", replay speed % (`:71-77`); formatted by `WidgetUtils.FormatTime` |
| 8 | Lua | `Scripting/Properties/MissionObjectiveProperties.cs`, `Scripting/Global/DateTimeGlobal.cs` (uses `TimeLimitManager`) | |

## Ingame UI wiring (C# logic <-> chrome YAML)

- Chrome YAML lists in `mods/<mod>/mod.yaml` `ChromeLayout:` (`mods/ra/mod.yaml:114-132`): shared `mods/common/chrome/ingame*.yaml` + per-mod `ingame-player.yaml`, `ingame-observer.yaml`, `ingame-debug.yaml`.
- Binding: widget YAML `Logic: ClassName[, Other]` + indented args -> `ChromeLogic` subclass (`OpenRA.Game/Widgets/Widget.cs:196`) with `[ObjectCreator.UseCtor]` ctor `(Widget widget, World world, ...)`. Args readable as `logicArgs`/`[Fluent]` consts. `Lint/CheckChromeLogic.cs` validates names; `CheckChromeHotkeys.cs` validates hotkey args.
- Entry: world actor trait `Traits/World/LoadWidgetAtGameStart.cs:26` (`IngameRoot = "INGAME_ROOT"`) opens `INGAME_ROOT` from `mods/common/chrome/ingame.yaml:1`, whose `Logic: LoadIngamePlayerOrObserverUILogic` (`Widgets/Logic/Ingame/LoadIngamePlayerOrObserverUILogic.cs:19`) loads `PLAYER_WIDGETS` (player) or `OBSERVER_WIDGETS` (no `LocalPlayer`) into `WORLD_ROOT/PLAYER_ROOT`, plus `DEBUG_WIDGETS`, `TRANSIENTS_PANEL`. After win/loss it swaps player->observer widgets after `GameOverDelay`; on `world.GameOver` closes menus and auto-clicks `OPTIONS_BUTTON`.
- Root containers (`mods/common/chrome/ingame.yaml`): `GLOBAL_KEYHANDLER` (music, screenshot, mute, quicksave hotkey logics), `WORLD_KEYHANDLER` (cycle bases/harvesters, jump, zoom, `PauseHotkeyLogic`, select-all), `WORLD_ROOT` (+`LoadIngamePerfLogic`), `PLAYER_ROOT`, `PERF_ROOT`, `MENU_ROOT` (`:66`), `TOOLTIP_CONTAINER`, `WorldInteractionController@INTERACTION_CONTROLLER` (`:41`).

| # | C# logic (`Widgets/Logic/Ingame/`) | YAML | role |
|---|---|---|---|
| 1 | `LoadIngamePlayerOrObserverUILogic.cs` | `mods/common/chrome/ingame.yaml:2` | picks player vs observer UI |
| 2 | `MenuButtonsChromeLogic.cs:18` | `mods/ra/chrome/ingame-player.yaml:319`, `ingame-observer.yaml:51` | `OPTIONS_BUTTON` -> `OpenMenuPanel` (`:84`) loads `MenuButtonWidget.MenuContainer` into `MENU_ROOT`; `DEBUG_BUTTON`; blinks on new objective |
| 3 | `IngameMenuLogic.cs:23` | `mods/common/chrome/ingame-menu.yaml:4` (`Buttons:` list `:5`) | pause-menu: builds buttons from ids (`RESUME`, `LOAD_GAME`, `SAVE_GAME`, `SETTINGS`, `MUSIC`, `SURRENDER`, `RESTART`, `ABORT_MISSION`, `SAVE_MAP`, `PLAY_MAP`, `EXIT_EDITOR`, `BACK_TO_EDITOR`); ctor `:161`, dictionary `:171-182`; loads `GAME_INFO_PANEL` into `PANEL_ROOT` `:225` |
| 4 | `GameInfoLogic`, `GameInfoBriefingLogic`, `GameInfoObjectivesLogic`, `GameInfoStatsLogic`, `DebugMenuLogic`/`DebugLogic` | `ingame-info*.yaml` | tabs of the info panel (`IngameInfoPanel` enum) |
| 5 | `IngameChatLogic.cs:24` (+`LoadIngameChatLogic.cs:16` loads `CHAT_PANEL`) | `ingame-chat.yaml`; `Logic: LoadIngameChatLogic` at `ingame-player.yaml:2` | chat entry; sends `Order.Chat(text, teamNumber)` via `orderManager.IssueOrder` (`:157`); `isMenuChat` arg |
| 6 | `IngameTransientNotificationsLogic` | `ingame-transients.yaml` | `TRANSIENTS_PANEL` |
| 7 | `GameTimerLogic.cs:20` | `ingame-player.yaml:617`, `ingame-observer.yaml:35` | timer |
| 8 | `IngameCashCounterLogic`, `IngamePowerCounterLogic`, `IngamePowerBarLogic`, `IngameSiloBarLogic`, `IngameRadarDisplayLogic` | `ingame-player.yaml:625,640,400` | resource HUD |
| 9 | `ClassicProductionLogic.cs`, `ProductionTabsLogic`, `ProductionTooltipLogic` | `ingame-player.yaml:426` | sidebar production palette (`ProductionPaletteWidget`, `ProductionTabsWidget`) |
| 10 | `SupportPowerBinLogic`, `CommandBarLogic`, `StanceSelectorLogic`, `OrderButtonsChromeLogic` | `ingame-player.yaml:16,52,207` | support powers, command bar (stop/guard/scatter...), stance, sell/repair/beacon buttons |
| 11 | Observer: `ObserverShroudSelectorLogic`, `ObserverStatsLogic`, `ReplayControlBarLogic` | `ingame-observer.yaml:93,223,131` | replay play/pause/speed (`ReplayControlBarLogic.cs:52-97` sets `world.ReplayTimestep`) |
| 12 | `LoadIngameHierarchicalPathFinderOverlayLogic`, `LoadIngamePerfLogic`, `ScriptErrorLogic`, `GameSaveLoadingLogic`, `LoadMapEditorLogic` | `ingame-debug-hpf.yaml`, `ingame-perf.yaml`, `ingame-infoscripterror.yaml` | debug/perf/errors/loading |

- To add an ingame widget: write `FooLogic : ChromeLogic` in `Widgets/Logic/Ingame/`, add `Logic: FooLogic` in each mod's `ingame-player.yaml` (and observer if needed), add strings to `mods/*/fluent/*.ftl`; run `OpenRA.Utility <mod> --check-yaml`.

## Cnc / D2k extras

- `OpenRA.Mods.Cnc/` (loaded by ra, cnc, d2k, ts): legacy Westwood formats (`FileSystem/MixFile, BigFile, MegFile, Pak`; `SpriteLoaders/ShpTD, TmpRA/TD/TS, ShpD2`; `AudioLoaders/Aud, Voc`; `VideoLoaders/Vqa, Wsa`; `FileFormats/` LZO/LCW/Blowfish/VXL/HVA); voxel rendering (`Graphics/Voxel*`, `Traits/Render/WithVoxel*`, `Traits/World/ModelRenderer.cs`); TS tiberium/veins (`Traits/World/TS*`); jumpjet (`JumpjetLocomotor`, `JumpjetActorLayer`, `Activities/Leap*`); `Traits/Infiltration/*` (spy-like infiltrate effects); support powers (`Chronoshift`, `IonCannon`, `GPS`, `DropPods`); `Disguise`, `MadTank`, `ResourcePurifier`, `TDGunboat`; `UtilityCommands/Import*MapCommand` + `LegacyRulesImporter`; `Widgets/ModelWidget.cs`; `CncLoadScreen.cs`.
- `OpenRA.Mods.D2k/` (only `mods/d2k/mod.yaml:78`): `Traits/Sandworm.cs`, `AttractsWorms`, `AttackSwallow` + `Activities/SwallowActor.cs`, `SpiceBloom`; `Traits/Buildings/D2kBuilding.cs` (concrete/terrain build rules) and `World/BuildableTerrainLayer`, `D2kResourceRenderer`, `D2kMapGenerator`, `SonicBlastRenderer`; `Player/HarvesterInsurance.cs`; `Projectiles/SonicBlast`, `Warheads/DamagesConcreteWarhead`; `SpriteLoaders/R8Loader`, `PackageLoaders/D2kSoundResources`; `UtilityCommands/ImportD2kMapCommand`; `Widgets/Logic/PurchaseWidgetLogic.cs`.
- Rule of thumb: mod-neutral gameplay -> Common; file formats / game-specific mechanics -> Cnc (shared by 4 mods) or D2k.

## Gotchas

1. `Refinery` is NOT a harvest-delivery state machine: docking is `DockHost` (building) + `DockClientManager`/`Harvester` (unit) + `MoveToDock`/`GenericDockSequence`; `Refinery.cs` only accepts resources and pays `PlayerResources`.
2. Bots: only `QueueOrder`; throughput throttled (`MinOrderQuotientPerTick`); bot logic runs in `Sync.RunUnsynced` so touching synced state there causes desyncs; disabled in replays.
3. Always honour `IsTraitDisabled`/`IsTraitPaused`; `ConditionalTrait` starts disabled when `RequiresCondition` is set (`ConditionalTrait.cs:60`).
4. Mutable synced fields need `[Sync]`/`ISync` (`Lint/CheckSyncAnnotations.cs`); UI code must not change world state except by issuing `Order`s (use `Sync.RunUnsynced` when UI reads synced data, e.g. `LoadIngamePlayerOrObserverUILogic.cs` `OPTIONS_BUTTON`).
5. `"Stop"` is handled by several traits (Mobile, AttackBase, ...), each cancelling activities; `AttackBase.OnStopOrder` (`:214`) deliberately skips `Resupply`/`ReturnToBase`.
6. Queued (Shift) orders: `order.Queued` -> `QueueActivity(true, ...)`; non-queued replaces current activity.
7. Grouped orders (`groupedActors`) have `Subject == null` until fanned out in `UnitOrders.cs:410` (bots use this for squads).
8. New trait YAML fields: add `[Desc]`, then regenerate docs via `UtilityCommands/Documentation`; renamed/removed fields need an `UpdateRules/Rules/<date>/` rule (+ register in `UpdatePath.cs`).
9. Public API consumed by third-party mods: keep signatures (comment at `AttackBase.cs:207` "Some 3rd-party mods rely on this being public").
10. Lua exposure is per trait via `Scripting/Properties/*Properties.cs` (`MobileProperties : ScriptActorProperties, Requires<MobileInfo>` pattern, `MobileProperties.cs:20`); engine side in `OpenRA.Game/Scripting/`.
11. `mods/*/chrome/ingame*.yaml` names must match widget ids queried in C# (`widget.Get("GAME_TIMER")`); missing ids throw at load, `GetOrNull` ids are optional (e.g. `GAME_TIMER_STATUS`).
