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

using System.Linq;
using OpenRA.Mods.Common.Traits;
using OpenRA.Primitives;
using OpenRA.Widgets;

namespace OpenRA.Mods.Common.Widgets.Logic
{
	/// <summary>Loads TURN_STATUS_PANEL into this widget when simultaneous turns are enabled.</summary>
	public class LoadTurnStatusLogic : ChromeLogic
	{
		[ObjectCreator.UseCtor]
		public LoadTurnStatusLogic(Widget widget, World world)
		{
			var turnManager = world.WorldActor.TraitOrDefault<TurnManager>();
			if (turnManager != null && turnManager.Enabled)
			{
				Game.LoadWidget(world, "TURN_STATUS_PANEL", widget, []);
				Game.LoadWidget(world, "TURN_COUNTDOWN", widget, []);
			}
		}
	}

	/// <summary>Big center-screen countdown: shown when Setup starts and for its last seconds.</summary>
	public class TurnCountdownLogic : ChromeLogic
	{
		[FluentReference]
		const string SetupTitle = "label-turn-countdown-setup";

		[FluentReference]
		const string EndingTitle = "label-turn-countdown-ending";

		const int ShowAtStartSeconds = 5;
		const int ShowAtEndSeconds = 10;

		[ObjectCreator.UseCtor]
		public TurnCountdownLogic(Widget widget, World world)
		{
			var turns = world.WorldActor.Trait<TurnManager>();
			int SecondsLeft() => (turns.TicksLeftInPhase * world.Timestep + 999) / 1000;
			bool Starting() => (turns.SetupLength - turns.TicksLeftInPhase) * world.Timestep < ShowAtStartSeconds * 1000;

			widget.IsVisible = () => turns.InSetup && (Starting() || SecondsLeft() <= ShowAtEndSeconds);

			var setupTitle = FluentProvider.GetMessage(SetupTitle);
			var endingTitle = FluentProvider.GetMessage(EndingTitle);
			var title = widget.Get<LabelWidget>("TITLE");
			title.GetText = () => Starting() ? setupTitle : endingTitle;
			title.GetColor = () => Color.FromArgb(120, 200, 255);

			var count = widget.Get<LabelWidget>("COUNT");
			count.GetText = () => SecondsLeft() <= ShowAtEndSeconds
				? SecondsLeft().ToString(System.Globalization.CultureInfo.InvariantCulture)
				: WidgetUtils.FormatTime(turns.TicksLeftInPhase, world.Timestep);
			count.GetColor = () => SecondsLeft() <= 3 ? Color.FromArgb(255, 90, 60) : Color.White;
		}
	}

	public class TurnStatusLogic : ChromeLogic
	{
		[FluentReference("turn")]
		const string PlanningTitle = "label-turn-planning";

		[FluentReference("turn")]
		const string ExecutingTitle = "label-turn-executing";

		[FluentReference("time")]
		const string TimeLeft = "label-turn-time-left";

		[FluentReference]
		const string NoTimeLimit = "label-turn-no-time-limit";

		[FluentReference("count")]
		const string PlannedOrders = "label-turn-planned-orders";

		[FluentReference("items")]
		const string PlannedBuilds = "label-turn-planned-builds";

		[FluentReference]
		const string StatusReady = "label-turn-player-ready";

		[FluentReference]
		const string StatusPlanning = "label-turn-player-planning";

		[FluentReference]
		const string StatusOut = "label-turn-player-out";

		[FluentReference]
		const string EndTurn = "button-end-turn";

		[FluentReference]
		const string Waiting = "button-end-turn-waiting";

		[FluentReference]
		const string SetupTitle = "label-turn-setup";

		[FluentReference("time")]
		const string SetupTimeLeft = "label-turn-setup-time-left";

		static readonly Color SetupColor = Color.FromArgb(120, 200, 255);
		static readonly Color PlanningColor = Color.FromArgb(255, 220, 60);
		static readonly Color ExecutingColor = Color.FromArgb(90, 230, 90);
		static readonly Color InactiveColor = Color.FromArgb(150, 150, 150);

		const int RowGap = 6;
		const int BottomPadding = 12;

		readonly Widget panel;
		readonly Widget phaseLabel;
		readonly Widget[] rows;
		readonly Widget players;
		readonly Widget endTurn;

