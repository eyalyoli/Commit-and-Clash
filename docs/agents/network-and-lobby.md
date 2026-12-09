# Network, server, lobby, saves/replays

All paths relative to repo root. Line numbers verified by grep/read; they drift, re-grep the symbol.

## Purpose
- Deterministic lockstep: every client simulates the same orders on the same net frame; the server only relays and orders them.
- Lobby state lives on the server (`Session`), pushed to clients as immediate orders (`SyncInfo`, `SyncLobbyClients`, ...).
- Every non-shellmap game, including single-player skirmish, runs through a real TCP `Server` on loopback.

## Key files
| # | file | what it owns |
|---|------|--------------|
| 1 | `OpenRA.Game/Network/OrderManager.cs` | Client lockstep: `pendingOrders` (:30), `NetFrameNumber` (:46), `IssueOrder` (:132), `ProcessOrders` (:234), `TryTick` (:300), `OutOfSync` (:86), `ReceiveSync` (:161) |
| 2 | `OpenRA.Game/Network/Connection.cs` | `IConnection` (:32); `EchoConnection` (:42, offline loopback); `NetworkConnection` (:99, TCP client + `Receive` dispatch :285) |
| 3 | `OpenRA.Game/Network/Order.cs` | `Order` class, `OrderType` byte enum (:18), `OrderFields` flags (:30), `Serialize` (:345), `Deserialize` (:95), helpers `Command` (:309), `Chat` (:281), `FromTargetString` (:286) |
| 4 | `OpenRA.Game/Network/OrderIO.cs` | `OrderPacket` (:18) + parse/serialize of Sync/Ping/Ack/Disconnect/TickScale/OrderPacket packets |
| 5 | `OpenRA.Game/Network/UnitOrders.cs` | `ProcessOrder` (:48) big switch of special orders; `default` -> `ResolveOrder` (:401, :417) |
| 6 | `OpenRA.Game/Network/Session.cs` | `Session` (:21): `Clients`, `Slots`, `GlobalSettings` (`Global` :207), `LobbyOptionState` (:188), `OptionOrDefault` (:251/:259) |
| 7 | `OpenRA.Game/Network/GameSave.cs` | Server-side save recorder/loader (`DispatchOrders` :199, `ParseOrders` :244, `Save` :279) |
| 8 | `OpenRA.Game/Network/ReplayConnection.cs` | `IConnection` that feeds recorded packets (:19, `Receive` :88) |
| 9 | `OpenRA.Game/Network/ReplayRecorder.cs` | Writes `.orarep` (:19); starts file on `StartGame` order (`Receive` :74) |
| 10 | `OpenRA.Game/Network/SyncReport.cs` | Opt-in per-frame trait-state dump for desync debugging (`UpdateSyncReport` :56, `DumpSyncReport` :107) |
| 11 | `OpenRA.Game/Network/Handshake.cs`, `OpenRA.Game/Server/ProtocolVersion.cs` | `HandshakeRequest/Response` yaml; `ProtocolVersion.Orders = 21` (:67), must bump if `Order.Serialize` changes |
| 12 | `OpenRA.Game/Server/Server.cs` | `Server` (:49), `ServerType` (:40), relay (`ReceiveOrders` :907), `StartGame` (:1355), `DropClient` (:1220), server thread loop (:349-390) |
| 13 | `OpenRA.Game/Server/OrderBuffer.cs` | Per-player order-arrival timing -> `TickScale` (max 1.1) |
| 14 | `OpenRA.Game/Server/TraitInterfaces.cs` | Server-trait interfaces: `IInterpretCommand`, `INotifySyncLobbyInfo`, `INotifyServerStart/Empty/Shutdown`, `IStartGame`, `IClientJoined`, `IEndGame`, `ITick` |
| 15 | `OpenRA.Mods.Common/ServerTraits/LobbyCommands.cs` | All `Command` lobby verbs (table :166-189) |
| 16 | `OpenRA.Mods.Common/ServerTraits/SkirmishLogic.cs` | Persists/restores skirmish setup for `ServerType.Skirmish` |
| 17 | `OpenRA.Mods.Common/ServerTraits/MasterServerPinger.cs` | Online advertising + LAN beacon (:205) |
| 18 | `OpenRA.Mods.Common/ServerTraits/PlayerPinger.cs` | 5 s ping loop (`PingInterval` :32) |
| 19 | `OpenRA.Game/Game.cs` | Connect/start glue: `JoinServer` :66, `JoinReplay` :106, `JoinLocal` :111, `InnerLogicTick` :625, `CreateServer` :953, `CreateLocalServer` :965 |
| 20 | `OpenRA.Game/Traits/TraitsInterfaces.cs` | `ILobbyOptions` :571, `LobbyOption` :576, `LobbyBooleanOption` :606, `IValidateOrder` :151 |
| 21 | `OpenRA.Game/GameSpeed.cs` | `GameSpeed` (Name/Timestep/OrderLatency) + `GameSpeeds` mod-data (:30) |

