using System.Diagnostics.CodeAnalysis;
using Dawnsbury.Audio;
using Dawnsbury.Auxiliary;
using Dawnsbury.Core;
using Dawnsbury.Core.Animations.Movement;
using Dawnsbury.Core.CharacterBuilder;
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
                            .WithDescription(
                                """
                                {i}During exploration mode, you can take a number of activities too slow to be usable during combat.{/i}

                                Once per combat, you can take one exploration activity. You can take another exploration activity whenever a combat ends.

                                Some features allow you to take more than one exploration activity, mainly to be able to Refocus as part of taking another activity.
                                """),
                        Subsections =
                        [
                            new PossibilitySection("Exploration Activities")
                            {
                                PossibilitySectionId = ModData.PossibilitySectionIds.ExplorationActivities,
                                Possibilities = activities
                            }
                        ]
                    };
                },
                Tag = (List<CombatAction>)[],
                AfterYouTakeAction = async (qfThis, action) =>
                {
                    if (!action.HasTrait(ModData.Traits.ExplorationActivity)
                        // Make a special exemption for Repair if you have Quick Repair.
                        || (action.ActionId == ModData.ActionIds.Repair && qfThis.Owner.HasFeat(ModData.FeatNames.QuickRepair)))
                        return;
                    (qfThis.Tag as List<CombatAction>)?.Add(action);
                },
                StateCheck = qfThis =>
                {
                    // Activities are normally only usable when pressure doesn't exist.
                    // If pressure ever suddenly exists, clear the list so that they're available
                    // after the end of the next fight.
                    if (NoPressureMovement.PressureExists(qfThis))
                        (qfThis.Tag as List<CombatAction>)?.Clear();
                },
            }.With(qfThis =>
                qfThis.PreventTakingAction = action =>
                {
                    // Don't bother for non-exploration actions.
                    if (!action.HasTrait(ModData.Traits.ExplorationActivity)
                        || qfThis.Tag is not List<CombatAction> activitiesTaken)
                        return null;

                    // Don't restrict if you've not taken any yet.
                    if (activitiesTaken.Count == 0)
                        return null;
                    
                    // Make a special exemption for Repair if you have Quick Repair.
                    bool isRepair = action.ActionId == ModData.ActionIds.Repair; // Whether this activity is to Repair...
                    if (isRepair && qfThis.Owner.HasFeat(ModData.FeatNames.QuickRepair))
                        return null;
                    
                    // You can never take more than 2 activities.
                    if (activitiesTaken.Count > 1)
                        return "Already used an exploration activity";
                    
                    // From here:
                    // Exactly one activity has been taken so far.

                    CombatAction previous = activitiesTaken.First();

                    // Whether that activity was, and this one is, to Refocus...
                    bool hasRefocused = previous.ActionId == ModData.ActionIds.Refocus;
                    bool isRefocus = action.ActionId == ModData.ActionIds.Refocus;

                    // You can only Refocus once.
                    if (hasRefocused && isRefocus)
                        return "Already refocused";

                    // From here:
                    // The first activity was either to Refocus and we're comparing another activity,
                    // or the first activity was something else and we're comparing it to Refocus.
                    
                    // Sorcerers can Refocus and take any other activity.
                    if (HasSorcerousRefocusing(qfThis.Owner))
                        return null;

                    // Clerics can Refocus and take one limited activity.
                    if (HasDeificRefocusing(qfThis.Owner, out _, out _))
                    {
                        // Whether that activity was, and this one is, to Treat Wounds...
                        bool hasTreated = previous.HasTrait(ModData.Traits.TreatWounds);
                        bool isTreat = action.HasTrait(ModData.Traits.TreatWounds);

                        // Good Clerics can Refocus and Treat Wounds
                        if (HasGoodDeityFocusSpells(qfThis.Owner)
                            && ((hasTreated && isRefocus) || (hasRefocused && isTreat)))
                            return null;

                        // Whether that activity was to Repair...
                        bool hasRepaired = previous.ActionId == ModData.ActionIds.Repair;

                        // Crafting Deities let Clerics Refocus and Repair
                        if (HasSkilledDeityFocusSpells(qfThis.Owner, Skill.Crafting)
                            && ((hasRepaired && isRefocus) || (hasRefocused && isRepair)))
                            return null;
                    }

                    return "Already used an exploration activity";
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
            });

        return battleMed;
    }

    public static CombatAction CreateRefocusAction(Creature owner)
    {
        bool isPsychicRefocus = owner.PersistentCharacterSheet?.Class?.ClassTrait == Trait.Psychic;
        bool isSorcererRefocus = owner.Spellcasting?.GetSourceByOrigin(Trait.Sorcerer)?.FocusSpells.Count > 0;
        bool hasGoodFocusSpells = HasGoodDeityFocusSpells(owner);
        bool hasCraftingDeity = HasSkilledDeityFocusSpells(owner, Skill.Crafting);
        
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
        else
        {
            if (hasGoodFocusSpells)
                description += "\n\n{Blue}{b}Good Deific Focus Spells{/b} You can take this activity in addition to the Treat Wounds activity.{/Blue}";
            if (hasCraftingDeity)
                description += "\n\n{Blue}{b}Crafting Deity Focus Spells{/b} You can take this activity in addition to the Repair activity.{/Blue}";
        }
        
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
            });

        return refocus;
    }

    public static bool HasSorcerousRefocusing(Creature caster)
    {
        return caster.Spellcasting
            ?.GetSourceByOrigin(Trait.Sorcerer)
            ?.FocusSpells.Count > 0;
    }
    
    public static bool HasDeificRefocusing(
        Creature caster,
        [NotNullWhen(true)]
        out CharacterSheet? sheet,
        [NotNullWhen(true)]
        out DeitySelectionFeat? deity)
    {
        if (caster.PersistentCharacterSheet?.Calculated.Deity is null)
        {
            sheet = null;
            deity = null;
            return false;
        }

        sheet = caster.PersistentCharacterSheet;
        deity = caster.PersistentCharacterSheet.Calculated.Deity;
        return
            deity is not null
            && (caster.PersistentCharacterSheet.Calculated.AllFeats.Any(feat =>
                    feat.HasTrait(Trait.ClericDomain))
                || caster.Spellcasting?.GetSourceByOrigin(Trait.Champion)?.FocusSpells.Count > 0);
    }

    public static bool HasGoodDeityFocusSpells(Creature caster)
    {
        return HasDeificRefocusing(caster, out CharacterSheet? sheet, out DeitySelectionFeat? deity)
               && deity.AllowedAlignments.ContainsOneOf([
                   NineCornerAlignment.LawfulGood, NineCornerAlignment.NeutralGood, NineCornerAlignment.ChaoticGood
               ])
               && deity.AllowedFonts.Contains(FeatName.HealingFont)
               && (sheet.Calculated.AllFeats.Any(feat =>
                       feat.HasTrait(Trait.ClericDomain))
                   || caster.Spellcasting?.GetSourceByOrigin(Trait.Champion)?.FocusSpells.Count > 0);
    }

    public static bool HasSkilledDeityFocusSpells(Creature caster, Skill skill)
    {
        return HasDeificRefocusing(caster, out CharacterSheet? sheet, out DeitySelectionFeat? deity)
               && deity.DivineSkill == skill;
    }
}