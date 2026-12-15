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
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using OpenRA.Activities;
using OpenRA.Primitives;
using OpenRA.Traits;

namespace OpenRA.Mods.Common.Traits
{
	public enum UnitStance { HoldFire, ReturnFire, Defend, AttackAnything }

	[RequireExplicitImplementation]
	public interface IActivityNotifyStanceChanged : IActivityInterface
	{
		void StanceChanged(Actor self, AutoTarget autoTarget, UnitStance oldStance, UnitStance newStance);
	}

	[RequireExplicitImplementation]
	public interface INotifyStanceChanged
	{
		void StanceChanged(Actor self, AutoTarget autoTarget, UnitStance oldStance, UnitStance newStance);
	}

	[Desc("The actor will automatically engage the enemy when it is in range.")]
	public class AutoTargetInfo : ConditionalTraitInfo, Requires<AttackBaseInfo>, IEditorActorOptions
	{
		[Desc("It will try to hunt down the enemy if it is set to AttackAnything.")]
		public readonly bool AllowMovement = true;

		[Desc("It will try to pivot to face the enemy if stance is not HoldFire.")]
		public readonly bool AllowTurning = true;

		[Desc("Scan for new targets when idle.")]
		public readonly bool ScanOnIdle = true;

		[Desc("Set to a value >1 to override weapons maximum range for this.")]
		public readonly int ScanRadius = -1;

		[Desc("Possible values are HoldFire, ReturnFire, Defend and AttackAnything.",
			"Used for computer-controlled players, both Lua-scripted and regular Skirmish AI alike.")]
		public readonly UnitStance InitialStanceAI = UnitStance.AttackAnything;

		[Desc("Possible values are HoldFire, ReturnFire, Defend and AttackAnything. Used for human players.")]
		public readonly UnitStance InitialStance = UnitStance.Defend;

		[Desc("Turn mode: how far a human player's ground unit or ship fights away from where it last stopped on the player's order.",
			"It only picks targets this close to that point, stops chasing past it, and walks back once the fight is over.")]
		public readonly WDist TurnLeashRange = WDist.FromCells(6);

		[GrantedConditionReference]
		[Desc("The condition to grant to self while in the HoldFire stance.")]
		public readonly string HoldFireCondition = null;

		[GrantedConditionReference]
		[Desc("The condition to grant to self while in the ReturnFire stance.")]
		public readonly string ReturnFireCondition = null;

		[GrantedConditionReference]
		[Desc("The condition to grant to self while in the Defend stance.")]
		public readonly string DefendCondition = null;

		[GrantedConditionReference]
		[Desc("The condition to grant to self while in the AttackAnything stance.")]
		public readonly string AttackAnythingCondition = null;

		[FieldLoader.Ignore]
		public FrozenDictionary<UnitStance, string> ConditionByStance = FrozenDictionary<UnitStance, string>.Empty;

		[Desc("Allow the player to change the unit stance.")]
		public readonly bool EnableStances = true;

		[Desc("Ticks to wait until next AutoTarget: attempt.")]
		public readonly int MinimumScanTimeInterval = 3;

		[Desc("Ticks to wait until next AutoTarget: attempt.")]
		public readonly int MaximumScanTimeInterval = 8;

		[Desc("Display order for the stance dropdown in the map editor")]
		public readonly int EditorStanceDisplayOrder = 1;

		public override object Create(ActorInitializer init) { return new AutoTarget(init, this); }

		public override void RulesetLoaded(Ruleset rules, ActorInfo info)
		{
			base.RulesetLoaded(rules, info);

			var conditionByStance = new Dictionary<UnitStance, string>();
			if (HoldFireCondition != null)
				conditionByStance[UnitStance.HoldFire] = HoldFireCondition;

			if (ReturnFireCondition != null)
				conditionByStance[UnitStance.ReturnFire] = ReturnFireCondition;

			if (DefendCondition != null)
				conditionByStance[UnitStance.Defend] = DefendCondition;

			if (AttackAnythingCondition != null)
				conditionByStance[UnitStance.AttackAnything] = AttackAnythingCondition;

			ConditionByStance = conditionByStance.ToFrozenDictionary();
		}

