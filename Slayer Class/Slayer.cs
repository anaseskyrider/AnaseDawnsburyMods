using Dawnsbury.Audio;
using Dawnsbury.Auxiliary;
using Dawnsbury.Core;
using Dawnsbury.Core.CharacterBuilder;
using Dawnsbury.Core.CharacterBuilder.AbilityScores;
using Dawnsbury.Core.CharacterBuilder.Feats;
using Dawnsbury.Core.CharacterBuilder.Feats.Features;
using Dawnsbury.Core.CharacterBuilder.FeatsDb;
using Dawnsbury.Core.CharacterBuilder.Selections.Options;
using Dawnsbury.Core.CombatActions;
using Dawnsbury.Core.Coroutines.Options;
using Dawnsbury.Core.Coroutines.Options.Reactive;
using Dawnsbury.Core.Coroutines.Requests;
using Dawnsbury.Core.Creatures;
using Dawnsbury.Core.Intelligence;
using Dawnsbury.Core.Mechanics;
using Dawnsbury.Core.Mechanics.Core;
using Dawnsbury.Core.Mechanics.Damage;
using Dawnsbury.Core.Mechanics.Enumerations;
using Dawnsbury.Core.Mechanics.Rules;
using Dawnsbury.Core.Mechanics.Targeting;
using Dawnsbury.Core.Mechanics.Targeting.TargetingRequirements;
using Dawnsbury.Core.Mechanics.Targeting.Targets;
using Dawnsbury.Core.Mechanics.Treasure;
using Dawnsbury.Core.Possibilities;
using Dawnsbury.Core.Roller;
using Dawnsbury.Core.StatBlocks.Monsters.L15;
using Dawnsbury.Display.Illustrations;
using Dawnsbury.IO;
using Dawnsbury.Modding;
using Dawnsbury.Mods.LoresAndWeaknesses;
using Microsoft.Xna.Framework;
using SpiritDamage;

namespace Dawnsbury.Mods.SlayerClass;

public static class Slayer
{
    public static (string Flavor, string Trigger, string Rules) OnTheHuntDescription = (
        "Whether you’re facing your quarry or not, your slayer's instincts let you seize on any advantage, chasing the thrill of battle to victory.",
        "You see your quarry be critically hit, or any creature within 60 feet be reduced to 0 Hit Points.",
        $"You gain the quickened condition until the end of your next turn, and you can use the extra action only to Step, Stride, or use an action with the {ModData.Tooltips.Relentless("relentless")} trait.");
    
    public static Lore MonsterLore { get; set; } = null!;

    public static void Load()
    {
        MonsterLore = Lores.RegisterNewLore(
            "Monster Lore",
            $"You can use this lore to {RecallWeakness.GetActionLink("Recall a Weakness {icon:Action}")} of non-humanoid creatures.",
            (_, d) =>
                !d.HasTrait(Trait.Humanoid),
            false,
            true);
        
        foreach (Feat ft in CreateFeats())
            ModManager.AddFeat(ft);
        
        LoadMirrorEntity();
    }
    
