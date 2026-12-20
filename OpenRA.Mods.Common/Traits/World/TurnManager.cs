#region Copyright & License Information
/*
 * Copyright (c) The OpenRA Developers and Contributors
 * This file is part of OpenRA, which is free software. It is made
 * available to you under the terms of the GNU General Public License
 * as published by the Free Software Foundation, either version 3 of
 * the License, or (at your option) any later version. For more
 * information, see COPYING.
 */
#endregion

using System;
using System.Collections.Generic;
using System.Linq;
using OpenRA.Activities;
using OpenRA.Graphics;
using OpenRA.Mods.Common.Activities;
using OpenRA.Mods.Common.Commands;
using OpenRA.Network;
using OpenRA.Primitives;
using OpenRA.Traits;
using OpenRA.Widgets;

namespace OpenRA.Mods.Common.Traits
{
	public enum TurnPhase { Planning, Execution, Setup }

	/// <summary>Player traits told when a Planning phase starts (synced). Bots use it to send their turn.</summary>
	[RequireExplicitImplementation]
	public interface INotifyTurnPlanning
	{
		void PlanningStarted(Actor self, int turnNumber);
	}

	/// <summary>A production queue entry in a turn-mode preview: Item is null for one a held order adds.</summary>
	public readonly record struct PlannedQueueEntry(ProductionItem Item, bool Paused)
	{
		public bool Planned => Item == null;
		public bool Done => Item != null && Item.Done;
	}

	[TraitLocation(SystemActors.World)]
	[IncludeStaticFluentReferences(typeof(TurnManager))]
	[Desc("Simultaneous turns (WeGo): a paused Planning phase alternates with a fixed-length Execution phase.",
		"Orders given during Planning are held and applied together when Execution starts.")]
	public class TurnManagerInfo : TraitInfo, ILobbyOptions
	{
		[NotificationReference("Sounds")]
		[Desc("Sound played when planning starts (each player can turn it off in Settings). None if unset.")]
		public readonly string PlanningNotification = null;

		[FluentReference]
		[Desc("Descriptive label for the turn-based checkbox in the lobby.")]
		public readonly string CheckboxLabel = "checkbox-turn-based.label";

		[FluentReference]
		[Desc("Tooltip description for the turn-based checkbox in the lobby.")]
		public readonly string CheckboxDescription = "checkbox-turn-based.description";

		[Desc("Default value of the turn-based checkbox in the lobby.")]
		public readonly bool CheckboxEnabled = false;

		[Desc("Prevent the turn-based option from being changed in the lobby.")]
		public readonly bool CheckboxLocked = false;

		[Desc("Whether to display the turn-based checkbox in the lobby.")]
		public readonly bool CheckboxVisible = true;

		[Desc("Display order for the turn-based checkbox in the lobby.")]
		public readonly int CheckboxDisplayOrder = 0;

		[FluentReference]
		[Desc("Descriptive label for the turn length dropdown in the lobby.")]
		public readonly string TurnLengthDropdownLabel = "dropdown-turn-length.label";

		[FluentReference]
		[Desc("Tooltip description for the turn length dropdown in the lobby.")]
		public readonly string TurnLengthDropdownDescription = "dropdown-turn-length.description";

		[Desc("Selectable lengths of the Execution phase, in seconds of game time.")]
		public readonly int[] TurnLengths = [5, 10, 15, 20, 30];

		[Desc("Default Execution phase length, in seconds. Must be one of " + nameof(TurnLengths) + ".")]
		public readonly int TurnLength = 10;

		[Desc("Prevent the turn length from being changed in the lobby.")]
		public readonly bool TurnLengthDropdownLocked = false;

		[Desc("Whether to display the turn length dropdown in the lobby.")]
		public readonly bool TurnLengthDropdownVisible = true;

		[Desc("Display order for the turn length dropdown in the lobby.")]
		public readonly int TurnLengthDropdownDisplayOrder = 0;

		[FluentReference]
		[Desc("Descriptive label for the planning time limit dropdown in the lobby.")]
		public readonly string PlanningTimeDropdownLabel = "dropdown-planning-time.label";

		[FluentReference]
		[Desc("Tooltip description for the planning time limit dropdown in the lobby.")]
		public readonly string PlanningTimeDropdownDescription = "dropdown-planning-time.description";

		[Desc("Selectable planning time limits, in seconds. 0 = no limit.")]
		public readonly int[] PlanningTimeLimits = [0, 30, 60, 90, 120];

		[Desc("Default planning time limit, in seconds. Must be one of " + nameof(PlanningTimeLimits) + ".")]
		public readonly int PlanningTimeLimit = 0;

