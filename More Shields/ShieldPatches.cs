using Dawnsbury.Auxiliary;
using Dawnsbury.Core;
using Dawnsbury.Core.CharacterBuilder.Feats;
using Dawnsbury.Core.CharacterBuilder.FeatsDb;
using Dawnsbury.Core.CharacterBuilder.FeatsDb.TrueFeatDb;
using Dawnsbury.Core.CombatActions;
using Dawnsbury.Core.Coroutines.Options.Reactive;
using Dawnsbury.Core.Creatures;
using Dawnsbury.Core.Mechanics;
using Dawnsbury.Core.Mechanics.Core;
using Dawnsbury.Core.Mechanics.Damage;
using Dawnsbury.Core.Mechanics.Enumerations;
using Dawnsbury.Core.Mechanics.Targeting;
using Dawnsbury.Core.Mechanics.Targeting.TargetingRequirements;
using Dawnsbury.Core.Mechanics.Treasure;
using Dawnsbury.Core.Possibilities;
using Dawnsbury.Core.Roller;
using Dawnsbury.Core.StatBlocks.Monsters.L5;
using Dawnsbury.Core.Tiles;
using Dawnsbury.Display;
using Dawnsbury.Display.Text;
using Dawnsbury.IO;
using HarmonyLib;
using Microsoft.Xna.Framework;

// ReSharper disable InconsistentNaming
// ReSharper disable UnusedType.Global
// ReSharper disable UnusedMember.Global

namespace Dawnsbury.Mods.MoreShields;