Server traits are listed in `mods/<mod>/mod.yaml` under `ServerTraits:` (ra: `LobbyCommands`, `SkirmishLogic`, `PlayerPinger`, `MasterServerPinger`); instantiated at `Server.cs:315`.

## Lockstep flow
1. UI/trait calls `world.IssueOrder(o)` (`World.cs:151`) -> `OrderManager.IssueOrder` (`OrderManager.cs:132`): `IsImmediate` -> `localImmediateOrders`, else `localOrders`.
2. Each logic tick `Game.InnerLogicTick` (`Game.cs:625`) runs `OrderManager.TickImmediate` (`OrderManager.cs:293`): `SendImmediateOrders` (frame 0) + `Connection.Receive`.
3. Then `TryTick` (`:300`). Only every `NetFrameInterval`th local frame is a net frame (`IsNetFrame` :332; `Session.Global.NetFrameInterval = 3`, `Session.cs:222`, never set elsewhere).
4. On a net frame, if all other clients have queued packets, `SendOrders` (`:224`) -> `Connection.Send(NetFrameNumber, localOrders)`; the packet is sent even when empty (it paces the sim).
5. `NetworkConnection.Send` (`Connection.cs:234`) keeps a copy in `sentOrders`, writes TCP; queued sync packets ride along (`Connection.cs:258`).
6. Server thread: `ConnectionPacketEvent` -> `Server.ReceiveOrders` (`Server.cs:907`). Non-immediate (`frame != 0`) gets `frame += OrderLatency` (:932), sender gets an Ack packet (`CreateAckFrame` :722), `LastOrdersFrame` stored (:940), others get the packet via `DispatchOrdersToClients` (:856, excludes sender), recorded via `RecordOrder` (:867), `GameSave.DispatchOrders` (:946).
7. Sender's `NetworkConnection.Receive` handles Ack (`Connection.cs:326`): pops its own `sentOrders` and calls `orderManager.ReceiveOrders(clientId, (ackFrame, packet))`. Others arrive via `TryParseOrderPacket` (:347).
8. `OrderManager.ReceiveOrders` (`:189`) enqueues into `pendingOrders[clientId]`; throws for unknown (disconnected) client.
9. `TryTick`: `IsReadyForNextFrame` (`:202`, every queue non-empty) -> `ProcessOrders` (`:234`): dequeue one packet per client, assert `frame == NetFrameNumber` (:244), `UnitOrders.ProcessOrder` for each order (:257), `Connection.SendSync(NetFrameNumber, World.SyncHash(), defeatState)` (:272), `++NetFrameNumber` (:284).
10. Return true -> `Game.cs:658`: `world.OrderGenerator.Tick` + `world.Tick()` (`World.cs:413`).
11. Sync check: server compares sync packets bytewise (`HandleSyncOrder` `Server.cs:816`, mismatch -> `OutOfSync` :795 drops replay); clients compare in `ReceiveSync` (`OrderManager.cs:161`) -> `OutOfSync` -> `SyncReport.DumpSyncReport` + `World.OutOfSync` (`World.cs:621`, ends game, pauses replay).
12. Disconnect: `DropClient` (`Server.cs:1220`) broadcasts `OrderType.Disconnect` at `LastOrdersFrame + 1` (:1264-1268); `ReceiveDisconnect` (`OrderManager.cs:147`) inserts a null marker, `ProcessOrders` calls `World.OnClientDisconnected` (:250).
13. Game start: server `StartGame` (`Server.cs:1355`) picks `OrderLatency`, sends `StartGame` immediate order (:1434), then pre-fills `OrderLatency` empty frames per client (:1458-1471). Client `UnitOrders` `"StartGame"` (:171) -> `Game.StartGame` -> `OrderManager.StartGame` (`OrderManager.cs:98`, `Game.cs:242`) sets `NetFrameNumber = 1`.
14. Pacing: server sends `TickScale` (`Server.cs:373`, from `OrderBuffer.GetTickScales`); client `ReceiveTickScale` -> `SuggestedTimestep` (`OrderManager.cs:204`).