		[Desc("Prevent the planning time limit from being changed in the lobby.")]
		public readonly bool PlanningTimeDropdownLocked = false;

		[Desc("Whether to display the planning time limit dropdown in the lobby.")]
		public readonly bool PlanningTimeDropdownVisible = true;

		[Desc("Display order for the planning time limit dropdown in the lobby.")]
		public readonly int PlanningTimeDropdownDisplayOrder = 0;

		[FluentReference]
		const string NoPlanningLimit = "options-planning-time.no-limit";

		[FluentReference]
		[Desc("Descriptive label for the setup time dropdown in the lobby.")]
		public readonly string SetupTimeDropdownLabel = "dropdown-setup-time.label";

		[FluentReference]
		[Desc("Tooltip description for the setup time dropdown in the lobby.")]
		public readonly string SetupTimeDropdownDescription = "dropdown-setup-time.description";

		[Desc("Selectable setup times (real-time play before turns begin), in minutes. 0 = none.")]
		public readonly int[] SetupTimes = [0, 1, 2, 3, 5];

		[Desc("Default setup time, in minutes. Must be one of " + nameof(SetupTimes) + ".")]
		public readonly int SetupTime = 0;

		[Desc("Prevent the setup time from being changed in the lobby.")]
		public readonly bool SetupTimeDropdownLocked = false;

		[Desc("Whether to display the setup time dropdown in the lobby.")]
		public readonly bool SetupTimeDropdownVisible = true;

		[Desc("Display order for the setup time dropdown in the lobby.")]
		public readonly int SetupTimeDropdownDisplayOrder = 0;

		[FluentReference]
		const string NoSetupTime = "options-setup-time.none";

		[FluentReference("minutes")]
		const string SetupTimeOption = "options-setup-time.minutes";

		[Desc("Orders that bypass the turn gate and resolve immediately.")]
		public readonly HashSet<string> UngatedOrders = ["EndTurn", "Surrender", "CreateGroup"];

		IEnumerable<LobbyOption> ILobbyOptions.LobbyOptions(MapPreview map)
		{
			yield return new LobbyBooleanOption(map, "turnbased", CheckboxLabel, CheckboxDescription,
				CheckboxVisible, CheckboxDisplayOrder, CheckboxEnabled, CheckboxLocked);

			var lengths = TurnLengths.ToDictionary(l => l.ToStringInvariant(), l => $"{l}s");
			yield return new DependentLobbyOption(map, "turnlength", TurnLengthDropdownLabel, TurnLengthDropdownDescription,
				TurnLengthDropdownVisible, TurnLengthDropdownDisplayOrder, lengths, TurnLength.ToStringInvariant(), TurnLengthDropdownLocked, "turnbased");

			var limits = PlanningTimeLimits.ToDictionary(l => l.ToStringInvariant(), l => l == 0 ? FluentProvider.GetMessage(NoPlanningLimit) : $"{l}s");
			yield return new DependentLobbyOption(map, "planningtime", PlanningTimeDropdownLabel, PlanningTimeDropdownDescription,
				PlanningTimeDropdownVisible, PlanningTimeDropdownDisplayOrder, limits, PlanningTimeLimit.ToStringInvariant(), PlanningTimeDropdownLocked, "turnbased");

			var setups = SetupTimes.ToDictionary(m => m.ToStringInvariant(),
				m => m == 0 ? FluentProvider.GetMessage(NoSetupTime) : FluentProvider.GetMessage(SetupTimeOption, "minutes", m));
			yield return new DependentLobbyOption(map, "setuptime", SetupTimeDropdownLabel, SetupTimeDropdownDescription,
				SetupTimeDropdownVisible, SetupTimeDropdownDisplayOrder, setups, SetupTime.ToStringInvariant(), SetupTimeDropdownLocked, "turnbased");
		}

		public override object Create(ActorInitializer init) { return new TurnManager(init.World, this); }
	}

	public class TurnManager : ITick, ITickWhilePaused, IWorldLoaded, IValidateOrder, INotifyPlayerDisconnected, IChatCommand, IRenderAnnotations, ISync
	{
		public const string EndTurnOrder = "EndTurn";

		/// <summary>Planning only: drops the player's last planned placement of TargetString. Never reaches a trait.</summary>
		public const string UnplanPlacementOrder = "UnplanPlacement";

		[FluentReference]
		const string EndTurnDescription = "description-end-turn";

		[FluentReference("minutes")]
		const string SetupStartedNotice = "notification-setup-started";

		[FluentReference("seconds")]
		const string SetupEndingNotice = "notification-setup-ending";

		[FluentReference]
		const string SetupOverNotice = "notification-setup-over";