		IEnumerable<EditorActorOption> IEditorActorOptions.ActorOptions(ActorInfo ai, World world)
		{
			// Indexed by UnitStance
			var stances = new[] { "holdfire", "returnfire", "defend", "attackanything" };

			var labels = new Dictionary<string, string>()
			{
				{ "holdfire", "Hold Fire" },
				{ "returnfire", "Return Fire" },
				{ "defend", "Defend" },
				{ "attackanything", "Attack Anything" },
			};

			yield return new EditorActorDropdown("Stance", EditorStanceDisplayOrder, _ => labels,
				(actor, _) =>
				{
					var init = actor.GetInitOrDefault<StanceInit>(this);
					var botOwned = actor.Owner.Bot != null || !actor.Owner.Playable;
					var stance = init?.Value;
					stance ??= botOwned ? InitialStanceAI : InitialStance;
					return stances[(int)stance];
				},
				(actor, value) => actor.ReplaceInit(new StanceInit(this, (UnitStance)stances.IndexOf(value))));
		}
	}

	public class AutoTarget : ConditionalTrait<AutoTargetInfo>, INotifyIdle, INotifyDamage, ITick, IResolveOrder, ISync, INotifyOwnerChanged
	{
		public readonly IEnumerable<AttackBase> ActiveAttackBases;

		readonly bool allowMovement;

		[VerifySync]
		int nextScanTime = 0;

		public UnitStance Stance { get; private set; }
		public bool AllowMove => allowMovement && Stance > UnitStance.Defend;

		[VerifySync]
		public Actor Aggressor;

		// Turn mode leash: Ordered = no home yet (after a player order or spawn), AtHome = idle at home,
		// Engaged = fighting on its own, Returning = walking back home.
		enum LeashState { Ordered, AtHome, Engaged, Returning }

		// A chase cut off by the leash leaves the unit firing without chasing for this long (5 s at normal speed),
		// so a target it can only reach by a detour past the leash doesn't keep it walking back and forth
		const int LeashCooldownTicks = 125;

		static readonly WDist TeleportDistance = WDist.FromCells(2);

		[VerifySync]
		bool leashed;
		LeashState leashState;
		WPos homePosition;
		[VerifySync]
		CPos homeCell;
		[VerifySync]
		int leashCooldown;

		// The auto-target attack that may move the unit; the leash cuts only this one off
		Activity chaseActivity;

		// Position last tick, to notice a teleport (e.g. Chronoshift), which gives the unit a new home
		WPos lastPosition;

		// NOT SYNCED: do not refer to this anywhere other than UI code
		public UnitStance PredictedStance;
		IOverrideAutoTarget[] overrideAutoTarget;
		INotifyStanceChanged[] notifyStanceChanged;
		IEnumerable<AutoTargetPriorityInfo> activeTargetPriorities;
		int conditionToken = Actor.InvalidConditionToken;

		public void SetStance(Actor self, UnitStance value)
		{
			if (Stance == value)
				return;

			var oldStance = Stance;
			Stance = PredictedStance = value;
			ApplyStanceCondition(self);

			foreach (var nsc in notifyStanceChanged)
				nsc.StanceChanged(self, this, oldStance, Stance);

			if (self.CurrentActivity != null)
				foreach (var a in self.CurrentActivity.ActivitiesImplementing<IActivityNotifyStanceChanged>())
					a.StanceChanged(self, this, oldStance, Stance);
		}

		void ApplyStanceCondition(Actor self)
		{
			if (conditionToken != Actor.InvalidConditionToken)
				conditionToken = self.RevokeCondition(conditionToken);

			if (Info.ConditionByStance.TryGetValue(Stance, out var condition))
				conditionToken = self.GrantCondition(condition);
		}

		public AutoTarget(ActorInitializer init, AutoTargetInfo info)
			: base(info)
		{
			var self = init.Self;
			ActiveAttackBases = self.TraitsImplementing<AttackBase>().ToArray().Where(t => !t.IsTraitDisabled);

			Stance = init.GetValue<StanceInit, UnitStance>(DefaultStance(self, info));

			PredictedStance = Stance;

			allowMovement = Info.AllowMovement && self.TraitOrDefault<IMove>() != null;
		}

		static UnitStance DefaultStance(Actor self, AutoTargetInfo info)
		{
			if (self.Owner.IsBot || !self.Owner.Playable)
				return info.InitialStanceAI;

			// Turn mode: the player can't react during execution, so mobile combat units on Defend engage on their own like the AI's.
			// Kept on their stance: defenses (no shots wasted on structures), healers and repairers (no AttackAnything
			// target list, so they would wander off to any damaged ally) and other stances (e.g. a Phase Tank's HoldFire).
			var turnBased = self.World.WorldActor?.TraitOrDefault<TurnManager>()?.Enabled ?? false;
			var mobileCombat = self.Info.HasTraitInfo<MobileInfo>() && info.AttackAnythingCondition != null;
			return turnBased && mobileCombat && info.InitialStance == UnitStance.Defend ? UnitStance.AttackAnything : info.InitialStance;
		}

