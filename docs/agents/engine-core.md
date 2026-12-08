# OpenRA.Game engine core (agent index)

Purpose:
- Index of `OpenRA.Game/` (engine core: loop, world, actors, traits, rules loading, UI base). Excludes `Network/`, `Server/`, `OpenRA.Mods.*`.
- All paths relative to `OpenRA.Game/`; line numbers verified by grep (may drift by a few lines).

## Key files

| # | File | Owns |
|---|------|------|
| 1 | `Game.cs` | Static `Game`: `Loop`, `LogicTick`, `RenderTick`, `StartGame`, `InitializeMod`, `ModData`/`Settings`/`OrderManager`/`worldRenderer` statics, `RunAfterTick/RunAfterDelay` (UI-level delayed actions) |
| 2 | `World.cs` | `World`: actors dict, effects lists, `Tick`, `TickRender`, `SyncHash`, `SharedRandom`/`LocalRandom`, `OrderValidators`, `Paused`, `AddFrameEndTask`, `OrderGenerator` |
| 3 | `Actor.cs` | `Actor`: trait arrays, activity queue, `Tick`, `ResolveOrder`, `Dispose`, `ChangeOwner` |
| 4 | `TraitDictionary.cs` | Per-world trait storage keyed by actor+type; `ActorsWithTrait<T>`, `Get<T>`, `WithInterface<T>` |
| 5 | `Traits/TraitsInterfaces.cs` | ~100 trait interfaces + `TraitInfo`/`TraitInfo<T>`, `Requires<T>`, `NotBefore<T>` |
| 6 | `Traits/ActivityUtils.cs` | `RunActivity` loop (hot path) |
| 7 | `Activities/Activity.cs` | `Activity` base class (states, child activities, `TickOuter`) |
| 8 | `Sync.cs` | `ISync`, `[VerifySync]`, IL-generated hash fns, `Sync.RunUnsynced`, `AssertUnsynced` |
| 9 | `Support/MersenneTwister.cs` | Deterministic RNG used by `SharedRandom`/`LocalRandom` |
| 10 | `WPos.cs` `WVec.cs` `WDist.cs` `WAngle.cs` `WRot.cs` | World-space (1024 units = 1 cell / 360 deg) |
| 11 | `CPos.cs` `CVec.cs` `MPos.cs` | Cell coords; `MPos` = map (storage) coords |
| 12 | `MiniYaml.cs` | YAML parser, `Merge`, `Inherits`/`-Removal` resolution, `Load` |
| 13 | `FieldLoader.cs` | YAML -> public fields via reflection; `[FieldLoader.Ignore/Require/LoadUsing]` |
| 14 | `ObjectCreator.cs` | `FindType(name)`, `CreateObject<T>(className)` over mod assemblies |
| 15 | `Manifest.cs` | Parsed `mod.yaml` (Rules, Sequences, Weapons, Chrome, Assemblies, ...) |
| 16 | `ModData.cs` | Loaded mod: `Manifest`, `ObjectCreator`, `MapCache`, `GetOrCreate<IGlobalModData>`, `GetSettings<T>` |
| 17 | `GameRules/Ruleset.cs` | `Ruleset`: `Actors`, `Weapons`, `Voices`, `Notifications`, `Music`; `Load`, `LoadDefaults` |
| 18 | `GameRules/ActorInfo.cs` | Builds `TraitInfo[]` from YAML; construct-order sort via `Requires<>`/`NotBefore<>` |
| 19 | `Orders/IOrderGenerator.cs` | Interface for mouse/key -> `Order` generators |
| 20 | `Widgets/Widget.cs` | `Ui` static, `Widget`, `ContainerWidget`, `InputWidget`, `ChromeLogic`, `WidgetArgs` |
| 21 | `Widgets/WidgetLoader.cs` | Loads chrome layout YAML into widgets + `Logic:` classes |
| 22 | `Settings.cs` | `Settings` + `SettingsModule` subclasses (`Game`, `Graphics`, `Sound`, `Player`, `Server`, `Debug`) |
| 23 | `Player.cs` | `Player`: `PlayerActor`, `Shroud`, `WinState`, faction, `IsBot`, `Spectating` |
| 24 | `Map/Map.cs` | `Map`: layers (`Tiles`,`Resources`,`Height`,`Ramp`), `Rules`, cell<->world conversion |
| 25 | `Map/MapGrid.cs` `Map/CellLayer.cs` `Map/MapPreview.cs` `Map/MapCache.cs` | Grid type (Rectangular/Isometric), per-cell arrays, preview/cache |
| 26 | `Traits/World/` `Traits/Player/` | Engine-owned traits: `ScreenMap`, `Faction`, `ScreenShaker`, `Shroud`, `FrozenActorLayer` |
| 27 | `Network/Order.cs` | `Order` class (covered by Network index); processed via `Network/UnitOrders.cs:48` |