		/// <summary>
		/// After the planning time runs out, late players' orders still in transit (issued a few net frames
		/// earlier, before their clock showed 0) are held for this long before the turn is auto-ended.
		/// </summary>
		const int PlanningGraceMilliseconds = 1000;

		readonly TurnManagerInfo info;
		readonly List<(int ClientId, Order Order)> heldOrders = [];
		readonly HashSet<Player> submitted = [];
		readonly HashSet<Player> disconnected = [];
		readonly World world;
		OrderManager orderManager;
		int turnLengthTicks;
		int planningLimitTicks;
		int blockedThisTurn;

		public bool Enabled { get; }

		public TurnPhase Phase { get; private set; }

		[VerifySync]
		public int TurnNumber { get; private set; }

		[VerifySync]
		int ticksLeftInPhase;

		[VerifySync]
		bool setupAnnounced;

		// Read by the sync hash through [VerifySync], which the unused-member analyzer can't see
#pragma warning disable IDE0051
		[VerifySync]
		bool IsPlanning => Phase == TurnPhase.Planning;

		[VerifySync]
		bool IsSetup => Phase == TurnPhase.Setup;

		[VerifySync]
		int HeldOrderCount => heldOrders.Count;

		[VerifySync]
		int SubmittedCount => submitted.Count;
#pragma warning restore IDE0051

		public TurnManager(World world, TurnManagerInfo info)
		{
			this.info = info;
			this.world = world;

			// Decided at construction so UI loaded during WorldLoaded can rely on it
			Enabled = world.LobbyInfo.GlobalSettings.OptionOrDefault("turnbased", info.CheckboxEnabled);
		}

		/// <summary>Real-time setup before turn 1 (orders apply at once).</summary>
		public bool InSetup => Phase == TurnPhase.Setup;

		/// <summary>True when the host set a planning time limit.</summary>
		public bool HasPlanningLimit => planningLimitTicks > 0;

		/// <summary>Length of the Setup phase in ticks (0 = no setup).</summary>
		public int SetupLength { get; private set; }

		/// <summary>Ticks left in the current phase, for UI (Planning: only when there is a limit).</summary>
		public int TicksLeftInPhase => Math.Max(0, ticksLeftInPhase);

		/// <summary>Players that must still press End Turn before Execution can start.</summary>
		public IEnumerable<Player> PlayersToWaitFor => world.Players.Where(p => MustSubmit(p) && !submitted.Contains(p));

		public bool HasSubmitted(Player p) => submitted.Contains(p);

		public bool IsDisconnected(Player p) => disconnected.Contains(p);

		/// <summary>
		/// What the player has planned this turn: the unit and player orders that will still matter when released,
		/// plus each change the held production orders make to a queue (a build added, a queued item cancelled,
		/// an item put on hold or resumed). Clicks that cancel each other out count for nothing.
		/// </summary>
		public int PlannedOrderCount(Player p) => EffectivePlannedOrders(p).Count() + PlannedProductionChanges(p);

		static readonly HashSet<string> ProductionOrders = ["StartProduction", "CancelProduction", "PauseProduction"];

		int PlannedProductionChanges(Player p)
		{
			var keys = heldOrders.Select(h => h.Order)
				.Where(o => ProductionOrders.Contains(o.OrderString) && o.Subject.Owner == p && o.TargetString != null)
				.Select(o => (o.Subject, o.TargetString))
				.Distinct();

			var changes = 0;
			foreach (var (queueActor, item) in keys)
			{
				var after = SimulateQueue(queueActor, item);
				var realBefore = SimulateQueue(queueActor, item, applyStarts: false, applyCancels: false).Count(e => !e.Planned);
				var realAfter = after.Where(e => !e.Planned).ToList();
				changes += after.Count(e => e.Planned) + (realBefore - realAfter.Count) + realAfter.Count(e => e.Paused != e.Item.Paused);
			}

			return changes;
		}

		/// <summary>
		/// The player's held unit and player orders that will still matter when released (production orders are counted
		/// by <see cref="PlannedProductionChanges"/>). A unit's later non-queued activity order (a targeted order such as
		/// move or attack, or Stop or Deploy) cancels its earlier activity orders, so those are left out. A Deploy or
		/// Unload that can't happen is left out itself (the world is paused in Planning, so checking now matches the release).
		/// </summary>
		public IEnumerable<Order> EffectivePlannedOrders(Player p)
		{
			var orders = heldOrders.Select(h => h.Order)
				.Where(o => o.Subject.Owner == p && !ProductionOrders.Contains(o.OrderString) && !IsNoOp(o)).ToList();
			var restartAt = new Dictionary<Actor, int>();
			for (var i = 0; i < orders.Count; i++)
				if (IsUnitActivityOrder(orders[i]) && (!orders[i].Queued || orders[i].OrderString == "Sell"))
					restartAt[orders[i].Subject] = i;

			return orders.Where((o, i) => !IsUnitActivityOrder(o) || !restartAt.TryGetValue(o.Subject, out var r) || i >= r);
		}