		// Only a human player's ground units and ships in turn mode, where the player can't react during execution
		static bool IsLeashed(Actor self) =>
			!self.Owner.IsBot && self.Owner.Playable && self.Info.HasTraitInfo<MobileInfo>() &&
			(self.World.WorldActor?.TraitOrDefault<TurnManager>()?.Enabled ?? false);

		bool HasHome => leashed && leashState != LeashState.Ordered;

		/// <summary>Turn mode leash: where the unit returns after fighting on its own, if it has one (UI and agent API).</summary>
		public CPos? LeashHome => HasHome ? homeCell : null;

		bool IsNearHome(WPos pos) => (pos - homePosition).HorizontalLengthSquared <= Info.TurnLeashRange.LengthSquared;

		// Whether the unit may move to attack now: leashed units only chase from inside the leash, and not right after a chase was cut off
		bool CanChase(Actor self) => AllowMove && (!HasHome || (leashCooldown <= 0 && IsNearHome(self.CenterPosition)));

		void SetHomeIfIdle(Actor self)
		{
			if (leashed && leashState == LeashState.Ordered && self.IsIdle)
			{
				homePosition = self.CenterPosition;
				homeCell = self.Location;
				leashState = LeashState.AtHome;
			}
		}

		// Called when idle: after a fight, find the next target near home or walk back. Returns true when it walked back.
		bool TickLeash(Actor self)
		{
			chaseActivity = null;
			SetHomeIfIdle(self);
			if (!HasHome)
				return false;

			if (leashState == LeashState.Returning)
			{
				// The way home was blocked short of the leash: where it stands becomes its home, so it doesn't sit there unable to fight
				if (!IsNearHome(self.CenterPosition))
				{
					homePosition = self.CenterPosition;
					homeCell = self.Location;
				}

				leashState = LeashState.AtHome;
				return false;
			}

			if (leashState != LeashState.Engaged)
				return false;

			// Still near home: take on the next enemy close by, if its stance looks for targets.
			// A unit pulled off its chase walks back first.
			if (IsNearHome(self.CenterPosition) && Info.ScanOnIdle && Stance >= UnitStance.Defend)
			{
				// Wait for the next scan, so an attack that ends at once doesn't rescan every tick
				if (nextScanTime > 0)
					return true;

				var canChase = CanChase(self);
				var target = ScanForTarget(self, canChase, Info.AllowTurning && Stance > UnitStance.HoldFire);

				// Walks home instead if no attack could be queued
				if (target.Type != TargetType.Invalid && Attack(self, target, canChase))
					return true;
			}

			if (self.Location == homeCell)
			{
				leashState = LeashState.AtHome;
				return false;
			}

			leashState = LeashState.Returning;
			self.QueueActivity(false, self.Trait<IMove>().MoveTo(homeCell, 0));
			return true;
		}

		protected override void Created(Actor self)
		{
			leashed = IsLeashed(self);
			lastPosition = self.CenterPosition;

			// AutoTargetPriority and their Priorities are fixed - so we can safely cache them with ToArray.
			// IsTraitEnabled can change over time, and so must appear after the ToArray so it gets re-evaluated each time.
			activeTargetPriorities =
				self.TraitsImplementing<AutoTargetPriority>()
					.OrderByDescending(ati => ati.Info.Priority).ToArray()
					.Where(t => !t.IsTraitDisabled).Select(atp => atp.Info);

			overrideAutoTarget = self.TraitsImplementing<IOverrideAutoTarget>().ToArray();
			notifyStanceChanged = self.TraitsImplementing<INotifyStanceChanged>().ToArray();
			ApplyStanceCondition(self);

			base.Created(self);
		}

		void INotifyOwnerChanged.OnOwnerChanged(Actor self, Player oldOwner, Player newOwner)
		{
			SetStance(self, DefaultStance(self, Info));
			leashed = IsLeashed(self);
			leashState = LeashState.Ordered;
			chaseActivity = null;
		}