Offline `EchoConnection` (`Connection.cs:42`): no server; orders echo back at `Frame + 1` (:87). Used only by `Game.JoinLocal` (shellmap, editor, idle main menu).

## Order types cheat-sheet
| # | kind | how identified | processed where |
|---|------|----------------|-----------------|
| 1 | Unit/game order (`Fields`) | `OrderType.Fields` 0xFF, `OrderString`, optional Subject/Target/Queued/Extra*/Grouped flags | `UnitOrders` `default` -> `ResolveOrder` -> `IValidateOrder`s (`World.cs:145`) -> `Subject.ResolveOrder` (`UnitOrders.cs:417-423`); frame-synced |
| 2 | Special string orders | `OrderString` in `UnitOrders.ProcessOrder` switch: `Message`, `FluentMessage`, `Chat`, `StartGame`, `PauseGame`, `SaveTraitData`, `GameSaved`, `HandshakeRequest`, `Server/AuthenticationError`, `SyncInfo`, `SyncLobbyClients/Slots/GlobalSettings`, `SyncConnectionQuality`, `SyncMapPool`, `GenerateMap`, `StartKickVote`... | `UnitOrders.cs:48-399` |
| 3 | Immediate (`IsImmediate = true`) | Sent with frame 0 (`Connection.cs:241`); NOT queued per frame | Client processes locally at once (`Connection.cs:288`); server only acts on `Command`, `Chat`, `GameSaveTraitData`, `CreateGameSave`, `LoadGameSave`, `GenerateMap`, `HandshakeResponse` (`Server.cs:998-1175`), everything else frame-0 is ignored |
| 4 | `Handshake` 0xFE | `OrderType.Handshake` (+TargetString) | `Server.InterpretServerOrder` (:1006), client `HandshakeRequest` case (`UnitOrders.cs:238`) |
| 5 | `SyncHash` 0x65 | 13 bytes (`Order.SyncHashOrderLength`) | `HandleSyncOrder`, `ReceiveSync` |
| 6 | `Ack` 0x10 / `Ping` 0x20 / `TickScale` 0x76 / `Disconnect` 0xBF | `OrderType` enum (`Order.cs:18`) | `NetworkConnection.Receive` (`Connection.cs:306-346`) |

- `Disconnect` is only accepted from client id 0 (`OrderIO.cs:103`); sender id 0 = server.
- `Command` (lobby text verbs) is `Order.Command(text)` -> immediate -> `Server.InterpretCommand` (:1474) -> `IInterpretCommand` traits.
- `OrderPacket` stores orders already serialized (`OrderIO.cs:18-30`): deserialization is deferred until `GetOrders(world)` so actor refs resolve at processing time.