		/// <summary>A deploy or unload that can't happen now: it returns at release without doing anything.</summary>
		static bool IsNoOp(Order o)
		{
			if (!o.Subject.IsInWorld)
				return false;

			if (o.OrderString == "GrantConditionOnDeploy")
				return !o.Subject.TraitsImplementing<GrantConditionOnDeploy>().Any(g => !g.IsTraitDisabled && !g.IsTraitPaused);

			if (o.Queued)
				return false;

			if (o.OrderString == "DeployTransform")
				return !o.Subject.TraitsImplementing<Transforms>().Any(t => t.CanDeploy());

			if (o.OrderString == "Unload")
				return !o.Subject.TraitsImplementing<Cargo>().Any(c => c.CanUnload());

			return false;
		}

		/// <summary>Targetless orders that replace a unit's current activity (Sell even when queued).</summary>
		static readonly HashSet<string> TargetlessActivityOrders =
			["Stop", "ReturnToBase", "DeployTransform", "GrantConditionOnDeploy", "Unload", "Sell", "Detonate"];

		/// <summary>Targeted orders that don't touch the unit's current activity.</summary>
		static readonly HashSet<string> TargetedNonActivityOrders = ["Disguise", "BeginMinefield", "SetRallyPoint"];

		internal static bool IsUnitActivityOrder(Order o)
		{
			if (!o.Subject.IsInWorld || o.Subject.OccupiesSpace == null
				|| PlacementOrders.Contains(o.OrderString) || TargetedNonActivityOrders.Contains(o.OrderString))
				return false;

			return o.Target.Type != TargetType.Invalid || TargetlessActivityOrders.Contains(o.OrderString);
		}

		/// <summary>
		/// Items per actor type the player's held StartProduction orders will still have in a queue once this turn's
		/// held orders resolve (see <see cref="SimulateQueue"/>).
		/// </summary>
		public Dictionary<string, int> PlannedProductionCounts(Player p)
		{
			var counts = new Dictionary<string, int>();
			var keys = heldOrders.Select(h => h.Order)
				.Where(o => o.OrderString == "StartProduction" && o.Subject.Owner == p && o.TargetString != null)
				.Select(o => (o.Subject, o.TargetString))
				.Distinct();

			foreach (var (queueActor, item) in keys)
			{
				var planned = SimulateQueue(queueActor, item).Count(e => e.Planned);
				if (planned > 0)
					counts[item] = counts.GetValueOrDefault(item) + planned;
			}

			return counts;
		}

		static readonly HashSet<string> PlacementOrders = ["PlaceBuilding", "LineBuild", "PlacePlug"];

		static bool IsPlacementOf(Order order, Player p, string item) =>
			PlacementOrders.Contains(order.OrderString) && order.Subject.Owner == p && order.TargetString == item;

		/// <summary>Ready items of this type in the actor's production queues once this turn's held orders resolve.</summary>
		/// A planned start can still be refused at release (build limit, cash, lost tech), and then a held cancel takes
		/// a ready item instead, so count both ways and keep the lower: this feeds CanPlan.
		public int ReadyAfterPlannedCancels(Actor queueActor, string item) => Math.Min(
			SimulateQueue(queueActor, item).Count(e => !e.Planned && e.Done),
			SimulateQueue(queueActor, item, applyStarts: false).Count(e => e.Done));

		/// <summary>
		/// UI preview: the actor's queue entries of one item type as they will be once this turn's held orders resolve.
		/// </summary>
		public List<PlannedQueueEntry> PreviewQueue(Actor queueActor, string item) => SimulateQueue(queueActor, item);