		void IResolveOrder.ResolveOrder(Actor self, Order order)
		{
			if (order.OrderString == "SetUnitStance")
			{
				if (Info.EnableStances)
					SetStance(self, (UnitStance)order.ExtraData);
			}
			else if (TurnManager.IsUnitActivityOrder(order) || order.OrderString == "Scatter")
			{
				// A player order that moves or busies the unit (queued too): its new home is wherever it ends up
				leashState = LeashState.Ordered;
			}
		}

		void INotifyDamage.Damaged(Actor self, AttackInfo e)
		{
			if (IsTraitDisabled || Stance < UnitStance.ReturnFire)
				return;

			// A unit walking home after a fight still fires back
			var returning = leashed && leashState == LeashState.Returning;
			if (!self.IsIdle && !returning)
				return;

			// Don't retaliate against healers
			if (e.Damage.Value < 0)
				return;

			var attacker = e.Attacker;
			if (attacker.Disposed)
				return;

			// Don't change targets when there is a target overriding auto-targeting
			foreach (var oat in overrideAutoTarget)
				if (oat.TryGetAutoTargetOverride(self, out _))
					return;

			if (!attacker.IsInWorld)
			{
				// If the aggressor is in a transport, then attack the transport instead
				var passenger = attacker.TraitOrDefault<Passenger>();
				if (passenger != null && passenger.Transport != null)
					attacker = passenger.Transport;
			}

			// Not a lot we can do about things we can't hurt... although maybe we should automatically run away?
			// Checked before anything reads the attacker's position: it also rules out attackers without one (e.g. the world actor).
			var attackerAsTarget = Target.FromActor(attacker);
			if (!ActiveAttackBases.Any(a => a.HasAnyValidWeapons(attackerAsTarget)))
				return;

			// Leashed: only chase from inside the leash, never while walking home, and only an attacker near home
			SetHomeIfIdle(self);
			var canChase = CanChase(self) && !returning;
			var canChaseAttacker = canChase && (!HasHome || IsNearHome(attacker.CenterPosition));

			// Don't fire at an invisible enemy when we can't move to reveal it
			if (!canChaseAttacker && !attacker.CanBeViewedByPlayer(self.Owner))
				return;

			// Walking home: only fire back at an attacker already in range, so long-range fire doesn't keep stopping it
			if (returning && !ActiveAttackBases.Any(a => attackerAsTarget.IsInRange(self.CenterPosition, a.GetMaximumRangeVersusTarget(attackerAsTarget))))
				return;

			// Don't retaliate against own units force-firing on us. It's usually not what the player wanted.
			if (attacker.AppearsFriendlyTo(self))
				return;

			// Respect AutoAttack priorities.
			if (Stance > UnitStance.ReturnFire)
			{
				var autoTarget = ScanForTarget(self, canChase, true);

				if (autoTarget.Type != TargetType.Invalid)
					attacker = autoTarget.Actor;
			}

			Aggressor = attacker;

			// Null for a target only seen as a fog snapshot: like stock, nothing is attacked
			if (Aggressor == null)
				return;

			var allowMove = canChase && (!HasHome || IsNearHome(Aggressor.CenterPosition));
			Attack(self, Target.FromActor(Aggressor), allowMove);
		}

		void INotifyIdle.TickIdle(Actor self)
		{
			if (IsTraitDisabled)
				return;

			if (leashed && TickLeash(self))
				return;

			if (!Info.ScanOnIdle || Stance < UnitStance.Defend)
				return;

			var allowTurn = Info.AllowTurning && Stance > UnitStance.HoldFire;
			ScanAndAttack(self, CanChase(self), allowTurn);
		}

		void ITick.Tick(Actor self)
		{
			if (leashed)
			{
				// Moved more than any unit drives in one tick: a teleport (e.g. Chronoshift), so its home is where it lands.
				// Tracked while the trait is disabled too, so re-enabling it doesn't look like a jump.
				if ((self.CenterPosition - lastPosition).HorizontalLengthSquared > TeleportDistance.LengthSquared)
				{
					leashState = LeashState.Ordered;
					chaseActivity = null;
				}

				lastPosition = self.CenterPosition;
			}

			if (IsTraitDisabled)
				return;

			if (nextScanTime > 0)
				--nextScanTime;

			if (leashCooldown > 0)
				--leashCooldown;

			// Leashed: an auto-target chase that has gone too far from home is dropped; the unit then walks back when idle.
			// Only that chase is cancelled: a player order queued behind it (Shift) still runs.
			if (HasHome && chaseActivity != null && self.CurrentActivity == chaseActivity && !IsNearHome(self.CenterPosition))
			{
				chaseActivity.Cancel(self, true);
				chaseActivity = null;
				leashCooldown = LeashCooldownTicks;
			}
		}

