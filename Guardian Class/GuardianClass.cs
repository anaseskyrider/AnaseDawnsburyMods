using Dawnsbury.Auxiliary;
using Dawnsbury.Core;
using Dawnsbury.Core.CharacterBuilder;
using Dawnsbury.Core.CharacterBuilder.AbilityScores;
using Dawnsbury.Core.CharacterBuilder.Feats;
using Dawnsbury.Core.CharacterBuilder.Feats.Features;
using Dawnsbury.Core.CharacterBuilder.FeatsDb;
using Dawnsbury.Core.CharacterBuilder.FeatsDb.Common;
using Dawnsbury.Core.CharacterBuilder.Selections.Options;
using Dawnsbury.Core.CharacterBuilder.Spellcasting;
using Dawnsbury.Core.CombatActions;
using Dawnsbury.Core.Coroutines.Options.Reactive;
using Dawnsbury.Core.Creatures;
using Dawnsbury.Core.Creatures.Parts;
using Dawnsbury.Core.Intelligence;
using Dawnsbury.Core.Mechanics;
using Dawnsbury.Core.Mechanics.Core;
using Dawnsbury.Core.Mechanics.Damage;
using Dawnsbury.Core.Mechanics.Enumerations;
using Dawnsbury.Core.Mechanics.Rules;
using Dawnsbury.Core.Mechanics.Targeting;
using Dawnsbury.Core.Mechanics.Targeting.Targets;
using Dawnsbury.Core.Mechanics.Treasure;
using Dawnsbury.Core.Possibilities;
using Dawnsbury.Core.Roller;
using Dawnsbury.Core.StatBlocks.Monsters.L15;
using Dawnsbury.Core.Tiles;
using Dawnsbury.Display;
using Dawnsbury.Display.Illustrations;
using Dawnsbury.Modding;
using Microsoft.Xna.Framework;

namespace Dawnsbury.Mods.GuardianClass;

/// <summary>Contains all methods for creating and loading the Guardian class, its features, and common actions and effects (Taunt, Intercept Attack).</summary>
public static class GuardianClass
{
    /// <summary>
    /// A list of all the existing toggle feats. List is added-to when <see cref="CreateInterceptAttackToggle"/> is invoked, and the size of the list is called to increase the multiple-choice list to allow all feats as options.
    /// </summary>
    public static readonly List<FeatName> InterceptAttackToggles = [];
    
    /// <summary>Creates and loads the Guardian class feat and class features.</summary>
    public static void LoadClass()
    {
        foreach (Feat feat in CreateFeatures())
            ModManager.AddFeat(feat);
        ModManager.AddFeat(CreateClassFeat());
        LoadMirrorEntity();
    }

    /// <summary>Creates the Guardian class feat.</summary>
    public static Feat CreateClassFeat()
    {
        Feat classFeat = new ClassSelectionFeat(
                ModData.FeatNames.GuardianClass,
                "Death and danger from all manner of enemies threaten all that you and your companions hold dear. But you are the shield, the steel wall that holds back the tide of opposition. You're clad in armor you wear like a second skin and can angle it to protect yourself and your allies from damage and keep foes at bay.",
                ModData.Traits.Guardian,
                new EnforcedAbilityBoost(Ability.Strength),
                12,
                [Trait.Perception, Trait.Reflex, Trait.Athletics, Trait.Unarmed, Trait.Simple, Trait.Martial, Trait.UnarmoredDefense, Trait.Armor],
                [Trait.Fortitude, Trait.Will],
                3,
                $$"""
                {b}1. Guardian's Armor.{/b} While wearing medium or heavy armor, you gain resistance to {{ModData.Tooltips.CommonDamageTypesRemastered("physical")}} damage equal to 1 + half your level. In addition, you can {{ModData.Tooltips.ArmorResting("rest normally")}} while wearing medium and heavy armor.
                
                {b}2. Taunt.{/b} Often, the best way to protect your allies is to have the enemy want to attack you instead. You gain the {{ModData.FeatNames.Taunt.ToLink("Taunt {icon:Action}")}} action.
                
                {b}3. Intercept Attack.{/b} You keep your charges safe from harm, even if it means you
                get hurt yourself. You gain the {{ModData.FeatNames.InterceptAttack.ToLink("Intercept Attack {icon:Reaction}")}} reaction.
                
                {b}4. Shield block {icon:Reaction}.{/b} You can use your shield to reduce damage you take from attacks.
                
                {b}5. Guardian feat.{/b}
                """,
                null)
            .WithEffectiveClassFeatures(cf => cf
                .AddFeature(3, ClassFeature.FromFeat(ModData.FeatNames.ToughToKill))
                .AddFeature(5, new ClassFeature(
                        "Expert in defenses",
                        "medium, heavy")
                    .WithOnSheet(values =>
                    {
                        foreach (Trait trait in (Trait[])[Trait.MediumArmor, Trait.HeavyArmor])
                            values.SetProficiency(trait, Proficiency.Expert);
                    }))
                .AddFeature(5, new ClassFeature(
                        "Expert in weapons",
                        "unarmed, simple, martial")
                    .WithOnSheet(values =>
                    {
                        foreach (Trait trait in (Trait[])[Trait.Simple, Trait.Martial, Trait.Unarmed])
                            values.SetProficiency(trait, Proficiency.Expert);
                    }))
                .AddFeature(7, WellKnownClassFeature.ExpertInPerception)
                .AddFeature(7, ClassFeature.FromFeat(ModData.FeatNames.ReactionTime))
                .AddFeature(7, WellKnownClassFeature.ExpertInReflex)
                .AddFeature(9, ClassFeature.FromFeat(ModData.FeatNames.BattleHardened))
                .AddFeature(9, WellKnownClassFeature.ExpertInClassDC)
                .AddFeature(11, new ClassFeature(
                        "Master in defenses",
                        "medium, heavy")
                    .WithOnSheet(values =>
                    {
                        foreach (Trait trait in (Trait[])[Trait.MediumArmor, Trait.HeavyArmor])
                            values.SetProficiency(trait, Proficiency.Master);
                    }))
                .AddFeature(11, new ClassFeature(
                        "Expert in other defenses",
                        "unarmored, light")
                    .WithOnSheet(values =>
                    {
                        foreach (Trait trait in (Trait[])[Trait.UnarmoredDefense, Trait.Light])
                            values.SetProficiency(trait, Proficiency.Expert);
                    }))
                .AddFeature(11, new ClassFeature(ModData.Tooltips.CommonWeaponSpec("Weapon Specialization"))
                    .WithOnCreature((values, creature) =>
                        creature.AddQEffect(QEffect.WeaponSpecialization(values.Tags.ContainsKey("GREATER_WEAPON_SPECIALIZATION")))))
                .AddFeature(13, new ClassFeature(
                        "Master in weapons",
                        "unarmed, simple, martial")
                    .WithOnSheet(values =>
                    {
                        foreach (Trait trait in (Trait[])[Trait.Simple, Trait.Martial, Trait.Unarmed])
                            values.SetProficiency(trait, Proficiency.Master);
                    }))
                .AddFeature(15, new ClassFeature(
                        "Legendary in defenses",
                        "medium, heavy")
                    .WithOnSheet(values =>
                    {
                        foreach (Trait trait in (Trait[])[Trait.MediumArmor, Trait.HeavyArmor])
                            values.SetProficiency(trait, Proficiency.Legendary);
                    }))
                .AddFeature(15, new ClassFeature(
                        "Master in other defenses",
                        "unarmored, light")
                    .WithOnSheet(values =>
                    {
                        foreach (Trait trait in (Trait[])[Trait.UnarmoredDefense, Trait.Light])
                            values.SetProficiency(trait, Proficiency.Master);
                    }))
                .AddFeature(17, new ClassFeature(ModData.Tooltips.CommonGreaterWeaponSpec("Greater Weapon Specialization"))
                    .WithOnSheet(values => values.Tags["GREATER_WEAPON_SPECIALIZATION"] = true))
                .AddFeature(17, ClassFeature.FromFeat(ModData.FeatNames.UnyieldingResolve))
                .AddFeature(19, WellKnownClassFeature.MasterInClassDC)
                .AddFeature(19, ClassFeature.FromFeat(ModData.FeatNames.GuardianMastery)))
            .WithOnSheet(values =>
            {
                values.AddClassFeatOption("GuardianFeat1", ModData.Traits.Guardian, 1);
                values.GrantFeat(FeatName.ShieldBlock);
                values.GrantFeat(ModData.FeatNames.GuardiansArmor);
                values.GrantFeat(ModData.FeatNames.Taunt);
                values.GrantFeat(ModData.FeatNames.InterceptAttack);
            });
        classFeat.RulesText = classFeat.RulesText
            .Replace("Key ability", "Key attribute");
        return classFeat;
    }
    