    public static IEnumerable<Feat> CreateFeats()
    {
        // Class Features //
        // "I've separated them this way so that in the future when the class is
        // fully released, I can grant these individual features without repeating
        // code for the multiclass archetype later down the line. They also serve
        // a secondary function of letting me use them for text insertions, rather
        // than repeating strings that I have to modify in multiple places."
        // - Anase Skyrider
        
        // On the Hunt
        Feat onTheHunt = new Feat(
                ModData.FeatNames.OnTheHunt,
                OnTheHuntDescription.Flavor,
                $$"""
                {b}Trigger{/b} {{OnTheHuntDescription.Trigger}}
                
                {{OnTheHuntDescription.Rules}}
                """,
                [], null)
            .WithPermanentQEffect(
                $"When your quarry is crit or any creature within 60 feet is reduced to 0 HP, become quickened until the end of your next turn {{i}}(only to Step, Stride, or use {ModData.Tooltips.Relentless("relentless")} actions){{/i}}.",
                qfFeat =>
                {
                    // Quarry be critically hit
                    qfFeat.AddGrantingOfTechnical(
                        cr =>
                            IsMyQuarry(qfFeat.Owner, cr)
                            && qfFeat.Owner.CanSee(cr),
                        qfTech =>
                        {
                            qfTech.Name = "[ON THE HUNT: QUARRY IS CRIT]";
                            qfTech.AfterYouAreTargetedReaction = (qfThis, action, result) =>
                            {
                                // A "critical hit" is an attack roll, but Dawnsbury Days
                                // treats rolls with Trait.Attack as an attack roll.
                                // I may or may not want to change this in the future.
                                if (result < CheckResult.CriticalSuccess
                                    || !action.HasTrait(Trait.Attack)
                                    || action.HasTrait(Trait.AttackDoesNotTargetAC))
                                    return null;

                                // user.ToColoredBoldedName() + " used " + action.ShortName + "."
                                ReactionOption? reactOpt = AskToGoOnTheHuntReaction(
                                    qfFeat.Owner,
                                    $"{action.Owner.ToColoredBoldedName()} used {action.ShortName} to {{Green}}critically hit{{/Green}} your quarry ({qfThis.Owner.ToColoredBoldedName()})");

                                // IDE complains about directly returning this, presumably for reasons
                                // related to implicit conversion. So I'm just avoiding it here.
                                if (reactOpt is null)
                                    return null;
                                return reactOpt;
                            };
                        });
                    
                    // Anyone within 60 feet going down
                    List<Creature> doNotHunt = []; // Buffer to not trigger multiple times at once
                    qfFeat.AddGrantingOfTechnical(
                        cr =>
                            cr != qfFeat.Owner
                            && cr.DistanceTo(qfFeat.Owner) <= (60/5)
                            && qfFeat.Owner.CanSee(cr)
                            && !doNotHunt.Contains(cr),
                        qfTech =>
                        {
                            qfTech.Name = "[ON THE HUNT: WHEN YOU DIE]";
                            qfTech.WhenCreatureDiesAtStateCheckAsync = async qfThis =>
                            {
                                doNotHunt.Add(qfThis.Owner);
                                await AskToGoOnTheHunt(
                                    qfFeat.Owner,
                                    qfThis.Owner.ToColoredName()+" has dropped to 0 HP");
                                doNotHunt.Remove(qfThis.Owner);
                            };
                            qfTech.AfterYouTakeDamageReaction = (qfThis, @event) =>
                            {
                                if (qfThis.Owner.HP > 0
                                    || qfThis.Owner.HasEffect(QEffectId.Unconscious)
                                    || qfThis.Owner.HasEffect(QEffectId.Dying))
                                    return null;
                                
                                ReactionOption? reactOpt = AskToGoOnTheHuntReaction(
                                    qfFeat.Owner,
                                    $"{qfThis.Owner.ToColoredBoldedName()} has been reduced to 0 Hit Points within 60 feet of you");

                                // IDE complains about directly returning this, presumably for reasons
                                // related to implicit conversion. So I'm just avoiding it here.
                                if (reactOpt is null)
                                    return null;
                                return reactOpt;
                            };
                        });
                });
        yield return onTheHunt;
        
        // Monster Lore
        Feat monsterLore = new Feat(
                ModData.FeatNames.MonsterLore,
                "Your training and experience means you have comprehensive knowledge about dangerous monsters, and you can often correctly deduce information about even creatures that are new to you.",
                $"You become trained in Monster Lore, a special Lore you can use to {RecallWeakness.GetActionLink("Recall a Weakness {icon:Action}")} of non-humanoid creatures. This increases to expert proficiency at 3rd level, to master at 7th level, and legendary at 15th level.",
                [],
                null)
            .WithOnSheet(values =>
            {
                values.TrainInThisOrSubstitute(MonsterLore);
                //values.SetProficiency(MonsterLore.Trait, Proficiency.Trained);
                //values.IncreaseProficiency(1, MonsterLore.Trait, Proficiency.Trained);
                values.IncreaseProficiency(3, MonsterLore.Trait, Proficiency.Expert);
                values.IncreaseProficiency(7, MonsterLore.Trait, Proficiency.Master);
                values.IncreaseProficiency(15, MonsterLore.Trait, Proficiency.Legendary);
            });
        yield return monsterLore;
        
        // Slayer's Arsenal
        Feat slayersArsenal = new Feat(
                ModData.FeatNames.SlayersArsenal,
                "You have an arsenal of hunting tools that you specially prepare to target your current quarry.",
                $"You gain a signature tool, an especially powerful {ModData.Tooltips.HuntingTool("hunting tool")} for which you have particular affinity, granting all of its 1st-level benefits. At level 7, you also gain its Specialized Arsenal benefit.",
                [],
                null)
            .WithOnSheet(values =>
            {
                values.AddSelectionOption(new SingleFeatSelectionOption(
                    "SlayersArsenal",
                    "First signature tool",
                    1,
                    ft =>
                        ft.HasTrait(ModData.Traits.HuntingTool)
                        && ft.Tag is HuntingTool { Kind: HuntingTools.ToolKind.Signature }));
                
                // Remove illegal designations
                values.AtEndOfRecalculation += values2 =>
                {
                    // Get all the tools I know
                    List<HuntingTool>? tools = HuntingToolsTag.GetTools(values);
                    
                    // Find all the items I have that are hunting tools
                    Inventory inv = values2.Sheet.IsCampaignCharacter
                        ? values2.Sheet.CampaignInventory
                        : values2.Sheet.Inventory;
                    List<Item> designations = inv.AllItems
                        .Where(HuntingTools.IsATool)
                        .ToList();
                    
                    // Ignore all the items I have that are hunting tools I know
                    if (tools is not null)
                        foreach (Item iTool in designations.ToList())
                        {
                            if (tools.Any(hTool => hTool.IsMyTool(iTool)))
                                designations.Remove(iTool);
                        }
                    
                    // Remove whatever is left (items that are tools I don't know)
                    foreach (Item iTool in designations.ToList())
                    {
                        iTool.WithoutModification(HuntingTools.ToolDesignation);
                        // TODO: Safely replace the de-designated tool with a de-trophied copy
                        /*foreach (Item trophy in iTool.Runes
                                     .Where(r => r.RuneProperties!.RuneKind == ModData.RuneKinds.SlayerTrophy)
                                     .ToList())
                        {
                            Item recreation = RunestoneRules.RecreateWithUnattachedSubitem(iTool, trophy, true);
                            if (inv.RemoveFirstInventoryItem(i => i == iTool) is { } removed)
                            {
                                inv.AddAtEndOfBackpack(recreation);
                                inv.AddAtEndOfBackpack(trophy);
                            }
                        }*/
                    }
                };
            });
        yield return slayersArsenal;
        
        // Mark Quarry
        Feat markQuarry = new Feat(
                ModData.FeatNames.MarkQuarry,
                "You are especially effective when you carefully research and track a worthy target.",
                $"At the start of combat, mark a creature of your level or higher as your quarry. You can only have one quarry at a time. Against them, you gain a +2 circumstance bonus to {RecallWeakness.GetActionLink("Recall a Weakness {icon:Action}")} with Society and Monster Lore. You also gain additional benefits against your quarry from your other feats and features.",
                [ModData.ModTrait, Trait.Concentrate],
                null)
            .WithPermanentQEffect(
                "At the start of combat, mark a creature of your level or higher as your quarry.",
                qfFeat =>
                {
                    if (Settings.CurrentDifficulty <= Difficulty.Easy)
                        qfFeat.Description += " {Blue}{b}Easy:{/b} The creature can be 1 level lower than you.{/Blue}";
                    
                    qfFeat.StartOfCombatReaction = qfThis =>
                    {
                        // Data
                        Feat markQuarry = AllFeats.GetFeatByFeatName(ModData.FeatNames.MarkQuarry);
                        
                        // Must be able to take Concentrate actions.
                        if (qfThis.Owner.QEffects.Any(qf =>
                                qf.PreventTakingAction?.Invoke(
                                        CombatAction.CreateSimple(qfThis.Owner, "Mark Quarry", Trait.Concentrate))
                                    is not null))
                            return null;

                        CombatAction displayMark = MarkQuarryAction(qfThis.Owner);
                        int max = qfThis.Owner.HasFeat(ModData.FeatNames.DoubleQuarry) ? 2 : 1;
                        bool hasPackSlayer = qfThis.Owner.HasFeat(ModData.FeatNames.PackSlayer);
                        CombatAction groupMark = MarkQuarryAction(qfThis.Owner, true);

                        bool canMark = false;
                        if (qfThis.Owner.Battle.AllCreatures.Any(cr =>
                                ((CreatureTarget)displayMark.Target).IsLegalTarget(
                                    displayMark.Owner,
                                    cr))
                            || hasPackSlayer
                            && qfThis.Owner.Battle.AllCreatures.Any(cr =>
                                ((CreatureTarget)groupMark.Target).IsLegalTarget(
                                    groupMark.Owner,
                                    cr)))
                            canMark = true;
                        if (!canMark)
                        {
                            qfThis.Owner.Overhead("*no quarry*", Color.Red,
                                qfThis.Owner + $" has no{(max > 1 ? (" " + 1.Ordinalize2() + " ") : " ")}quarry to mark.", "Mark Quarry {icon:FreeAction}",
                                "{i}" + markQuarry.FlavorText + "{/i}\n\n" + markQuarry.RulesText,
                                new Traits([..markQuarry.Traits.ToList(), ModData.Traits.Slayer]));
                            qfThis.StartOfCombatReaction = null;
                            return null;
                        }

                        return ReactionOption.CreateFromCombatActionCustom(
                            displayMark,
                            $"Choose {(max > 1 ? max : "a")} {(hasPackSlayer ? "creature or group" : "creature")} to become your quarry.",
                            async () =>
                            {
                                // If false, this doesn't consume your use of the reaction and can be tried again.
                                bool completed = false;
                                
                                for (int i = 1; i <= max; i++)
                                {
                                    // Copying from FoB. Keep this.
                                    await qfThis.Owner.Battle.GameLoop.StateCheck();

                                    List<Option> options = [];

                                    // Primary mark
                                    CombatAction bigMark = MarkQuarryAction(qfThis.Owner);
                                    GameLoop.AddDirectUsageOnCreatureOptions(bigMark, options);

                                    // Group mark from Pack Slayer
                                    if (hasPackSlayer)
                                    {
                                        CombatAction groupMarkCa = MarkQuarryAction(qfThis.Owner, true)
                                            .With(ca =>
                                            {
                                                ((CreatureTarget)ca.Target).WithAdditionalConditionOnTargetCreature((a, d) =>
                                                    d.Battle.AllCreatures.Count(cr => cr.BaseName == d.BaseName) >= 3
                                                        ? Usability.Usable
                                                        : Usability.NotUsableOnThisCreature("Not in a group"));
                                                ca.WithFullRename("Mark Quarry (group)");
                                            })
                                            .WithEffectOnEachTarget(async (_, caster, target, _) =>
                                            {
                                                foreach (Creature enemy in caster.Battle.AllCreatures
                                                             .Where(cr => cr.BaseName == target.BaseName)
                                                             .ToList())
                                                {
                                                    QEffect? groupMarkQf = enemy.QEffects.FirstOrDefault(qf =>
                                                        qf.Id == ModData.QEffectIds.MarkedQuarry && qf.Source == caster);
                                                    if (groupMarkQf is null)
                                                    {
                                                        groupMarkQf = MarkQuarry(caster);
                                                        enemy.AddQEffect(groupMarkQf);
                                                    }

                                                    // When this creature dies, ensure all others in its group can no longer
                                                    // grant a trophy upon death.
                                                    groupMarkQf.WhenCreatureDiesAtStateCheckAsync += async qfMark =>
                                                    {
                                                        foreach (Creature enemy2 in qfMark.Owner.Battle.AllCreatures
                                                                     .Where(cr => cr.BaseName == qfMark.Owner.BaseName))
                                                        {
                                                            QEffect? myMark = enemy2.QEffects.FirstOrDefault(qf =>
                                                                qf.Id == ModData.QEffectIds.MarkedQuarry
                                                                && qf.Source == caster);
                                                            if (!(myMark?.Traits.Contains(ModData.Traits.DoNotClaimTrophy) ??
                                                                  false))
                                                            {
                                                                myMark?.Traits.Add(ModData.Traits.DoNotClaimTrophy);
                                                                myMark?.Description = MarkQuarry(caster, true).Description;
                                                            }
                                                        }
                                                    };
                                                }
                                            });
                                        GameLoop.AddDirectUsageOnCreatureOptions(groupMarkCa, options);
                                    }

                                    Option chosenOption;

                                    // Let the player know they don't have any options
                                    if (options.Count == 0)
                                    {
                                        /*qfThis.Owner.Overhead("*no quarry*", Color.Red,
                                            qfThis.Owner + $" has no{(max > 1 ? (" " + 1.Ordinalize2() + " ") : " ")}quarry to mark.", "Mark Quarry {icon:FreeAction}",
                                            "{i}" + markQuarry.FlavorText + "{/i}\n\n" + markQuarry.RulesText,
                                            new Traits([..markQuarry.Traits.ToList(), ModData.Traits.Slayer]));*/
                                        completed = true;
                                        break;
                                    }
                                    else if (options.Count <= max)
                                        chosenOption = options[0];
                                    else
                                    {
                                        options.Add(new PassViaButtonOption("Pass"));
                                        chosenOption = (await qfThis.Owner.Battle.SendRequest(
                                            new AdvancedRequest(qfThis.Owner, "Choose a creature to Mark as a Quarry.", options)
                                            {
                                                TopBarText = "Choose a creature to Mark as a Quarry." + (max > 1
                                                    ? $" ({i}/{max})"
                                                    : null),
                                                TopBarIcon = ModData.Illustrations.MarkQuarry,
                                            })).ChosenOption;
                                    }

                                    if (chosenOption is CancelOption)
                                    {
                                        completed = false;
                                        break;
                                    }

                                    completed = await chosenOption.Action();
                                }
                                
                                qfThis.StartOfCombatReaction = null;

                                return completed;
                            });
                    };
                    
                    qfFeat.BonusToSkillChecks = (skill, action, target) =>
                        target is not null
                        && IsMyQuarry(qfFeat.Owner, target)
                        && action.ActionId == RecallWeakness.RWActionId
                        && (skill == Skill.Society || skill == MonsterLore.Skill)
                            ? new Bonus(2, BonusType.Circumstance, "Mark quarry")
                            : null;
                });
        yield return markQuarry;
        
        // Claim Trophy
        Feat claimTrophy = new Feat(
                ModData.FeatNames.ClaimTrophy,
                "When your quarry finally falls, you can swiftly claim a trophy and use it to reinforce your own tools, readying yourself for the next hunt.",
                $"At the end of an encounter, you claim a {ModData.Tooltips.Trophy("trophy")} from your quarry. You also gain a trophy case, an item that stores up to 5 unused trophies.",
                [],
                null)
            .WithOnSheet(values =>
            {
                // Create collection of all inventories, campaign and free play
                var inventories = new Dictionary<int, Inventory>(/*values.Sheet.InventoriesByLevel*/)
                {
                    { 0, values.Sheet.CampaignInventory },
                    /*{ 1, values.Sheet.InventoriesByLevel[1] }*/
                };
                if (values.Sheet.InventoriesByLevel.TryGetValue(1, out Inventory? value))
                    inventories.Add(1, value);
                foreach (var (level, inv) in inventories)
                {
                    // If you don't have a trophy case, add one
                    Item? trophyCase = inv.AllItems.FirstOrDefault(item => item.ItemName == Trophies.TrophyCase);
                    if (trophyCase is null)
                    {
                        trophyCase = Items.CreateNew(Trophies.TrophyCase);
                        /*if (inv.IsEmpty
                            && inventories
                                .Where(kvp => kvp.Key >= 1 && kvp.Key < level && !kvp.Value.IsEmpty)
                                .Select(kvp => kvp.Value)
                                .LastOrDefault()
                            is {} prevInv)
                        {
                            inv.BecomeFrom(prevInv);
                        }*/
                        inv.AddAtEndOfBackpack(trophyCase);
                    }

                    // If you don't have any trophies, add a reminder note
                    Item? startingTrophy = inv.AllItems.FirstOrDefault(item =>
                        item.Name == "To my dear slayer," || item.ItemName == Trophies.TrophyItem);
                    if (startingTrophy is null)
                    {
                        Item note = new Item(
                            ItemName.SpellScroll,
                            new ScrollIllustration(IllustrationName.Scroll, ModData.Illustrations.DdSun),
                            "To my dear slayer,",
                            0, 0)
                            .WithDescription(
                                """
                                {i}Your tutor has packed a note, ensuring good health and safety on your adventures.{/i}

                                "Don't forget to bring a starting trophy! Slayers are nothing without their trophies!" - your tutor

                                {i}They're quite doting.{/i}
                                
                                {Red}Visit the shop to buy one of the available starting trophies and reinforce your hunting tools.{/Red}
                                """);
                        trophyCase.StoredItems.Add(note);
                    }
                }
            })
            .WithPermanentQEffect("You have a trophy case. At the end of an encounter, claim a trophy from your quarry.", _ => { });
        yield return claimTrophy;
        
        // Class //
        Feat slayerClass = new ClassSelectionFeat(
                ModData.FeatNames.SlayerClass,
                """
                The world is full of dangerous and mighty beings, but slayers know that no threat is unbeatable. You could be a trapper in pursuit of rarer game, a brave defender of the weak, or a dogged pursuer of a hated nemesis; whatever your reasons, few are more skilled than you at hunting singular and deadly foes.

                Equipped with an arsenal of specialized tools, the spoils of your previous hunts, and your indomitable spirit, you’re always more prepared for each new quarry than the last.
                """,
                ModData.Traits.Slayer,
                new LimitedAbilityBoost(Ability.Strength, Ability.Dexterity),
                10,
                [Trait.Reflex, Trait.Survival, Trait.Simple, Trait.Martial, Trait.Unarmed, Trait.LightArmor, Trait.MediumArmor, Trait.UnarmoredDefense],
                [Trait.Perception, Trait.Fortitude, Trait.Will],
                4,
                $$"""
                {b}1. Monster Lore.{/b} {{monsterLore.RulesText}}
                
                {b}2. Mark Quarry {icon:FreeAction}.{/b} (concentrate, slayer) {{markQuarry.FlavorText}} {{markQuarry.RulesText}}
                
                {b}3. On the Hunt {icon:Reaction}.{/b} (slayer) {{onTheHunt.FlavorText}} You gain the {{onTheHunt.ToLink("On the Hunt {icon:Reaction}")}} reaction.
                
                {b}4. Claim Trophy.{/b} {{claimTrophy.FlavorText}} {{claimTrophy.RulesText}}
                
                {b}5. Slayer's Arsenal.{/b} {{slayersArsenal.FlavorText}} {{slayersArsenal.RulesText}}
                
                {b}6. Reinforce Arsenal.{/b} Out of combat, you can right-click appropriate items to designate them as one of your known hunting tools; and can attach and detach a trophy from a hunting tool to grant it additional benefits, as described by the Reinforced benefits of the tool. To make choices, such as selecting one of a trophy's damage types, right-click the tool after attaching the trophy.
                
                {b}7. Slayer feat.{/b}
                """,
                null)
            .WithEffectiveClassFeatures(features =>
            {
                features
                    .AddFeature(3, WellKnownClassFeature.ExpertInReflex)
                    .AddFeature(5, new ClassFeature(ModData.Tooltips.TipOfTheTongue("Tip of the Tongue"))
                        .WithOnSheet(values =>
                        {
                            Feat assurance =
                                AllFeats.GetFeatByFeatName(New_Skill_Feats_and_Items.SkillFeats.Assurance!.FeatName);
                            Feat automaticKnowledge =
                                AllFeats.GetFeatByFeatName(LoresAndWeaknesses.RecallWeakness.FNAutomaticKnowledge);
                            if (assurance.Subfeats!.FirstOrDefault(ft =>
                                        ft.Tag is Skill { } skill
                                        && skill == MonsterLore.Skill)
                                    is { } mslAssurance
                                && automaticKnowledge.Subfeats!.FirstOrDefault(ft =>
                                        ft.Tag is Skill { } skill
                                        && skill == MonsterLore.Skill)
                                    is { } mslAutomatic)
                            {
                                values.GrantFeat(assurance.FeatName, mslAssurance.FeatName);
                                values.GrantFeat(automaticKnowledge.FeatName, mslAutomatic.FeatName);
                            }
                        }))
                    .AddFeature(5, new ClassFeature(
                            "Expert weapon proficiency",
                            "You become expert in simple weapons, martial weapons, and unarmed attacks.")
                        .WithOnSheet(values =>
                        {
                            values.IncreaseProficiency(5, Trait.Simple, Proficiency.Expert);
                            values.IncreaseProficiency(5, Trait.Martial, Proficiency.Expert);
                            values.IncreaseProficiency(5, Trait.Unarmed, Proficiency.Expert);
                        }))
                    .AddFeature(7, WellKnownClassFeature.ExpertInPerception)
                    .AddFeature(7, new ClassFeature(ModData.Tooltips.CommonWeaponSpec("Weapon Specialization"))
                        .WithOnCreature((values, creature) =>
                            creature.AddQEffect(
                                QEffect.WeaponSpecialization(
                                    values.Tags.ContainsKey("GREATER_WEAPON_SPECIALIZATION")))))
                    .AddFeature(7, new ClassFeature(ModData.Tooltips.SpecializedArsenal("Specialized Arsenal"))
                        .WithOnSheet(values => HuntingToolsTag.GetTag(values)?
                            .AddSpecialized(tool =>
                                tool.Kind is HuntingTools.ToolKind.Signature)))
                    .AddFeature(9, new ClassFeature(ModData.Tooltips.PersistentFocus("Persistent Focus"))
                        .WithOnSheet(values =>
                            values.SetProficiency(Trait.Will, Proficiency.Master))
                        .WithOnCreature((sheet, creature) =>
                            CommonCharacterFeatures.AddEvasion(sheet, creature, "Persistent Focus", Defense.Will)))
                    .AddFeature(9, WellKnownClassFeature.ExpertInClassDC)
                    .AddFeature(11, new ClassFeature(ModData.Tooltips.ExpandedArsenal("Expanded Arsenal"))
                        .WithOnSheet(values => values.AddSelectionOption(new SingleFeatSelectionOption(
                            "ExpandedArsenal",
                            "Second signature tool",
                            11,
                            ft =>
                                ft.HasTrait(ModData.Traits.HuntingTool)
                                && ft.Tag is HuntingTool { Kind: HuntingTools.ToolKind.Signature }))))
                    .AddFeature(11, WellKnownClassFeature.ExpertInUnarmoredDefenseAndLightArmorAndMediumArmor)
                    .AddFeature(11, new ClassFeature(ModData.Tooltips.NaturalResilience("Natural Resilience"))
                        .WithOnSheet(values =>
                            values.SetProficiency(Trait.Fortitude, Proficiency.Master))
                        .WithOnCreature((sheet, creature) =>
                            CommonCharacterFeatures.AddEvasion(sheet, creature, "Natural Resilience",
                                Defense.Fortitude)))
                    .AddFeature(13, new ClassFeature("Master weapon proficiency",
                            "You become master in simple weapons, martial weapons, and unarmed attacks.")
                        .WithOnSheet(values =>
                        {
                            values.IncreaseProficiency(5, Trait.Simple, Proficiency.Master);
                            values.IncreaseProficiency(5, Trait.Martial, Proficiency.Master);
                            values.IncreaseProficiency(5, Trait.Unarmed, Proficiency.Master);
                        }))
                    .AddFeature(15,
                        new ClassFeature(ModData.Tooltips.GreaterPersistentFocus("Greater Persistent Focus"))
                            .WithOnSheet(values =>
                            {
                                values.SetProficiency(Trait.Will, Proficiency.Legendary);
                                values.Tags["GREATER_RESOLVE"] = true;
                            }))
                    .AddFeature(15,
                        new ClassFeature(ModData.Tooltips.CommonGreaterWeaponSpec("Greater Weapon Specialization"))
                            .WithOnSheet(values => values.Tags["GREATER_WEAPON_SPECIALIZATION"] = true))
                    .AddFeature(15,
                        new ClassFeature(ModData.Tooltips.GreaterSpecializedArsenal("Greater Specialized Arsenal"))
                            .WithOnSheet(values => HuntingToolsTag.GetTag(values)?
                                .AddSpecialized((tag, tool) =>
                                    tool.Kind is HuntingTools.ToolKind.Signature
                                    && !tag.IsSpecialized(tool))))
                    .AddFeature(17, WellKnownClassFeature.LegendaryInPerception)
                    .AddFeature(17, WellKnownClassFeature.MasterInClassDC)
                    .AddFeature(19, WellKnownClassFeature.MasterInUnarmoredDefenseAndLightArmorAndMediumArmor)
                    // TODO: Add "Fated Foe"
                    .AddFeature(19,
                        new ClassFeature("Fated Foe",
                                ModData.Illustrations.DdSun.IllustrationAsIconString + " {b}NYI{/b}")
                            { KeepCapitalization = true });
            })
            .WithOnSheet(values =>
            {
                values.AddClassFeatOption("SlayerFeat1", ModData.Traits.Slayer, 1);
                values.GrantFeat(ModData.FeatNames.MonsterLore);
                values.GrantFeat(ModData.FeatNames.OnTheHunt);
                values.GrantFeat(ModData.FeatNames.MarkQuarry);
                values.GrantFeat(ModData.FeatNames.ClaimTrophy);
                values.GrantFeat(ModData.FeatNames.SlayersArsenal);
            });
        yield return slayerClass;
    }