## Tick / frame flow

1. `Game.Loop` (`Game.cs:771`) -- while `state == Running`; picks `logicInterval` (`OrderManager.SuggestedTimestep` / `world.Timestep`, `Ui.Timestep` if none); calls `LogicTick()` when `now >= nextLogic` (`Game.cs:~820`), then `RenderTick()` when due or forced (`renderBeforeNextTick`).
2. `Game.LogicTick` (`Game.cs:676`) -- `PerformDelayedActions()`, connection-state check, `InnerLogicTick(OrderManager)`; also ticks `worldRenderer.World.OrderManager` if it differs.
3. `Game.InnerLogicTick` (`Game.cs:625`):
   - 3a. `Sync.RunUnsynced(world, Ui.Tick)` + `Cursor.Tick()` (own `Ui.LastTickTime`)
   - 3b. `Sound.Tick()`; `orderManager.TickImmediate` (unsynced)
   - 3c. `orderManager.TryTick()` -- true only when net frame is ready; it processes orders -> `UnitOrders.ProcessOrder` (`Network/OrderManager.cs:181,257`)
   - 3d. `world.OrderGenerator.Tick(world)` (unsynced) then `world.Tick()`
   - 3e. `world.TickRender(worldRenderer)` only once `LocalFrameNumber > 0`
4. `UnitOrders.ProcessOrder` (`Network/UnitOrders.cs:48`) -> `world.OrderValidators.All(OrderValidation)` (`:422`) -> `Actor.ResolveOrder` (`Actor.cs:446`) -> each `IResolveOrder.ResolveOrder`.
5. `World.Tick` (`World.cs:413`), skipped body if `Paused` (shellmap may be paused by setting; still ticks once when `WorldTick == 0`):
   - 5a. `WorldTick++`
   - 5b. `foreach actors.Values: a.Tick()` -> `Actor.Tick` (`Actor.cs:272`): `ActivityUtils.RunActivity(CurrentActivity)`; then `INotifyBecomingIdle` / `INotifyIdle.TickIdle`
   - 5c. `ApplyToActorsWithTraitTimed<ITick>` (`World.cs:~444`): every `ITick.Tick(actor)`
   - 5d. `effects.DoTimed(e => e.Tick(this))`
   - 5e. ALWAYS (even paused): drain `frameEndActions` queue (`World.cs:453`)
6. `World.TickRender` (`World.cs:458`): all `ITickRender`, then `ScreenMap.TickRender()` -- runs unsynced, ignores pause.
7. `Game.RenderTick` (`Game.cs:701`): `worldRenderer.BeginFrame` -> `Viewport.Tick` + `PrepareRenderables` -> `Ui.PrepareRenderables` -> `worldRenderer.Draw` (`:731`) / `DrawAnnotations` (`:739`) -> `Ui.Draw` (`:741`) -> cursor -> `Renderer.EndFrame` (`:753`).
8. Activity run (`Activity.TickOuter`, `Activities/Activity.cs:95`): Queued -> `OnFirstRun` -> Active; ticks child first if `ChildHasPriority`; `Tick` returns true when done -> `OnLastRun`, returns `NextActivity`. `ActivityUtils.RunActivity` loops until the returned activity stops changing.

World start: `Game.StartGame` (`Game.cs:187,196`) -> `new World` (`World.cs:~195`: seeds `SharedRandom` from `LobbyInfo.GlobalSettings.RandomSeed` `:199`, `LocalRandom` unseeded `:200`, creates `WorldActor` `:203`, caches `OrderValidators` `:208`, runs `ICreatePlayers`) -> `World.LoadComplete` (`World.cs:260`): `IWorldLoaded` on world + player actors, then `IPostWorldLoaded`.