    /// <summary>Enumerable function to create feats for the Guardian's features.</summary>
    public static IEnumerable<Feat> CreateFeatures()
    {
        // Guardian's Armor
        yield return new Feat(
                ModData.FeatNames.GuardiansArmor,
                "Even when you are struck, your armor protects you from some harm.",
                $"While wearing medium or heavy armor, you gain resistance to {ModData.Tooltips.CommonDamageTypesRemastered("physical")} damage equal to 1 + half your level.\n\nIn addition, you can rest normally while wearing medium and heavy armor.",
                [],
                null)
            .WithPermanentQEffect(null, qfFeat =>
            {
                qfFeat.AddToDefenseBlock = qfThis =>
                {
                    const string line = "{b}Guardian's Armor.{/b} ";
                    if (qfThis.Owner.Armor.Item is { } item &&
                        (item.HasTrait(Trait.MediumArmor) || item.HasTrait(Trait.HeavyArmor)))
                        return line + "You can rest normally in all armor.";
                    return line + $"While wearing medium or heavy armor, you resist {{Blue}}{1 + (qfFeat.Owner.Level / 2)}{{/Blue}} {ModData.Tooltips.CommonDamageTypesRemastered("physical")} damage. You can also rest normally in all armor.";
                };
                qfFeat.StateCheck = self =>
                {
                    if (self.Owner.Armor.Item is not { } item ||
                        (!item.HasTrait(Trait.MediumArmor) && !item.HasTrait(Trait.HeavyArmor)))
                        return;
                    int amount = 1 + (self.Owner.Level / 2);
                    self.Owner.WeaknessAndResistance.AddSpecialResistance(
                        "physical",
                        (_, dk) => dk.IsPhysical(),
                        amount,
                        null);
                };
                qfFeat.StartOfCombatBeforeOpeningCutscene = async qfThis =>
                {
                    qfThis.Tag = qfThis.Owner.BaseArmor;
                };
                qfFeat.StartOfCombat = async qfThis =>
                {
                    if (qfThis.Owner.BaseArmor is null && qfThis.Tag is Item { ArmorProperties: not null } tagItem)
                    {
                        qfThis.Owner.BaseArmor = tagItem;
                        // TODO: Comfort trait
                        // Heavy armor is replaced with padded armor?
                        if ((tagItem.HasTrait(Trait.MediumArmor) || tagItem.HasTrait(Trait.HeavyArmor)) && qfThis.Owner.FindQEffect(QEffectId.SpeakAboutMissingArmor) is { } s2e3_armor)
                            s2e3_armor.StartOfYourPrimaryTurn = async (effect, self) =>
                            {
                                if (!self.Actions.CanTakeActions())
                                    return;
                                effect.ExpiresAt = ExpirationCondition.Immediately;
                                await self.Battle.Cinematics.ShowQuickBubble(
                                    self,
                                    "{Green}{b}Guardian's Armor!{b}{/Green}\nIt's a good thing I can sleep in my armor. Now to pick up my weapons.");
                            };
                    }
                };
            });
        
        // Taunt
        yield return new Feat(
                ModData.FeatNames.Taunt,
                "With an attention-grabbing gesture, noise, cutting remark, or threatening shout, you attempt to draw an enemy to you instead of your allies. Even mindless creatures are drawn to your taunts.",
                """
                Choose an enemy within 30 feet to be your taunted enemy. If your taunted enemy takes a hostile action that includes at least one of your allies but doesn't include you, they take a –1 circumstance penalty to their attack rolls and DCs for that action, and they also become off-guard until the start of their next turn.

                Your enemy remains taunted until the start of your next turn, and you can have only one Taunt in effect at a time. Taunting a new enemy ends this effect on any current target.

                Taunt gains the auditory trait, visual trait, or both, depending on how you draw the target's attention.
                """,
                [Trait.Concentrate],
                null)
            .WithPermanentQEffect(null, qfFeat =>
            {
                qfFeat.AddToOffenseBlock = qfThis =>
                {
                    string targets = qfFeat.Owner.HasFeat(ModData.FeatNames.GroupTaunt)
                        ? "{Blue}up to 3 enemies{/Blue}"
                        : "an enemy";
                    string range = qfFeat.Owner.HasFeat(ModData.FeatNames.LongDistanceTaunt)
                        ? "{Blue}120 feet{/Blue}"
                        : "30 feet";
                    return $"{{b}}Taunt {{icon:Action}}{{/b}} Designate {targets} within {range}. Hostile actions which don't include you are penalized and make them off-guard.";
                };
                qfFeat.ProvideMainAction = qfThis =>
                {
                    CombatAction visualTaunt = CreateTaunt(qfThis.Owner, false, Trait.Visual);
                    visualTaunt.ContextMenuName = "Taunt (Visual)";
                    CombatAction audibleTaunt = CreateTaunt(qfThis.Owner, false, Trait.Auditory);
                    audibleTaunt.ContextMenuName = "Taunt (Auditory)";
                    
                    return new SubmenuPossibility(
                        qfThis.Owner.HasFeat(ModData.FeatNames.GroupTaunt) ? ModData.Illustrations.Taunt_3 : ModData.Illustrations.Taunt_1,
                        "Taunt")
                    {
                        SubmenuId = ModData.SubmenuIds.Taunt,
                        PossibilityGroup = ModData.PossibilityGroups.TAUNT_ACTIONS,
                        SpellIfAny = CreateTaunt(qfThis.Owner),
                        Subsections = [
                            new PossibilitySection("Taunt")
                            {
                                PossibilitySectionId = ModData.PossibilitySectionIds.BasicTaunts,
                                Possibilities = [
                                    new ActionPossibility(audibleTaunt){Caption = "Auditory"},
                                    new ActionPossibility(visualTaunt){Caption = "Visual"},
                                ]
                            },
                            new PossibilitySection("Other Activities")
                            {
                                PossibilitySectionId = ModData.PossibilitySectionIds.TauntActivities
                            }
                        ]
                    };
                };
            });
        
        // Intercept Attack Toggles
        yield return CreateInterceptAttackToggle(
            ModData.FeatNames.InterceptToggleAlreadyReducedDamage,
            "for damage that's already being reduced by any amount, unless that damage would knock out an ally.",
            "For most builds, there's not much point in responding to damage that's already been reduced, since the gains in value are small.",
            (action, dEvent) =>
                dEvent.KindedDamages.Any(kd => kd.ResolvedDamage < kd.OriginalResolvedDamage)
                && dEvent.TargetCreature.HP > dEvent.KindedDamages.Sum(kd => kd.ResolvedDamage)
                    ? "Damage is already being reduced"
                    : null,
            IllustrationName.DeflectCriticalHit);
        yield return CreateInterceptAttackToggle(
            ModData.FeatNames.InterceptToggleCompanions,
            "for animal companions.",
            "You may have companions which are expendable to your party, have an easier time healing them than the guardian, or otherwise are in a tough fight where losing your companion is a necessary sacrifice.",
            (action, dEvent) =>
                dEvent.TargetCreature.HasTrait(Trait.AnimalCompanion)
                    ? "Creature is a companion"
                    : null,
            IllustrationName.AnimalFormBear);
        yield return CreateInterceptAttackToggle(
            ModData.FeatNames.InterceptToggleCrits,
            "a critical hit, unless that ally would be knocked out.",
            "Resistance is a flat reduction, barely affecting the damage total. Your guardian might be one of your party's primary damage dealers, and can't afford to eat a crit slightly better than another party member. You might also have better tools to mitigate or avenge wild crits.",
            (action, dEvent) =>
                dEvent.CheckResult >= CheckResult.CriticalSuccess
                && dEvent.TargetCreature.HP > dEvent.KindedDamages.Sum(kd => kd.ResolvedDamage)
                    ? "Damage is critical"
                    : null,
            IllustrationName.StarHit);
        yield return CreateInterceptAttackToggle(
            ModData.FeatNames.InterceptToggleHits,
            "a normal hit, unless that ally would be knocked out.",
            "Your Guardian might be using their reaction in a highly offensive way, such as for Reactive Strike, or prefer to use Shield Block instead. Whatever the reason, this ensures you only use Intercept Attack when absolutely necessary (critical hits).",
            (action, dEvent) =>
                dEvent.CheckResult < CheckResult.CriticalSuccess
                && dEvent.TargetCreature.HP > dEvent.KindedDamages.Sum(kd => kd.ResolvedDamage)
                    ? "Damage is just a normal hit"
                    : null,
            IllustrationName.Swipe);
        yield return CreateInterceptAttackToggle(
            ModData.FeatNames.InterceptToggleKO,
            "a hit that would knock you out. {i}(Note: Guardian's Armor is factored in, but not any other potential damage reduction.){/i}",
            "Your Guardian might be a medic or can cast healing spells. You might be a major striker in the party (using 2H weapons instead of having a 2nd reaction for Shield Block). Either way, you can't afford to be the one to go down most of the time.",
            (action, dEvent) =>
            {
                int totalDamage = dEvent.KindedDamages.Sum(kd => kd.ResolvedDamage);
                int appliedGuardiansArmor = dEvent.KindedDamages.Count(kd =>
                    kd.DamageKind.IsPhysical()) * (1 + (action.Owner.HP / 2));
                    /*? action.Owner.WeaknessAndResistance.Resistances.MaxBy(res =>
                        (res.DamageKind.IsPhysical() || (res is SpecialResistance {} spec && spec.Applicable.Invoke(dEvent.CombatAction, kd, dEvent)))
                            ? res.Value
                            : 0)*/
                int hp = action.Owner.HP + appliedGuardiansArmor;
                return totalDamage > hp
                    ? "Damage would knock you out"
                    : null;
            },
            IllustrationName.Dying);
        yield return CreateInterceptAttackToggle(
            ModData.FeatNames.InterceptToggleSummons,
            $"for summoned creatures (including the tree produced by {SpellId.ProtectorTree.ToLink("protector tree", Trait.Druid, 1)}).",
            "Your party might have a large number of summons, either in quantity or in spawn-rate; or otherwise you value your own HP more than theirs.",
            (action, dEvent) =>
                dEvent.TargetCreature.HasTrait(Trait.Summoned)
                || dEvent.TargetCreature.CreatureId == CreatureId.ProtectorTree
                    ? "Creature is a summon"
                    : null,
            IllustrationName.SummonElemental);
        
        // Intercept Attack
        yield return new Feat(
                ModData.FeatNames.InterceptAttack,
                "You fling yourself in the way of oncoming harm to protect an ally.",
                """
                {b}Trigger{/b} An ally within 10 feet of you takes physical damage.
                
                You can Step, but you must end your movement adjacent to the triggering ally. You take the damage instead of the triggering ally. Apply your own immunities, weaknesses, and resistances to the damage, not the ally's.

                {b}Special{/b} You can extend this ability to an ally within 15 feet of you if the damage comes from your taunted enemy. If this ally is farther than you can Step to reach, you can Stride instead of Stepping; you still must end the movement adjacent to your ally.
                """,
                [],
                null)
            .WithOnSheet(values =>
            {
                values.AddSelectionOption(new MultipleFeatSelectionOption(
                        "InterceptAttackToggles",
                        ModData.Illustrations.InterceptAttack.IllustrationAsIconString + "Don't Intercept for...",
                        SelectionOption.PRECOMBAT_PREPARATIONS_LEVEL,
                        ft => ft.HasTrait(ModData.Traits.InterceptAttackToggle),
                        InterceptAttackToggles.Count)
                    .WithIsOptional());
            })
            .WithPermanentQEffect(null, qfFeat =>
            {
                // Cache these since they don't change often.
                string frequency = qfFeat.Owner.HasFeat(ModData.FeatNames.GuardiansIntercept)
                    ? " (Once per combat) "
                    : " ";
                string damage = "physical" + (qfFeat.Owner.HasFeat(ModData.FeatNames.EnergyInterceptor)
                    ? " {Blue}or energy (but not vitality or void){/Blue}"
                    : null);
                bool unarmored =
                    qfFeat.Owner.HasFeat(ModData.FeatNames.ArmoredResistance)
                    && !ModData.CommonRequirements.MustWearMediumOrHeavyArmor()
                        .Satisfied(qfFeat.Owner, qfFeat.Owner);
                // Add Intercept Attack to the defense section,
                // with considerations for multiclassed Guardians.
                qfFeat.AddToDefenseBlock = qfThis =>
                {
                    const string title = "{b}Intercept Attack {icon:Reaction}{/b}";
                    string desc = $"Take {damage} damage for an adjacent ally, Stepping towards the ally if necessary, or Striding if the attacker is your taunted enemy";
                    if (qfThis.Owner.HasFeat(ModData.FeatNames.ArmoredResistance))
                    {
                        desc += "; ";
                        if (unarmored)
                            desc += "{Red}(must be wearing medium or heavy armor){/Red} ";
                        desc += $"{{Blue}}and resisting {{b}}{qfThis.Owner.Level / 2}{{/b}} physical damage{{/Blue}}";
                    }
                    desc += ".";
                    return title + (frequency + desc).WithTag(qfThis.Owner.PersistentUsedUpResources.UsedUpActions.Contains(
                        ModData.PersistentActions.GUARDIANS_INTERCEPT)
                        ? "strike"
                        : null);
                };
                
                qfFeat.Traits.Add(ModData.Traits.InterceptAttackToggle);
                qfFeat.Tag = new List<FeatName>(); // Don't intercept for

                // Intercept Attack functionality
                const int interceptRange = 3;
                qfFeat.AddGrantingOfTechnical(cr =>
                        qfFeat.Owner.FriendOfAndNotSelf(cr)
                        && cr.DistanceTo(qfFeat.Owner) <= interceptRange,
                    qfTech =>
                    {
                        qfTech.YouAreDealtDamageReaction = (qfTech2, dEvent) =>
                        {
                            Creature guardian = qfFeat.Owner;
                            Creature ally = qfTech2.Owner;
                            Creature attacker = dEvent.Source;
                            
                            CombatAction interceptAttack = CreateInterceptAttack(
                                guardian, attacker, dEvent, out DamageEvent iEvent);
                            
                            if (!interceptAttack.CanBeginToUse(qfFeat.Owner))
                                return null;
                            
                            bool canStride = ModData.CommonRequirements.IsMyTauntedEnemy(guardian, attacker);
                            bool isCritical = dEvent.CheckResult is CheckResult.CriticalSuccess or CheckResult.CriticalFailure;
                            int allyDamage = dEvent.TotalResolvedDamage;
                            guardian.WeaknessAndResistance.Reset();
                            int guardianDamage = iEvent.KindedDamages
                                .Where(kd =>
                                    !guardian.WeaknessAndResistance.Immunities.Contains(kd.DamageKind)
                                    && (!Alignments.IsAlignmentDamage(kd.DamageKind)
                                        || Alignments.IsCreatureVulnerableToAlignmentDamage(guardian, kd.DamageKind)))
                                .Sum(kd =>
                                {
                                    int dmg = kd.DiceFormula?.RollResult() ?? 0;
                                    if (dmg == 0)
                                        return dmg;
                                    int weak = guardian.WeaknessAndResistance
                                        .GetAndApplyWeakness(iEvent.CombatAction, kd, iEvent)
                                        .Sum(weak => weak.Item1);
                                    dmg += weak;
                                    int resist = guardian.WeaknessAndResistance.GetAndApplyResistanceWithName(
                                        iEvent.CombatAction, kd, dmg, iEvent).Item1;
                                    dmg -= resist;
                                    return dmg;
                                });
                            string describeDamage = guardianDamage.WithTag("b").WithColor(isCritical ? "Red" : null);
                            if (allyDamage != guardianDamage)
                                describeDamage += $" of {allyDamage.WithTag("b").WithColor(isCritical ? "Red" : null)}";
                            describeDamage += ModData.Tooltips.InterceptAttackEstimation;
                            guardian.WeaknessAndResistance.Reset();

                            ReactionOption react = ReactionOption.WrapFullcastWithChosenTargets(
                                interceptAttack,
                                ChosenTargets.CreateSingleTarget(ally),
                                $"Step {(canStride ? "{Green}or Stride{/Green} " : null)}towards {ally.ToColoredName()} and take {describeDamage} damage.");

                            return react;
                        };
                    });
                
                // Intercept filter toggles
                qfFeat.ProvideActionIntoPossibilitySection = (qfThis, section) =>
                {
                    if (qfThis.Owner.PersistentCharacterSheet is null)
                        return null;
                    if (section.PossibilitySectionId is not PossibilitySectionId.SkillActions)
                        return null;
                    
                    return new SubmenuPossibility(
                            ModData.Illustrations.InterceptAttack,
                            "Intercept Attack Options")
                    {
                        Subsections =
                        [
                            new PossibilitySection("Intercept for...")
                            {
                                PossibilitySectionId = ModData.PossibilitySectionIds.InterceptAttackToggles,
                                Possibilities = InterceptAttackToggles
                                    .Select(fn => (Possibility)CreateToggleAction(AllFeats.GetFeatByFeatName(fn)))
                                    .ToList()
                            }
                        ]
                    }
                    .WithPossibilityGroup(Constants.POSSIBILITY_GROUP_TOGGLES);

                    ActionPossibility CreateToggleAction(Feat toggle)
                    {
                        List<FeatName>? activeToggles = qfFeat.Tag as List<FeatName>;
                        bool noIntercept =
                            activeToggles is not null
                            && activeToggles.Contains(toggle.FeatName);
                        string baseName = toggle.DisplayName(qfThis.Owner.PersistentCharacterSheet!);
                        return new ActionPossibility(
                            new CombatAction(
                                qfThis.Owner,
                                new CornerIllustration(
                                    toggle.Illustration ?? IllustrationName.Shield,
                                    noIntercept ? ModData.Illustrations.NoSymbol : ModData.Illustrations.CheckSymbol,
                                    Direction.Southeast),
                                baseName + (noIntercept ? " (Enable)" : " (Disable)"),
                                [Trait.Basic, Trait.DoesNotPreventDelay, Trait.DoNotShowOverheadOfActionName],
                                noIntercept
                                    ? toggle.RulesText.Replace("Don't ask to", "Ask to")
                                    : toggle.RulesText,
                                Target.Self())
                            .WithActionCost(0)
                            .WithEffectOnSelf(async (action, self) =>
                            {
                                if (activeToggles is null)
                                    return;
                                if (noIntercept)
                                    activeToggles.Remove(toggle.FeatName);
                                else
                                    activeToggles.Add(toggle.FeatName);
                                noIntercept = !noIntercept;
                                self.Overhead(
                                    // Text is mirrored; overhead tells you what you set it to
                                    (noIntercept ? "Don't Intercept: " : "Intercept: ") + baseName,
                                    Color.Black,
                                    self.Name + "");
                            }))
                        {
                            Caption = baseName + (noIntercept ? " (Disabled)" : " (Enabled)")
                        };
                    }
                };
                
                // Applying Intercept filter toggles
                qfFeat.PreventTakingAction = action =>
                {
                    if (action.ActionId != ModData.ActionIds.InterceptAttack
                        || action.Tag is not DamageEvent dEvent)
                        return null;
                    if (qfFeat.Owner.QEffects.FirstOrDefault(qf => qf.Traits.Contains(ModData.Traits.InterceptAttackToggle))
                            is not { Tag: List<FeatName> activeToggles })
                        return null;
                    foreach (Feat feat in activeToggles.Select(AllFeats.GetFeatByFeatName))
                    {
                        if (feat.Tag is not Func<CombatAction, DamageEvent, string?> preventAction)
                            continue;
                        if (preventAction.Invoke(action, dEvent) is { } reason)
                            return reason;
                    }
                    return null;
                };
            });
        
        // Tough to Kill
        yield return new Feat(
                ModData.FeatNames.ToughToKill,
                "The protectiveness of your armor ensures that even if you fall, you take longer to die.",
                "You gain the Diehard general feat {i}(you should retrain it if you already have it){/i}. Additionally, the first time each day you'd die while at dying 3 or higher, you stay at dying 2 instead.",
                [],
                null)
            .WithOnSheet(values =>
            {
                if (values.HasFeat(FeatName.Diehard))
                    values.AddSelectionOption(new SingleFeatSelectionOption(
                        "RetrainDieHard",
                        "Retrain die hard",
                        values.CurrentLevel,
                        ft => ft.HasTrait(Trait.General) && ft.LevelIfAny <= 3));
                else
                    values.GrantFeat(FeatName.Diehard);
            })
            .WithPermanentQEffect(null, qfFeat =>
            {
                // Cache so that updating it is less performance intensive
                string description = "Once per day, you remain at dying 2 when you'd die.";
                qfFeat.AddToDefenseBlock = _ => "{b}Tough to Kill.{/b} " + description;
                
                // Update description if already used
                if (qfFeat.Owner.PersistentUsedUpResources.UsedUpActions.Contains(ModData.PersistentActions.TOUGH_TO_KILL))
                    UseUpDescription();
                
                // Change from tabletop: Only triggers when you'd actually die.
                qfFeat.PreventDeathDueToDyingReaction = (qfThis, dEvent) =>
                {
                    // Only works if you're dying at dying 3+, such that dying 2 would keep you alive
                    if (dEvent.Dying.Value < 3
                        || DeathRules.GetMaximumDying(qfThis.Owner) < 3
                        || qfThis.Owner.PersistentUsedUpResources.UsedUpActions.Contains(ModData.PersistentActions
                            .TOUGH_TO_KILL))
                        return null;

                    CombatAction ttk = new CombatAction(
                            qfThis.Owner,
                            ModData.Illustrations.ToughToKill,
                            "Tough to Kill",
                            [ModData.Traits.Guardian],
                            """
                            {i}The protectiveness of your armor ensures that even if you fall, you take longer to die.{/i}

                            You gain the Diehard general feat. Additionally, the first time each day you'd die while at dying 3 or higher, you stay at dying 2 instead.
                            """,
                            Target.Self())
                        .WithActionCost(0);

                    ReactionOption alive = ReactionOption.CreateFromCombatActionCustom(
                            ttk,
                            $"Reduce your dying {dEvent.Dying.Value} to dying 2 and remain alive.",
                            async () => StayingAlive(dEvent, ttk))
                        .WithDoesNotCountAsYourTriggerResponse();

                    return alive;
                };
                return;

                void StayingAlive(DeathEvent dEvent, CombatAction ttk) // Ah! Ha! Ha! Ha!
                {
                    dEvent.Dying.Value = 2;
                    dEvent.PreventDeath = true;
                    dEvent.Dying.Owner.PersistentUsedUpResources.UsedUpActions
                        .Add(ModData.PersistentActions.TOUGH_TO_KILL);
                    dEvent.Dying.Owner.Overhead(
                        "Tough to Kill!!",
                        Color.Lime,
                        $"{dEvent.Dying.Owner.ToColoredName()} remains at dying 2 due to {{b}}Tough to Kill{{/b}}!",
                        ttk.Name, ttk.Description, ttk.Traits);
                    UseUpDescription();
                }

                void UseUpDescription()
                {
                    if (description[0] != '{')
                        description = description.WithTag("strike");
                }
            });
        
        // Reaction Time
        yield return new Feat(
                ModData.FeatNames.ReactionTime,
                "You're always on the lookout for danger and can react to it in an instant.",
                // Wording altered slightly since multiclasses cannot acquire Ever Ready, nor Reaction Time.
                "At the start of combat and for each of your turns, you gain an additional reaction that you can use only for reactions from guardian feats or class features (including Shield Block).",
                [],
                null)
            .WithPermanentQEffect(
                "You have an extra reaction you can use for guardian feats and features (including Shield Block).",
                qfFeat =>
                {
                    qfFeat.Id = ModData.QEffectIds.ReactionTime;
                    qfFeat.OfferExtraReaction = (qfThis, questionText, reactionTraits) => 
                        reactionTraits.ContainsOneOf([
                            ModData.Traits.Guardian,
                            Trait.AttackOfOpportunity,
                            Trait.ShieldBlock,
                        ]) || questionText.ToLower().Contains("reactive shield")
                            ? ModData.CommonReactionKeys.REACTION_TIME
                            : null;
                });
        
        // Battle Hardened
        yield return new Feat(
                ModData.FeatNames.BattleHardened,
                "Your experience in battle helps protect you against magic and toxins alike.",
                "Your proficiency rank for Fortitude saves increases to master. When you roll a success on a Fortitude save, you get a critical success instead.",
                [], null)
            .WithOnSheet(values =>
                values.SetProficiency(Trait.Fortitude, Proficiency.Master))
            .WithOnCreature((sheet, self) =>
            {
                CommonCharacterFeatures.AddEvasion(sheet, self, "Battle Hardened", Defense.Fortitude);
                self.QEffects.FirstOrDefault(qf => qf.Name == "Battle Hardened")
                    ?.With(qf =>
                    {
                        qf.Innate = false;
                        string desc = qf.Description!;
                        qf.Description = null;
                        qf.AddToDefenseBlock = _ => "{b}Battle Hardened.{/b} " + desc;
                    });
            });
        
        // Unyielding Resolve
        yield return new Feat(
                ModData.FeatNames.UnyieldingResolve,
                "Stalwart as your armor, you refuse to break.",
                "Your proficiency ranks for Will saves increases to master. When you roll a success on a Will save, you get a critical success instead.",
                [], null)
            .WithOnSheet(values =>
                values.SetProficiency(Trait.Will, Proficiency.Master))
            .WithOnCreature((sheet, self) =>
            {
                CommonCharacterFeatures.AddEvasion(sheet, self, "Unyielding Resolve", Defense.Will);
                self.QEffects.FirstOrDefault(qf => qf.Name == "Unyielding Resolve")
                    ?.With(qf =>
                    {
                        qf.Innate = false;
                        string desc = qf.Description!;
                        qf.Description = null;
                        qf.AddToDefenseBlock = _ => "{b}Unyielding Resolve.{/b} " + desc;
                    });
            });
        
        // Guardian Mastery
        yield return new Feat(
                ModData.FeatNames.GuardianMastery,
                "You are known for your suit of armor more than the person inside.",
                "While wearing armor, when you attempt a Reflex save, you can add your armor's item bonus to AC instead of your Dexterity modifier if it's higher; if your armor has the bulwark trait, increase this bonus by 1. If you get a success when you do this, you get a critical success instead.",
                /*"While wearing armor, when you attempt a Reflex save to avoid a damaging effect, such as a fireball, you can add your armor's item bonus to AC instead of your Dexterity modifier; if your armor has the bulwark trait, increase this bonus by 1. If you get a success when you do this, you get a critical success instead."*/
                [],
                null)
            .WithPermanentQEffect(null, qfFeat =>
            {
                qfFeat.AddToDefenseBlock = qfThis =>
                {
                    string bonus = qfThis.Tag is not true
                        ? "your armor's AC".WithColor("Red")
                        : $"a {{b}}+{ACBonus().AC}{{/b}} item bonus";
                    return $"{{b}}Guardian Mastery.{{/b}} You use {bonus} instead of your Dexterity for Reflex saves{(qfThis.Tag is not true ? " (+1 with bulwark)" : null)}. If you succeed on a Reflex save, you critically succeed instead.";
                };
                qfFeat.StateCheck = qfThis =>
                {
                    qfThis.Tag = qfThis.Owner.BaseArmor is { ArmorProperties: not null };
                };
                qfFeat.AdjustSavingThrowCheckResult = (qfThis, def,_, result) =>
                    def != Defense.Reflex || result != CheckResult.Success || qfThis.Owner.Armor.Item == null
                        ? result
                        : CheckResult.CriticalSuccess;
                qfFeat.BonusToDefenses = (qfThis, _, def) =>
                {
                    if (def is not Defense.Reflex || qfThis.Tag is not true)
                        return null;
                    return new Bonus(ACBonus().Final, BonusType.Item, "Guardian mastery");
                };
                
                return;

                (int Final, int AC, int DEX) ACBonus()
                {
                    Armor armor = qfFeat.Owner.Armor;
                    int dexterity = qfFeat.Owner.PersistentCharacterSheet != null
                        ? qfFeat.Owner.PersistentCharacterSheet.Calculated.FinalAbilityScores.TotalModifier(Ability.Dexterity)
                        : qfFeat.Owner.Abilities.Dexterity;
                    bool hasBulwark = armor.Item != null && armor.Item.HasTrait(Trait.Bulwark);
                    bool hasMightyBulwark = qfFeat.Owner.HasEffect(QEffectId.MightyBulwark);
                    int finalDex = Math.Max(
                        dexterity,
                        hasBulwark ? (hasMightyBulwark ? 4 : 3) : -99);
                    int AC = armor.ItemBonus + (hasBulwark ? 1 : 0); // Includes base AC plus increases
                    int amount = Math.Max(0, AC - finalDex);
                    return (amount, AC, finalDex);
                }
            });
    }