		/// <summary>
		/// The actor's queue entries of one item type, oldest first, after replaying this turn's held StartProduction,
		/// CancelProduction and PauseProduction orders for it in order, as ProductionQueue resolves them: a start appends
		/// (a priority start, not queued, goes in right after the item in production), a cancel removes the newest entry,
		/// a pause (or resume) applies to the oldest. Build limits and cash are not checked, so this is a preview.
		/// </summary>
		List<PlannedQueueEntry> SimulateQueue(Actor queueActor, string item, bool applyStarts = true, bool applyCancels = true)
		{
			var queues = queueActor.TraitsImplementing<ProductionQueue>().ToList();
			var queue = queues.FirstOrDefault(q => q.AllQueued().Any(i => i.Item == item))
				?? queues.FirstOrDefault(q => q.BuildableItems().Any(b => b.Name == item));
			var all = queue?.AllQueued().ToList() ?? [];
			var entries = all.Where(i => i.Item == item).Select(i => new PlannedQueueEntry(i, i.Paused)).ToList();

			// Whether the item in production (the queue head) is this type: a priority start goes in after it
			var headIsItem = all.Count > 0 ? all[0].Item == item : (bool?)null;

			foreach (var (_, order) in heldOrders)
			{
				if (order.Subject != queueActor || order.TargetString != item)
					continue;

				// ProductionQueue starts and cancels exactly ExtraData items (starts are further capped by limits, not modelled)
				if (order.OrderString == "StartProduction" && applyStarts)
				{
					for (var i = 0; i < order.ExtraData; i++)
					{
						headIsItem ??= true;
						var index = order.Queued || entries.Count == 0 ? entries.Count : headIsItem.Value ? 1 : 0;
						entries.Insert(index, new PlannedQueueEntry(null, false));
					}
				}
				else if (order.OrderString == "CancelProduction" && applyCancels)
				{
					var n = (int)Math.Min(order.ExtraData, (uint)entries.Count);
					entries.RemoveRange(entries.Count - n, n);
				}
				else if (order.OrderString == "PauseProduction" && entries.Count > 0)
					entries[0] = entries[0] with { Paused = order.ExtraData != 0 };
			}

			return entries;
		}

		/// <summary>
		/// UI only: the local player's orders can't be planned now (Execution, or their turn is ended).
		/// Input is then ignored without sounds or markers, so nothing suggests it will happen.
		/// </summary>
		public static bool LocalOrdersLocked(World world)
		{
			var turns = world.WorldActor.TraitOrDefault<TurnManager>();
			var p = world.LocalPlayer;
			return turns != null && turns.Enabled && turns.TurnNumber > 0 && p != null && turns.MustSubmit(p)
				&& (turns.Phase == TurnPhase.Execution || turns.HasSubmitted(p));
		}

		/// <summary>How many placements of this actor type the player planned this turn.</summary>
		public int PlannedPlacements(Player p, string item) => heldOrders.Count(h => IsPlacementOf(h.Order, p, item));

		/// <summary>Players (humans and bots) still in the game. Spectators, defeated and disconnected players never block a turn.</summary>
		public bool MustSubmit(Player p) =>
			p.Playable && !p.NonCombatant && !p.Spectating && p.WinState == WinState.Undefined && !disconnected.Contains(p);

		void IWorldLoaded.WorldLoaded(World w, WorldRenderer wr)
		{
			if (!Enabled)
				return;

			w.ManualPauseDisabled = true;

			var turnLength = Exts.ParseInt32Invariant(w.LobbyInfo.GlobalSettings.OptionOrDefault("turnlength", info.TurnLength.ToStringInvariant()));
			turnLengthTicks = turnLength * 1000 / w.Timestep;

			var planningTime = Exts.ParseInt32Invariant(w.LobbyInfo.GlobalSettings.OptionOrDefault("planningtime", info.PlanningTimeLimit.ToStringInvariant()));
			planningLimitTicks = planningTime * 1000 / w.Timestep;

			var setupMinutes = Exts.ParseInt32Invariant(w.LobbyInfo.GlobalSettings.OptionOrDefault("setuptime", info.SetupTime.ToStringInvariant()));
			SetupLength = setupMinutes * 60 * 1000 / w.Timestep;

			// Shown from the first frame (the first tick announces it); without Setup, turn 1 planning starts after that tick
			if (SetupLength > 0)
			{
				Phase = TurnPhase.Setup;
				ticksLeftInPhase = SetupLength;
			}

			var console = w.WorldActor.TraitOrDefault<ChatCommands>();
			if (console != null)
			{
				console.RegisterCommand("endturn", this);
				w.WorldActor.TraitOrDefault<HelpCommand>()?.RegisterHelp("endturn", EndTurnDescription);
			}

			// Planning starts after the first tick (see ITick): shroud, starting units, etc. initialize on it
		}

		/// <summary>Called when a player's EndTurn order resolves (synced).</summary>
		public void Submit(Player p)
		{
			if (!Enabled || Phase != TurnPhase.Planning || !MustSubmit(p) || !submitted.Add(p))
				return;

			Log.Write("debug", $"[turns] turn {TurnNumber}: {p.ResolvedPlayerName} ended turn");
		}