    public static void LoadMirrorEntity()
    {
        MirrorEntity.RegisterClassTemplate(
            ModData.Traits.Slayer,
            MirrorEntity.MirrorEntityBaseStatblock.Fighter,
            cr =>
            {
                // Attributes
                // Enhance STR and INT.
                // For balance, add a CON penalty since WIS is their more iconic defense, and lower their CHA.
                cr.Abilities.Strength++;
                cr.Abilities.Intelligence++;
                cr.Abilities.Constitution--;
                cr.Abilities.Charisma--;
                
                // Skills
                cr.Skills.Set(Skill.Society, 25);
                cr.Skills.Set(MonsterLore.Skill, 25);
                
                // Equipment
                // Replace greatsword with a battleaxe.
                // Keep other hand free.
                cr.HeldItems.Clear();
                cr.AddHeldItem(Items.CreateNew(ItemName.BattleAxe)
                    .WithModificationRune(ItemName.WeaponPotencyRunestone2)
                    .WithModificationRune(ItemName.GreaterStrikingRunestone)
                    .WithModificationRune(ItemName.FlamingRunestoneGreater)
                    .WithModificationRune(ItemName.FrostRunestoneGreater));
                
                // Features
                // 1. On the Hunt
                cr.WithFeat(ModData.FeatNames.OnTheHunt);
                if (Settings.CurrentDifficulty >= Difficulty.Hard)
                {
                    QEffect? huntQf = cr.QEffects
                        .FirstOrDefault(qf =>
                            qf.Description?.Contains(
                                "When your quarry is crit or any creature within 60 feet is reduced to 0 HP") ?? false);
                    huntQf?.Description = huntQf.Description?.Replace(
                        "When your quarry is crit or any creature within 60 feet is reduced to 0 HP",
                        "When combat begins, an enemy is crit, or any creature within 60 feet is reduced to 0 HP");
                }
                // 2. Honed Strike
                cr.AddQEffect(new QEffect()
                {
                    AddToOffenseBlock = _ =>
                        $"{{b}}Honed Strike {{icon:TwoActions}}{{/b}} [concentrate, {ModData.Tooltips.Relentless("relentless")}] Strike with a +2 circumstance bonus and ignore the Concealed condition.",
                    ProvideStrikeModifierIncludingForThrownStrike = (item, thrown) =>
                    {
                        CombatAction honedStrike = StrikeRules.CreateStrike(
                                cr,
                                item,
                                thrown || item.HasTrait(Trait.Ranged)
                                    ? RangeKind.Ranged
                                    : RangeKind.Melee,
                                -1,
                                thrown,
                                new StrikeModifiers()
                                {
                                    AdditionalBonusesToAttackRoll =
                                    [
                                        new Bonus(2, BonusType.Circumstance, "Honed strike")
                                    ],
                                    AdditionalTraits = [Trait.Concentrate, ModData.Traits.Relentless],
                                    HuntersAim = true,
                                })
                            .WithStrikeNameAndIllustrationChange(
                                "Honed Strike",
                                IllustrationName.TargetSheet,
                                thrown)
                            .WithActionCost(2)
                            .With(ca =>
                            {
                                ca.Description = StrikeRules.CreateBasicStrikeDescription2(ca.StrikeModifiers,
                                    "You gain a +2 circumstance bonus to the attack roll and ignore your target's Concealed condition (but not the Hidden condition).");
                                ca.ShortDescription += ", and ignore the Concealed condition";
                                ca.Traits = new Traits([ModData.ModTrait, ..ca.Traits.ToList()], ca);
                            });

                        return honedStrike;
                    }
                });
                // 3. Hunting Spike
                // BUG: Not valuing Hunting Spike enough. Not sure if goodness isn't working well.
                cr.AddQEffect(new QEffect()
                {
                    AddToDefenseBlock = _ =>
                        "{b}Consecrated Panoply.{/b} You have a +1 status bonus to saves vs magic.",
                    BonusToDefenses = (_, action, def) =>
                        action?.CountsAsMagical is true && def.IsSavingThrow()
                            ? new Bonus(1, BonusType.Status, "Consecrated panoply") : null,
                    AddToOffenseBlock = qfThis =>
                        $"{{b}}Hunting Spike {{icon:Action}}{{/b}} [manipulate, {ModData.Tooltips.Relentless("relentless")}] If you have a free hand, draw and Strike with one of your {qfThis.AdditionalUnarmedStrike?.Name}s.",
                    AdditionalUnarmedStrike = Items.CreateHuntingSpike(cr, ItemName.Dagger, UnholyTrait.Unholy)
                        .WithModificationRune(ItemName.WeaponPotencyRunestone2)
                        .WithModificationRune(ItemName.GreaterStrikingRunestone)
                        .WithModificationRune(ItemName.UnholyRunestone)
                        .WithModificationRune(ItemName.WoundingRunestone),
                    AdjustStrikeAction = (qfThis, action) =>
                    {
                        if (!action.HasTrait(Trait.Strike)
                            || action.Item?.HasTrait(ModData.Traits.HuntingSpike) != true)
                            return;
                        action.WithExtraTrait(Trait.Manipulate);
                        action.WithExtraTrait(ModData.Traits.Relentless);
                        action.WithAdjustTarget<CreatureTarget>(crTar => crTar
                            .WithAdditionalConditionOnTargetCreature(new FreeHandTargetingRequirement()));
                        // Include bleed damage evaluation.
                        // Goal is for the AI to prefer to make an agile -4 Strike
                        // to apply Bleed, over a direct -5 Strike.
                        var oldGoodness = (action.Target as CreatureTarget)!.CreatureGoodness;
                        action.WithGoodnessAgainstEnemy((tar, a, d) =>
                        {
                            return
                                oldGoodness(tar, a, d)
                                + (d.QEffects.Any(qf =>
                                    qf.Id is QEffectId.PersistentDamage
                                    && qf.GetPersistentDamageKind() is DamageKind.Bleed)
                                    ? 0f
                                    // Uses d6 average across 2 turns of taking damage.
                                    : (2 * 3.5f));
                        });
                    }
                });
                // 4. Automatic Recall Weakness
                cr.AddQEffect(new QEffect()
                {
                    ProvideMainAction = qfThis =>
                        (ActionPossibility)RecallWeakness
                            .CreateRecallWeaknessAction(qfThis.Owner)
                            .With(ca =>
                            {
                                ca.WithFullRename("Fast Recall Weakness");
                                ca.Traits = new Traits([..ca.Traits.Where(t => t is not Trait.Basic)], ca);
                            })
                            .WithActionCost(0)
                            .WithShortDescription(
                                "(Once per round) Choose an enemy and make a check (usually Society) against a standard DC for their level, imposing a -1 circumstance penalty to their next saving throw on a success (-2 on a critical success).")
                            .WithAdjustTarget<CreatureTarget>(crTar => crTar
                                .WithAdditionalConditionOnTargetCreature((_, _) =>
                                    qfThis.UsedThisTurn
                                        ? Usability.NotUsable("used this turn")
                                        : Usability.Usable))
                            .WithEffectOnChosenTargets(async (caster, chosen) =>
                                qfThis.UsedThisTurn = true)
                            .WithGoodnessAgainstEnemy((tar, a, d) =>
                            {
                                var spec = tar.OwnerAction.ActiveRollSpecification!;
                                var bonus = spec.TaggedDetermineBonus
                                    .CalculatedNumberProducer(tar.OwnerAction, a, d)
                                    .TotalNumber;
                                var def = spec.TaggedDetermineDC
                                    .CalculatedNumberProducer(tar.OwnerAction, a, d)
                                    //.BonusNumberForAI;
                                    .TotalNumber;
                                /*return action.Owner.AI.DealDamageWithAttack(action, bonus, def, defender, action.Owner.AiLevelMinimum1);*/
                                return ((21 - (def - bonus)) / 20f) * a.AiLevelMinimum1;
                            }),
                    /*AddToOffenseBlock = _ =>
                        "{b}Fast Recall {icon:FreeAction}{/b} [concentrate] (Once per round) Choose an enemy and make a check (usually Society) against a standard DC for their level, imposing a -1 circumstance penalty to their next saving throw on a success (-2 on a critical success).",*/
                    /*ModifyActionPossibility = (qfThis, action) =>
                    {
                        if (action.ActionId == RecallWeakness.RWActionId)
                            action.WithActionCost(0);
                    },*/
                    // Encourage AI goodness of Recall Weakness
                    /*AdditionalGoodness = (qfThis, action, defender) =>
                    {
                        if (action.ActionId != RecallWeakness.RWActionId)
                            return 0;
                        if (action.Owner.Actions.ActionHistoryThisTurn.Any(ca =>
                                ca.ActionId == RecallWeakness.RWActionId)
                            || defender.HasEffect(RecallWeakness.RecallWeaknessEffect))
                            return AIConstants.BASICALLY_NEVER;
                        var spec = action.ActiveRollSpecification!;
                        var bonus = spec.TaggedDetermineBonus
                            .CalculatedNumberProducer(action, action.Owner, defender)
                            .TotalNumber;
                        var def = spec.TaggedDetermineDC
                            .CalculatedNumberProducer(action, action.Owner, defender)
                            //.BonusNumberForAI;
                            .TotalNumber;
                        /*return action.Owner.AI.DealDamageWithAttack(action, bonus, def, defender, action.Owner.AiLevelMinimum1);#1#
                        return ((21 - (def - bonus)) / 20f) * action.Owner.AiLevelMinimum1;
                    },*/
                });

                // Class feats (4-5)
                // 1. Blood Rush
                // This is baked into On the Hunt's description, but
                // functions as Blood Rush (slightly nerfed, uses reaction).
                if (Settings.CurrentDifficulty >= Difficulty.Hard)
                {
                    cr.AddQEffect(new QEffect()
                    {
                        // Debuggable identifier, not meant for display anywhere.
                        Name = "[BLOOD RUSH]",
                        // Doesn't need to be pretty, don't use ReactionOption.
                        StartOfCombat = async qfThis =>
                            await AskToGoOnTheHunt(qfThis.Owner, "Combat has begun.", "Blood Rush")
                    });
                }
                // 2-4. Double Quarry, Instant Enmity, Endless Enmity
                // This isn't a true effect. All enemies are considered its quarry for
                // requirement purposes, and it doesn't actually mark anybody.
                // (See: IsMyQuarry()).
                // 5. Blood for Blood
                cr.WithFeat(ModData.FeatNames.BloodForBlood);
                // 6. Open Wound
                cr.WithFeat(ModData.FeatNames.OpenWound);
            });
    }
    