    public static void LoadMirrorEntity()
    {
        MirrorEntity.RegisterClassTemplate(
            ModData.Traits.Guardian,
            MirrorEntity.MirrorEntityBaseStatblock.Fighter,
            cr =>
            {
                // The basic concept is this:
                // - It should feel both unique and iconic to fight.
                // - It should not have as much offense, since it's more durable.
                // - It can also have some of its offense put into control.
                
                // Unique and iconic: shield build.
                // Unique: control runes.
                // (This also helps to reduce their damage.)
                cr.WithFeat(FeatName.ShieldBlock);
                cr.HeldItems.Clear();
                cr.AddHeldItem(Items.CreateNew(ItemName.Longsword)
                    .WithModificationRune(ItemName.WeaponPotencyRunestone2)
                    .WithModificationRune(ItemName.GreaterStrikingRunestone)
                    .WithModificationRune(ItemName.NightmareRunestone)
                    .WithModificationRune(ItemName.RootingRunestoneGreater));
                cr.AddHeldItem(Items.CreateNew(ItemName.SturdyShield15)
                    .WithModificationRune(ItemName.WeaponPotencyRunestone2)
                    .WithModificationRune(ItemName.GreaterStrikingRunestone)
                    .WithModificationRune(ItemName.NightmareRunestone)
                    .WithModificationRune(ItemName.RootingRunestoneGreater));
                
                // Balance:
                // - Bonus STR (this is an offensive martial)
                // - Lower DEX (heavy guardians are clunky)
                // - Lower INT
                cr.Abilities.Strength++;
                cr.Abilities.Dexterity--;
                cr.Abilities.Intelligence--;
                
                // Iconic: wears heavy armor.
                cr.WithExtraTrait(Trait.MetalArmor);
                
                // Iconic: physical resistance.
                // - This takes the place of bonus HP (Fighter), healing (Champion, Lay on Hands), or other durability (Barbarian, Rage).
                cr.AddQEffect(QEffect.DamageResistancePhysical(5));
                
                // Balance: +2 AC.
                // - Champion gets this, so Guardian does too.
                cr.AddQEffect(new QEffect()
                {
                    BonusToDefenses = (_, _, def) =>
                        def is Defense.AC ? new Bonus(2, BonusType.Untyped, "Guardian") : null,
                });
                
                // Iconic: Intercept Attack.
                cr.WithFeat(ModData.FeatNames.InterceptAttack);
                
                // Iconic: Taunt.
                // To incentivize Taunting, and to simplify feat-lines like
                // Taunting Strike or Group Taunt, this is a free action after any Strike or Raise a Shield.
                cr.AddQEffect(new QEffect()
                {
                    // Up to 3 targets
                    Id = ModData.QEffectIds.GroupTaunt,
                    AddToOffenseBlock = qfThis =>
                        $"{{b}}Effortless Taunts.{{/b}} ({qfThis.Owner.Battle.AllCreatures.Count(enemy => ModData.CommonRequirements.IsMyTauntedEnemy(qfThis.Owner, enemy))}/3) you Raise a Shield or make a Strike, you Taunt {{icon:FreeAction}} a creature until the start of your next turn; a taunted enemy who takes a hostile action against one of your allies that doesn't include you suffers a -1 circumstance penalty to the action's attacks and DCs, and becomes {{r:flat-footed}}off-guard{{/r}} for 1 round.",
                    AfterYouTakeAction = async (qfThis, action) =>
                    {
                        // Only 3 taunted enemies
                        if (qfThis.Owner.Battle.AllCreatures
                                .Count(enemy =>
                                    enemy.FindQEffect(ModData.QEffectIds.TauntTarget) is { } taunt
                                    && taunt.Source == qfThis.Owner)
                            > 2)
                            return;

                        // Strikes and Raise a Shield only.
                        if (!action.HasTrait(Trait.Strike) && action.ActionId is not ActionId.RaiseShield)
                            return;
                        
                        // Visual taunts, as fidelity to Taunting Strike and Shielding Taunt.
                        // This also makes them not ignore concealment mechanics.
                        CombatAction taunt = CreateTaunt(
                                qfThis.Owner, true, Trait.Visual)
                            .WithActionCost(0)
                            .WithNewTarget(Target.Ranged(6)
                                .WithAdditionalConditionOnTargetCreature((a, d) =>
                                    ModData.CommonRequirements.IsMyTauntedEnemy(a, d)
                                        ? Usability.NotUsableOnThisCreature("already taunted")
                                        : Usability.Usable));
                        
                        Creature? target = null;
                        // Use a chosen target (Strike) if there is one, and it's not already taunted.
                        if (action.HasTrait(Trait.Strike)
                            && action.ChosenTargets.ChosenCreature is not null
                            && !ModData.CommonRequirements.IsMyTauntedEnemy(qfThis.Owner, action.ChosenTargets.ChosenCreature))
                            target = action.ChosenTargets.ChosenCreature;

                        if (target is null)
                            await qfThis.Owner.Battle.GameLoop.FullCast(taunt);
                        else
                            await qfThis.Owner.Battle.GameLoop.FullCast(
                            taunt, ChosenTargets.CreateSingleTarget(target));
                    }
                });
                
                // Needs feat-power (4-5).
                // 1. Taunting Strike. (rolled into Effortless Taunts)
                // 2. Shielding Taunt. (rolled into Effortless Taunts)
                // 3. Group Taunt. (rolled into Effortless Taunts)
                // 4. Shield Wallop
                cr.WithFeat(ModData.FeatNames.ShieldWallop);
                // 5. Devastating Shield Wallop
                cr.WithFeat(ModData.FeatNames.DevastatingShieldWallop);
            });
    }

