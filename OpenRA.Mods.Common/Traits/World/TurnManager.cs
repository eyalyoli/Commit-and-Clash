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
using OpenRA.Graphics;
using OpenRA.Traits;

namespace OpenRA.Mods.Common.Traits
{
	public enum TurnPhase { Planning, Execution }

	[TraitLocation(SystemActors.World)]
	[Desc("Simultaneous turns (WeGo): a paused Planning phase alternates with a fixed-length Execution phase.")]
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

		[Desc("Temporary until End Turn exists: Planning ends automatically after this many seconds.")]
		public readonly int PlanningSeconds = 3;

		IEnumerable<LobbyOption> ILobbyOptions.LobbyOptions(MapPreview map)
		{
			yield return new LobbyBooleanOption(map, "turnbased", CheckboxLabel, CheckboxDescription,
				CheckboxVisible, CheckboxDisplayOrder, CheckboxEnabled, CheckboxLocked);
		}

		public override object Create(ActorInitializer init) { return new TurnManager(this); }
	}

	public class TurnManager : ITick, ITickWhilePaused, IWorldLoaded, ISync
	{
		readonly TurnManagerInfo info;
		World world;

		public bool Enabled { get; private set; }

		public TurnPhase Phase { get; private set; }

		[VerifySync]
		bool IsPlanning => Phase == TurnPhase.Planning;

		[VerifySync]
		public int TurnNumber { get; private set; }

		[VerifySync]
		int ticksLeftInPhase;

		public TurnManager(TurnManagerInfo info)
		{
			this.info = info;
		}

		/// <summary>Seconds left in the current phase, for UI.</summary>
		public int SecondsLeftInPhase => ticksLeftInPhase * world.Timestep / 1000;

		void IWorldLoaded.WorldLoaded(World w, WorldRenderer wr)
		{
			world = w;
			Enabled = w.LobbyInfo.GlobalSettings.OptionOrDefault("turnbased", info.CheckboxEnabled);
			if (!Enabled)
				return;

			w.ManualPauseDisabled = true;
			StartPlanning();
		}

		void StartPlanning()
		{
			Phase = TurnPhase.Planning;
			TurnNumber++;
			ticksLeftInPhase = SecondsToTicks(info.PlanningSeconds);
			world.SetSimulationPause(true);
			Log.Write("debug", $"[turns] turn {TurnNumber} planning (world tick {world.WorldTick})");
		}

		void StartExecution()
		{
			Phase = TurnPhase.Execution;
			ticksLeftInPhase = SecondsToTicks(info.TurnLengthSeconds);
			world.SetSimulationPause(false);
			Log.Write("debug", $"[turns] turn {TurnNumber} execution (world tick {world.WorldTick})");
		}

		int SecondsToTicks(int seconds) => seconds * 1000 / world.Timestep;

		void ITick.Tick(Actor self)
		{
			if (Enabled && Phase == TurnPhase.Execution && --ticksLeftInPhase <= 0)
				StartPlanning();
		}

		void ITickWhilePaused.TickWhilePaused(Actor self)
		{
			if (Enabled && Phase == TurnPhase.Planning && --ticksLeftInPhase <= 0)
				StartExecution();
		}
	}
}