		public Target ScanForTarget(Actor self, bool allowMove, bool allowTurn, bool ignoreScanInterval = false)
		{
			if ((ignoreScanInterval || nextScanTime <= 0) && ActiveAttackBases.Any())
			{
				foreach (var oat in overrideAutoTarget)
					if (oat.TryGetAutoTargetOverride(self, out var existingTarget))
						return existingTarget;

				if (!ignoreScanInterval)
					nextScanTime = self.World.SharedRandom.Next(Info.MinimumScanTimeInterval, Info.MaximumScanTimeInterval);

				foreach (var ab in ActiveAttackBases)
				{
					// If we can't attack right now, there's no need to try and find a target.
					var attackStances = ab.UnforcedAttackTargetStances();
					if (attackStances != PlayerRelationship.None)
					{
						var range = Info.ScanRadius > 0 ? WDist.FromCells(Info.ScanRadius) : ab.GetMaximumRange();
						var target = ChooseTarget(self, ab, attackStances, range, allowMove, allowTurn);
						if (target.Type != TargetType.Invalid)
							return target;
					}
				}
			}

			return Target.Invalid;
		}

		public void ScanAndAttack(Actor self, bool allowMove, bool allowTurn)
		{
			var target = ScanForTarget(self, allowMove, allowTurn);
			if (target.Type != TargetType.Invalid)
				Attack(self, target, allowMove);
		}

		// Returns whether an attack was queued
		bool Attack(Actor self, in Target target, bool allowMove)
		{
			// Before anything reads its position (an invalid target has none)
			if (target.Type == TargetType.Invalid)
				return false;

			// Leashed: a target in range but far from home is fired at without chasing
			SetHomeIfIdle(self);
			var hasHome = HasHome;
			if (hasHome)
			{
				allowMove &= CanChase(self) && IsNearHome(target.CenterPosition);

				// Can't move and can't hit it from here: not a fight (so an idle unit walks home instead of retrying)
				var capturedTarget = target;
				if (!allowMove && !ActiveAttackBases.Any(ab => capturedTarget.IsInRange(self.CenterPosition, ab.GetMaximumRangeVersusTarget(capturedTarget))))
					return false;
			}

			var lastBefore = LastActivity(self);
			foreach (var ab in ActiveAttackBases)
				ab.AttackTarget(target, AttackSource.AutoTarget, false, allowMove);

			// Only an attack that was actually queued counts as a fight
			var queued = LastActivity(self);
			if (queued == null || queued == lastBefore)
				return false;

			if (hasHome)
			{
				leashState = LeashState.Engaged;
				chaseActivity = allowMove ? queued : null;
			}

			return true;
		}

		static Activity LastActivity(Actor self)
		{
			var a = self.CurrentActivity;
			while (a?.NextActivity != null)
				a = a.NextActivity;

			return a;
		}

		public bool HasValidTargetPriority(Actor self, Player owner, BitSet<TargetableType> targetTypes)
		{
			if (owner == null || Stance <= UnitStance.ReturnFire)
				return false;

			return activeTargetPriorities.Any(ati =>
			{
				// Incompatible relationship
				if (!ati.ValidRelationships.HasRelationship(self.Owner.RelationshipWith(owner)))
					return false;

				// Incompatible target types
				if (!ati.ValidTargets.Overlaps(targetTypes) || ati.InvalidTargets.Overlaps(targetTypes))
					return false;

				return true;
			});
		}