    /// <summary>
    /// Creates the Taunt <see cref="CombatAction"/>.
    /// </summary>
    /// <param name="owner">The guardian that owns this action.</param>
    /// <param name="oneCreatureOnly">If TRUE, then this Taunt only affects one creature, even if it could affect more due to some other ability.</param>
    /// <param name="extraTraits">Extra <see cref="Trait"/>s, if any, to add to the action. This will usually be <see cref="Trait.Auditory"/> and <see cref="Trait.Visual"/>.</param>
    /// <returns></returns>
    public static CombatAction CreateTaunt(Creature owner, bool oneCreatureOnly = false, params Trait[] extraTraits)
    {
        if (extraTraits.Contains(Trait.Auditory) && !extraTraits.Contains(Trait.UnaffectedByConcealment))
            extraTraits = extraTraits.Append(Trait.UnaffectedByConcealment).ToArray();
        bool hasGroupTaunt = owner.HasEffect(ModData.QEffectIds.GroupTaunt);
        int tauntLimit = hasGroupTaunt ? 3 : 1;
        int distance = (owner.HasFeat(ModData.FeatNames.LongDistanceTaunt) ? 120 : 30) / 5;
        Illustration tauntIcon = !oneCreatureOnly && hasGroupTaunt
            ? ModData.Illustrations.Taunt_3
            : ModData.Illustrations.Taunt_1;
        Target tauntTargeting = Target.MultipleCreatureTargets(
            !oneCreatureOnly && hasGroupTaunt ? tauntLimit : 1,
            () => extraTraits.Contains(Trait.Visual)
                ? Target.Ranged(distance)
                : Target.Distance(distance));
        return new CombatAction(
                owner,
                tauntIcon,
                "Taunt",
                [Trait.Basic, ModData.ModTrait, ModData.Traits.Guardian, Trait.Concentrate, Trait.DoNotShowOverheadOfActionName, ..extraTraits],
                $$"""
                  {i}With an attention-grabbing gesture, noise, cutting remark, or threatening shout, you attempt to draw an enemy to you instead of your allies. Even mindless creatures are drawn to your taunts.{/i}

                  {b}Range{b} {{distance * 5}} feet

                  The target becomes your taunted enemy. If they take a hostile action that includes at least one of your allies but doesn't include you, they take a –1 circumstance penalty to their attack rolls and DCs for that action, and they also become off-guard until the start of their next turn.

                  Your enemy remains taunted until the start of your next turn, and you can have only one Taunt in effect at a time. Taunting a new enemy ends this effect on any current target.{{(extraTraits.Length == 0 ? "\n\nTaunt gains the auditory trait, visual trait, or both, depending on how you draw the target's attention." : null)}}
                  """,
                tauntTargeting)
            .WithActionCost(1)
            .WithActionId(ModData.ActionIds.Taunt)
            .WithSoundEffect(ModData.SfxNames.Taunt(owner, extraTraits))
            .With(caThis =>
            {
                if (caThis.HasTrait(Trait.UnaffectedByConcealment))
                    return;
                caThis.TooltipCreator = (action, target, index) =>
                {
                    if (HiddenRules.DetermineConcealmentCheckDC(action, target) is not { } DC)
                        return "Choose this creature as the target.";
                    
                    return CombatActionExecution.BreakdownAttackForTooltip(
                            CombatAction.CreateSimple(action.Owner, action.Name)
                                .WithActiveRollSpecification(new ActiveRollSpecification(
                                    (_, _, _) =>
                                        new CalculatedNumber(0, "Flat Check", []),
                                    Checks.FlatDC(DC))),
                            target)
                        .TooltipDescription;
                };
            })
            .WithEffectOnEachTarget(async (thisAction, caster, target, result) =>
            {
                target.AddQEffect(TauntedTarget(caster));
            })
            .WithEffectOnChosenTargets(async (caster, targets) =>
            { 
                // Handle when you have too many new taunted creatures
                List<Creature> newTaunts = targets.ChosenCreatures;
                List<Creature> oldTaunts = caster.Battle.AllCreatures
                    .Except(newTaunts)
                    .Where(cr => ModData.CommonRequirements.IsMyTauntedEnemy(caster, cr))
                    .ToList();
                int tauntCount = oldTaunts.Count + newTaunts.Count;
                int overLimit = Math.Max(0, tauntCount - tauntLimit);
                bool passed = false;
                for (int i = 0; i < overLimit; i++)
                {
                    if (oldTaunts.Count == 0)
                        break;
                    if (passed || oldTaunts.Count == overLimit-i)
                    {
                        oldTaunts.Remove(RemoveMyTaunt(caster, oldTaunts[0]));
                        continue;
                    }
                    Creature? chosenCreature = await caster.Battle.AskToChooseACreature(
                        caster,
                        oldTaunts,
                        tauntIcon,
                        $"Choose a creature to cease Taunting. (1/{overLimit})",
                        "Remove {Blue}Taunted{/Blue}.",
                        "Pick Anyone");
                    if (chosenCreature == null)
                        passed = true;
                    else
                        oldTaunts.Remove(RemoveMyTaunt(caster, chosenCreature));
                }

                return;
                
                Creature RemoveMyTaunt(Creature taunter, Creature tauntee)
                {
                    tauntee.RemoveAllQEffects(qf =>
                        qf.Id == ModData.QEffectIds.TauntTarget
                        && qf.Source == taunter);
                    tauntee.Battle.Log($"{tauntee.Name} is no longer taunted by {taunter.Name}.");
                    return tauntee;
                }
            });
    }