		void StartPlanning()
		{
			if (blockedThisTurn > 0)
				Log.Write("debug", $"[turns] turn {TurnNumber}: blocked {blockedThisTurn} orders during execution");

			Phase = TurnPhase.Planning;
			TurnNumber++;
			submitted.Clear();
			blockedThisTurn = 0;
			ticksLeftInPhase = planningLimitTicks;
			world.SetSimulationPause(true);
			Log.Write("debug", $"[turns] turn {TurnNumber} planning (world tick {world.WorldTick})");
			Sync.RunUnsynced(world, AlertPlanning);

			// At frame end, so every player trait has ticked this frame first
			var turn = TurnNumber;
			world.AddFrameEndTask(w =>
			{
				foreach (var p in w.Players)
					foreach (var t in p.PlayerActor.TraitsImplementing<INotifyTurnPlanning>())
						t.PlanningStarted(p.PlayerActor, turn);
			});
		}

		/// <summary>Automated sessions (agent, test runs) set this so the window doesn't flash every turn.</summary>
		public static bool SuppressAlerts;

		// Local only: the planning phase reached while catching up on a loaded save is announced once loading ends
		bool alertAfterLoad;

		// Local only (not synced): tell a player who looked away, e.g. at their editor, that it's time to plan
		void AlertPlanning()
		{
			// Catching up on a loaded save: only the phase it resumes in is announced, from TickWhilePaused
			alertAfterLoad = world.IsLoadingGameSave;

			// Not for replays, or anyone with nothing to plan (spectators, defeated players)
			if (alertAfterLoad || SuppressAlerts || world.IsReplay || !Game.Settings.Game.TurnAlert ||
				world.LocalPlayer == null || !MustSubmit(world.LocalPlayer) || HasSubmitted(world.LocalPlayer))
				return;

			if (info.PlanningNotification != null)
				Game.Sound.PlayNotification(world.Map.Rules, null, "Sounds", info.PlanningNotification, null);

			Game.Renderer?.RequestAttention();
		}

		// Render-only: the activities that player orders started, so the planning overlay draws only those, not what units do
		// on their own (auto-attack chases, walking home, harvesting). Never read by the simulation.
		readonly Dictionary<Activity, Actor> orderedActivities = [];

		static Activity LastActivity(Actor a)
		{
			var act = a.CurrentActivity;
			while (act?.NextActivity != null)
				act = act.NextActivity;

			return act;
		}

		void StartExecution()
		{
			foreach (var (act, actor) in orderedActivities.ToList())
				if (act.State == ActivityState.Done || actor.IsDead)
					orderedActivities.Remove(act);

			Phase = TurnPhase.Execution;
			ticksLeftInPhase = turnLengthTicks;
			world.SetSimulationPause(false);

			var released = 0;
			foreach (var (clientId, order) in heldOrders)
			{
				// Same checks UnitOrders.ResolveOrder applies, skipping this gate
				if (order.Subject == null || order.Subject.IsDead)
					continue;

				if (world.OrderValidators.All(v => v == this || v.OrderValidation(orderManager, world, clientId, order)))
				{
					var lastBefore = LastActivity(order.Subject);
					order.Subject.ResolveOrder(order);
					var lastAfter = LastActivity(order.Subject);
					if (lastAfter != null && lastAfter != lastBefore)
						orderedActivities[lastAfter] = order.Subject;
					released++;
				}
			}

			Log.Write("debug", $"[turns] turn {TurnNumber} execution (world tick {world.WorldTick}): " +
				$"released {released}/{heldOrders.Count} held orders");
			heldOrders.Clear();
		}

		/// <summary>
		/// Refuse at planning time an order that can't work when released: a build the player can't start now,
		/// or a placement beyond the items that are ready (each ready item can be placed once).
		/// </summary>
		bool CanPlan(Order order)
		{
			if (PlacementOrders.Contains(order.OrderString))
			{
				// ExtraData is the actor holding the production queue
				var queueActor = world.GetActorById(order.ExtraData);
				if (queueActor == null || order.TargetString == null)
					return false;

				return ReadyAfterPlannedCancels(queueActor, order.TargetString) > PlannedPlacements(order.Subject.Owner, order.TargetString);
			}

			if (order.OrderString != "StartProduction")
				return true;

			if (order.TargetString == null || !order.Subject.World.Map.Rules.Actors.TryGetValue(order.TargetString, out var unit))
				return false;

			var bi = unit.TraitInfoOrDefault<BuildableInfo>();
			return bi != null && order.Subject.TraitsImplementing<ProductionQueue>()
				.Any(q => q.Enabled && bi.Queue.Contains(q.Info.Type) && q.BuildableItems().Any(b => b.Name == order.TargetString));
		}

