using Dawnsbury.Audio;
using Dawnsbury.Core;
using Dawnsbury.Core.Animations.Movement;
using Dawnsbury.Core.CharacterBuilder.Feats;
using Dawnsbury.Core.CharacterBuilder.FeatsDb.TrueFeatDb.Specific;
using Dawnsbury.Core.CombatActions;
using Dawnsbury.Core.Creatures;
using Dawnsbury.Core.Mechanics;
using Dawnsbury.Core.Mechanics.Enumerations;
using Dawnsbury.Core.Mechanics.Targeting;
using Dawnsbury.Core.Mechanics.Targeting.TargetingRequirements;
using Dawnsbury.Core.Mechanics.Targeting.Targets;
using Dawnsbury.Core.Possibilities;
using Dawnsbury.Display.Illustrations;
using Dawnsbury.Display.Text;
using Dawnsbury.Modding;

namespace Dawnsbury.Mods.MoreBasicActions;

public static class Exploration
{
    public static void Load()
    {
        ModManager.RegisterActionOnEachCreature(cr =>
        {
            // Only apply to player characters
            if (cr.PersistentCharacterSheet is null)
                return;
            
            // Exploration Activity granter
            cr.AddQEffect(new QEffect()
            {
                Name = "[MORE BASIC ACTIONS: EXPLORATION ACTIVITY GRANTER]",
                UsedUpPermanently = false,
                ProvideContextualAction = qfThis =>
                {
                    if (NoPressureMovement.PressureExists(qfThis))
                        return null;

                    List<Possibility> activities = [];
                    
                    if (qfThis.Owner.Proficiencies.Get(Trait.Medicine) is {} proficiency
                        && qfThis.Owner.CanTakeTrainedOnlyActions(Trait.Medicine))
                    {
                        List<ActionPossibility> actions =
                        [
                            CreateTreatWoundsAction(qfThis.Owner, Proficiency.Trained)
                        ];
                        if (proficiency >= Proficiency.Expert)
                            actions.Add(CreateTreatWoundsAction(qfThis.Owner, Proficiency.Expert));
                        if (proficiency >= Proficiency.Master)
                            actions.Add(CreateTreatWoundsAction(qfThis.Owner, Proficiency.Master));
                        if (proficiency >= Proficiency.Legendary)
                            actions.Add(CreateTreatWoundsAction(qfThis.Owner, Proficiency.Legendary));
                        
                        activities.Add(new SubmenuPossibility(
                            IllustrationName.HealersTools,
                            "Treat Wounds")
                        {
                            Subsections = [
                                new PossibilitySection("Treat Wounds")
                                {
                                    Possibilities = [..actions],
                                }
                            ]
                        });
                    }

                    if (qfThis.Owner.Spellcasting?.FocusPointsMaximum is > 0)
                    {
                        activities.Add((ActionPossibility)CreateRefocusAction(qfThis.Owner));
                    }

                    Illustration expIcon = new BagOfIllustrationsIllustration(
                        IllustrationName.HealersTools,
                        IllustrationName.RemoveConfusion,
                        IllustrationName.Hide);

                    if (activities.Count < 1)
                        return null;

                    return new SubmenuPossibility(
                        expIcon,
                        "Exploration Activities")
                    {
                        SpellIfAny = CombatAction.CreateSimple(
                            qfThis.Owner,
                            "Exploration Activities",
                            [ModData.ModTrait, Trait.Homebrew, ModData.Traits.ExplorationActivity])
                            .WithActionCost(0)
                            .WithIllustration(expIcon)
                            .WithDescription("Once per combat, you can take one exploration activity. This refreshes when a combat ends, but the encounter remains."),
                        Subsections =
                        [
                            new PossibilitySection("Exploration Activities")
                            {
                                Possibilities = activities
                            }
                        ]
                    };
                },
                AfterYouTakeAction = async (qfThis, action) =>
                {
                    if (action.HasTrait(ModData.Traits.ExplorationActivity))
                        qfThis.UsedUpPermanently = true;
                }
            }.With(qf =>
            {
                qf.PreventTakingAction = action =>
                {
                    if (action.HasTrait(ModData.Traits.ExplorationActivity)
                        && qf.UsedUpPermanently)
                        return "One exploration activity per combat";
                    return null;
                };
                qf.StateCheck += qfThis =>
                {
                    // If there are hostile enemies, then flag this effect to allow explorations later.
                    // If there aren't any, then if this is flagged for expiration, remove it.
                    if (NoPressureMovement.PressureExists(qfThis)
                        && qfThis.UsedUpPermanently)
                        qfThis.UsedUpPermanently = false;
                };
            }));
        });
    }