    /// <summary>
    /// The "taunted enemy" QEffect.
    /// </summary>
    public static QEffect TauntedTarget(Creature taunter)
    {
        return new QEffect(
            "Taunted",
            $"Hostile actions that don't include {{Blue}}{taunter.Name}{{/Blue}} take a -1 circumstance penalty to any of its attack rolls and DCs, and you become off-guard until the start of your next turn.",
            ExpirationCondition.ExpiresAtStartOfSourcesTurn,
            taunter,
            ModData.Illustrations.Taunt_1)
        {
            Id = ModData.QEffectIds.TauntTarget,
            Key = ModData.CommonQfKeys.TAUNTED_ENEMY+taunter.Name, // Discard duplicates for each source
            CountsAsADebuff = true,
            BonusToAttackRolls = (qfThis, action, target) =>
            {
                if (!action.HasTrait(Trait.Attack))
                    return null;
                if (action.ActiveRollSpecification?.TaggedDetermineBonus.InvolvedSkill != null)
                    return null;
                if (!ActionTriggersTaunt(action, taunter))
                    return null;
                return TauntPenalty(target);
            },
            BonusToSpellSaveDCsForSpecificSpell = (qfThis2, action) =>
            {
                if (!ActionTriggersTaunt(action, taunter))
                    return null;
                return TauntPenalty(action.ChosenTargets.ChosenCreatures
                    .Union(action.ChosenTargets.AllCreaturesInArea)
                    .FirstOrDefault(cr => cr.QEffects.Any(qf =>
                        qf.Id == ModData.QEffectIds.BodyguardCharge && qf.Source == taunter)));
            },
            YouBeginAction = async (qfThis, action) =>
            {
                if (!ActionTriggersTaunt(action, taunter))
                    return;
                QEffect offguard = QEffect.FlatFooted("Taunt");
                offguard.Name = "Off-Guard (Taunt)";
                offguard.Description = "{i}You ignored {Blue}"+taunter.Name+"{/Blue}'s taunt.{/i}\n" + offguard.Description;
                offguard.ExpiresAt = ExpirationCondition.ExpiresAtStartOfYourTurn;
                offguard.Source = taunter;
                offguard.Key = ModData.CommonQfKeys.OFF_GUARD_DUE_TO_TAUNT+taunter;
                offguard.WhenYouAcquireThis += qfGuard =>
                    qfGuard.Owner.Battle.Log($"{{b}}Taunt:{{/b}} Inflict {{r:flat-footed}}off-guard{{/r}} on {qfGuard.Owner.Name} until the start of their next turn.");
                qfThis.Owner.AddQEffect(offguard);
                
                // PETR: Temporary fix until all CombatActions which have a SavingThrow will let you apply DC penalties.
                if (!action.HasTrait(Trait.Spell))
                {
                    action.WithBonusToSave((action2, attacker, defender) =>
                        TauntPenalty(
                            defender,
                            BonusType.Untyped,
                            "Untyped (Taunt, temporary solution)",
                            true));
                }
            },
            WhenYouAcquireThis = qfThis =>
            {
                qfThis.Owner.Battle.Log($"{qfThis.Owner.Name} becomes {qfThis.Source?.Name ?? "???"}'s taunted enemy.");
            }
        };

        Bonus TauntPenalty(Creature? target, BonusType type = BonusType.Circumstance, string name = "Taunt", bool invert = false)
        {
            int amount;
            if (taunter.HasFeat(ModData.FeatNames.Bodyguard)
                && (target?.QEffects.Any(qf =>
                    qf.Id == ModData.QEffectIds.BodyguardCharge && qf.Source == taunter) ?? false))
                amount = -2;
            else
                amount = -1;
            return new Bonus(amount * (invert?-1:1), BonusType.Circumstance, name, invert ? true : null);
        }

        bool ActionTriggersTaunt(CombatAction action, Creature guardian)
        {
            var chosenCr = action.ChosenTargets.ChosenCreatures;
            var chosenArea = action.ChosenTargets.AllCreaturesInArea;
            return
                (!chosenCr.Contains(guardian) && chosenCr.Any(guardian.FriendOf))
                || (!chosenArea.Contains(guardian) && chosenArea.Any(guardian.FriendOf));
        }
    }