    public static CombatAction MarkQuarryAction(Creature slayer, bool isGroup = false)
    {
        Feat markQuarry = AllFeats.GetFeatByFeatName(ModData.FeatNames.MarkQuarry);
        
        CreatureTargetingRequirement[] reqs = [
            new EnemyCreatureTargetingRequirement(),
            // Not undetected
            new LegacyCreatureTargetingRequirement((a,d) =>
                d.DetectionStatus.IsUndetectedTo(a)
                    ? Usability.NotUsableOnThisCreature("Undetected") : Usability.Usable),
            // Not already my quarry
            new LegacyCreatureTargetingRequirement((a,d) =>
                Slayer.IsMyQuarry(a, d)
                    ? Usability.NotUsableOnThisCreature("Already my quarry")
                    : Usability.Usable),
        ];
        if (!isGroup)
            // Level requirement
            reqs = reqs.Append(new LegacyCreatureTargetingRequirement((a, d) =>
                    d.Level < a.Level - (Settings.CurrentDifficulty > Difficulty.Easy ? 0 : 1)
                        ? Usability.NotUsableOnThisCreature("Level too low")
                        : Usability.Usable))
                .ToArray();
        
        return new CombatAction(
                slayer,
                ModData.Illustrations.MarkQuarry,
                "Mark Quarry",
                [Trait.Concentrate, ModData.Traits.Slayer, Trait.DoNotShowInCombatLog, Trait.DoNotShowOverheadOfActionName, Trait.UnaffectedByConcealment],
                null!,
                new CreatureTarget(RangeKind.Ranged, reqs, (_, _, them) => them.Level))
            .WithDescription(markQuarry.FlavorText, markQuarry.RulesText)
            .WithActionId(ModData.ActionIds.MarkQuarry)
            .WithActionCost(0)
            .WithSoundEffect(ModData.SfxNames.MarkQuarry)
            .WithTargetingTooltip((_, cr, _) =>
                $"Mark {(isGroup ? "all {Blue}"+cr.BaseName+"{/Blue}" : "this creature")} as your quarry.")
            .WithEffectOnEachTarget(async (action, caster, target, _) =>
            {
                target.AddQEffect(Slayer.MarkQuarry(caster));
                
                // Prettier log flavor
                slayer.Battle.Log(
                    $"{slayer} {{b}}Marks{{/b}} {{Blue}}{target}{{/Blue}} as their {{b}}Quarry{{/b}}.",
                    "Mark Quarry {icon:FreeAction}",
                    action.Description,
                    action.Traits);
            });
    }