## Pause mechanics
1. Trigger: `world.SetPauseState(bool)` (`World.cs:399`); callers: `PauseHotkeyLogic.cs:36`, chat command `/pause` (`PlayerCommands.cs:51`), menu open (`MenuButtonsChromeLogic.cs:98`), scripts (`Media.cs`).
2. Ignored if `IsGameOver`. Issues `Order.FromTargetString("PauseGame", "Pause"|"UnPause", isImmediate: false)` -> a normal frame-synced order (`World.cs:404`) and sets `PredictedPaused` locally.
3. Travels the full lockstep path above (server adds `OrderLatency`, relays, all clients queue it).
4. `ProcessOrders` -> `UnitOrders` `"PauseGame"` (`UnitOrders.cs:217-236`): sets `World.Paused` and `PredictedPaused` on every client at the same net frame; ignores unpause when game over; chat notice only if >1 non-bot clients.
5. Effect: `World.Tick` skips `WorldTick++` and actor ticks while `Paused` (`World.cs:440`) but net frames, order exchange and sync checks keep running, so pausing is itself an order and unpausing works.
6. `SetLocalPauseState` (`World.cs:408`) sets state without an order (not synced).

## Lobby options: how to add one
Mechanism: world/player actor trait infos implement `ILobbyOptions.LobbyOptions(MapPreview)` (`TraitsInterfaces.cs:571`) and yield `LobbyOption` (dropdown) or `LobbyBooleanOption` (checkbox, values "True"/"False", `:606`).
- Server: `LobbyCommands.LoadMapSettings` (`LobbyCommands.cs:1389`) seeds `GlobalSettings.LobbyOptions[id]` from all `ILobbyOptions` of `Map.PlayerActorInfo` + `Map.WorldActorInfo`; `option <id> <value>` (`Option` :692) admin-only, rejects locked/unknown values, resets all clients to NotReady; `reset_options` (:741).
- Client UI: `LobbyOptionsLogic.cs:80` enumerates the same options (no per-option UI code needed).
- Read at runtime: `world.LobbyInfo.GlobalSettings.OptionOrDefault("<id>", default)` (`Session.cs:251/:259`).
- Skirmish persists/restores options by id (`SkirmishLogic.cs:98`).

Example 1: boolean "creeps" (`OpenRA.Mods.Common/Traits/World/MapCreeps.cs:19-58`)
```csharp
public class MapCreepsInfo : TraitInfo, ILobbyOptions
{
    [FluentReference] public readonly string CheckboxLabel = "dropdown-map-creeps.label";
    [FluentReference] public readonly string CheckboxDescription = "dropdown-map-creeps.description";
    public readonly bool CheckboxEnabled = true;
    public readonly bool CheckboxLocked = false;
    public readonly bool CheckboxVisible = true;
    public readonly int CheckboxDisplayOrder = 0;

    IEnumerable<LobbyOption> ILobbyOptions.LobbyOptions(MapPreview map)
    {
        yield return new LobbyBooleanOption(map, "creeps", CheckboxLabel, CheckboxDescription,
            CheckboxVisible, CheckboxDisplayOrder, CheckboxEnabled, CheckboxLocked);
    }
    public override object Create(ActorInitializer init) { return new MapCreeps(this); }
}
// consumer (INotifyCreated.Created): Enabled = self.World.LobbyInfo.GlobalSettings.OptionOrDefault("creeps", info.CheckboxEnabled);
```
YAML (trait on `World:`), `mods/cnc/rules/world.yaml:198-201`:
```yaml
	MapCreeps:
		CheckboxVisible: False
		CheckboxEnabled: True
		CheckboxLocked: True
```
Strings: `mods/cnc/fluent/rules.ftl:31` (`dropdown-map-creeps = / .label / .description`).