/// <summary>
/// Uses Harmony to overhaul internal behavior related to raising a shield, shield blocking, and more. Listed alterations are as follows:
/// </summary>
public static class ShieldPatches
{
    /// <summary>The Raise a Shield CombatAction is improved to work with AC bonuses other than +2, to work with the Hefty trait, removes the action ID for the Devoted Guardian activity, to only disallow the action when the specific shield is already raised instead of any shield, and to enhance the action description.</summary>
    [HarmonyPatch(typeof(Fighter), nameof(Fighter.CreateRaiseShieldCore))]
    internal static class PatchCreateRaiseShieldCore
    {
        internal static void Postfix(Creature self, Item shield, bool devotedGuardian, ref CombatAction __result)
        {
            bool hasShieldBlock = self.HasEffect(QEffectId.ShieldBlock) || shield.HasTrait(Trait.AlwaysOfferShieldBlock);
            int acBonus = (int)CommonShieldRules.GetAC(shield)!; // Suppress. Only gets called on an item that is a shield.
            bool isCoverable = shield.HasTrait(ModData.Traits.CoverShield);
            bool isRaised = self.QEffects.Any(qf =>
                qf.Id is QEffectId.RaisingAShield && qf.Tag == shield);
            int theirBonus = isCoverable ? 2 : 1;

            // Add mod trait
            __result.Traits = new Traits([ModData.ModTrait, ..__result.Traits.ToList()], __result);
            
            // Address hefty trait
            if (shield.HasTrait(ModData.Traits.Hefty14))
            {
                if (self.Abilities.Strength < 2)
                    __result.ActionCost++;
                __result.Traits.Add(ModData.Traits.Hefty14);
            }
            
            // Remove ActionId if Devoted Guardian.
            // It's so that you can't use this when offered to raise a shield.
            if (devotedGuardian)
                __result.ActionId = ActionId.None;
            
            // Enhance targeting.
            // Account for different possible AC bonuses in AI goodness.
            // Add "must not already be raised" requirement.
            __result.Target = devotedGuardian
                ? Target.AdjacentFriend()
                : Target.Self((_, ai) => ai.GainBonusToAC(acBonus))
                    .WithAdditionalRestriction(self2 =>
                        self2.QEffects.Any(qf =>
                            qf.Id is QEffectId.RaisingAShield
                            && qf.Tag == shield)
                            ? "Already raised"
                            : null);
            
            // Update description.
            // Flavor text is more dynamic.
            // Uses cover shield trait instead of tower shield reference.
            // Refers to actual shield AC instead of +2 assumption.
            // Other wording tweaks.
            string flavor = devotedGuardian
                ? "{i}You adopt a wide stance, ready to defend both yourself and your chosen ward.{/i}"
                : $"{{i}}You raise the {shield.Name} you're wielding, readying it to deflect blows.{{/i}}";
            string rules = devotedGuardian
                ? "Choose an adjacent ally. Until the start of your next turn, "
                  + (isRaised
                      ? $"your ally gains a {{Blue}}+{theirBonus}{{/Blue}} circumstance bonus to AC"
                      : acBonus != theirBonus
                          ? $"you gain a {{Blue}}+{acBonus}{{/Blue}} circumstance bonus to AC and the ally gains a {{Blue}}+{theirBonus}{{/Blue}} circumstance bonus to AC"
                          : $"both of you gain a {{Blue}}+{acBonus}{{/Blue}} circumstance bonus to AC")
                  + (hasShieldBlock && !isRaised
                      ? ", and can Shield Block {icon:Reaction} with this shield"
                      : null)
                  + ".\n\nYour ally loses the bonus if they're no longer adjacent to you."
                  + (isRaised
                      ? "\n\n{icon:Action} {Green}(Last action was to Raise this Shield){/Green}"
                      : null)
                : $"Until the start of your next turn, you gain a {{Blue}}+{acBonus}{{/Blue}} circumstance bonus to AC{(hasShieldBlock
                    ? " and can Shield Block {icon:Reaction} with this shield"
                    : "")}.";
            __result.Description = $"{flavor}\n\n{rules}";
        }
    }

    /// <summary>
    /// This function has been altered to work for different bonus shields, plus minor cosmetic improvements; and handling for <see cref="ModData.Traits.CoverShield"/>, not just tower shields.
    /// </summary>
    /// <para>Devoted Guardian's effect tooltip gained some textual enhancements, has CountAsABuff set to true, and works with any cover shield instead of just tower shields.</para>
    /// <para>Shield Warden's reaction prompt is also changed in caption to be Shield Warden.</para>
    /// <seealso cref="PatchShieldBlock"/>
    [HarmonyPatch(typeof(Fighter), nameof(Fighter.RaiseShield))]
    internal static class PatchRaiseShieldExecution
    {
        internal static bool Prefix(
            Creature caster,
            Item shield,
            Creature target,
            bool devotedGuardian)
        {
            if (CommonShieldRules.GetAC(shield) is not {} acBonus)
                throw new ArgumentException("Cannot get AC bonus from this item. See MoreShields.CommonShieldRules.GetAC().", nameof(shield));
            
            bool shieldBlock = caster.HasEffect(QEffectId.ShieldBlock) || shield.HasTrait(Trait.AlwaysOfferShieldBlock);
            
            QEffect qfRaised = QEffect.RaisingAShield(shieldBlock, shield)
                .WithName("Shield raised (" + shield.Name + ")")
                .With(qfThis =>
                {
                    // Update the description to reflect this shield.
                    qfThis.Description = qfThis.Description?.Replace("+2", "+" + acBonus);
                    // Update the StateCheck to handle worn shields.
                    Action<QEffect>? oldSC = qfThis.StateCheck;
                    qfThis.StateCheck = qfThis2 =>
                    {
                        // If the shield is worn (always false for non-wearables), don't end
                        if (qfThis2.Tag is Item { IsWorn: true })
                            return;
                        oldSC?.Invoke(qfThis2);
                    };
                    // Associates defensive bonuses to the raised shield
                    qfThis.BonusToDefenses = (qfThis2, attackAction, targetDefense) =>
                    {
                        // Unchanged behavior
                        if (targetDefense != Defense.AC
                            && (!qfThis2.Owner.HasEffect(QEffectId.SparklingTarge)
                                || !qfThis2.Owner.HasEffect(QEffectId.ArcaneCascade)
                                || !targetDefense.IsSavingThrow()
                                || attackAction is not { CountsAsMagical: true })
                            && (!qfThis2.Owner.HasEffect(QEffectId.NecromanticDeflection)
                                || attackAction == null
                                || !attackAction.HasTrait(Trait.Necromancy)
                                || !attackAction.HasTrait(Trait.Spell)))
                            return null;
                    
                        // Gets shield associated with effect
                        if ((qfThis2.Tag as Item) is not { } shield2
                            || CommonShieldRules.GetAC(shield2) is not { } shieldAC)
                            return null;
                
                        return shield2.HasTrait(ModData.Traits.CoverShield) && qfThis2.Owner.HasEffect(QEffectId.TakingCover)
                            ? new Bonus(4, BonusType.Circumstance, "raised shield in cover")
                            : new Bonus(shieldAC, BonusType.Circumstance, "raised shield");

                    };
                    // If you can block with this shield for any reason, add this reduction reaction
                    if (shieldBlock)
                    {
                        if (caster.HasFeat(FeatName.ShieldWarden))
                            qfThis.AddGrantingOfTechnical(
                                ally =>
                                    ally.FriendOfAndNotSelf(caster) && ally.IsAdjacentTo(caster),
                                qfAlly => qfAlly.YouAreDealtDamageReaction = (qfWard, damageEvent) =>
                                {
                                    ReactionOptions? returns = Fighter.ShieldBlockYouAreDealtDamageReaction(
                                        damageEvent, qfWard.Owner, caster, shield);
                                    // Shield Warden has a new caption.
                                    if (returns?.FirstOrDefault() is { } block)
                                        block.Caption = block.Caption.Replace("Shield Block", "Shield Warden");
                                    return returns;
                                });
                        
                        // Unchanged from base.
                        qfThis.YouAreDealtDamageReaction = (qEffect, damageEvent) =>
                            Fighter.ShieldBlockYouAreDealtDamageReaction(
                                damageEvent, qEffect.Owner, qEffect.Owner, shield);
                    }
                });
            
            // Adds devoted guardian to the target.
            // Bonus amount is accounted for.
            // Guardian caster's name is now blue.
            if (devotedGuardian)
            {
                bool isCoverShield = shield.Traits.Contains(ModData.Traits.CoverShield);
                int bonus = isCoverShield ? 2 : 1;
                target.AddQEffect(new QEffect(
                    "Devoted Guardian",
                    $"You have a +{bonus} circumstance bonus to AC as long as you're adjacent to {{Blue}}{caster}{{/Blue}}.",
                    ExpirationCondition.ExpiresAtStartOfSourcesTurn,
                    caster,
                    shield.Illustration)
                {
                    CountsAsABuff = true,
                    BonusToDefenses = (_, _, defense) =>
                        defense != Defense.AC
                            ? null
                            : new Bonus(bonus, BonusType.Circumstance, "Devoted Guardian"),
                    StateCheck = qfSelf =>
                    {
                        if (caster.IsAdjacentTo(qfSelf.Owner))
                            return;
                        qfSelf.ExpiresAt = ExpirationCondition.Immediately;
                    }
                });
            }
            
            // Only raise once
            if (!caster.QEffects.Any(qf => qf.Id == QEffectId.RaisingAShield && qf.Tag == shield))
                caster.AddQEffect(qfRaised);
            
            // Always overwrite the function.
            return false;
        }
    }
    
    /// <summary>Hardness is now calculated using QEffect bonuses.</summary>
    [HarmonyPatch(typeof(Fighter), nameof(Fighter.ShieldBlockAmount))]
    internal static class PatchShieldBlockAmount
    {
        internal static bool Prefix(
            Item shield,
            DamageStuff damageStuff,
            Creature blockingCreature,
            ref int __result)
        {
            // Don't overwrite the function if you can't get the attacker
            if (damageStuff.Power is not { } power)
                return true;

            Creature attacker = power.Owner;
            Creature? target = power.ChosenTargets.GetAllTargetCreatures().FirstOrDefault();

            // Don't overwrite the function if you can't get the target
            if (target is null)
                return true;
            
            __result = Math.Min(
                shield.Hardness + CommonShieldRules.GetShieldBlockHardnessBonuses(attacker, damageStuff, target, blockingCreature, shield),
                damageStuff.Amount);
            
            // Overwrite the function.
            return false;
        }
    }
    
    /// <summary>The Shield Block reaction now keys into an executed CombatAction, with prettier UI prompting and stat block displays.</summary>
    [HarmonyPatch(typeof(Fighter), nameof(Fighter.ShieldBlockYouAreDealtDamageReaction))]
    internal static class PatchShieldBlockDamageReaction
    {
        internal static bool Prefix(
            DamageEvent damageEvent,
            Creature targetedCreature,
            Creature blockingCreature,
            Item shield,
            ref ReactionOptions? __result)
        {
            // From when this was `void Postfix()`
            /*if (__result?.FirstOrDefault() is not { } block)
                return;*/
            
            __result = null;

            if (Fighter.ShieldBlockApplicable(damageEvent, blockingCreature) is { } damageStuff)
            {
                int preventHowMuch = Fighter.ShieldBlockAmount(shield, damageStuff, blockingCreature);

                CombatAction shieldAction = CommonShieldRules.ShieldBlockAction(
                    damageEvent,
                    targetedCreature,
                    blockingCreature,
                    shield,
                    shield.Hardness,
                    preventHowMuch);

                if (shieldAction.CanBeginToUse(blockingCreature))
                {
                    string preventWhat = S.AllOrNumber(preventHowMuch, damageEvent.TotalResolvedDamage);
                    
                    // If Targe response, then add in a note about triggering Targe's benefits.
                    string whatDamage =
                        Magus.DoesSparklingTargeShieldBlockApply(damageStuff, blockingCreature)
                            ? "{Blue}magical{/Blue} damage"
                            : "damage";

                    int? remainingHP = shield.GetShieldProperties()?.HP;
                    int remainingDmg = Math.Max(0, damageEvent.TotalResolvedDamage - preventHowMuch);
                    bool willBreak = remainingHP - remainingDmg <= 0;
                    string? hpString =
                        remainingHP is not null
                        && !preventWhat.Contains("all")
                        && !PlayerProfile.Instance.IsBooleanOptionEnabled(
                            ModData.BooleanOptions.ShieldsDontTakeDamage)
                            ? $" {{i}}(Shield takes {$"{remainingDmg} damage".WithColor(willBreak ? "Red" : null).WithTag(willBreak ? "b" : null)} of {remainingHP} HP){{/i}}"
                            : null;

                    // Replace with a combat action display instead, for UEX.
                    ReactionOption reaction = ReactionOption.WrapFullcast(
                        shieldAction,
                        $"{shield.Illustration.IllustrationAsIconString} Prevent {preventWhat} of this {whatDamage}.{hpString}");

                    __result = reaction;
                }
            }

            // Always overwrite the function
            return false;
        }
    }

    /// <summary>
    /// The ShieldBlock ability now has a stat block description.
    /// </summary>
    [HarmonyPatch(typeof(QEffect), nameof(QEffect.ShieldBlock))]
    internal static class PatchShieldBlock
    {
        internal static void Postfix(ref QEffect __result)
        {
            __result.Description = "If you take physical damage while a shield is raised, you can block with it to reduce the damage.";
        }
    }

    /// <summary>
    /// Reactive Shield now allows you to specify which shield to raise if you have more than one option. Includes enhanced log information.
    /// </summary>
    [HarmonyPatch(typeof(QEffect), nameof(QEffect.ReactiveShield))]
    internal static class PatchReactiveShield
    {
        internal static void Postfix(ref QEffect __result)
        {
            __result.YouAreTargetedByARoll = async (qfThis, action, breakdownResult) =>
            {
                if (breakdownResult.CheckResult < CheckResult.Success
                    || !action.HasTrait(Trait.Strike)
                    || action.ActiveRollSpecification == null
                    || !action.HasTrait(Trait.Melee)) // Basic validity check
                    return false;
                
                Creature defender = qfThis.Owner;

                if (CommonShieldRules.GetRaisableShields(defender) is not { Count: > 0 } raisableShields)
                    return false;
                
                int threshold = breakdownResult.GetCircumstanceBonusThresholdNeededToDowngrade();

                List<Item> downgradeShields = raisableShields
                    .Where(shield =>
                        CommonShieldRules.GetAC(shield) >= threshold)
                    .ToList();
                bool canBeDowngraded = downgradeShields.Count > 0;
                List<Item> shieldOptions = canBeDowngraded
                    ? downgradeShields
                    : raisableShields;

                if (shieldOptions.Count == 0)
                    return false;

                // Prettied text
                string question = "{b}Reactive Shield{/b} {icon:Reaction}\n";
                if (action.Owner == defender.Battle.Pseudocreature)
                    question += "You're about to be hit by ";
                else
                    question += $"{action.Owner.ToColoredName()} is about to hit you with ";
                question += "{Blue}" + action.Name + "{/Blue}.\nRaise a Shield";
                if (canBeDowngraded)
                    question += $" and downgrade the {breakdownResult.CheckResult.Greenify()} into a {(breakdownResult.CheckResult - 1).Greenify()}?";
                // If you have a bonus reaction you could use
                else if (defender.Actions.DetermineReactionToUse(
                             question + "? {i}(You will still be hit but you'll be able to Shield Block.){/i}",
                             [Trait.ShieldBlock]) is not null
                         // If it has predictable damage kinds
                         && action.Item?.WeaponProperties is not null
                         && ((List<DamageKind?>)
                         [
                             ..action.Item.DetermineDamageKinds(),
                             ..action.Item.WeaponProperties.AdditionalDamage
                                 .Select(tup => tup.Item2),
                             action.Item.WeaponProperties.AdditionalSplashDamageKind,
                         ])
                         .Where(dk =>
                             dk is not null)
                         .Cast<DamageKind>()
                         .Select(dk =>
                             new KindedDamage(DiceFormula.FromText("1"), dk))
                         .ToList() is { Count: > 0 } kinds
                         // Deals physical damage or is an alternative kind you can block
                         && Fighter.ShieldBlockApplicable(new DamageEvent(
                             action,
                             defender,
                             action.CheckResult,
                             kinds.ToArray()),
                             defender) is not null)
                    question += "? {i}(You will still be hit but you'll be able to Shield Block.){/i}";
                else
                    return false;
                
                string[] stringOptions = shieldOptions
                    .Select(shield =>
                        shield.Illustration.IllustrationAsIconString + shield.Name)
                    .ToArray();
                
                if (await defender.Battle.AskToUseReaction(
                        defender,
                        question,
                        ModData.Illustrations.ReactiveShield, // New icon
                        stringOptions) is not {} chosenIndex) // Lets you choose which shield to raise
                    return false;
                
                Item chosenShield = shieldOptions[chosenIndex];
                    
                // Custom overhead
                qfThis.Owner.Overhead(
                    "reactive shield",
                    Color.Lime,
                    defender + " uses {b}Reactive Shield{/b}.",
                    "Reactive Shield {icon:Reaction}",
                    """
                    {i}You can snap your shield into place just as you would take a blow, avoiding the hit at the last second.{/i}

                    If you'd be hit by a melee Strike, you immediately Raise a Shield as a reaction.
                    """,
                    new Traits([..AllFeats.GetFeatByFeatName(FeatName.ReactiveShield).Traits.ToList()]));
                
                Fighter.RaiseShield(defender, chosenShield, defender, false);
                
                return true;
            };
        }
    }

    /// <summary>
    /// Aggressive Block now uses AfterYouTakeActionReaction on the expectation that there is a Shield Block CombatAction that is being executed (change made by this mod).
    /// </summary>
    /// <remarks>
    /// This change also completely avoids using <see cref="Doorwarden.CreateAggressiveBlockTemporaryQEffect"/>.
    /// </remarks>
    [HarmonyPatch(typeof(Doorwarden), nameof(Doorwarden.CreateAggressiveBlock))]
    internal static class PatchAggressiveBlockPopup
    {
        internal static void Postfix(ref QEffect __result)
        {
            __result.WhenYouUseShieldBlock = null;
            
            __result.AfterYouTakeActionReaction = (qfThis, action) =>
            {
                if (!action.HasTrait(Trait.ShieldBlock)
                    || action.Tag is not DamageEvent dEvent
                    || action.Item is not {} shield)
                    return null;

                Creature defender = action.Owner;
                Creature attacker = dEvent.Source;
                
                if (attacker.Space.Size > defender.Space.Size
                    || !defender.IsAdjacentTo(attacker))
                    return null;
                
                CombatAction shoveAct = new CombatAction(
                        defender,
                        IllustrationName.Shove,
                        "Aggressive Block",
                        [ModData.ModTrait, Trait.Fighter],
                        """
                        {i}You push back as you block the attack, knocking your foe away or off balance.{/i}

                        When you use the Shield Block reaction against an attack of an adjacent enemy of your size or smaller, you can choose to automatically Shove that enemy 5 feet. If it can't be pushed away, it's instead flat-footed until the start of your next turn.
                        """,
                        Target.Self())
                    .WithActionCost(0)
                    .WithEffectOnEachTarget(async (aggroAct, caster, _, _) =>
                    {
                        // Delay shove until after damage is taken.
                        attacker.AddQEffect(new QEffect(ExpirationCondition.EphemeralAtEndOfImmediateAction)
                        {
                            AfterYouTakeAction = async (_, _) =>
                            {
                                Tile previousPosition = attacker.Space.TopLeftTile;

                                CombatAction shove = CombatManeuverPossibilities
                                    .CreateShoveAction(defender, shield)
                                    .WithActionCost(0)
                                    .WithActiveRollSpecification(null)
                                    .With(ca =>
                                    {
                                        // Remove free hand requirement
                                        ca.Target = Target.Reach(shield)
                                            .WithAdditionalConditionOnTargetCreature(
                                                new TargetMustNotBeTwoSizesAboveYouCreatureTargetingRequirement());
                                
                                        // Automatic success result
                                        var oldEffect = ca.EffectOnOneTarget;
                                        ca.EffectOnOneTarget = async (shove, caster2, target2, _) =>
                                            await oldEffect?.Invoke(shove, caster2, target2, CheckResult.Success)!;
                                    });
                                await caster.Battle.GameLoop.FullCast(shove, ChosenTargets.CreateSingleTarget(attacker));
                
                                if (ReferenceEquals(previousPosition, attacker.Space.TopLeftTile))
                                    attacker.AddQEffect(QEffect.FlatFooted("Aggressive Block")
                                        .WithExpirationAtStartOfSourcesTurn(caster, 1));
                            }
                        });
                    });

                ReactionOption reactOpt = ReactionOption.WrapFullcastWithChosenTargets(
                        shoveAct,
                        ChosenTargets.CreateSingleTarget(attacker),
                        $"Shove {attacker.ToColoredName()} 5 feet away (automatic success), or knock flat-footed if they can't be moved.")
                    .WithIsFreeAction();

                return reactOpt;
            };
        }
    }
    
    /// <summary>
    /// Adjusts the characters' listed speed breakdown to account for a Fortress Shield.
    /// </summary>
    /// <remarks>Since two Tower Shields don't double your penalty, the presence of a Fortress Shield is designed for "use worst penalty" here. If a Fortress Shield is present, it needs to be added to the list. This penalty can be reduced by Unburdened Iron. Consequently, if Unburdened Iron is present, the reduced-penalty can be added since the Tower Shield wouldn't show at all. If it's not, then the description must be updated too.</remarks>
    [HarmonyPatch(typeof(Creature), nameof(Creature.DetermineLandSpeed))]
    internal static class PatchTowerShieldSpeedPenalty
    {
        internal static void Postfix(Creature __instance, ref (int, string) __result)
        {
            // This only exists to patch the presence of a Fortress Shield.
            bool hasFortressShield = __instance.HeldItems.Any(itm => itm.HasTrait(ModData.Traits.FortressShield));
            if (!hasFortressShield)
                return;
            
            // Cache the old speed so it can be replaced later.
            int cachedSpeed = __result.Item1;
            
            // Get the penalty for a Fortress Shield.
            bool unburdenedIron = __instance.HasEffect(QEffectId.UnburdenedIron);
            int penalty = unburdenedIron ? -1 : -2;
            List<Bonus> bonuses =
            [
                new Bonus(penalty, BonusType.Untyped, "Fortress Shield")
            ];
            (int _, string fShieldDesc) = Bonus.CalculateBestNonNull(bonuses, true, true);
            
            // If a Tower Shield is present in the description, account for this.
            bool hasTowerShield = __instance.HeldItems.Any(itm => itm.HasTrait(Trait.TowerShield));
            if (hasTowerShield && !unburdenedIron)
            {
                // Get the Tower Shield's description.
                (int _, string tShieldDesc) = Bonus.CalculateBestNonNull(
                    [ new Bonus(-1, BonusType.Untyped, "Tower Shield") ],
                    true, true);
                // Replace the Tower Shield with the Fortress Shield.
                __result.Item2 = __result.Item2.Replace(tShieldDesc, fShieldDesc);
                // Reduce the user's speed by 1 more unit (use worst penalty).
                __result.Item1 -= 1;
            }
            // Unburdened Iron is present (so there was never a penalty),
            // or there was no Tower Shield. Regardless, simply add the
            // Fortress Shield's penalty and add it to the description.
            else
            {
                // Reduce your speed from the Fortress Shield.
                __result.Item1 += penalty;
                __result.Item2 = __result.Item2.Replace(
                    $"\n\n{{b}}{cachedSpeed * 5} feet{{/b}} Final speed",
                    $"\n{fShieldDesc}\n\n{{b}}{cachedSpeed * 5} feet{{/b}} Final speed");
            }
            
            __result.Item2 = __result.Item2.Replace($"{{b}}{cachedSpeed * 5} feet{{/b}} Final speed", $"{{b}}{__result.Item1 * 5} feet{{/b}} Final speed");
        }
    }

    [HarmonyPatch(typeof(Item), nameof(Item.Duplicate))]
    internal static class PatchShieldDuplication
    {
        internal static void Postfix(Item __instance, ref Item __result)
        {
            if (__instance.GetShieldProperties() is not { } props)
                return;

            CommonShieldRules.ShieldProperties newProps = props.Duplicate();
            // Remove what was added by the action on each item.
            __result.WithoutModification(CommonShieldRules.ShieldPropertiesModification);
            __result.AddShieldProperties(newProps);
        }
    }

    [HarmonyPatch(typeof(Item), nameof(Item.DuplicateWithout))]
    internal static class PatchShieldDuplicationWithout
    {
        internal static void Postfix(
            ItemModificationKind kind,
            Item __instance, ref Item __result)
        {
            if (__instance.GetShieldProperties() is not { } props)
                return;
            if (kind == CommonShieldRules.ShieldPropertiesModification)
                return;

            CommonShieldRules.ShieldProperties newProps = props.Duplicate();
            // Remove what was added by the action on each item.
            __result.WithoutModification(CommonShieldRules.ShieldPropertiesModification);
            __result.AddShieldProperties(newProps);
        }
    }

    [HarmonyPatch(typeof(RulesBlock), nameof(RulesBlock.GetItemDescriptionWithoutUsability))]
    internal static class PatchItemDescription
    {
        internal static void Postfix(Item item, ref string __result)
        {
            string hardness = $"{{b}}Hardness{{/b}} {item.Hardness}\n";
            if (!__result.Contains(hardness))
                return;
            
            string? shieldPropertiesBlock = item.DescribeShieldProperties(false);

            if (string.IsNullOrEmpty(shieldPropertiesBlock))
                return;
            
            __result = __result.Replace(hardness, shieldPropertiesBlock);
        }
    }
}