    public static QEffect MarkQuarry(Creature slayer, bool doNotClaimTrophy = false)
    {
        return new QEffect(
            "Marked Quarry",
            $$"""
              You have been marked by {Blue}{{slayer}}{/Blue} as their quarry.

              They gain a +2 circumstance bonus to Monster Lore and Society checks against you, as well as benefits from their hunting tools.
              
              {{(doNotClaimTrophy ? "{Red}A trophy can't be claimed from you.{/Red}" : "At the end of the encounter, a trophy will be claimed from you.")}}
              """,
            ExpirationCondition.Never,
            slayer,
            ModData.Illustrations.MarkQuarry)
        {
            Id = ModData.QEffectIds.MarkedQuarry,
            Traits = doNotClaimTrophy ? [ModData.Traits.DoNotClaimTrophy] : [],
            // TODO: Grant trophies upon win, not upon kill, so that backing out or failing does not grant a trophy.
            // QEffect.EndOfCombat supplies a bool that says whether you won or not
            WhenCreatureDiesAtStateCheckAsync = async qfThis =>
            {
                if (qfThis.Traits.Contains(ModData.Traits.DoNotClaimTrophy))
                    return;
                Item newTrophy = Trophies.CreateTrophy(qfThis.Owner);
                slayer.Battle.Encounter.Rewards.Add(newTrophy);
                slayer.Battle.CampaignState?.CommonLoot.Add(newTrophy);
                slayer.Battle.Log(
                    "Trophy claimed from {Blue}" + qfThis.Owner.Name + "{/Blue}.",
                    newTrophy.Name,
                    newTrophy.Description,
                    new Traits(newTrophy.Traits));
                // Prevent duplicate trophies in some instances
                qfThis.Traits.Add(ModData.Traits.DoNotClaimTrophy);
            }
        };
    }