Example 2: "shortgame" / "techlevel" / "gamespeed" are all yielded by `MapOptionsInfo` (`OpenRA.Mods.Common/Traits/World/MapOptions.cs:86-106`); YAML `mods/ra/rules/world.yaml:224-227`:
```yaml
	MapOptions:
		ShortGameCheckboxDisplayOrder: 2
		TechLevelDropdownDisplayOrder: 2
		GameSpeedDropdownDisplayOrder: 1
```
- Short game strings: `mods/common/fluent/rules.ftl:30`; effect read via `MapOptions.ShortGame` (`MissionObjectiveProperties.cs:29`, `PlayerExtensions.cs:22`).
- Game speed dropdown values come from `GameSpeeds:` in `mods/<mod>/mod.yaml` (ra :286: slowest/slower/default/fast/faster/fastest with `Timestep` + `OrderLatency`). Comment at `MapOptions.cs:103`: the backend for `gamespeed` is hardcoded: `World.cs:194-197` (Timestep) and `Server.cs:1407-1413` (`OrderLatency`, `OrderBuffer`), `ReplayConnection.cs:90-92`.

Steps to add one:
1. New (or existing) world/player trait Info implements `ILobbyOptions`, yields `LobbyBooleanOption`/`LobbyOption` with a unique id; add `[FluentReference]` strings to `mods/*/fluent/*.ftl`.
2. Add the trait to `World:` (or `Player:`) in `mods/<mod>/rules/*.yaml` with Checkbox*/Dropdown* fields.
3. Read via `OptionOrDefault(id, default)` in the trait's `Created`/`WorldLoaded`; do not read lobby options in unsynced-only code if it affects sim.
4. Other options of the same id overwrite earlier ones (`LobbyCommands.cs:707-710`).

## Skirmish vs LAN vs dedicated
| # | mode | entry | `ServerType` | transport | notes |
|---|------|-------|--------------|-----------|-------|
| 1 | Skirmish (vs bots) | `MainMenuLogic.cs:454` -> `Game.CreateLocalServer(map, isSkirmish: true)` (`Game.cs:965`) | `Skirmish` | TCP loopback `127.0.0.1:0`, `OrderLatency = 1` (`Server.cs:137`) | `AdvertiseOnLocalNetwork = !isSkirmish` -> not advertised; `SkirmishLogic` restores saved setup/bots (`SkirmishLogic.cs:189-205`) |
| 2 | Missions / load save / benchmark | `IngameMenuLogic.cs:557`, `Game.LoadMap` (:1002), `Game.RestartGame` (:263) | `Local` | same loopback | `CreateAndStartLocalServer` (`Game.cs:300`) joins then issues setup `Command`s when lobby ready; LAN-advertised flag on, but beacon only starts when `IsMultiplayer` (`MasterServerPinger.cs:102`) |
| 3 | Hosted MP (LAN/online) | `ServerCreationLogic.cs:237` -> `Game.CreateServer` (`Game.cs:953`) | `Multiplayer` | TCP on `Settings.ListenPort`, v6+v4 any; UPnP via `Nat` (`Server.cs:313`) | `OrderLatency` from game speed (`Server.cs:1412`); no replay on server, clients record |
| 4 | Dedicated | `OpenRA.Server/Program.cs:100` | `Dedicated` | TCP | auth/whitelist (`Server.cs:666-694`), server-side replay `-Server` (:339), no game saves (`LoadGameSave` ignored :1081) |
| 5 | Offline (shellmap/editor) | `Game.JoinLocal` (`Game.cs:111`) | none | `EchoConnection`, no server | spectator client index 1 |

- `IsMultiplayer` = Multiplayer or Dedicated (`Server.cs:119`).
- LAN discovery: UDP beacon via NuGet `rix0rrr.BeaconLib` (`OpenRA.Mods.Common.csproj:12`). Host: `new Beacon("OpenRALANGame", LanAdvertisePort)` (`MasterServerPinger.cs:205-210`), data updated with `gs.ToPOSTData(true)` (:89), when `Settings.AdvertiseOnLocalNetwork` (default true, `Settings.cs:104`). Client: `new Probe("OpenRALANGame")` (`ServerListLogic.cs:410`), merged into list at :485-523.
- Online advert: `MasterServerPinger` pings master every `MasterPingInterval` 3 min (:30) when `AdvertiseOnline`.

