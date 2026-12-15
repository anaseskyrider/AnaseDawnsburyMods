using Dawnsbury.Audio;
using Dawnsbury.Auxiliary;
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
                ProvideContextualAction = qfThis =>
                {
                    if (NoPressureMovement.PressureExists(qfThis))
                        return null;

                    List<Possibility> activities = [];
                    
                    // Treat Wounds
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

                    // Refocus
                    if (qfThis.Owner.Spellcasting?.FocusPointsMaximum is > 0)
                    {
                        activities.Add((ActionPossibility)CreateRefocusAction(qfThis.Owner));
                    }
                    
                    // Repair
                    if (QuickRepair.CreateRepairMenu(qfThis.Owner, false) is {} repair)
                        activities.Add(repair);

                    Illustration expIcon = new BagOfIllustrationsIllustration(
                        IllustrationName.HealersTools,
                        IllustrationName.RemoveConfusion,
                        ModData.Illustrations.Repair);

                    if (activities.Count < 1)
                        return null;

                    return new SubmenuPossibility(
                        expIcon,
                        "Exploration Activities")
                    {
                        SubmenuId = ModData.SubmenuIds.ExplorationActivities,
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
                                PossibilitySectionId = ModData.PossibilitySectionIds.ExplorationActivities,
                                Possibilities = activities
                            }
                        ]
                    };
                }
            });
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
            + "\n\n{b}Exploration{/b} You can only take one exploration activity after each combat.";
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
                caster.AddQEffect(UsedUpExplorationActivities(action));
            });

        return battleMed;
    }

    public static CombatAction CreateRefocusAction(Creature owner)
    {
        bool isPsychicRefocus = owner.PersistentCharacterSheet?.Class?.ClassTrait == Trait.Psychic;
        bool isSorcererRefocus = owner.Spellcasting?.GetSourceByOrigin(Trait.Sorcerer)?.FocusSpells.Count > 0;
        bool hasGoodFocusSpells = HasGoodDeityFocusSpells(owner);
        
        int regainAmount = 1;

        if (isPsychicRefocus)
            regainAmount++;

        string description = 
            $$"""
              {i}With a moment's respite, you attune to your source of magic to replenish yourself.{/i}

              Regain {{S.HeightenedVariable(regainAmount, 1)}} expended focus {{S.PluralizeIf("point", regainAmount)}}.

              {b}Exploration{/b} You can only take one exploration activity after each combat.
              """;

        if (isPsychicRefocus)
            description += "\n\n{Blue}{b}Psychic Focus Spells{/b} You regain 2 Focus Points instead of only 1.";
        if (isSorcererRefocus)
            description += "\n\n{Blue}{b}Sorcerer Focus Spells{/b} You can take this activity in addition to any other activity.{/Blue}";
        else if (hasGoodFocusSpells)
            description += "\n\n{Blue}{b}Good Deific Focus Spells{/b} You can take this activity in addition to the Treat Wounds activity.{/Blue}";
        
        CombatAction refocus = new CombatAction(
                owner,
                IllustrationName.RemoveConfusion,
                "Refocus",
                [ModData.ModTrait, ModData.Traits.ExplorationActivity, Trait.Concentrate],
                description,
                Target.Self()
                    .WithAdditionalRestriction(self =>
                        self.Spellcasting?.FocusPointsMaximum is > 0
                            ? self.Spellcasting.FocusPoints < self.Spellcasting.FocusPointsMaximum
                                ? null
                                : "Maximum focus points"
                            : "No focus point pool"))
            .WithActionCost(0)
            .WithActionId(ModData.ActionIds.Refocus)
            .WithSoundEffect(SfxName.Bless)
            .WithEffectOnSelf(async (action, caster) =>
            {
                if (caster.Spellcasting is not { } spellcasting)
                    return;
                
                int regained = Math.Min(
                    regainAmount,
                    spellcasting.FocusPointsMaximum - spellcasting.FocusPoints);
                caster.Battle.Log($"{caster.Name} refocuses ({regained} focus {S.PluralizeIf("point", regained)} recovered).");
                spellcasting.FocusPoints += regained;
                caster.AddQEffect(UsedUpExplorationActivities(action));
            });

        return refocus;
    }

    public static QEffect UsedUpExplorationActivities(CombatAction takenActivity)
    {
        Func<CombatAction, bool>? exceptions = null;
        
        // Sorcerers can take any activity and refocus
        if (takenActivity.Owner.Spellcasting?.GetSourceByOrigin(Trait.Sorcerer)?.FocusSpells.Count > 0)
        {
            if (takenActivity.ActionId == ModData.ActionIds.Refocus)
                exceptions = action => action.ActionId != ModData.ActionIds.Refocus;
            else
                exceptions = action => action.ActionId == ModData.ActionIds.Refocus;
        }
        // Clerics of a good deity can heal and refocus
        else if (HasGoodDeityFocusSpells(takenActivity.Owner))
        {
            if (takenActivity.HasTrait(ModData.Traits.TreatWounds))
                exceptions = action => action.ActionId == ModData.ActionIds.Refocus;
            if (takenActivity.ActionId == ModData.ActionIds.Refocus)
                exceptions = action => action.HasTrait(ModData.Traits.TreatWounds);
        }
        
        QEffect preventQf = new QEffect()
        {
            Name = "[MORE BASIC ACTIONS: PREVENT EXPLORATION ACTIVITIES]",
            StateCheck = qfThis =>
            {
                // Activities are normally only usable when pressure doesn't exist.
                // If pressure ever suddenly exists, remove this so that it's available
                // at the end of the next fight.
                if (NoPressureMovement.PressureExists(qfThis))
                    qfThis.ExpiresAt = ExpirationCondition.Immediately;
            }
        };
        preventQf.PreventTakingAction = action =>
        {
            if (!action.HasTrait(ModData.Traits.ExplorationActivity))
                return null;

            // Allow exceptions, if any.
            if (exceptions?.Invoke(action) ?? false)
                return null;
            
            return "One exploration activity per combat";
        };

        return preventQf;
    }

    public static bool HasGoodDeityFocusSpells(Creature caster)
    {
        return caster.PersistentCharacterSheet?.Calculated.Deity is { } deity
               && deity.AllowedAlignments.ContainsOneOf([
                   NineCornerAlignment.LawfulGood, NineCornerAlignment.NeutralGood, NineCornerAlignment.ChaoticGood
               ])
               && deity.AllowedFonts.Contains(FeatName.HealingFont)
               && (caster.PersistentCharacterSheet.Calculated.AllFeats.Any(feat =>
                   feat.HasTrait(Trait.ClericDomain))
                   || caster.Spellcasting?.GetSourceByOrigin(Trait.Champion)?.FocusSpells.Count > 0);
    }
}