    public static bool IsMyQuarry(Creature slayer, Creature target)
    {
        return
            // NPCs treat all enemies as their quarry without using the effect itself.
            (slayer.PersistentCharacterSheet is null && slayer.EnemyOf(target))
            || target.QEffects.Any(qf =>
                qf.Id == ModData.QEffectIds.MarkedQuarry && qf.Source == slayer);
    }
    
    public static bool CanGoOnTheHunt(Creature slayer)
    {
        return !slayer.QEffects.Any(qf =>
            qf.Key == ModData.CommonQfKeys.ON_THE_HUNT
            && qf.CannotExpireThisTurn)
            && slayer.Actions.CanTakeActions();
    }

    public static async Task<bool> AskToGoOnTheHunt(Creature slayer, string reason, string? subName = null, bool isFreeAction = false)
    {
        // Don't ask again if it wouldn't be longer
        if (CanGoOnTheHunt(slayer))
            return false;
        string question =
            $$"""
              {b}On The Hunt{{(subName is null ? null : $" ({subName})")}} {icon:Reaction}{/b}
              {{reason}}. Become quickened until the end of your next turn? {i}(Only to Step, Stride, or use {{ModData.Tooltips.Relentless("relentless")}} actions.){/i}
              """;
        if (!isFreeAction && !await slayer.Battle.AskToUseReaction(
                slayer, question,
                ModData.Illustrations.OnTheHunt,
                [ModData.Traits.Slayer, ModData.Traits.Relentless]))
            return false;
        if (isFreeAction && !await slayer.Battle.AskForConfirmation(
                slayer,
                ModData.Illustrations.OnTheHunt,
                question,
                "Yes"))
            return false;
        await GoOnTheHunt(slayer, isFreeAction);
        return true;
    }