    // BUG: Does not combine with Ward Medic from More Archetypes
    public static CombatAction CreateTreatWoundsAction(Creature medic, Proficiency prof)
    {
        CombatAction battleMed = BattleMedicine
            .CreateBattleMedicineAction(medic, prof)
            .WithActionCost(0)
            .WithExtraTrait(0, ModData.ModTrait)
            .WithExtraTrait(1, ModData.Traits.ExplorationActivity)
            .WithExtraTrait(ModData.Traits.TreatWounds)
            .WithAdjustTarget<CreatureTarget>(crTar =>
            {
                // Cache and clear the CreatureTargetingRequirements of this action.
                // Use this to add a work-around for immune-based unusability from the
                // stock action requirements, and add in our own special immunity to
                // Treat Wounds.
                var cached = crTar.CreatureTargetingRequirements.ToList();
                crTar.CreatureTargetingRequirements.Clear();
                crTar.CreatureTargetingRequirements.Add(new LegacyCreatureTargetingRequirement((a, d) =>
                {
                    foreach (CreatureTargetingRequirement req in cached)
                    {
                        if (d.Damage == 0 && !a.HasEffect(QEffectId.ParagonBattleMedicine))
                            return Usability.NotUsableOnThisCreature("healthy");
                        Usability usability = req.Satisfied(a, d);
                        if (usability.UnusableReason == "immune"
                            || usability.UnusableReason == Usability.CommonReasons.NoFreeHandForManeuver.UnusableReason)
                            continue;
                        if (!usability.CanBeUsed)
                            return usability;
                    }
                    
                    return Usability.Usable;
                }));
            });
        battleMed.WithFullRename($"Treat Wounds (DC {prof switch
        {
            Proficiency.Legendary => 40,
            Proficiency.Master => 30,
            Proficiency.Expert => 20,
            _ => 15
        }})");
        battleMed.Description = battleMed.Description.Replace(
            "the target is then temporarily immune to your Battle Medicine for the rest of the day.",
            "the target is then temporarily immune to your Treat Wounds until the end of the next combat.")
            + "\n\n{b}Exploration Activity{/b} You can only take one exploration activity after each combat.";
        battleMed.EffectOnOneTarget = Delegates.SmartCombineDelegates(
            battleMed.EffectOnOneTarget,
            async (action, caster, target, result) =>
            {
                target.AddQEffect(QEffect
                    .ImmunityToTargeting(ModData.Traits.TreatWounds, caster)
                    .With(qf => qf.StateCheck += qfThis =>
                    {
                        // If there are hostile enemies, then flag this effect for expiration.
                        // If there aren't any, then if this is flagged for expiration, remove it.
                        if (NoPressureMovement.PressureExists(qfThis))
                            qfThis.UsedUpPermanently = true;
                        else if (qfThis.UsedUpPermanently)
                            qfThis.ExpiresAt = ExpirationCondition.Immediately;
                    }));
            });

        return battleMed;
    }

    public static CombatAction CreateRefocusAction(Creature owner)
    {
        CombatAction refocus = new CombatAction(
                owner,
                IllustrationName.RemoveConfusion,
                "Refocus",
                [ModData.ModTrait, ModData.Traits.ExplorationActivity, Trait.Concentrate],
                """
                {i}With a moment's respite, you attune to your source of magic to replenish yourself.{/i}
                
                Regain 1 expended focus point.
                
                {b}Exploration Activity{/b} You can only take one exploration activity after each combat.
                """,
                Target.Self()
                    .WithAdditionalRestriction(self =>
                        self.Spellcasting?.FocusPointsMaximum is > 0
                            ? self.Spellcasting.FocusPoints < self.Spellcasting.FocusPointsMaximum
                                ? null
                                : "Maximum focus points"
                            : "No focus point pool"))
            .WithActionCost(0)
            .WithSoundEffect(SfxName.Bless)
            .WithEffectOnSelf(async (action, caster) =>
            {
                caster.Battle.Log($"{caster.Name} refocuses (1 focus point recovered).");
                caster.Spellcasting?.FocusPoints += 1;
            });

        return refocus;
    }
}