		Target ChooseTarget(Actor self, AttackBase ab, PlayerRelationship attackStances, WDist scanRange, bool allowMove, bool allowTurn)
		{
			var chosenTarget = Target.Invalid;
			var chosenTargetPriority = int.MinValue;
			var chosenTargetRange = 0;

			var activePriorities = activeTargetPriorities.ToList();
			if (activePriorities.Count == 0)
				return chosenTarget;

			var targetsInRange = self.World.FindActorsInCircle(self.CenterPosition, scanRange)
				.Select(Target.FromActor);

			if (allowMove || ab.Info.TargetFrozenActors)
				targetsInRange = targetsInRange
					.Concat(self.Owner.FrozenActorLayer.FrozenActorsInCircle(self.World, self.CenterPosition, scanRange)
					.Select(Target.FromFrozenActor));

			// PERF: Avoid allocating a new list for each target.
			List<AutoTargetPriorityInfo> validPriorities = [];

			foreach (var target in targetsInRange)
			{
				BitSet<TargetableType> targetTypes;
				Player owner;
				if (target.Type == TargetType.Actor)
				{
					// PERF: Most units can only attack enemy units. If this is the case but the target is not an enemy, we
					// can bail early and avoid the more expensive targeting checks and armament selection. For groups of
					// allied units, this helps significantly reduce the cost of auto target scans. This is important as
					// these groups will continuously rescan their allies until an enemy finally comes into range.
					if (attackStances == PlayerRelationship.Enemy && !target.Actor.AppearsHostileTo(self))
						continue;

					// Check whether we can auto-target this actor
					targetTypes = target.Actor.GetEnabledTargetTypes();

					if (PreventsAutoTarget(self, target.Actor) || !target.Actor.CanBeViewedByPlayer(self.Owner))
						continue;

					owner = target.Actor.Owner;
				}
				else if (target.Type == TargetType.FrozenActor)
				{
					if (attackStances == PlayerRelationship.Enemy && self.Owner.RelationshipWith(target.FrozenActor.Owner) == PlayerRelationship.Ally)
						continue;

					// Bot-controlled units aren't yet capable of understanding visibility changes
					// Prevent that bot-controlled units endlessly fire at frozen actors.
					// TODO: Teach the AI to support long range artillery units with units that provide line of sight
					if (self.Owner.IsBot && target.FrozenActor.Actor == null)
						continue;

					targetTypes = target.FrozenActor.TargetTypes;
					owner = target.FrozenActor.Owner;
				}
				else
					continue;

				// Leashed: only chase targets near home. Targets in range need no move and are always fine
				// (no limit while carrying out a player order, e.g. attack-move)
				if (HasHome && allowMove && !IsNearHome(target.CenterPosition) && !target.IsInRange(self.CenterPosition, ab.GetMaximumRange()))
					continue;

				validPriorities.Clear();
				foreach (var ati in activePriorities)
				{
					// Already have a higher priority target
					if (ati.Priority < chosenTargetPriority)
						continue;

					// Incompatible relationship
					if (!ati.ValidRelationships.HasRelationship(self.Owner.RelationshipWith(owner)))
						continue;

					// Incompatible target types
					if (!ati.ValidTargets.Overlaps(targetTypes) || ati.InvalidTargets.Overlaps(targetTypes))
						continue;

					validPriorities.Add(ati);
				}

				if (validPriorities.Count == 0)
					continue;

				// Make sure that we can actually fire on the actor
				var armaments = ab.ChooseArmamentsForTarget(target, false);
				if (!allowMove)
				{
					// PERF: This lambda captures, contain it within a local function to prevent
					// the compiler allocating the helper class at the top of the loop.
					static Func<Armament, bool> IsInRange(Actor self, Target target) =>
						arm =>
							target.IsInRange(self.CenterPosition, arm.MaxRange()) &&
							!target.IsInRange(self.CenterPosition, arm.Weapon.MinRange);

					armaments = armaments.Where(IsInRange(self, target));
				}

				if (!armaments.Any())
					continue;

				if (!allowTurn && !ab.TargetInFiringArc(self, target, ab.Info.FacingTolerance))
					continue;

				// Evaluate whether we want to target this actor
				var targetRange = (target.CenterPosition - self.CenterPosition).Length;
				foreach (var ati in validPriorities)
				{
					if (chosenTarget.Type == TargetType.Invalid || chosenTargetPriority < ati.Priority
						|| (chosenTargetPriority == ati.Priority && targetRange < chosenTargetRange))
					{
						chosenTarget = target;
						chosenTargetPriority = ati.Priority;
						chosenTargetRange = targetRange;
					}
				}
			}

			return chosenTarget;
		}

		static bool PreventsAutoTarget(Actor attacker, Actor target)
		{
			foreach (var deat in target.TraitsImplementing<IDisableEnemyAutoTarget>())
				if (deat.DisableEnemyAutoTarget(target, attacker))
					return true;

			return false;
		}
	}

	public class StanceInit : ValueActorInit<UnitStance>, ISingleInstanceInit
	{
		public StanceInit(TraitInfo info, UnitStance value)
			: base(info, value) { }
	}
}