    /// <summary>
    /// Create a ReactionOption for reactions that go On the Hunt.
    /// </summary>
    /// <remarks>
    /// This overload is for the original On the Hunt reaction itself.
    /// </remarks>
    /// <param name="slayer">The reacting slayer.</param>
    /// <param name="reason">The <see cref="ReactionOption.TriggerReason"/>.</param>
    public static ReactionOption? AskToGoOnTheHuntReaction(Creature slayer, string reason)
    {
        // Don't ask again if it wouldn't be longer
        if (!CanGoOnTheHunt(slayer))
            return null;
        
        ReactionOption reactOpt = ReactionOption.WrapFullcast(
                OnTheHuntAction(slayer),
                $"Become {{r}}quickened{{/r}} until the end of your next turn. {{i}}(Only to Step, Stride, or use {ModData.Tooltips.Relentless("relentless")} actions.){{/i}}")
            .WithTriggerReason(reason.TrimEnd('.')+".");
        
        return reactOpt;
    }

    /// <summary>
    /// Create a ReactionOption for reactions that go On the Hunt.
    /// </summary>
    /// <remarks>
    /// This overload is suitable for reactions that go On the Hunt as a free action, and therefore don't benefit from Ever Vigilant.
    /// </remarks>
    /// <param name="slayer">The reacting slayer.</param>
    /// <param name="icon">The <see cref="CombatAction.Illustration"/>.</param>
    /// <param name="name">The <see cref="CombatAction.Name"/>.</param>
    /// <param name="flavorText">The <see cref="CombatAction"/>'s flavor text, if any.</param>
    /// <param name="rulesText">The <see cref="CombatAction"/>'s rules text.</param>
    /// <param name="isFreeAction">Whether this ReactionOption is a free action. This doesn't affect On the Hunt itself, which is always used as a free action.</param>
    /// <param name="reason">The <see cref="ReactionOption.TriggerReason"/>.</param>
    public static ReactionOption? AskToGoOnTheHuntReaction(Creature slayer, Illustration? icon, string name, string? flavorText, string rulesText, bool isFreeAction, string reason)
    {
        // Don't ask again if it wouldn't be longer
        if (!CanGoOnTheHunt(slayer))
            return null;

        CombatAction reaction = new CombatAction(
                slayer,
                icon ?? ModData.Illustrations.OnTheHunt,
                name,
                [ModData.Traits.Slayer],
                null!,
                Target.Self())
            .WithDescription(flavorText, rulesText)
            .WithActionCost(0)
            .WithEffectOnSelf(async (_, self) =>
                // Executes subsidiary action
                await GoOnTheHunt(self, true));
        
        ReactionOption reactOpt = ReactionOption.WrapFullcast(
                reaction,
                $"Become {{r}}quickened{{/r}} until the end of your next turn. {{i}}(Only to Step, Stride, or use {ModData.Tooltips.Relentless("relentless")} actions.){{/i}}")
            .WithTriggerReason(reason.TrimEnd('.')+".");

        if (isFreeAction)
            reactOpt.WithIsFreeAction();
        
        return reactOpt;
    }