		[ObjectCreator.UseCtor]
		public TurnStatusLogic(Widget widget, World world)
		{
			panel = widget;
			phaseLabel = widget.Get("PHASE");
			var turns = world.WorldActor.Trait<TurnManager>();
			bool IsPlanning() => turns.Phase == TurnPhase.Planning;

			var phase = widget.Get<LabelWidget>("PHASE");
			phase.GetText = () => turns.InSetup ? FluentProvider.GetMessage(SetupTitle)
				: FluentProvider.GetMessage(IsPlanning() ? PlanningTitle : ExecutingTitle, "turn", turns.TurnNumber);
			phase.GetColor = () => turns.InSetup ? SetupColor : IsPlanning() ? PlanningColor : ExecutingColor;

			var noTimeLimit = FluentProvider.GetMessage(NoTimeLimit);
			var time = widget.Get<LabelWidget>("TIME");
			time.GetText = () => turns.InSetup
				? FluentProvider.GetMessage(SetupTimeLeft, "time", WidgetUtils.FormatTime(turns.TicksLeftInPhase, world.Timestep))
				: IsPlanning() && !turns.HasPlanningLimit
				? noTimeLimit
				: FluentProvider.GetMessage(TimeLeft, "time", WidgetUtils.FormatTime(turns.TicksLeftInPhase, world.Timestep));

			var orders = widget.Get<LabelWidget>("ORDERS");
			orders.IsVisible = () => IsPlanning() && world.LocalPlayer != null && turns.MustSubmit(world.LocalPlayer);
			orders.GetText = () => FluentProvider.GetMessage(PlannedOrders, "count", turns.PlannedOrderCount(world.LocalPlayer));

			var builds = widget.Get<LabelWidget>("BUILDS");
			var buildsFont = Game.Renderer.Fonts[builds.Font];
			string BuildNames()
			{
				// "Power Plant x2, Rifle Infantry", cut to the panel width
				var names = turns.PlannedProductionCounts(world.LocalPlayer).Select(kv =>
				{
					var tooltip = world.Map.Rules.Actors[kv.Key].TraitInfos<TooltipInfo>().FirstOrDefault(t => t.EnabledByDefault);
					var name = tooltip != null ? FluentProvider.GetMessage(tooltip.Name) : kv.Key;
					return kv.Value > 1 ? $"{name} x{kv.Value}" : name;
				});

				var text = FluentProvider.GetMessage(PlannedBuilds, "items", string.Join(", ", names));
				return WidgetUtils.TruncateText(text, builds.Bounds.Width, buildsFont);
			}

			builds.IsVisible = () => orders.IsVisible() && turns.PlannedProductionCounts(world.LocalPlayer).Count > 0;
			builds.GetText = BuildNames;

			// One row per player in the match
			var statusReady = FluentProvider.GetMessage(StatusReady);
			var statusPlanning = FluentProvider.GetMessage(StatusPlanning);
			var statusOut = FluentProvider.GetMessage(StatusOut);

			var list = widget.Get("PLAYERS");
			var template = list.Get<LabelWidget>("PLAYER_TEMPLATE");
			list.RemoveChildren();

			var y = 0;
			foreach (var player in world.Players.Where(p => p.Playable && !p.NonCombatant))
			{
				var row = (LabelWidget)template.Clone();
				row.Bounds.Y = y;
				y += template.Bounds.Height;

				string Status()
				{
					if (!turns.MustSubmit(player))
						return statusOut;

					if (!IsPlanning())
						return "";

					return turns.HasSubmitted(player) ? statusReady : statusPlanning;
				}

				row.GetText = () => $"{player.ResolvedPlayerName}   {Status()}";
				row.GetColor = () =>
				{
					if (!turns.MustSubmit(player))
						return InactiveColor;

					if (!IsPlanning())
						return player.Color;

					return turns.HasSubmitted(player) ? ExecutingColor : PlanningColor;
				};

				list.AddChild(row);
			}

			list.Bounds.Height = y;
			players = list;
			rows = [time, orders, builds];

			var endTurn = widget.Get<ButtonWidget>("END_TURN");
			this.endTurn = endTurn;

			var endTurnText = FluentProvider.GetMessage(EndTurn);
			var waitingText = FluentProvider.GetMessage(Waiting);
			bool LocalPlayerSubmitted() => turns.HasSubmitted(world.LocalPlayer);

			endTurn.IsVisible = () => !turns.InSetup && world.LocalPlayer != null && turns.MustSubmit(world.LocalPlayer);
			endTurn.IsDisabled = () => !IsPlanning() || LocalPlayerSubmitted();
			endTurn.GetText = () => LocalPlayerSubmitted() ? waitingText : endTurnText;
			endTurn.OnClick = () => world.IssueOrder(new Order(TurnManager.EndTurnOrder, world.LocalPlayer.PlayerActor, false));

			// Lay out once now, so the first frame doesn't draw before the first Tick
			Tick();
		}

		/// <summary>Stack the visible rows under the title, so hidden ones leave no gap.</summary>
		public override void Tick()
		{
			var y = phaseLabel.Bounds.Bottom;
			foreach (var row in rows)
			{
				if (!row.IsVisible())
					continue;

				row.Bounds.Y = y;
				y = row.Bounds.Bottom;
			}

			players.Bounds.Y = y + RowGap;
			y = players.Bounds.Bottom;
			if (endTurn.IsVisible())
			{
				endTurn.Bounds.Y = y + RowGap;
				y = endTurn.Bounds.Bottom;
			}

			panel.Bounds.Height = y + BottomPadding;
		}
	}
}