Actor lifecycle: `World.CreateActor` (`World.cs:327`) -> `new Actor` (`Actor.cs:129`; assigns `ActorID` via `NextAID`, instantiates `Info.TraitsInConstructOrder()` -> `TraitInfo.Create`) -> `Initialize` (`Actor.cs:213`): `INotifyCreated.Created`, initial activity (`ICreationActivity`), `World.Add` (`World.cs:334`) -> `INotifyAddedToWorld`. Removal: `World.Remove` (`:344`) -> `INotifyRemovedFromWorld`. Disposal: `Actor.Dispose` (`Actor.cs:419`) runs in a frame-end task -> `INotifyActorDisposing`, `TraitDict.RemoveActor`.

## Trait system cheat-sheet

How YAML maps to C#:
- YAML key `Foo:` or `Foo@bar:` under an actor in `Rules` -> `ActorInfo.LoadTraitInfo` (`GameRules/ActorInfo.cs:76`) -> `ObjectCreator.CreateObject<TraitInfo>("Foo" + "Info")` (`:84`) -> `FindType` (`ObjectCreator.cs:104`) searches all namespaces of `OpenRA.Game` + `mod.yaml` `Assemblies`. So class MUST be named `FooInfo`.
- Part after `@` is stored in `TraitInfo.InstanceName` (`TraitsInterfaces.cs:344-350`). Fields are filled by `FieldLoader.Load(info, yaml)` (`ActorInfo.cs:~91`): public fields = YAML keys of the same name; missing `[FieldLoader.Require]`-less fields keep initializer defaults.
- Weapons projectile/warhead use the same pattern (`GameRules/WeaponInfo.cs:153`: `Proj + "Info"`).
- Rules merged from `mod.yaml` `Rules:` list + map rules by `Ruleset.Load` (`GameRules/Ruleset.cs:174`) through `MiniYaml.Merge`/`Load` (`MiniYaml.cs:408,684`). Inheritance via `Inherits:` / `Inherits@x:` (`MiniYaml.cs:470`); `-Trait:` removes (`:492`).
- `mod.yaml` is parsed in `Manifest.cs` (keys at `Manifest.cs:82-85`; `Rules` at `:124`).

Adding a trait (checklist):
1. Create `OpenRA.Mods.<Mod>/Traits/Foo.cs` with `public class FooInfo : TraitInfo` (or `TraitInfo<Foo>` if no ctor args) and `public class Foo : ...interfaces`.
2. In `FooInfo` override `public override object Create(ActorInitializer init) => new Foo(init, this);` (`TraitsInterfaces.cs:349`).
3. Document fields with `[Desc("...")]`; use `[FieldLoader.Require]` for mandatory ones.
4. Declare ordering/deps on the Info: `: TraitInfo, Requires<OtherInfo>` / `NotBefore<OtherInfo>` (`TraitsInterfaces.cs:361,364`; enforced in `ActorInfo.cs:104-170`).
5. Implement the interfaces you need (table below).
6. Add to YAML: `Rules/*.yaml` under the actor (or `^Template`) as `Foo:`; no registration step; `ObjectCreator.FindType` finds the class by name.
7. Optional: `IRulesetLoaded<ActorInfo>` on Info for post-load validation (`TraitsInterfaces.cs:567`); `IDisabledTrait` (`:228`) for `IsTraitDisabled`.

Most important interfaces (all in `Traits/TraitsInterfaces.cs`):

| # | Interface | Line | Purpose |
|---|-----------|------|---------|
| 1 | `ITick` | 110 | `Tick(Actor)` per world tick (synced) |
| 2 | `ITickRender` | 112 | per tick render state, ignores pause, unsynced |
| 3 | `IRender` | 113 | produce `IRenderable`s |
| 4 | `IIssueOrder` | 123 | trait offers `IOrderTargeter`s, builds `Order` from UI |
| 5 | `IOrderTargeter` | 141 | cursor/target matching for an order id |
| 6 | `IResolveOrder` | 150 | execute an `Order` on the actor (synced) |
| 7 | `IValidateOrder` | 151 | on WorldActor: veto orders from a client |
| 8 | `INotifyCreated` | 155 | after all traits constructed; look up sibling traits here |
| 9 | `INotifyAddedToWorld` / `INotifyRemovedFromWorld` | 158 / 160 | world membership |
| 10 | `INotifyActorDisposing` | 163 | final cleanup |
| 11 | `INotifyOwnerChanged` | 164 | `ChangeOwner` hook |
| 12 | `INotifyBecomingIdle` / `INotifyIdle` | 426 / 429 | activity queue drained / idle tick |
| 13 | `IWorldLoaded` / `IPostWorldLoaded` | 373 / 374 | map load hooks (WorldActor and PlayerActor traits) |
| 14 | `IGameOver`, `INotifyGameLoaded` | 557, 376 | game end, savegame restored |
| 15 | `IDisabledTrait` | 228 | condition-gated traits |
| 16 | `ISync` | `Sync.cs:26` | marker; fields with `[VerifySync]` go into the sync hash |
| 17 | `ITargetable`, `IOccupySpace`, `IFacing`, `IHealth` | 537, 315, 333, 53 | core capability interfaces (each has `...Info : ITraitInfoInterface`) |
| 18 | `ICreationActivity` | 627 | initial activity on spawn |