    public static async Task GoOnTheHunt(Creature slayer, bool isFreeAction = false)
    {
        CombatAction goHunting = OnTheHuntAction(slayer, isFreeAction);
        if ((goHunting.Target as SelfTarget)!.CanBeginToUse(slayer))
            await slayer.Battle.GameLoop.FullCast(goHunting);
    }

    public static CombatAction OnTheHuntAction(Creature slayer, bool isFreeAction = false)
    {
        CombatAction goHunting = new CombatAction(
                slayer,
                ModData.Illustrations.OnTheHunt,
                "On the Hunt",
                [ModData.Traits.Slayer],
                $$"""
                  {i}{{OnTheHuntDescription.Flavor}}{/i}

                  {b}Trigger{/b} {{OnTheHuntDescription.Trigger}}
                  
                  {{OnTheHuntDescription.Rules}}
                  """,
                Target.Self()
                    // Doesn't work. Was hoping to make it so you'd only react while it was applied if it was your current turn so that you could extend the duration.
                    /*.WithAdditionalRestriction(self =>
                        self.QEffects.Any(qf => qf is { Key: ModData.CommonQfKeys.ON_THE_HUNT, RoundsLeft: 0 })
                            ? "Already on the hunt"
                            : null)*/)
            .WithActionCost(isFreeAction ? 0 : -2)
            .WithActionId(ModData.ActionIds.OnTheHunt)
            .WithSoundEffect(ModData.SfxNames.OnTheHunt)
            .WithCastsOrUses("goes")
            .WithEffectOnSelf(async (_, self) =>
                self.AddQEffect(OnTheHunt(self)));

        return goHunting;
    }

    public static QEffect OnTheHunt(Creature slayer)
    {
        QEffect onTheHunt = QEffect.Quickened(ca =>
                ca.ActionId is ActionId.Step or ActionId.Stride or ActionId.StepByStepStride
                || ca.HasTrait(ModData.Traits.Relentless))
            .WithExpirationAtEndOfSourcesNextTurn(slayer, true);
        onTheHunt.DoNotShowUpOverhead = true;
        onTheHunt.Description =
            "You have an extra action each turn. It can only be used to Step, Stride, or use an action with the relentless trait.";
        onTheHunt.Key = ModData.CommonQfKeys.ON_THE_HUNT;
        return onTheHunt;
    }
}