		bool IValidateOrder.OrderValidation(OrderManager orderManager, World world, int clientId, Order order)
		{
			// Turn 0 is real time: Setup, or the first tick before turn 1 planning starts
			if (!Enabled || TurnNumber == 0 || info.UngatedOrders.Contains(order.OrderString))
			{
				// A Setup order runs now: note what it starts, so turn 1 planning draws a path still under way
				if (Enabled && TurnNumber == 0 && order.Subject.IsInWorld && IsUnitActivityOrder(order))
				{
					var subject = order.Subject;
					var lastBefore = LastActivity(subject);
					world.AddFrameEndTask(_ =>
					{
						var lastAfter = LastActivity(subject);
						if (lastAfter != null && lastAfter != lastBefore)
							orderedActivities[lastAfter] = subject;
					});
				}

				return true;
			}

			this.orderManager = orderManager;
			var owner = order.Subject.Owner;
			if (Phase == TurnPhase.Planning)
			{
				// Holding returns false, which stops the remaining validators: run them first (e.g. the sender must control the subject)
				if (!world.OrderValidators.All(v => v == this || v.OrderValidation(orderManager, world, clientId, order)))
					return false;

				// A player who already ended their turn is committed
				if (order.OrderString == UnplanPlacementOrder)
				{
					var i = heldOrders.FindLastIndex(h => IsPlacementOf(h.Order, owner, order.TargetString));
					if (!submitted.Contains(owner) && i >= 0)
					{
						heldOrders.RemoveAt(i);
						Log.Write("debug", $"[turns] turn {TurnNumber}: {owner.ResolvedPlayerName} unplanned a {order.TargetString} placement");
					}
				}
				else if (!submitted.Contains(owner) && CanPlan(order))
				{
					heldOrders.Add((clientId, order));
					Log.Write("debug", $"[turns] turn {TurnNumber}: held {order.OrderString} for {order.Subject.Info.Name} " +
						$"(owner {owner.ResolvedPlayerName}, target {order.Target.Type}, item {order.TargetString}, data {order.ExtraData})");
				}

				return false;
			}

			// Execution: nobody's orders are accepted. Bots hold theirs locally until Planning (ModularBot).
			blockedThisTurn++;

			return false;
		}

		void ITick.Tick(Actor self)
		{
			// A finished game stays as EndGame left it: no more phase changes
			if (!Enabled || world.IsGameOver)
				return;

			if (TurnNumber == 0)
			{
				// Setup: real-time play with no gate, then turn 1 planning
				if (SetupLength > 0 && !setupAnnounced)
				{
					setupAnnounced = true;
					TextNotificationsManager.AddSystemLine(FluentProvider.GetMessage(SetupStartedNotice, "minutes", SetupLength * world.Timestep / 60000));
					Log.Write("debug", $"[turns] setup: {SetupLength} ticks of real-time play (world tick {world.WorldTick})");
					return;
				}

				if (Phase == TurnPhase.Setup && --ticksLeftInPhase > 0)
				{
					foreach (var s in new[] { 30, 10 })
						if (ticksLeftInPhase == s * 1000 / world.Timestep)
							TextNotificationsManager.AddSystemLine(FluentProvider.GetMessage(SetupEndingNotice, "seconds", s));

					return;
				}

				if (Phase == TurnPhase.Setup)
					TextNotificationsManager.AddSystemLine(FluentProvider.GetMessage(SetupOverNotice));

				StartPlanning();
				return;
			}

			if (Phase == TurnPhase.Execution && --ticksLeftInPhase <= 0)
				StartPlanning();
		}

		void ITickWhilePaused.TickWhilePaused(Actor self)
		{
			if (!Enabled || Phase != TurnPhase.Planning || world.IsGameOver)
				return;

			if (alertAfterLoad && !world.IsLoadingGameSave)
				Sync.RunUnsynced(world, AlertPlanning);

			// Counted on world ticks while paused, which every client runs in lockstep
			if (planningLimitTicks > 0 && --ticksLeftInPhase <= -PlanningGraceMilliseconds / world.Timestep)
			{
				// Time's up: whoever hasn't ended their turn is submitted with the orders they planned so far
				var late = PlayersToWaitFor.ToList();
				foreach (var p in late)
					submitted.Add(p);

				if (late.Count > 0)
					Log.Write("debug", $"[turns] turn {TurnNumber}: planning time up, auto-ended for " +
						string.Join(", ", late.Select(p => p.ResolvedPlayerName)));
			}

			if (!PlayersToWaitFor.Any())
				StartExecution();
		}

		void INotifyPlayerDisconnected.PlayerDisconnected(Actor self, Player p)
		{
			disconnected.Add(p);

			// Bots run (and end their turns) only on the client that controls them: they leave with it
			foreach (var bot in world.Players.Where(b => b.IsBot))
				if (world.LobbyInfo.ClientWithIndex(bot.ClientIndex)?.BotControllerClientIndex == p.ClientIndex)
					disconnected.Add(bot);
		}