    /// <summary>
    /// Creates a precombat (and mid-combat) preparation.
    /// </summary>
    /// <param name="featName">The FeatName unique to the toggle.</param>
    /// <param name="interceptForWhat">A succinct description of what you will or won't react to while this selection is enabled. Precombat preps are framed as "Don't ask to Intercept ", while the combat action toggles use different language.</param>
    /// <param name="tacticsText">Additional paragraph that appears below the primary description, which explains why you might want to enable this option.</param>
    /// <param name="preventAction">The PreventTakingAction function that stops you from using Intercept Attack. </param>
    /// <param name="toggleIcon">The icon for this particular toggle setting. Used for Feat Illustrations and CombatAction CornerIllustrations.</param>
    /// <returns></returns>
    public static Feat CreateInterceptAttackToggle(FeatName featName, string interceptForWhat, string tacticsText,
        Func<CombatAction, DamageEvent, string?> preventAction, Illustration toggleIcon)
    {
        string description = $"Don't ask to Intercept {interceptForWhat.ToLower()}\n\n{{b}}Tactics{{/b}} {tacticsText}";
        Feat toggleFeat = new Feat(
                featName,
                null,
                description,
                [ModData.Traits.InterceptAttackToggle],
                null)
            .WithIllustration(toggleIcon)
            .WithTag(preventAction)
            .WithOnCreature(self =>
            {
                if (self.QEffects.FirstOrDefault(qf => qf.Traits.Contains(ModData.Traits.InterceptAttackToggle))
                    is not { Tag: List<FeatName> activeToggles })
                    return;
                activeToggles.Add(featName);
            });
        InterceptAttackToggles.Add(toggleFeat.FeatName);
        return toggleFeat;
    }