## Saves / replays / sync implications
- Replay = recording of every packet (`clientId`, len, data) incl. frame-0 immediate orders (`ReplayRecorder.Receive` :74); file starts at the `StartGame` order (`IsGameStart` :29). Path: `Platform.SupportDir/Replays/<mod>/<version>/*.orarep` (`ReplayRecorder.cs:48`).
- Two recorders: client-side per `NetworkConnection` (`Game.JoinServer` :70, metadata at `World.cs:297`) and dedicated server (`Server.cs:339`). Server drops the replay's metadata on desync (`Server.cs:795-810`).
- `ReplayConnection` ignores local orders (:97-99), `LocalClientId = -1`, `LocalClient` is null; feeds chunks while `chunk.Frame <= NetFrameNumber + orderLatency` (:111); replay lobby comes from the `SyncInfo` order (:71).
- Therefore any change to order serialization, special-order semantics, or sim code that reads non-recorded state breaks old replays: bump `ProtocolVersion.Orders` (`ProtocolVersion.cs:67`) for wire-format changes.
- Game save (`GameSave.cs`): only for non-dedicated servers with exactly one human (`Server.cs:1370`); stores all frame orders per slot (spectator/bot orders remapped to first bot slot, `GameSave.cs:234` HACK) + last sync packet + lobby settings + trait yaml (`IGameSaveTraitData`, `World.cs:577`). Created by immediate `CreateGameSave` order (`World.cs:584`, `Server.cs:1052`), loaded by `LoadGameSave` (`LoadGameBrowserLogic.cs:1005`, `Server.cs:1079`), game start replays saved orders with `SaveLastOrdersFrame`/`SaveSyncFrame` (`Server.cs:1424-1451`); clients fast-forward while `World.IsLoadingGameSave` (`World.cs:116`), timestep 1 (`OrderManager.cs:211`).
- Save-restore only works if orders re-simulate identically: same mod version (path includes version), deterministic traits.
- Desync tooling: `[VerifySync]` fields hashed by `World.SyncHash` (`World.cs:482`, `Sync.cs:24`); `Settings.Debug.SyncCheckUnsyncedCode` (`Settings.cs:230`) makes `Sync.RunUnsynced` throw if unsynced code changes hash; `Settings.EnableSyncReports` (`Settings.cs:140`) -> `generateSyncReport` (`OrderManager.cs:109`, off for replays).

## Gotchas
1. `NetFrameNumber` counts net frames (every 3rd local tick), `LocalFrameNumber` counts ticks; server `OrderLatency` is in net frames.
2. Immediate orders are NOT synced to a frame; never put sim-changing logic in an immediate order. Server drops unknown frame-0 orders silently (`Server.cs:1020` switch has no default).
3. Non-immediate orders from a client are never echoed to it by the server; it applies them from its local `sentOrders` via Ack. A broken Ack count throws (`Connection.cs:328`).
4. Every client must send a packet for every net frame, even empty; a stalled/missing client stalls everyone (`IsReadyForNextFrame`).
5. `ProcessOrders` throws `InvalidDataException` on frame mismatch (:245) to fail fast instead of desyncing.
6. `PauseGame` is a frame-synced order: pausing needs the server round trip; `PredictedPaused` gives immediate UI feedback.
7. Lobby `Client.State` is not synced state (updated immediately on disconnect, `OrderManager.cs:155`).
8. Local server always binds loopback only (`Game.cs:980`); `EnableSingleplayer` forced true for non-dedicated (`Server.cs:331`).
9. New endpoint types for server commands: add a verb to `commandHandlers` (`LobbyCommands.cs:166`) or a new `IInterpretCommand` trait registered under `ServerTraits:` in `mod.yaml`.
10. `LobbyCommands.ValidateCommand` (:212) rejects all commands once the game started, and rejects non-`state`/`startgame` commands from Ready clients.
11. Replay/desync: after `OutOfSync` the world ends and (replay) timestep is set 0 (`World.cs:621-626`).
12. `docs/` had no existing agent docs; `OpenRA.Server/Program.cs` is the dedicated-server entry.