- `ITraitInfoInterface` (`:342`) marks interfaces queryable on `ActorInfo` (`TraitInfo<T>()`, `TraitInfos<T>()`, `ActorInfo.cs:187-190`).
- Runtime lookups: `self.Trait<T>()` (`Actor.cs:399`), `TraitOrDefault<T>` (`:404`), `TraitsImplementing<T>` (`:409`), `world.ActorsWithTrait<T>()` (`World.cs:514`), `world.ActorsHavingTrait<T>()` (`:529`).
- Interfaces `IResolveOrder`, `ISync`, `INotifyBecomingIdle`, `INotifyIdle` are cached in arrays in `Actor` ctor (`Actor.cs:~157-208`); most others go through `TraitDictionary`.
- Activities: subclass `Activity` (`Activities/Activity.cs:49`); override `Tick` (`:166`, return true = done), `OnFirstRun` (`:174`), `OnLastRun` (`:179`), `OnActorDispose` (`:185`), `Cancel` (`:198`); queue with `Actor.QueueActivity` (`Actor.cs:351,359`), `CancelActivity` (`:370`), children via `QueueChild` (`Activity.cs:220`). Do not queue before `Created` (throws, `Actor.cs:362`). Activities needing lookups by type use `IActivityInterface` (`TraitsInterfaces.cs:366`).

## Coordinates

| # | Type | Meaning | Notes |
|---|------|---------|-------|
| 1 | `WPos`/`WVec`/`WDist`/`WAngle` | world space, ints | 1024 = 1 cell (`WDist.cs:22,35`), 1024 = 360 deg (`WAngle.cs:22`) |
| 2 | `CPos`/`CVec` | cell coords + layer | `CPos.cs:19`; `Bits`-compared |
| 3 | `MPos` | map storage coords (u,v) | `MPos.cs:17`; convert `ToCPos(map)` (`:40`) / `CPos.ToMPos` (`CPos.cs:70`) |
| 4 | Conversions | | `Map.CenterOfCell` (`Map/Map.cs:973`), `Map.CellContaining` (`:1053`), `Map.Contains(CPos)` (`:913`) |

## Determinism rules

MUST:
1. Keep gameplay logic inside `ITick` / `IResolveOrder` / `Activity.Tick` / `IEffect.Tick` -- these run on every client in lockstep.
2. Use `world.SharedRandom` (`World.cs:51`, seeded from lobby seed, hashed in `SyncHash` `:503`) for any random value affecting game state.
3. Use integer math only (`WPos/WDist/WAngle` are ints); use `WAngle`/`WDist` helpers, not float/`Math.Sin`.
4. Mark state that must match across clients with `ISync` + `[VerifySync]` on fields/properties (`Sync.cs:23-24`); supported types are limited (throws `NotImplementedException` for unhashable, `Sync.cs:73`).
5. Wrap unsynced-but-world-touching code in `Sync.RunUnsynced(world, fn)` (`Sync.cs:166-204`); it hashes before/after and throws `"RunUnsynced: sync-changing code may not run here"` if it changed (only when `Settings.Debug.SyncCheckUnsyncedCode`).
6. Defer world mutation from callbacks via `world.AddFrameEndTask` (`World.cs:383`); queue drains at end of `World.Tick` even when paused.
7. Make player intent an `Order` (via `IIssueOrder` -> `world.IssueOrder` `World.cs:151`); handle in `IResolveOrder`.