    /// <summary>
    /// Creates a CombatAction with an action cost of 0 (used as a reaction) for a given damage event.
    /// </summary>
    /// <remarks>
    /// This action should be used with <see cref="GameLoop.FullCast(CombatAction)"/> in order to apply its effects. Because this is a reaction, the target is supplied when creating the action; do not use it with the alternative overload (<see cref="GameLoop.FullCast(CombatAction, ChosenTargets)"/>).
    /// </remarks>
    /// <param name="guardian_1">The guardian taking this reaction.</param>
    /// <param name="attacker">The creature dealing damage from a damage event.</param>
    /// <param name="dEvent">The damage event being reacted to.</param>
    /// <param name="interceptEvent">The second damage event of the Intercepted Attack on the guardian.</param>
    public static CombatAction CreateInterceptAttack(Creature guardian_1, Creature attacker, DamageEvent dEvent, out DamageEvent interceptEvent)
    {
        const int interceptRange = 3;
        bool canStride = attacker.HasEffect(ModData.QEffectIds.TauntTarget);
        int stepSpeed = guardian_1.HasEffect(QEffectId.ElfStep) ? 2 : 1;
        
        List<KindedDamage> damages = [];
        foreach (KindedDamage kd in dEvent.KindedDamages)
        {
            KindedDamage newKd = new KindedDamage(
                DiceFormula.FromText(
                    kd.OriginalResolvedDamage.ToString(),
                    "Original " + kd.DamageKind.HumanizeLowerCase2()),
                kd.DamageKind)
            {
                ApplyCriticalAndHalvingEffects = kd.ApplyCriticalAndHalvingEffects,
            };
            damages.Add(newKd);
        }
        
        DamageEvent interceptedDamage = new DamageEvent(
            dEvent.CombatAction,
            guardian_1,
            dEvent.CheckResult,
            damages.ToArray())
        {
            IsSplashDamage = dEvent.IsSplashDamage,
            ContainsPrecisionDamage = dEvent.ContainsPrecisionDamage,
            //DoubleDamage = dEvent.DoubleDamage, // Doubles twice
            //HalveDamage = dEvent.HalveDamage, // Halves twice
            //Bonuses = @event.Bonuses, // Recalculates
        };

        interceptEvent = interceptedDamage;
        
        CombatAction interceptAttack = new CombatAction(
                guardian_1, 
                ModData.Illustrations.InterceptAttack, 
                "Intercept Attack", 
                [ModData.ModTrait, ModData.Traits.Guardian, Trait.UnaffectedByConcealment, Trait.DoNotShowInCombatLog, Trait.DoNotShowOverheadOfActionName], 
                $$"""
                {i}You fling yourself in the way of oncoming harm to protect an ally.{/i}
                
                {b}Trigger{/b} An ally within 10 feet of you takes physical{{(guardian_1.HasFeat(ModData.FeatNames.EnergyInterceptor) ? " {Blue}or energy (but not vitality or void){/Blue}" : null)}} damage.

                You can Step, but you must end your movement adjacent to the triggering ally. You take the damage instead of the triggering ally. Apply your own immunities, weaknesses, and resistances to the damage, not the ally's.

                {b}Special{/b} You can extend this ability to an ally within 15 feet of you if the damage comes from your taunted enemy. If this ally is farther than you can Step to reach, you can Stride instead of Stepping; you still must end the movement adjacent to your ally.
                """, 
                Target.RangedFriend(interceptRange - (canStride ? 0 : 1))
                    .WithAdditionalConditionOnTargetCreature((a,d) =>
                    {
                        if (dEvent.CombatAction?.ActionId == ActionId.BattleMedicine)
                            return Usability.NotUsable("Battle Medicine does not trigger Intercept Attack");
                        if (attacker == guardian_1.Battle.Pseudocreature)
                            return Usability.NotUsable("Pseudocreature");
                        if (d != dEvent.TargetCreature)
                            return Usability.NotUsableOnThisCreature("Not the target of Intercept Attack");
                        if (!dEvent.KindedDamages.Any(kd =>
                                ModData.CommonRequirements.IsInterceptableDamageType(a, kd)))
                            return Usability.NotUsable("Damage does not trigger Intercept Attack");
                        if (!a.IsAdjacentTo(d)
                            && GetLegalTiles(a, d, canStride).Count == 0)
                            return Usability.NotUsableOnThisCreature("Nowhere to move");
                        return Usability.Usable;
                    }))
            .WithActionCost(-2)
            .WithActionId(ModData.ActionIds.InterceptAttack)
            .WithTag(dEvent) // Store the damage event
            .WithEffectOnEachTarget(async (action, guardian_2, ally, _) =>
            {
                // Move enemy back because it's kind of annoying to react to otherwise.
                if (dEvent.Source.Space.OccupiesSpace)
                    await dEvent.Source.FictitiousSingleTileMoveBack();
                
                bool canLegallyMove =
                    guardian_2.WouldBeAbleToStride()
                    || CombatAction.CreateSimple(
                            guardian_2, "Step", Trait.Move, Trait.DoesNotTriggerAnyReactions, Trait.DoesNotProvoke)
                        .WithActionId(ActionId.Step)
                        .WithActionCost(0)
                        .CanBeginToUse(guardian_2);
                string? refundReason = null;
                
                // If able to move,
                if (canLegallyMove)
                {
                    string warningColor = guardian_2.IsAdjacentTo(ally) ? "Green" : "Red";
                    string question =
                        $"Choose where to Step{(canStride ? " or Stride" : null)} with Intercept Attack or right-click to continue. You must end your movement {"adjacent to the triggering ally".WithColor(warningColor)}.";
                    // Pick a tile,
                    Tile? chosenTile = await guardian_2.Battle.AskToChooseATile(
                        guardian_2,
                        Pathfinding.Floodfill(
                                guardian_2, guardian_2.Battle, new PathfindingDescription()
                                {
                                    Squares = guardian_2.Speed,
                                    Style =
                                    {
                                        MaximumSquares = guardian_2.Speed,
                                        PermitsStep = true
                                    }
                                })
                            .Intersect(GetLegalTiles(guardian_2, ally, canStride)),
                        ModData.Illustrations.InterceptAttack,
                        question,
                        "Move here",
                        true, true,
                        guardian_2,
                        ("Don\'t step" + (canStride ? " or stride" : null)).WithColor(warningColor));

                    // Step/Stride to that tile.
                    if (chosenTile != null)
                        await guardian_2.StrideAsync(question, allowStep: true, strideTowards: chosenTile);
                    else // Otherwise mark a reason to refund.
                        refundReason += "no square chosen";
                }
                else // Otherwise mark a reason to refund.
                    refundReason += "unable to move";
                
                // If not adjacent,
                if (!guardian_2.IsAdjacentTo(ally))
                {
                    // Refund if you have a reason to,
                    if (refundReason is not null)
                        RefundReaction(refundReason + ", and not adjacent to ally");
                    return; // End reaction early; do not take damage.
                }
                
                // Take damage
                guardian_2.Overhead(
                    "intercept attack",
                    Color.White,
                    guardian_2 + " {b}Intercepts{/b} the {b}Attack{/b} against " + ally + ".",
                    action.Name +" {icon:Reaction}",
                    action.Description,
                    action.Traits);

                await guardian_2.FictitiousSingleTileMove(ally);
                
                await CommonSpellEffects.DealDirectDamage(interceptedDamage);
                
                await guardian_2.FictitiousSingleTileMoveBack();
                
                dEvent.ReduceBy(dEvent.KindedDamages.Sum(kd => kd.ResolvedDamage), "Intercept attack");
                
                return;
                
                void RefundReaction(string reason)
                {
                    string log = "reaction";
                    if (guardian_2.Actions.DetermineReactionToUse(
                                "{b}Intercept Attack{/b} {icon:Reaction}",
                                [ModData.Traits.Guardian])
                            is {} reactionToRestore
                        && guardian_2.Actions.RefundReaction(reactionToRestore))
                        log = $"{reactionToRestore} {log}";
                    else
                        guardian_2.Actions.RefundReaction();
                    guardian_2.Battle.Log(log.Capitalize() + " refunded: " + reason + ".");
                }
            });
        
        return interceptAttack;

        List<Tile> GetLegalTiles(Creature guardian, Creature ally_2, bool canStride_2)
        {
            // Get the rectangular region of tiles that the Guardian can attempt to move to based on its size.
            // (0,0) is located in the top left.
            // Therefor the top-left corner of the rectangle around the ally is a decreased X and increased Y.
            Point topLeft = new Point(
                ally_2.Space.TopLeftTile.X - guardian.Space.SizeInSquares,
                ally_2.Space.TopLeftTile.Y - guardian.Space.SizeInSquares
            );
            Point bottomRight = new Point(
                (ally_2.Space.TopLeftTile.X + (ally_2.Space.SizeInSquares - 1)) + guardian.Space.SizeInSquares,
                (ally_2.Space.TopLeftTile.Y + (ally_2.Space.SizeInSquares - 1)) + guardian.Space.SizeInSquares
            );
            List<Tile> rectangle = guardian.Battle.Map
                .TilesInRectangle(
                    Math.Clamp(topLeft.X, 0, guardian.Battle.Map.Width - 1),
                    Math.Clamp(topLeft.Y, 0, guardian.Battle.Map.Height - 1),
                    Math.Clamp(bottomRight.X, 0, guardian.Battle.Map.Width - 1),
                    Math.Clamp(bottomRight.Y, 0, guardian.Battle.Map.Height - 1))
                .ToList();
            // Don't just accept top-left aligned large spaces,
            // the entire creature must be contained within this distance to be adjacent
            List<Tile> spaces = rectangle
                .Where(tile => tile.TilesToTheBottomRight(guardian.Space.SizeInSquares).All(subspace => rectangle.Contains(subspace)))
                .ToList();
            return spaces
                .Where(tile => IsLegalTile(tile, guardian, ally_2, canStride_2))
                .ToList();
        }

        bool IsLegalTile(Tile tile, Creature guardian, Creature ally_2, bool canStride_2)
        {
            // Must be within Step distance or Stride distance
            if (guardian.Space.TopLeftTile.DistanceTo(tile) > (canStride_2 ? guardian.Speed : stepSpeed))
                return false;
            // If I can't Stride, then I must be able to Step
            if (!canStride_2)
            {
                // Is DT and I can't Step in DT.
                if (!guardian.HasEffect(QEffectId.FeatherStep)
                    && tile.CountsAsNonignoredDifficultTerrainFor(guardian))
                    return false;
            }
            if (!tile.LooksFreeTo(guardian))
                return false;
            if (DistanceToAbs(ally_2, tile) > guardian.Space.SizeInSquares)
                return false;
            return true;
        }

        int DistanceToAbs(Creature cr, Tile? tile)
        {
            if (!cr.Space.OccupiesSpace || tile == null)
                return 10000;
            Tile closestTileTo = cr.Space.GetClosestTileTo(tile);
            int num1 = Math.Abs(tile.X - closestTileTo.X);
            int num2 = Math.Abs(tile.Y - closestTileTo.Y);
            return Math.Max(num1, num2);
        }
    }
}