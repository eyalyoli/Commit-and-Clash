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

using System.Collections.Generic;
using System.Linq;
using OpenRA.Graphics;
using OpenRA.Mods.Common.Commands;
using OpenRA.Network;
using OpenRA.Traits;

namespace OpenRA.Mods.Common.Traits
{
	public enum TurnPhase { Planning, Execution }

	[TraitLocation(SystemActors.World)]
	[IncludeStaticFluentReferences(typeof(TurnManager))]
	[Desc("Simultaneous turns (WeGo): a paused Planning phase alternates with a fixed-length Execution phase.",
		"Orders given during Planning are held and applied together when Execution starts.")]
	public class TurnManagerInfo : TraitInfo, ILobbyOptions
	{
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

		[Desc("Length of the Execution phase, in seconds of game time.")]
		public readonly int TurnLengthSeconds = 10;

		[Desc("Orders that bypass the turn gate and resolve immediately.")]
		public readonly HashSet<string> UngatedOrders = ["EndTurn", "Surrender"];

		IEnumerable<LobbyOption> ILobbyOptions.LobbyOptions(MapPreview map)
		{
			yield return new LobbyBooleanOption(map, "turnbased", CheckboxLabel, CheckboxDescription,
				CheckboxVisible, CheckboxDisplayOrder, CheckboxEnabled, CheckboxLocked);
		}

		public override object Create(ActorInitializer init) { return new TurnManager(this); }
	}

	public class TurnManager : ITick, ITickWhilePaused, IWorldLoaded, IValidateOrder, INotifyPlayerDisconnected, IChatCommand, ISync
	{
		public const string EndTurnOrder = "EndTurn";

		[FluentReference]
		const string EndTurnDescription = "description-end-turn";

		readonly TurnManagerInfo info;
		readonly List<(int ClientId, Order Order)> heldOrders = [];
		readonly HashSet<Player> submitted = [];
		readonly HashSet<Player> disconnected = [];
		World world;
		OrderManager orderManager;
		int blockedThisTurn;

		public bool Enabled { get; private set; }

		public TurnPhase Phase { get; private set; }

		[VerifySync]
		public int TurnNumber { get; private set; }

		[VerifySync]
		int ticksLeftInPhase;

		[VerifySync]
		bool IsPlanning => Phase == TurnPhase.Planning;

		[VerifySync]
		int HeldOrderCount => heldOrders.Count;

		[VerifySync]
		int SubmittedCount => submitted.Count;

		public TurnManager(TurnManagerInfo info)
		{
			this.info = info;
		}

		/// <summary>Seconds left in the Execution phase, for UI.</summary>
		public int SecondsLeftInPhase => ticksLeftInPhase * world.Timestep / 1000;

		/// <summary>Players that must still press End Turn before Execution can start.</summary>
		public IEnumerable<Player> PlayersToWaitFor => world.Players.Where(p => MustSubmit(p) && !submitted.Contains(p));

		public bool HasSubmitted(Player p) => submitted.Contains(p);

		/// <summary>Humans who are still in the game. Bots, spectators, defeated and disconnected players never block a turn.</summary>
		bool MustSubmit(Player p) => p.Playable && !p.NonCombatant && !p.IsBot && !p.Spectating && !disconnected.Contains(p);

		void IWorldLoaded.WorldLoaded(World w, WorldRenderer wr)
		{
			world = w;
			Enabled = w.LobbyInfo.GlobalSettings.OptionOrDefault("turnbased", info.CheckboxEnabled);
			if (!Enabled)
				return;

			w.ManualPauseDisabled = true;

			var console = w.WorldActor.TraitOrDefault<ChatCommands>();
			if (console != null)
			{
				console.RegisterCommand("endturn", this);
				w.WorldActor.TraitOrDefault<HelpCommand>()?.RegisterHelp("endturn", EndTurnDescription);
			}

			StartPlanning();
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
				Log.Write("debug", $"[turns] turn {TurnNumber}: blocked {blockedThisTurn} human orders during execution");

			Phase = TurnPhase.Planning;
			TurnNumber++;
			submitted.Clear();
			blockedThisTurn = 0;
			world.SetSimulationPause(true);
			Log.Write("debug", $"[turns] turn {TurnNumber} planning (world tick {world.WorldTick})");
		}

		void StartExecution()
		{
			Phase = TurnPhase.Execution;
			ticksLeftInPhase = info.TurnLengthSeconds * 1000 / world.Timestep;
			world.SetSimulationPause(false);

			var released = 0;
			foreach (var (clientId, order) in heldOrders)
			{
				// Same checks UnitOrders.ResolveOrder applies, skipping this gate
				if (order.Subject == null || order.Subject.IsDead)
					continue;

				if (world.OrderValidators.All(v => v == this || v.OrderValidation(orderManager, world, clientId, order)))
				{
					order.Subject.ResolveOrder(order);
					released++;
				}
			}

			Log.Write("debug", $"[turns] turn {TurnNumber} execution (world tick {world.WorldTick}): " +
				$"released {released}/{heldOrders.Count} held orders");
			heldOrders.Clear();
		}

		bool IValidateOrder.OrderValidation(OrderManager orderManager, World world, int clientId, Order order)
		{
			if (!Enabled || info.UngatedOrders.Contains(order.OrderString))
				return true;

			this.orderManager = orderManager;
			var owner = order.Subject.Owner;
			if (Phase == TurnPhase.Planning)
			{
				// A player who already ended their turn is committed
				if (!submitted.Contains(owner))
					heldOrders.Add((clientId, order));

				return false;
			}

			// Execution: humans are blocked. Until bots get a planning pass, their orders wait for the next Execution.
			if (owner.IsBot)
				heldOrders.Add((clientId, order));
			else
				blockedThisTurn++;

			return false;
		}

		void ITick.Tick(Actor self)
		{
			if (Enabled && Phase == TurnPhase.Execution && --ticksLeftInPhase <= 0)
				StartPlanning();
		}

		void ITickWhilePaused.TickWhilePaused(Actor self)
		{
			if (Enabled && Phase == TurnPhase.Planning && !PlayersToWaitFor.Any())
				StartExecution();
		}

		void INotifyPlayerDisconnected.PlayerDisconnected(Actor self, Player p)
		{
			disconnected.Add(p);
		}

		void IChatCommand.InvokeCommand(string command, string arg)
		{
			if (command == "endturn" && world.LocalPlayer != null)
				world.IssueOrder(new Order(EndTurnOrder, world.LocalPlayer.PlayerActor, false));
		}
	}
}