		/// <summary>Planned-orders overlay: the local player's held orders, and the paths its units are still on. Render-only.</summary>
		IEnumerable<IRenderable> IRenderAnnotations.RenderAnnotations(Actor self, WorldRenderer wr)
		{
			if (!Enabled || Phase != TurnPhase.Planning || world.LocalPlayer == null || !Ui.WidgetsVisible)
				yield break;

			var planned = EffectivePlannedOrders(world.LocalPlayer).ToList();
			var lastPoint = new Dictionary<Actor, WPos>();

			// Units still carrying out an earlier order keep doing so next turn: draw that path dimmed, unless a planned
			// order replaces it. What units do on their own (auto-attack, walking home, harvesting) isn't drawn.
			var replaced = planned.Where(o => !o.Queued && (IsUnitActivityOrder(o) || o.OrderString == "Scatter"))
				.Select(o => o.Subject).ToHashSet();
			foreach (var a in world.Actors)
			{
				if (a.Owner != world.LocalPlayer || !a.IsInWorld || a.IsDead || a.CurrentActivity == null ||
					replaced.Contains(a))
					continue;

				var prev = a.CenterPosition;
				for (var act = a.CurrentActivity; act != null; act = act.NextActivity)
				{
					if (act.IsCanceling || !orderedActivities.ContainsKey(act) ||
						(act is FindAndDeliverResources harvest && !harvest.IsGoingToOrderedField))
						continue;

					foreach (var n in act.TargetLineNodes(a))
					{
						if (n.Target.Type == TargetType.Invalid || n.Tile != null)
							continue;

						var pos = n.Target.CenterPosition;
						yield return new TargetLineRenderable([prev, pos], Color.FromArgb(128, n.Color), 1, 2);
						prev = pos;
					}
				}

				// A queued (Shift) planned order runs after this path, so its line starts where the path ends
				lastPoint[a] = prev;
			}

			foreach (var order in planned)
			{
				var subject = order.Subject;

				// Planned building placement: outline the footprint
				if (PlacementOrders.Contains(order.OrderString))
				{
					var bi = world.Map.Rules.Actors[order.TargetString].TraitInfoOrDefault<BuildingInfo>();
					if (bi == null)
						continue;

					foreach (var r in FootprintOutline(bi, world.Map.CellContaining(order.Target.CenterPosition)))
						yield return r;

					continue;
				}

				// Player-actor orders (production, support powers) have no map position
				if (!subject.IsInWorld || subject.OccupiesSpace == null)
					continue;

				// Deploying into a building (e.g. MCV): outline where it will unfold
				if (order.OrderString == "DeployTransform")
				{
					var transforms = subject.Info.TraitInfos<TransformsInfo>().FirstOrDefault(t => t.IntoActor != null);
					var bi = transforms != null ? world.Map.Rules.Actors[transforms.IntoActor].TraitInfoOrDefault<BuildingInfo>() : null;
					if (bi != null)
					{
						foreach (var r in FootprintOutline(bi, subject.Location + transforms.Offset))
							yield return r;

						continue;
					}
				}

				// Orders without a target (stop, ...): a marker on the unit
				if (order.Target.Type == TargetType.Invalid)
				{
					yield return new TargetLineRenderable([subject.CenterPosition, subject.CenterPosition], Color.Yellow, 1, 5);
					continue;
				}

				// A non-queued order replaces earlier ones for the same unit, so restart its path from the unit
				if (!order.Queued || !lastPoint.TryGetValue(subject, out var from))
					from = subject.CenterPosition;

				var to = order.Target.CenterPosition;
				lastPoint[subject] = to;
				var color = order.OrderString.Contains("Attack") ? Color.Red : Color.LimeGreen;
				yield return new TargetLineRenderable([from, to], color, 1, 2);
			}
		}

		IEnumerable<IRenderable> FootprintOutline(BuildingInfo bi, CPos topLeft)
		{
			foreach (var cell in bi.Tiles(topLeft))
			{
				var c = world.Map.CenterOfCell(cell);
				yield return new TargetLineRenderable([
					c + new WVec(-512, -512, 0), c + new WVec(512, -512, 0),
					c + new WVec(512, 512, 0), c + new WVec(-512, 512, 0), c + new WVec(-512, -512, 0)
				], Color.Cyan, 1, 1);
			}
		}

		bool IRenderAnnotations.SpatiallyPartitionable => false;

		void IChatCommand.InvokeCommand(string command, string arg)
		{
			if (command == "endturn" && world.LocalPlayer != null)
				world.IssueOrder(new Order(EndTurnOrder, world.LocalPlayer.PlayerActor, false));
		}
	}
}
