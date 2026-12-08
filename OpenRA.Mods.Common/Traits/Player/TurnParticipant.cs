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

using OpenRA.Traits;

namespace OpenRA.Mods.Common.Traits
{
	[TraitLocation(SystemActors.Player)]
	[Desc("Resolves the player's EndTurn order for the world's " + nameof(TurnManager) + ".")]
	public class TurnParticipantInfo : TraitInfo<TurnParticipant> { }

	public class TurnParticipant : IResolveOrder
	{
		void IResolveOrder.ResolveOrder(Actor self, Order order)
		{
			if (order.OrderString == TurnManager.EndTurnOrder)
				self.World.WorldActor.TraitOrDefault<TurnManager>()?.Submit(self.Owner);
		}
	}
}