MUST NOT:
1. Use `world.LocalRandom` (`World.cs:52`, unseeded) for anything that changes synced state -- cosmetic/render only.
2. Use `System.Random`, `DateTime`, `Stopwatch`, `Game.RunTime`/`Game.LocalTick` in gameplay logic.
3. Iterate `Dictionary`/`HashSet` or use `GetHashCode()` order for gameplay decisions without a deterministic order (actors dict is keyed by `ActorID` assigned sequentially `World.cs:477`).
4. Read local-only state (`Game.Settings`, `world.LocalPlayer`, `Viewport`, selection, `Paused` vs `PredictedPaused`) in synced code.
5. Mutate actors/traits from `ITickRender`, `IRender`, widgets, `IOrderGenerator` (unsynced contexts).
6. Create an `Actor`/add effects from render code or the UI thread outside `AddFrameEndTask`/orders.

## Orders / Widgets / Settings

- `IOrderGenerator` (`Orders/IOrderGenerator.cs:17`): `Order(world, cell, worldPixel, mi)` yields `Order`s, `Tick`, `Render*`, `GetCursor`, `HandleKeyPress`, `SelectionChanged`. Default type named by `mod.yaml` `DefaultOrderGenerator` (`World.cs:185-192`); `World.CancelInputMode` (`:172`) resets to it.
- `Ui` (`Widgets/Widget.cs:24`): `Root`, `OpenWindow` (`:68,73`), `LoadWidget` (`:90,98`), `Tick`/`Draw`/`HandleInput`/`HandleKeyPress` (`:106,111,119,152`), `Subscribe/Send` mediator (`:183-193`).
- `Widget` (`:219`): override `Draw` (`:509`), `Tick` (`:521`), `HandleMouseInput`; `ChromeLogic` (`:196`) = logic class bound via `Logic:` node in chrome YAML (`WidgetLoader.cs:66`). Widget `Foo` in YAML -> class `FooWidget` (`WidgetLoader.cs:80`).
- Settings: `Game.Settings` created from `<SupportDir>/settings.yaml` (`Game.cs:332`); modules in `Settings.cs:92-319`; field defaults omitted when saved (`Settings.cs:76`). Mod-specific modules via `ModData.GetSettings<T>`.
- `Player` (`Player.cs`): one per player, owns `PlayerActor` (with player traits), `Shroud` (`:56`), `FrozenActorLayer` (`:57`), `WinState` (`:35,73`).

## Gotchas

1. There is NO `[Sync]` attribute; it is `[VerifySync]` on members of a class implementing `ISync` (`Sync.cs:23-26`). Examples: `Traits/Player/Shroud.cs:104`.
2. Trait YAML name `Foo` requires class `FooInfo` (not `Foo`); the runtime class is whatever `FooInfo.Create` returns.
3. `Actor` caches only some interfaces (`IResolveOrder`, `ISync`, idle notifiers); a trait added later via `AddTrait` (`Actor.cs:414`) will not appear in those arrays.
4. Pausing: `World.Paused` skips actors/traits/effects but NOT `frameEndActions` or `TickRender`; use `SetPauseState` (issues a `PauseGame` order, `World.cs:399`) not `SetLocalPauseState`.
5. `Game.RunAfterTick/RunAfterDelay` are for widgets/disposing objects only (comment at `Game.cs:600`); world-related deferral goes through `world.AddFrameEndTask`.
6. `Actor.Dispose` is deferred via frame-end task; `Disposed` flips later than `WillDispose` (`Actor.cs:58-59,426,440`).
7. `World.Tick` iterates `actors.Values` -- adding/removing actors inside `ITick` must use `AddFrameEndTask`.
8. `Actor.QueueActivity` before `INotifyCreated.Created` throws (`Actor.cs:362`).
9. Every `SharedRandom` call advances the shared sequence and feeds `SyncHash` (`World.cs:503`); an extra call on one client desyncs it.
10. Rules are reloaded per map (`Ruleset.Load` with map rules, `Ruleset.cs:174`); `Map.Rules` (`Map/Map.cs:241`) is the per-map ruleset, not `ModData` defaults (`Ruleset.LoadDefaults` `:118`).
11. Coordinates: `CPos` has a `Layer` (bridges/tunnels); `==` compares `Bits` (all of x,y,layer).
12. `mod.yaml` `Rules:` files are merged via `MiniYaml.Merge` (`MiniYaml.cs:408`); check `Manifest.Rules` order when a trait seems ignored.
