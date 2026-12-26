using Dawnsbury.Audio;
using Dawnsbury.Auxiliary;
using Dawnsbury.Core;
using Dawnsbury.Core.CharacterBuilder;
using Dawnsbury.Core.CharacterBuilder.Feats;
using Dawnsbury.Core.CharacterBuilder.FeatsDb.Common;
using Dawnsbury.Core.CharacterBuilder.FeatsDb.TrueFeatDb.Archetypes;
using Dawnsbury.Core.CharacterBuilder.Selections;
using Dawnsbury.Core.CharacterBuilder.Selections.Options;
using Dawnsbury.Core.CharacterBuilder.Spellcasting;
using Dawnsbury.Core.CombatActions;
using Dawnsbury.Core.Coroutines.Options;
using Dawnsbury.Core.Coroutines.Requests;
using Dawnsbury.Core.Creatures;
using Dawnsbury.Core.Creatures.Parts;
using Dawnsbury.Core.Mechanics;
using Dawnsbury.Core.Mechanics.Core;
using Dawnsbury.Core.Mechanics.Enumerations;
using Dawnsbury.Core.Mechanics.Rules;
using Dawnsbury.Core.Mechanics.Squeezing;
using Dawnsbury.Core.Mechanics.Targeting;
using Dawnsbury.Core.Mechanics.Targeting.TargetingRequirements;
using Dawnsbury.Core.Mechanics.Targeting.Targets;
using Dawnsbury.Core.Mechanics.Treasure;
using Dawnsbury.Core.Possibilities;
using Dawnsbury.Core.Roller;
using Dawnsbury.Core.Tiles;
using Dawnsbury.Display;
using Dawnsbury.Display.Illustrations;
using Dawnsbury.Display.Text;
using Dawnsbury.Modding;
using Microsoft.Xna.Framework;

namespace Dawnsbury.Mods.MoreArchetypes.Archetypes;

public static class Werecreature
{
    public const string UNSPECIFIC_BENEFITS = "You gain a movement speed, unarmed attacks, and potentially other abilities based on your werecreature type. These unarmed attacks are in the brawling group.";
 
    // Sheet tags
    public const string TAG_WERECREATURE = "WERECREATURE";
    
    // QEffect tags
    public const string WERECREATURE_SHAPE_HYBRID = "WerecreatureHybridShape";
    public const string WERECREATURE_SHAPE_ANIMAL = "WerecreatureAnimalShape";
    
    // Precombat shape IDs
    public const string PRECOMBAT_SHAPE_NO_SHAPE = "PRECOMBAT_NO_SHAPE";
    public const string PRECOMBAT_SHAPE_ANIMAL_SHAPE = "PRECOMBAT_ANIMAL_SHAPE";
    public const string PRECOMBAT_SHAPE_HYBRID_SHAPE = "PRECOMBAT_HYBRID_SHAPE";

    public static List<Feat> WereShapes { get; } = [];

    public static Dictionary<string, Feat> WereShapesById { get; } = [];

    public static class WereShapeIds
    {
        public const string WEREBAT = "Werebat";
        public const string WEREBEAR = "Werebear";
        public const string WEREBOAR = "Wereboar";
        public const string WERECROCODILE = "Werecrocodile";
        public const string WEREMOOSE = "Weremoose";
        public const string WERERAT = "Wererat";
        public const string WERESHARK = "Wereshark";
        public const string WERETIGER = "Weretiger";
        public const string WEREWOLF = "Werewolf";
    }

    internal static void Load()
    {
        foreach (Feat ft in LoadShapes())
        {
            ModManager.AddFeat(ft);
            WereShapes.Add(ft);
            WereShapesById.TryAdd((ft.Tag as WereShape)!.Id, ft);
        }

        // Make this trait visible
        TraitExtensions.TraitProperties[Trait.Werecreature].Relevant = true;
        
        Feat dedication = ArchetypeFeats.CreateAgnosticArchetypeDedication(
                Trait.Werecreature,
                "While many werecreatures have little control over their own transformations, formal training or an exceptionally strong will has enabled you to exert a degree of mastery over the beast that rages within you.",
                $"You're a werecreature, able to shift between your humanoid shape, an animal shape, and a monstrous hybrid of the two. You gain the beast and werecreature traits. Choose your werecreature type. You gain the {FeatName.Toughness.ToLink("Toughness")} feat but also a weakness to silver equal to half your level. You gain the Change Shape action.",
                /*"On the night of the full moon, you automatically use Change Shape to assume your hybrid shape, and you can't voluntarily activate or dismiss Change Shape until sunrise.\n\n{b}Special{/b} If you're a beastkin, you can use unarmed attacks from your hybrid shape while you're in your werecreature hybrid shape. These forms are otherwise separate."*/
                [..WereShapes])
            .WithRulesBlockForCombatAction(cr => ChangeShapeMenuAction(cr))
            .WithOnSheet(values =>
            {
                values.AdditionalClassTraits.Add(Trait.Beast);
                values.GrantFeat(FeatName.Toughness);
            })
            .WithOnCreature((values, cr) =>
            {
                cr.Traits.Add(Trait.Beast);
                cr.AddQEffect(QEffect.DamageWeakness(Trait.Silver, Math.Max(1, cr.Level/2)));
            });
        dedication.Traits.Insert(0, ModData.Traits.Rare);
        ModData.FeatNames.WerecreatureDedication = dedication.FeatName;
        ModManager.AddFeat(dedication);
        
        foreach (Feat ft in LoadArchetypeFeats())
            ModManager.AddFeat(ft);
    }

    public static IEnumerable<Feat> LoadShapes()
    {
        // Werebat: 10 feet, fly 15 feet; Fangs (1d8 piercing); --; When Flying due to the fly speed granted by this form, you must begin and end your movement on a solid surface or immediately fall
        yield return new WereShape(
                WereShapeIds.WEREBAT,
                new ModdedIllustration(
                    ModData.Illustrations.MOD_FOLDER + "bat.png"),
                null,
                IllustrationName.Bat256,
                // Uses faster fly speed as universal speed
                (15/5),
                () => new Item(
                            IllustrationName.DragonClaws,
                            "Fangs",
                            [Trait.Brawling, Trait.Unarmed, Trait.Polymorph, Trait.Magical])
                        { Tag = ModData.QEffectIds.WereShape }
                    .WithWeaponProperties(new WeaponProperties(
                        "1d8",
                        DamageKind.Piercing)))
            .WithFlying()
            .ToFeat();
        
        // Werebear: 25 feet; Jaws (1d8 piercing); Claw (1d6 slashing; Agile); --
        yield return new WereShape(
                WereShapeIds.WEREBEAR,
                new ModdedIllustration(
                    ModData.Illustrations.MOD_FOLDER + "bear-face.png"),
                null,
                IllustrationName.Bear256,
                (25/5),
                () => new Item(
                            IllustrationName.Jaws, "Jaws",
                            Trait.Brawling, Trait.Unarmed, Trait.Polymorph, Trait.Magical)
                        { Tag = ModData.QEffectIds.WereShape }
                    .WithWeaponProperties(new WeaponProperties(
                        "1d8",
                        DamageKind.Piercing)),
                () => new Item(
                            IllustrationName.DragonClaws, "Claw",
                            Trait.Agile, Trait.Brawling, Trait.Unarmed, Trait.Polymorph, Trait.Magical)
                        { Tag = ModData.QEffectIds.WereShape }
                    .WithWeaponProperties(new WeaponProperties(
                        "1d6",
                        DamageKind.Slashing)))
            .ToFeat();
        
        // Wereboar: 30 feet; Tusk (1d8 slashing; Sweep); --
        yield return new WereShape(
                WereShapeIds.WEREBOAR,
                new ModdedIllustration(
                    ModData.Illustrations.MOD_FOLDER + "boar-tusks.png"),
                null,
                new ModdedIllustration(
                    ModData.Illustrations.MOD_FOLDER + "boar-shape.png"),
                (30/5),
                () => new Item(
                            IllustrationName.Jaws, "Tusk",
                            Trait.Brawling, Trait.Sweep, Trait.Unarmed, Trait.Polymorph, Trait.Magical)
                        { Tag = ModData.QEffectIds.WereShape }
                    .WithWeaponProperties(new WeaponProperties(
                        "1d8",
                        DamageKind.Piercing)))
            .ToFeat();
        
        // Werecrocodile: 25 feet, swim 15 feet; Jaws (1d8 piercing; Grapple); You can hold your breath for 2 hours in animal or hybrid shape
        yield return new WereShape(
                WereShapeIds.WERECROCODILE,
                new ModdedIllustration(
                    ModData.Illustrations.MOD_FOLDER + "croc-jaws.png"),
                null,
                new ModdedIllustration(
                    ModData.Illustrations.MOD_FOLDER + "croc-shape.png"),
                // Uses faster speed as universal speed
                (25/5),
                () => new Item(
                            IllustrationName.Jaws, "Jaws",
                            [Trait.Brawling, Trait.Unarmed, Trait.Polymorph, Trait.Magical])
                        { Tag = ModData.QEffectIds.WereShape }
                    .WithWeaponProperties(new WeaponProperties(
                        "1d8",
                        DamageKind.Piercing)),
                // Replace breath-holding with grapple buff
                adjustShape: qfShape =>
                {
                    qfShape.BonusToSkillChecks = (skill, action, target) =>
                        action.ActionId is ActionId.Grapple
                        && skill is Skill.Athletics
                        && qfShape.Owner.FindQEffect(ModData.QEffectIds.WereShape)
                            is { Key: WERECREATURE_SHAPE_ANIMAL }
                            ? new Bonus(1, BonusType.Circumstance, "werecrocodile")
                            : null;
                })
            .WithSwimming()
            .WithSpecialEntry("You have a +1 circumstance bonus to Athletics checks made to Grapple while in animal shape.")
            .ToFeat();
        
        // Weremoose: 25 feet; Antler (1d8 piercing; Shove); --
        yield return new WereShape(
                WereShapeIds.WEREMOOSE,
                new ModdedIllustration(
                    ModData.Illustrations.MOD_FOLDER + "stag-head.png"),
                null,
                new ModdedIllustration(
                    ModData.Illustrations.MOD_FOLDER + "moose-shape.png"),
                (25/5),
                () => new Item(
                            IllustrationName.Jaws,
                            "Antler",
                            [Trait.Brawling, Trait.Shove, Trait.Unarmed, Trait.Polymorph, Trait.Magical])
                        { Tag = ModData.QEffectIds.WereShape }
                    .WithWeaponProperties(new WeaponProperties(
                        "1d8",
                        DamageKind.Piercing)))
            .ToFeat();
        
        // Wererat: 25 feet; Jaws (1d6 piercing; Finesse); Claw (1d4 slashing; Agile, Finesse); Your animal shape is Small in size.
        yield return new WereShape(
                WereShapeIds.WERERAT,
                new ModdedIllustration(
                    ModData.Illustrations.MOD_FOLDER + "rat.png"),
                null,
                IllustrationName.GiantRat256,
                (25/5),
                () => new Item(
                            IllustrationName.Jaws,
                            "Jaws",
                            [Trait.Brawling, Trait.Finesse, Trait.Unarmed, Trait.Polymorph, Trait.Magical])
                        { Tag = ModData.QEffectIds.WereShape }
                    .WithWeaponProperties(new WeaponProperties(
                        "1d6",
                        DamageKind.Piercing)),
                () => new Item(
                        IllustrationName.DragonClaws, "Claw",
                        [Trait.Agile, Trait.Brawling, Trait.Finesse, Trait.Unarmed, Trait.Polymorph])
                    .WithWeaponProperties(new WeaponProperties(
                        "1d4",
                        DamageKind.Slashing)))
            .WithSpecialEntry("Your animal shape is Small in size.")
            .WithAnimalShapeSize(Size.Small)
            .ToFeat();
        
        // Wereshark: 15 feet, swim 25 feet; Jaws (1d8 piercing; Grapple); Your hybrid shape gains the amphibious trait. In your animal shape, you lose your land Speed and your Swim speed increases to 35 feet, and you gain the aquatic trait.
        yield return new WereShape(
                WereShapeIds.WERESHARK,
                new ModdedIllustration(
                    ModData.Illustrations.MOD_FOLDER + "shark-fin.png"),
                null,
                IllustrationName.AnimalFormShark,
                // Use higher speed as universal speed
                (25/5),
                () => new Item(
                            IllustrationName.Jaws, "Jaws",
                            Trait.Brawling, Trait.Unarmed, Trait.Polymorph, Trait.Magical)
                        { Tag = ModData.QEffectIds.WereShape }
                    .WithWeaponProperties(new WeaponProperties(
                        "1d8",
                        DamageKind.Piercing)),
                adjustShape: qfShape =>
                {
                    if (qfShape.Key is not WERECREATURE_SHAPE_ANIMAL)
                        return;
                    
                    qfShape.BonusToAllSpeeds = qfThis =>
                    {
                        if (qfThis.Owner.HasEffect(QEffectId.AquaticCombat)
                            || qfThis.Owner.Space.AnyTile(tile =>
                                tile.Kind
                                    is TileKind.ShallowWater
                                    or TileKind.Water))
                            return new Bonus(2, BonusType.Untyped, "wereshark");
                        return null;
                    };
                })
            .WithSwimming()
            .WithSpecialEntry("While swimming in your animal shape, your speed increases to 35 feet.")
            .ToFeat();
        
        // Weretiger: 25 feet; Jaws (1d8 piercing); Claw (1d6 slashing; Agile); --
        yield return new WereShape(
                WereShapeIds.WERETIGER,
                new ModdedIllustration(
                    ModData.Illustrations.MOD_FOLDER + "tiger-head.png"),
                null,
                IllustrationName.Cat,
                (25/5),
                () => new Item(
                            IllustrationName.Jaws, "Jaws",
                            Trait.Brawling, Trait.Unarmed, Trait.Polymorph, Trait.Magical)
                        { Tag = ModData.QEffectIds.WereShape }
                    .WithWeaponProperties(new WeaponProperties(
                        "1d8",
                        DamageKind.Piercing)),
                () => new Item(
                            IllustrationName.DragonClaws, "Claw",
                            Trait.Agile, Trait.Brawling, Trait.Unarmed, Trait.Polymorph, Trait.Magical)
                        { Tag = ModData.QEffectIds.WereShape }
                    .WithWeaponProperties(new WeaponProperties(
                        "1d6",
                        DamageKind.Slashing)))
            .ToFeat();
        
        // Werewolf: 30 feet; Jaws (1d8 piercing; Trip); --
        yield return new WereShape(
                WereShapeIds.WEREWOLF,
                new ModdedIllustration(
                    ModData.Illustrations.MOD_FOLDER + "wolf-head.png"),
                QuickCustomToken(new ModdedIllustration(
                    ModData.Illustrations.MOD_FOLDER + "halloween2.png")),
                IllustrationName.Wolf,
                (30/5),
                () => new Item(
                            IllustrationName.Jaws, "Jaws",
                            Trait.Brawling, Trait.Trip, Trait.Unarmed, Trait.Polymorph, Trait.Magical)
                        { Tag = ModData.QEffectIds.WereShape }
                    .WithWeaponProperties(new WeaponProperties(
                        "1d8",
                        DamageKind.Piercing)))
            .ToFeat();
    }

    public static IEnumerable<Feat> LoadArchetypeFeats()
    {
        // Lv4: Animal Fleetness
        yield return new TrueFeat(
                ModData.FeatNames.AnimalFleetness, 4,
                "You're adept at using your animal shape's natural means of locomotion.",
                "While you're in animal shape, the Speeds granted by that shape increases by 10 feet.",
                [])
            .WithAvailableAsArchetypeFeat(Trait.Werecreature)
            .WithPermanentQEffect(
                "While in your werecreature animal shape, that form's speeds increase by 10 feet.",
                qfFeat =>
                {
                    // Integrated into the animal shape directly
                    /*qfFeat.BonusToAllSpeeds = qfThis =>
                        qfThis.Owner.FindQEffect(ModData.QEffectIds.WereShape)
                            is { Key: WERECREATURE_SHAPE_ANIMAL }
                            ? new Bonus(2, BonusType.Untyped, "animal fleetness")
                            : null;*/
                });
        
        // Lv4: Beastkin Resilience
        // lmao no
        
        // Lv4: Feral Senses
        yield return new TrueFeat(
                ModData.FeatNames.FeralSenses, 4,
                "The eyes and noses of animals are naturally sharper than most humanoids.",
                """
                While in your hybrid or animal shape, you gain the following benefits:
                • {b}Low-light Vision{/b} You have a +1 circumstance bonus to your AC and saving throws against effects with the light trait.
                • {b}Imprecise Scent{/b} (30 feet) Creatures within range can't be undetected while you are conscious.
                """,
                [])
            .WithAvailableAsArchetypeFeat(Trait.Werecreature)
            .WithOnCreature(self =>
            {
                self.AddQEffect(new QEffect()
                {
                    StateCheck = qfThis =>
                    {
                        if (IsInWereShape(qfThis.Owner))
                            return;
                        qfThis.Owner
                            .AddQEffect(QEffect
                                .LowLightVision()
                                .WithExpirationEphemeral()
                                .With(qf =>
                                {
                                    qf.Innate = false;
                                    qf.HideFromPortrait = true;
                                }))
                            .AddQEffect(QEffect
                                .ImpreciseScent()
                                .WithExpirationEphemeral()
                                .With(qf =>
                                {
                                    qf.Innate = false;
                                    qf.HideFromPortrait = true;
                                }));
                    }
                });
            });
        
        // Lv6: Antler Rush
        yield return new TrueFeat(
                ModData.FeatNames.AntlerRush, 6,
                null,
                $$"""
                {b}Requirements{/b} You're in your {{WereShapesById["Weremoose"].Tag as WereShape}} animal or hybrid shape.

                Stride twice. If you end your movement within your antlers' reach of an enemy, you can Disarm, Shove, or Strike with your antlers.
                """,
                [Trait.Flourish])
            .WithActionCost(2)
            .WithAvailableAsArchetypeFeat(Trait.Werecreature)
            .WithWereShapePrerequisite(WereShapeIds.WEREMOOSE)
            .WithPermanentQEffect(qfFeat =>
            {
                qfFeat.ProvideMainAction = qfThis =>
                {
                    Item? antlers = GetWereShapeUnarmed(qfThis.Owner, "antler", "Weremoose");
                    
                    CombatAction antlerRush = new CombatAction(
                            qfThis.Owner,
                            new SideBySideIllustration(
                                IllustrationName.FleetStep,
                                antlers?.Illustration ?? IllustrationName.Jaws),
                            "Antler Rush",
                            [Trait.Archetype, Trait.Flourish],
                            $$"""
                              {b}Requirements{/b} You're in your {{WereShapesById["Weremoose"].Tag as WereShape}} animal or hybrid shape.

                              Stride twice. If you end your movement within your antlers' reach of an enemy, you can Disarm, Shove, or Strike with your antlers.
                              """,
                            Target.Self()
                                .WithAdditionalRestriction(self =>
                                {
                                    if (!IsInWereShape(self, specificId: "Weremoose"))
                                        return "Not in a weremoose shape";
                                    if (antlers is null)
                                        return "No antlers unarmed attack";
                                    return null;
                                }))
                        .WithActionCost(2)
                        .WithShortDescription("Stride twice. Then make a Disarm, Shove, or Strike with your antlers.")
                        .WithEffectOnSelf(async (action, self) =>
                        {
                            if (antlers is null
                                || !await self.StrideOrStepAsync(
                                    "Choose where to Stride with Antler Rush. (1/2)",
                                    allowCancel: true))
                                action.RevertRequested = true;
                            else if (!await self.StrideOrStepAsync(
                                         "Choose where to Stride with Antler Rush. You should end your movement within melee reach of an enemy. (2/2)",
                                         allowPass: true,
                                         passText: "Convert to simple Stride"))
                            {
                                self.Battle.Log("Antler Rush was converted to a simple Stride.");
                                action.SpentActions = 1;
                                action.Traits.Remove(Trait.Flourish);
                                action.RevertRequested = true;
                            }
                            else
                            {
                                List<Option> options = [];
                                
                                // Strike
                                CombatAction strike = StrikeRules.CreateStrike(
                                        self, antlers, RangeKind.Melee, -1)
                                    .WithActionCost(0);
                                GameLoop.AddDirectUsageOnCreatureOptions(strike, options, true);
                                
                                // Disarm
                                CombatAction disarm = CombatManeuverPossibilities
                                    .CreateDisarmAction(self, antlers)
                                    .WithActionCost(0);
                                RemoveHandRequirements(disarm);
                                GameLoop.AddDirectUsageOnCreatureOptions(disarm, options, true);
                                
                                // Shove
                                CombatAction shove = CombatManeuverPossibilities
                                    .CreateShoveAction(self, antlers)
                                    .WithActionCost(0);
                                RemoveHandRequirements(shove);
                                GameLoop.AddDirectUsageOnCreatureOptions(shove, options, true);
                                
                                options.Add(new PassViaButtonOption("Convert to two Strides"));
                                
                                Option chosenOption = (await self.Battle.SendRequest(new AdvancedRequest(
                                    self,
                                    "Choose a creature.",
                                    options)
                                {
                                    TopBarIcon = antlers.Illustration,
                                    TopBarText = "Choose a creature to Disarm, Shove, or Strike with your antlers.",
                                })).ChosenOption;
                                
                                switch (chosenOption)
                                {
                                    case PassViaButtonOption:
                                    {
                                        self.Battle.Log("Antler Rush was converted to two Strides.");
                                        action.Traits.Remove(Trait.Flourish);
                                        return;
                                    }
                                }

                                await chosenOption.Action();

                                return;
                                
                                void RemoveHandRequirements(CombatAction handed)
                                {
                                    handed.WithAdjustTarget<CreatureTarget>(crTar =>
                                        crTar.CreatureTargetingRequirements.RemoveAll(req =>
                                            req.Satisfied(self, self) == Usability.CommonReasons.NoFreeHandForManeuver));
                                }
                            }
                        });
                    
                    return new ActionPossibility(antlerRush);
                };
            });

        // Lv6: Bear Hug
        yield return new TrueFeat(
                ModData.FeatNames.BearHug, 6,
                "You hug your opponent.",
                $$"""
                {b}Requirements{/b} You're in your {{WereShapesById["Werebear"].Tag as WereShape}} animal or hybrid shape, and your last action was a successful claw Strike.

                You make another claw Strike against the same target. If this Strike hits, the target is grabbed until the end of your next turn, unless you move or your target Escapes.
                """,
                [])
            .WithActionCost(2)
            .WithAvailableAsArchetypeFeat(Trait.Werecreature)
            .WithWereShapePrerequisite(WereShapeIds.WEREBEAR)
            .WithPermanentQEffect(qfFeat =>
            {
                qfFeat.AddToOffenseBlock = qfThis =>
                    qfThis.Name!.WithTag("b") + " While in a werebear shape, you can follow a successful claw Strike with another claw Strike that grabs on a hit.";
                
                qfFeat.ProvideStrikeModifier = item =>
                {
                    if (item != GetWereShapeUnarmed(qfFeat.Owner, "claw", "Werebear"))
                        return null;

                    CombatAction? last = qfFeat.Owner.Actions.ActionHistoryThisTurn.LastOrDefault();

                    StrikeModifiers strikeMods = new StrikeModifiers()
                    {
                        OnEachTarget = async (caster, target2, checkResult) =>
                        {
                            if (checkResult < CheckResult.Success)
                                return;
                            await Possibilities.Grapple(caster, target2, CheckResult.Success);
                        }
                    };
                    CombatAction clawStrike = StrikeRules.CreateStrike(
                            qfFeat.Owner, item,
                            RangeKind.Melee, -1,
                            strikeModifiers: strikeMods)
                        .WithExtraTrait(Trait.Archetype)
                        .WithActionCost(2)
                        .WithIllustration(new SideBySideIllustration(
                            item.Illustration,
                            IllustrationName.Grapple))
                        .WithDescription(StrikeRules
                            .CreateBasicStrikeDescription4(
                                strikeMods,
                                prologueText:
                                $"{{b}}Requirements{{/b}} You're in your {(WereShapesById["Werebear"].Tag as WereShape)?.ToString().Replace("{Blue}","").Replace("{/Blue}","")} animal or hybrid shape, and your last action was a successful claw Strike.\n",
                                additionalSuccessText: "Grab the target using your free hand.")
                            .Replace("\n{/Blue} Make", "{/Blue}\n\nMake")
                            .Replace("\n{Blue}{b}Req", "{Blue}{b}Req"))
                        .WithAdjustTarget<CreatureTarget>(crTar => crTar
                            .WithAdditionalConditionOnTargetCreature((a, d) =>
                                !IsInWereShape(a, specificId: "Werebear")
                                    ? Usability.NotUsable("Not in a werebear shape")
                                    : Usability.Usable)
                            .WithAdditionalConditionOnTargetCreature((a, d) =>
                                !a.HasFreeHand
                                    ? Usability.CommonReasons.NoFreeHandForManeuver
                                    : Usability.Usable)
                            .WithAdditionalConditionOnTargetCreature((a, d) =>
                            {
                                if (last is null)
                                    return Usability.NotUsable("Haven't acted yet");
                                if (!last.HasTrait(Trait.Strike))
                                    return Usability.NotUsable("Last action wasn't a Strike");
                                if (last.Item != item)
                                    return Usability.NotUsable("Last action wasn't a werebear claw Strike");
                                if (last.CheckResult < CheckResult.Success)
                                    return Usability.NotUsable("Claw Strike missed");
                                if (last.ChosenTargets.ChosenCreature != d)
                                    return Usability.NotUsableOnThisCreature(
                                        "Not the target of your last claw Strike");
                                return Usability.Usable;
                            }));
                    
                    clawStrike.WithFullRename("Bear Hug");
                    
                    return clawStrike;
                };
            });

        // Lv6: Death Roll
        yield return new TrueFeat(
                ModData.FeatNames.DeathRoll, 6,
                "You corkscrew your body, twisting your victim.",
                $$"""
                {b}Requirements{/b} You're in your {{WereShapesById["Werecrocodile"].Tag as WereShape}} animal or hybrid shape, and have a creature {r}grabbed{/r}.

                You attempt a jaws Strike against the {r}grabbed{/r} creature, with a +2 circumstance bonus if you're fighting in water. If the Strike hits, you knock the creature {r}Prone{/r}; if it misses, they escape your grab.
                """,
                [])
            .WithActionCost(1)
            .WithAvailableAsArchetypeFeat(Trait.Werecreature)
            .WithWereShapePrerequisite(WereShapeIds.WERECROCODILE)
            .WithPermanentQEffect(qfFeat =>
            {
                qfFeat.AddToOffenseBlock = qfThis =>
                    qfThis.Name!.WithTag("b") + " While in a werecrocodile shape, you can make a jaws Strike against a creature you're grabbing, knocking prone on a hit or releasing on a miss.";
                
                qfFeat.ProvideStrikeModifier = item =>
                {
                    if (item != GetWereShapeUnarmed(qfFeat.Owner, "jaws", "Werecrocodile"))
                        return null;

                    StrikeModifiers strikeMods = new StrikeModifiers()
                    {
                        QEffectForStrike = BonusInWater(),
                        OnEachTarget = async (caster, target, result) =>
                        {
                            if (result < CheckResult.Success)
                                await Possibilities.Grapple(caster, target, CheckResult.Failure);
                            else
                                await target.FallProne();
                        }
                    };
                    CombatAction deathRoll = StrikeRules.CreateStrike(
                            qfFeat.Owner, item,
                            RangeKind.Melee, -1,
                            strikeModifiers: strikeMods)
                        .WithExtraTrait(Trait.Archetype)
                        .WithActionCost(1)
                        .WithIllustration(new SideBySideIllustration(
                            item.Illustration,
                            IllustrationName.Grapple))
                        .WithDescription(StrikeRules
                            .CreateBasicStrikeDescription4(
                                strikeMods,
                                prologueText:
                                $"{{b}}Requirements{{/b}} You're in your {(WereShapesById["Werecrocodile"].Tag as WereShape)?.ToString().Replace("{Blue}","").Replace("{/Blue}","")} animal or hybrid shape, and your have a creature grabbed.\n",
                                additionalSuccessText: "The target falls {r}prone{/r}.",
                                additionalFailureText: "The target is released.")
                            .Replace("\n{/Blue} Make", "{/Blue}\n\nMake")
                            .Replace("\n{Blue}{b}Req", "{Blue}{b}Req"))
                        .WithAdjustTarget<CreatureTarget>(crTar => crTar
                            .WithAdditionalConditionOnTargetCreature((a, d) =>
                                !IsInWereShape(a, specificId: "Werecrocodile")
                                    ? Usability.NotUsable("Not in a werecrocodile shape")
                                    : Usability.Usable)
                            .WithAdditionalConditionOnTargetCreature((a, d) =>
                                a.HeldItems.Any(held => held.Grapplee == d)
                                    ? Usability.Usable
                                    : Usability.NotUsableOnThisCreature("Not grabbed by you")))
                        .WithTargetingTooltip((action, target, _) =>
                        {
                            QEffect bonusInWater = BonusInWater();
                            action.Owner.AddQEffect(bonusInWater);
                            string description = CombatActionExecution
                                .BreakdownAttackForTooltip(action, target)
                                .TooltipDescription;
                            action.Owner.RemoveAllQEffects(qf => qf == bonusInWater);
                            return description;
                        });
                    
                    deathRoll.WithFullRename("Death Roll");
                    
                    return deathRoll;
                    
                    QEffect BonusInWater()
                    {
                        return new QEffect()
                        {
                            BonusToAttackRolls = (qfStrike, action, target) =>
                                action.HasTrait(Trait.Strike)
                                && action.Item == item
                                && action.Owner.Space.AnyTile(tile =>
                                    tile.IsWater)
                                    ? new Bonus(2, BonusType.Circumstance, "Death roll in water")
                                    : null
                        };
                    }
                };
            });

        // Lv6: Echolocation
        // hmm maybe?

        // Lv6: Fearful Symmetry
        yield return new TrueFeat(
                ModData.FeatNames.FearfulSymmetry, 6,
                "You attack with a feline grace as captivatingly beautiful as it is deadly.",
                $$"""
                {b}Requirements{/b} Your last action was a critically successful Strike with one of your {{WereShapesById["Weretiger"].Tag as WereShape}} unarmed attacks.
                
                All enemies within 30 feet of the creature you critically hit must attempt at a Will save against your class DC.{{S.FourDegreesOfSuccess(
                    null, "The creature is unaffected.",
                    "The creature becomes {r}frightened 1{/r}. Additionally, they take a -2 status penalty to skill checks that don't target you, and can't target anyone with concentrate actions except you. This effect lasts 1 round, and ends early if one of your allies uses a hostile action against them.", null)}}
                
                Regardless of the effects of the save, the creature is immune to Fearful Symmetry for the rest of the encounter.
                """,
                [Trait.Emotion, Trait.Fear, Trait.Mental, Trait.Visual])
            .WithActionCost(1)
            .WithAvailableAsArchetypeFeat(Trait.Werecreature)
            .WithWereShapePrerequisite(WereShapeIds.WERETIGER)
            .WithPermanentQEffect(qfFeat =>
            {
                qfFeat.AddToOffenseBlock = qfThis =>
                    qfThis.Name!.WithTag("b") + " [fear, visual] After a critical hit with a weretiger unarmed Strike, make all enemies within 30 feet of the target save against becoming {r}frightened 1{/r} and more for 1 round.";

                qfFeat.ProvideContextualAction = qfThis =>
                {
                    if (qfThis.Owner.Actions.ActionHistoryThisTurn.LastOrDefault()
                        is not { Item: { } qualifyingItem } qualifyingStrike
                        || qualifyingItem.Tag?.Equals(ModData.QEffectIds.WereShape) is not true
                        || qualifyingStrike.CheckResult < CheckResult.CriticalSuccess
                        || !qualifyingStrike.HasTrait(Trait.Strike)
                        || qualifyingStrike.ChosenTargets.ChosenCreature is not { } struckWho)
                        return null;

                    EmanationTarget emTar = (EmanationTarget)Target.Emanation(6)
                        .WithIncludeOnlyIf((tar, target) =>
                            target.EnemyOf(tar.OwnerAction.Owner)
                            && !target.QEffects.Any(qf =>
                                qf.Id == QEffectId.ImmunityToTargeting
                                && qf.Tag?.Equals(ModData.ActionIds.FearfulSymmetry) is true))
                        .WithAlternateCreatureOfOrigin(struckWho)
                        .WithAdditionalRequirementOnCaster(a =>
                            a.Battle.AllCreatures.Any(cr =>
                                cr.EnemyOf(a)
                                && cr.DistanceTo(struckWho) <= 6
                                && !cr.QEffects.Any(qf =>
                                    qf.Id == QEffectId.ImmunityToTargeting
                                    && qf.Tag?.Equals(ModData.ActionIds.FearfulSymmetry) is true))
                                ? Usability.Usable
                                : Usability.NotUsable("All enemies are immune within range"));

                    CombatAction symm = new CombatAction(
                            qfThis.Owner,
                            new BagOfIllustrationsIllustration(
                                qualifyingItem.Illustration,
                                IllustrationName.Fear),
                            "Fearful Symmetry",
                            [ModData.ModTrait, Trait.Emotion, Trait.Fear, Trait.Mental, Trait.Visual],
                            $$"""
                              {i}You attack with a feline grace as captivatingly beautiful as it is deadly.{/i}

                              {b}Requirements{/b} Your last action was a critically successful Strike with one of your {{WereShapesById["Weretiger"].Tag as WereShape}} unarmed attacks.

                              All enemies within 30 feet of the creature you critically hit must attempt at a Will save against your class DC.{{S.FourDegreesOfSuccess(
                                  null, "The creature is unaffected.",
                                  "The creature becomes {r}frightened 1{/r}. Additionally, they take a -2 status penalty to skill checks that don't target you, and can't target anyone with concentrate actions except you. This effect lasts 1 round, and ends early if one of your allies uses a hostile action against them.", null)}}

                              Regardless of the effects of the save, the creature is immune to Fearful Symmetry for the rest of the encounter.
                              """,
                            emTar)
                        .WithActionCost(1)
                        .WithActionId(ModData.ActionIds.FearfulSymmetry)
                        .WithSavingThrow(new SavingThrow(Defense.Will, qfThis.Owner.ClassDC()))
                        .WithProjectileCone(VfxStyle.BasicProjectileCone(IllustrationName.Fear))
                        .WithSoundEffect(SfxName.Fear)
                        .WithEffectOnEachTarget(async (action, caster, defender, result) =>
                        {
                            defender.AddQEffect(QEffect.ImmunityToTargeting(action.ActionId, action.Owner));

                            if (result > CheckResult.Failure)
                                return;

                            defender.AddQEffect(QEffect.Frightened(1)
                                .WithSourceAction(action)
                                .With(qf => qf.Source = action.Owner));

                            defender.AddQEffect(new QEffect(
                                "Distracted",
                                $"You have a -2 status penalty to skill checks don't target {caster.Illustration.IllustrationAsIconString}{caster.ToColoredName()}, and you can't use concentrate actions that don't target them either.\n\nThis ends early if one of their allies uses a hostile action against you.",
                                ExpirationCondition.ExpiresAtStartOfSourcesTurn,
                                caster,
                                caster.Illustration)
                            {
                                BonusToSkillChecks = (skill, debuffedAction, target) =>
                                    target == caster ? null : new Bonus(-2, BonusType.Status, action.Name),
                                YouAreTargeted = async (qfDistract, enemyAction) =>
                                {
                                    if (enemyAction.IsHostileAction && enemyAction.Owner.FriendOfAndNotSelf(caster))
                                    {
                                        qfDistract.Owner.RemoveAllQEffects(qf => qf == qfDistract);
                                        qfDistract.Owner.Battle.Log(
                                            $"{qfDistract.Owner.Name}'s distraction ends early.",
                                            action.Name, action.Description, action.Traits);
                                    }
                                }
                            }
                            .AddGrantingOfTechnical(
                                (qfDistract, cr) => cr != qfDistract.Owner && cr != qfDistract.Source,
                                (qfDistract, qfTech) => qfTech.PreventTargetingBy = debuffedAction =>
                                    debuffedAction.Owner == qfDistract.Owner
                                    && debuffedAction.HasTrait(Trait.Concentrate)
                                        ? $"Distracted by {qfDistract.Source?.Name}"
                                        : null));
                        });

                    return (ActionPossibility)symm;
                };
            });

        // Lv6: Feeding Frenzy

        // Lv6: Pack Attack
        yield return new TrueFeat(
                ModData.FeatNames.PackAttack, 6,
                "You have mastered techniques for hunting alongside your pack.",
                "Your Strikes deal an additional 1d4 precision damage to creatures within reach of at least two of your allies.",
                [])
            .WithAvailableAsArchetypeFeat(Trait.Werecreature)
            .WithWereShapePrerequisite(WereShapeIds.WEREWOLF)
            .WithPermanentQEffect(qfFeat =>
            {
                qfFeat.AddToOffenseBlock = qfThis =>
                    qfThis.Name!.WithTag("b") + " Your Strikes deal +1d4 precision damage to enemies within reach of 2+ allies.";

                qfFeat.YourStrikeMayDealPrecisionDamage = (qfThis, action, target) =>
                    qfThis.Owner.Battle.AllCreatures
                        .Where(qfThis.Owner.FriendOfAndNotSelf)
                        .Count(friend => friend.DistanceTo(target) <= friend.Space.ActualReach)
                    < 2 ? null : DiceFormula.FromText("1d4", "Pack Attack");
            });

        // Lv6: Plague Rat

        // Lv6: Rushing Boar

        // Lv8: Cornered Animal

        // Lv8: Feral Mending
        yield return new TrueFeat(
                ModData.FeatNames.FeralMending, 8,
                "Your birth as a true werecreature allows you to heal your wounds while reshaping your flesh.",
                """
                {b}Frequency{/b} Once per encounter.
                {b}Requirements{/b} Your previous action was to Change Shape {icon:Action}.
                
                You regain 1d6 Hit Points for every 2 levels you have.
                """,
                [Trait.Healing, Trait.Primal])
            .WithActionCost(1)
            .WithAvailableAsArchetypeFeat(Trait.Werecreature)
            .WithPermanentQEffect(qfFeat =>
            {
                if (WereShapeTag.GetTag(qfFeat.Owner) is not { } wereTag)
                    return;
                
                int numDice = Math.Max(1, qfFeat.Owner.Level / 2);
                
                qfFeat.AddToDefenseBlock = qfThis =>
                    qfThis.Name!.WithTag("b") + " " + S.DescribeAbilityWithFrequency(
                        $"If your last action was to Change Shape, you regain {$"{numDice}d6".WithColor("Blue")} HP.",
                        !qfFeat.UsedUpPermanently, usableFrequency: "encounter");

                qfFeat.ProvideContextualAction = qfThis =>
                {
                    if (qfThis.UsedUpPermanently
                        || qfThis.Owner.Actions.ActionHistoryThisTurn.LastOrDefault() is not { } last
                        || last.ActionId != ModData.ActionIds.WereShape)
                        return null;

                    CombatAction mend = new CombatAction(
                            qfThis.Owner,
                            new DoublePortraitIllustration(wereTag.WereShape.ActionIcon, IllustrationName.Heal),
                            "Feral Mending",
                            [ModData.ModTrait, Trait.Healing, Trait.Primal],
                            $$"""
                              {i}Your birth as a true werecreature allows you to heal your wounds while reshaping your flesh.{/i}
                              
                              {b}Frequency{/b} Once per encounter.
                              {b}Requirements{/b} Your previous action was to Change Shape {icon:Action}.
                              
                              You regain {{$"{numDice}d6".WithColor("Blue")}} Hit Points.
                              """,
                            Target.Self()
                                .WithAdditionalRestriction(caster =>
                                    caster.Damage > 0 ? null : "Healthy"))
                        .WithActionCost(1)
                        .WithEffectOnSelf(async (action, caster) =>
                        {
                            await caster.HealAsync($"{numDice}d6", action);
                            qfThis.UsedUpPermanently = true;
                        });

                    return (ActionPossibility)mend;
                };
            })
            .WithPrerequisite(
                values => !values.HasFeat(ModData.FeatNames.TerrifyingTransformation),
                "You must not have the Terrifying Transformation werecreature feat.");

        // Lv8: Terrifying Transformation
        yield return new TrueFeat(
                ModData.FeatNames.TerrifyingTransformation, 8,
                "Your affliction with the curse of the werecreature in life allows your flesh to tear and warp as you transform.",
                "Attempt Intimidation checks to Demoralize each enemy within 30 feet. This Demoralize loses the auditory trait and gains the visual trait, and you don't take a penalty if a creature doesn't understand your language. Regardless of the results of your checks, each creature is temporarily immune to Terrifying Transformation for 1 minute.",
                [Trait.Visual])
            .WithActionCost(1)
            .WithAvailableAsArchetypeFeat(Trait.Werecreature)
            .WithPermanentQEffect(qfFeat =>
            {
                qfFeat.ProvideSectionIntoSubmenu = (qfThis, menu) =>
                {
                    if (menu.SubmenuId != ModData.SubmenuIds.WereShape)
                        return null;
                    
                    Target emTar = ((EmanationTarget)Target.EnemiesOnlyTargetedEmanation(6))
                        .WithIncludeOnlyIf((tar, target) =>
                            target.EnemyOf(tar.OwnerAction.Owner)
                            && !target.QEffects.Any(qf =>
                                qf.Id == QEffectId.ImmunityToTargeting
                                && qf.Tag?.Equals(ModData.ActionIds.TerrifyingTransformation) is true))
                        .WithAdditionalRequirementOnCaster(a =>
                            a.Battle.AllCreatures.Any(cr =>
                                cr.EnemyOf(a)
                                && cr.DistanceTo(a) <= 6
                                && !cr.QEffects.Any(qf =>
                                    qf.Id == QEffectId.ImmunityToTargeting
                                    && qf.Tag?.Equals(ModData.ActionIds.TerrifyingTransformation) is true))
                                ? Usability.Usable
                                : Usability.NotUsable("All enemies are immune within range"));

                    PossibilitySection newSect = new PossibilitySection("Terrifying Transformation")
                    {
                        Possibilities = [
                            (ActionPossibility) new CombatAction(
                                    qfThis.Owner,
                                    IllustrationName.Demoralize,
                                    "Terrifying Transformation",
                                    [ModData.ModTrait, Trait.Visual],
                                    $$"""
                                    {i}Your affliction with the curse of the werecreature in life allows your flesh to tear and warp as you transform.{/i}

                                    Attempt Intimidation checks ({{S.SkillBonus(qfThis.Owner, Skill.Intimidation)}}) to Demoralize each enemy within 30 feet. This Demoralize loses the auditory trait and gains the visual trait, and you don't take a penalty if a creature doesn't understand your language. Regardless of the results of your checks, each creature is temporarily immune to Terrifying Transformation for 1 minute.
                                    """,
                                    emTar)
                                .WithActionCost(1)
                                .WithActionId(ModData.ActionIds.TerrifyingTransformation)
                                .WithProjectileCone(VfxStyle.BasicProjectileCone(IllustrationName.Demoralize))
                                .WithSoundEffect(SfxName.Fear)
                                .WithEffectOnEachTarget(async (action, caster, target, result) =>
                                {
                                    target.AddQEffect(QEffect.ImmunityToTargeting(ModData.ActionIds.TerrifyingTransformation, caster));
                                    
                                    QEffect glare = new QEffect() { Id = QEffectId.IntimidatingGlare };
                                    caster.AddQEffect(glare);
                                    CombatAction demo = CommonCombatActions.Demoralize(caster)
                                        .WithActionCost(0)
                                        .WithExtraTrait(Trait.Visual)
                                        .WithExtraTrait(Trait.DoNotShowOverheadOfActionName)
                                        .WithProjectileCone(VfxStyle.NoAnimation())
                                        .WithSoundEffect(null);
                                    caster.RemoveAllQEffects(qf => qf == glare);

                                    await caster.Battle.GameLoop.FullCast(demo, ChosenTargets.CreateSingleTarget(target));
                                })
                        ]
                    };

                    return newSect;
                };
            })
            .WithPrerequisite(
                values => !values.HasFeat(ModData.FeatNames.FeralMending),
                "You must not have the Feral Mending werecreature feat.")
            .WithRulesBlockForCombatAction(self =>
            {
                QEffect glare = new QEffect() { Id = QEffectId.IntimidatingGlare };
                self.AddQEffect(glare);
                CombatAction demo = CommonCombatActions.Demoralize(self).WithExtraTrait(Trait.Visual);
                self.RemoveAllQEffects(qf => qf == glare);
                return demo;
            });

        // Lv8: You Don't Smell Right
        // Maybe useful just for extending feral sense, if that's made to do anything
        
        // Lv10: Dire Growth
        yield return new TrueFeat(
                ModData.FeatNames.DireGrowth, 10,
                "You transform into a primal reflection of your animal shape.",
                $"If you aren't already in your werecreature animal shape, you {{b}}Change Shape {{icon:FreeAction}}{{/b}} into it. As long as you stay in animal shape, you have the effects of {SpellId.Enlarge.ToLink("enlarge", null, null)}.",
                [Trait.Primal])
            .WithActionCost(2)
            .WithAvailableAsArchetypeFeat(Trait.Werecreature)
            .WithPermanentQEffect(qfFeat =>
            {
                if (WereShapeTag.GetTag(qfFeat.Owner) is not { } wereTag)
                    return;
                
                qfFeat.ProvideSectionIntoSubmenu = (qfThis, possibility) =>
                {
                    if (possibility.SubmenuId != ModData.SubmenuIds.WereShape)
                        return null;

                    PossibilitySection growthSect = new PossibilitySection("Dire Growth")
                    {
                        Possibilities = [
                            (ActionPossibility) new CombatAction(
                                    qfThis.Owner,
                                    new DoublePortraitIllustration(
                                        wereTag.WereShape.AnimalIcon ?? wereTag.WereShape.ActionIcon,
                                        IllustrationName.Enlarge),
                                    "Dire Growth",
                                    [ModData.ModTrait, Trait.Primal],
                                    $$"""
                                      {i}You transform into a primal reflection of your animal shape.{/i}

                                      If you aren't already in your werecreature animal shape, you {b}Change Shape {icon:FreeAction}{/b} into it. As long as you stay in animal shape, you have the effects of {{SpellId.Enlarge.ToLink("enlarge", null, null)}}.
                                      """,
                                    Target.Self()
                                        .WithAdditionalRestriction(self =>
                                            self.Space.Size <= Size.Large ? null : "too-large")
                                        .WithAdditionalRestriction(self =>
                                            new TargetNotSqueezingCreatureTargetingRequirement()
                                                .Satisfied(self, self)
                                                .UnusableReason)
                                        .WithAdditionalRestriction(self =>
                                            GetWereShapeEffect(self, true, false)?.Description?.Contains("Dire Growth") is true
                                                ? "Already in Dire Animal Shape" : null))
                                .WithActionCost(2)
                                .WithEffectOnSelf(async (action, caster) =>
                                {
                                    QEffect? animalShape;
                                    
                                    if ((animalShape = GetWereShapeEffect(caster, true, false)) is null)
                                        await caster.Battle.GameLoop.FullCast(
                                            AnimalShape(caster, wereTag.WereShape)
                                                .WithActionCost(0));

                                    if ((animalShape = GetWereShapeEffect(caster, true, false)) is null)
                                        return;
                                    
                                    if (await caster.Space.GrowTo(Size.Large))
                                    {
                                        animalShape.Name = $"Dire {animalShape.Name}";
                                        animalShape.Description +=
                                            "\n\n{b}{Blue}Dire Growth{/Blue}{/b} You gain the effects of {i}{Blue}enlarge{/Blue}{/i} until this shape ends.";
                                        animalShape.BonusToDamage = (_, attack, _) =>
                                            attack.HasTrait(Trait.Melee) || attack.HasTrait(Trait.VersatileMelee)
                                                ? new Bonus(2, BonusType.Status, "Enlarge")
                                                : null;
                                        animalShape.StateCheck += qfForm => qfForm.Owner.AddQEffect(
                                            QEffect.Clumsy(1)
                                                .WithExpirationEphemeral()
                                                .With(qf =>
                                                {
                                                    qf.Description +=
                                                        "\n\nThis lasts while you are in your dire animal shape.";
                                                    qf.Supereffect = qfForm;
                                                }));
                                    }
                                    else
                                        caster.Overhead(
                                            "nowhere to grow", Color.Red,
                                            $"{caster.ToColoredBoldedName()} cannot be enlarged because there is no space to fit the creature's enlarged form.");
                                })
                        ]
                    };

                    return growthSect;
                };
            })
            .WithPrerequisite(
                values => WereShapeTag.GetTag(values)?.WereShape.AnimalShapeSize > Size.Small,
                "Your werecreature animal shape must not be small.")
            .WithRulesBlockForSpell(SpellId.Enlarge);
        
        // Lv10: Feral Lunge
        
        // Lv10: Feral Scramble
        /*  ———————————— No Climbing? ———————————————
            ⠀⣞⢽⢪⢣⢣⢣⢫⡺⡵⣝⡮⣗⢷⢽⢽⢽⣮⡷⡽⣜⣜⢮⢺⣜⢷⢽⢝⡽⣝
            ⠸⡸⠜⠕⠕⠁⢁⢇⢏⢽⢺⣪⡳⡝⣎⣏⢯⢞⡿⣟⣷⣳⢯⡷⣽⢽⢯⣳⣫⠇
            ⠀⠀⢀⢀⢄⢬⢪⡪⡎⣆⡈⠚⠜⠕⠇⠗⠝⢕⢯⢫⣞⣯⣿⣻⡽⣏⢗⣗⠏⠀
            ⠀⠪⡪⡪⣪⢪⢺⢸⢢⢓⢆⢤⢀⠀⠀⠀⠀⠈⢊⢞⡾⣿⡯⣏⢮⠷⠁⠀⠀
            ⠀⠀⠀⠈⠊⠆⡃⠕⢕⢇⢇⢇⢇⢇⢏⢎⢎⢆⢄⠀⢑⣽⣿⢝⠲⠉⠀⠀⠀⠀
            ⠀⠀⠀⠀⠀⡿⠂⠠⠀⡇⢇⠕⢈⣀⠀⠁⠡⠣⡣⡫⣂⣿⠯⢪⠰⠂⠀⠀⠀⠀
            ⠀⠀⠀⠀⡦⡙⡂⢀⢤⢣⠣⡈⣾⡃⠠⠄⠀⡄⢱⣌⣶⢏⢊⠂⠀⠀⠀⠀⠀⠀
            ⠀⠀⠀⠀⢝⡲⣜⡮⡏⢎⢌⢂⠙⠢⠐⢀⢘⢵⣽⣿⡿⠁⠁⠀⠀⠀⠀⠀⠀⠀
            ⠀⠀⠀⠀⠨⣺⡺⡕⡕⡱⡑⡆⡕⡅⡕⡜⡼⢽⡻⠏⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀
            ⠀⠀⠀⠀⣼⣳⣫⣾⣵⣗⡵⡱⡡⢣⢑⢕⢜⢕⡝⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀
            ⠀⠀⠀⣴⣿⣾⣿⣿⣿⡿⡽⡑⢌⠪⡢⡣⣣⡟⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀
            ⠀⠀⠀⡟⡾⣿⢿⢿⢵⣽⣾⣼⣘⢸⢸⣞⡟⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀
            ⠀⠀⠀⠀⠁⠇⠡⠩⡫⢿⣝⡻⡮⣒⢽⠋⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀⠀
            ——————————————————————————————————————
         */

        // Lv10: Feral Toss
        
        // Lv10: Touch of Lunacy
        
        // Lv12: Pouncing Transformation
        
        // Lv12: Shared Tide
        
        // Lv12: Undying Beast
        yield return new TrueFeat(
                ModData.FeatNames.UndyingBeast, 12,
                "You can be injured by non-silver sources but recover with staggering speed.",
                "When you are reduced to 0 Hit Points by non-silver damage and don't immediately die from a death effect or a high dying value, you stabilize immediately afterward. You gain the wounded condition as normal.",
                [])
            .WithAvailableAsArchetypeFeat(Trait.Werecreature)
            .WithPermanentQEffect(qfFeat =>
            {
                qfFeat.AddToDefenseBlock = qfThis =>
                    qfThis.Name!.WithTag("b") + " You automatically stabilize when you're reduced to 0 HP from non-silver non-death effect damage.";
                
                qfFeat.YouAreDealtLethalDamage = async (qfThis, attacker, dStuff, defender) =>
                {
                    if (dStuff.Power?.HasTrait(Trait.Silver) is true
                        || dStuff.Power?.HasTrait(Trait.Death) is true
                        || (defender.GetQEffectValue(QEffectId.Wounded)
                            + (dStuff.Power?.CheckResult is CheckResult.CriticalSuccess or CheckResult.CriticalFailure ? 2 : 1))
                        >= DeathRules.GetMaximumDying(defender))
                        return null;

                    defender.AddQEffect(new QEffect(ExpirationCondition.ExpiresAtEndOfAnyTurn)
                    {
                        Name = "[MORE ARCHETYPES (WERECREATURE): UNDYING BEAST]",
                        YouAcquireQEffect = (qfUndying, qfNew) =>
                        {
                            if (qfNew.Id is QEffectId.Dying)
                            {
                                qfUndying.ExpiresAt = ExpirationCondition.Immediately;
                                qfNew.Value = 0;
                                qfNew.WhenExpires += qfDying =>
                                {
                                    qfDying.Owner.Battle.Log(
                                        $"{qfDying.Owner.Name} automatically recovers from dying due to {{b}}Undying Beast{{/b}}.",
                                        "Undying Beast",
                                        """
                                        {i}You can be injured by non-silver sources but recover with staggering speed.{/i}

                                        When you are reduced to 0 Hit Points by non-silver damage and don't immediately die from a death effect or a high dying value, you stabilize immediately afterward. You gain the wounded condition as normal.
                                        """,
                                        new Traits([Trait.Archetype]));
                                };
                            }

                            return qfNew;
                        }
                    });

                    return null;
                };
            });

        // Lv12: Wings of the Moon
        // Speeds are already buffed to apply as they do in DD, as a modifier to Striding.
        
        // Lv14: Rapid Hybridization
        // Niche. Low power effect.
        
        // Lv14: Scarred Hide
        yield return new TrueFeat(
                ModData.FeatNames.ScarredHide, 14,
                "Your hide is an impenetrable mass of scars, accrued over countless bloody conflicts.",
                "When in your hybrid or animal shape, you gain resistance to non-silver slashing damage equal to half your level.",
                [])
            .WithAvailableAsArchetypeFeat(Trait.Werecreature)
            .WithPermanentQEffect(qfFeat =>
            {
                int resistAmount = qfFeat.Owner.Level / 2;
                
                qfFeat.AddToDefenseBlock = qfThis =>
                    IsInWereShape(qfThis.Owner) ? null : (qfThis.Name!.WithTag("b") + $" While in any werecreature shape, you gain {(resistAmount).WithColor("Blue")} resistance to non-silver slashing damage.");

                qfFeat.StateCheck = qfThis =>
                {
                    if (!IsInWereShape(qfThis.Owner))
                        return;
                    qfThis.Owner.WeaknessAndResistance.AddSpecialResistance(
                        "slashing",
                        (action, kind) =>
                            kind == DamageKind.Slashing
                            && action?.HasTrait(Trait.Silver) is false or null,
                        resistAmount,
                        "silver");
                };
            });

        // Lv16: Force of Nature
    }
    
    /// <summary>This action doesn't perform any function except to be a display for feats and the submenu possibility.</summary>
    public static CombatAction ChangeShapeMenuAction(Creature owner, WereShape? wereShape = null, string? benefits = null)
    {
        return new CombatAction(
                owner,
                wereShape?.ActionIcon ?? IllustrationName.Action,
                "Change Shape",
                [Trait.Basic, Trait.Concentrate, Trait.Polymorph, Trait.Primal],
                "You transform into your hybrid or animal shape. Your equipment transforms with you and continues to provide bonuses, but your animal shape cannot use weapons, shields, or other held items, and cannot use manipulate actions.\n\n"+(benefits ?? UNSPECIFIC_BENEFITS)+"\n\nYou can Dismiss the effect to return to your humanoid shape, and you resume your humanoid shape automatically if you're reduced to 0 Hit Points.",
                Target.Self())
            .WithActionCost(1);
    }

    public static CombatAction HumanShape(Creature owner, WereShape wereShape)
    {
        return new CombatAction(
                owner,
                owner.Illustration,
                "Dismiss Shape",
                [ModData.ModTrait, Trait.Basic, Trait.Concentrate],
                $"You Dismiss your {wereShape} shape to return to your humanoid form.",
                Target.Self()
                    .WithAdditionalRestriction(self =>
                        self.HasEffect(ModData.QEffectIds.WereShape)
                            ? null
                            : "Not in a werecreature shape"))
            .WithActionCost(1)
            //.WithActionId(ModData.ActionIds.WereShape)
            .WithSoundEffect(ModData.SfxNames.HumanShape(owner))
            .WithEffectOnSelf(async self =>
            {
                self.RemoveAllQEffects(qf => qf.Id == ModData.QEffectIds.WereShape);
            });
    }
    
    public static CombatAction AnimalShape(Creature owner, WereShape wereShape)
    {
        string benefits = wereShape.DescribeBenefits(owner, true);
        return new CombatAction(
                owner,
                wereShape.AnimalIcon ?? wereShape.HybridIcon ?? wereShape.ActionIcon,
                "Animal Shape",
                [ModData.ModTrait, Trait.Basic, Trait.Concentrate, Trait.Polymorph, Trait.Primal],
                $$"""
                  You transform into your {{wereShape}} {{"animal".WithColor("Blue")}} shape. Your equipment transforms with you and continues to provide bonuses. Your shape ends early if you're reduced to 0 Hit Points.

                  {{benefits}}

                  {b}Animal Shape{/b} You cannot use weapons, shields, or other held items; and cannot use manipulate actions.
                  """,
                Target.Self()
                    .WithAdditionalRestriction(self =>
                    {
                        if (self.FindQEffect(ModData.QEffectIds.WereShape)
                            is { Key: WERECREATURE_SHAPE_ANIMAL })
                            return "Already in animal shape";
                        return null;
                    }))
            .WithActionCost(1)
            .WithActionId(ModData.ActionIds.WereShape)
            .WithSoundEffect(ModData.SfxNames.ANIMAL_SHAPE)
            .WithEffectOnSelf(async (action, self) =>
            {
                if (!await self.Space.GrowTo(wereShape.AnimalShapeSize))
                {
                    action.RevertRequested = true;
                    self.Overhead("nowhere to grow", Color.Red,
                        $"{owner.ToColoredBoldedName()} cannot enter this animal shape because there is no space to fit the creature's new form.");
                    return;
                }
                
                self.RemoveAllQEffects(qf => qf.Id == ModData.QEffectIds.WereShape);
                self.AddQEffect(AnimalShapeEffect(self, wereShape, benefits));
            });
    }
    
    public static CombatAction HybridShape(Creature owner, WereShape wereShape)
    {
        string benefits = wereShape.DescribeBenefits(owner);
        return new CombatAction(
                owner,
                CreateHybridIcon(owner, wereShape),
                "Hybrid Shape",
                [ModData.ModTrait, Trait.Basic, Trait.Concentrate, Trait.Polymorph, Trait.Primal],
                $"""
                 You transform into your {wereShape} {"hybrid".WithColor("Blue")} shape. Your equipment transforms with you and continues to provide bonuses. Your shape ends early if you're reduced to 0 Hit Points.

                 {benefits}
                 """,
                Target.Self()
                    .WithAdditionalRestriction(self =>
                    {
                        if (self.FindQEffect(ModData.QEffectIds.WereShape)
                            is { Key: WERECREATURE_SHAPE_HYBRID })
                            return "Already in hybrid shape";
                        return null;
                    }))
            .WithActionCost(1)
            .WithActionId(ModData.ActionIds.WereShape)
            .WithSoundEffect(ModData.SfxNames.HYBRID_SHAPE)
            .WithEffectOnSelf(async self =>
            {
                self.RemoveAllQEffects(qf => qf.Id == ModData.QEffectIds.WereShape);
                self.AddQEffect(HybridShapeEffect(self, wereShape, benefits));
            });
    }
    
    public static QEffect WereShapeEffect(Creature owner, string name, string key, WereShape wereShape, Illustration portrait, string? benefits)
    {
        Item attack1 = wereShape.AttackOne.Invoke();
        Item? attack2 = wereShape.AttackTwo?.Invoke();
        
        QEffect shapeQf = new QEffect(
            name,
            $"You are in your {wereShape} {key switch { WERECREATURE_SHAPE_ANIMAL => "animal", WERECREATURE_SHAPE_HYBRID => "hybrid", _ => "???"}} shape. This effect ends early if you're reduced to 0 Hit Points.{benefits?.AddIfNotNull("\n\n", null)}",
            ExpirationCondition.Never,
            owner,
            wereShape.ActionIcon)
        {
            Id = ModData.QEffectIds.WereShape,
            DoNotShowUpOverhead = true,
            Traits = [Trait.Polymorph, Trait.Primal, Trait.SizeChangingEffect],
            Tag = wereShape,
            Key = key,
            StateCheck = qfThis =>
            {
                if (qfThis.Owner.HP == 0)
                    qfThis.ExpiresAt = ExpirationCondition.Immediately;

                qfThis.Owner.ReplacementIllustration = portrait;
                                    
                qfThis.Owner.AddQEffect(new QEffect(ExpirationCondition.Ephemeral)
                {
                    AdditionalUnarmedStrike = attack1,
                    Supereffect = qfThis,
                });
            },
            SetBaseSpeedTo = wereShape.Speed,
            WhenExpires = qfThis =>
            {
                SizeChangeRules.SizeChangingEffectExpires(qfThis);
            },
        };
        
        if (attack2 != null)
            shapeQf.StateCheck += qfThis =>
                qfThis.Owner.AddQEffect(new QEffect()
                {
                    ExpiresAt = ExpirationCondition.Ephemeral,
                    AdditionalUnarmedStrike = attack2,
                    Supereffect = qfThis,
                });

        if (wereShape.CanFly)
            shapeQf.StateCheck += qfThis =>
                qfThis.Owner.AddQEffect(QEffect.Flying().WithExpirationEphemeral());
        if (wereShape.CanSwim)
            shapeQf.StateCheck += qfThis =>
                qfThis.Owner.AddQEffect(QEffect.Swimming().WithExpirationEphemeral());
        
        wereShape.AdjustShape?.Invoke(shapeQf);
        WereShapeTag.GetTag(owner)?.AdjustShape?.Invoke(shapeQf);
        
        return shapeQf;
    }
    
    public static QEffect AnimalShapeEffect(Creature owner, WereShape wereShape, string? benefits)
    {
        QEffect animalShape = WereShapeEffect(
            owner,
            "Animal Shape",
            WERECREATURE_SHAPE_ANIMAL,
            wereShape,
            wereShape.AnimalIcon ?? wereShape.HybridIcon ?? wereShape.ActionIcon,
            benefits);

        animalShape.Description += "\n\nYou cannot use weapons, shields, or other held items; and cannot use manipulate actions.";

        if (owner.HasFeat(ModData.FeatNames.AnimalFleetness))
            animalShape.SetBaseSpeedTo += 2;
        
        animalShape.PreventTakingAction += action =>
        {
            if (action.Item is { } item)
                if (item.HasTrait(Trait.Weapon) && !item.HasTrait(Trait.Unarmed))
                    return "Animal shape can't use weapons";
                else if (item.HasTrait(Trait.Shield))
                    return "Animal shape can't use shields";
                else if (action.Owner.HeldItems.Contains(item))
                    return "Animal shape can't use held items";
            if (action.HasTrait(Trait.Manipulate))
                return "Animal shape can't take manipulates";
            return null;
        };
        
        List<Item> previouslyHeldItems = [];
        animalShape.WhenYouAcquireThis += qfThis =>
        {
            foreach (Item heldItem in owner.HeldItems.ToList())
            {
                if (heldItem.Grapplee != null)
                    continue;
                
                Item droppedItem = owner.ExitAndRemoveHeldItem(heldItem);
                previouslyHeldItems.Add(droppedItem);
                owner.CarriedItems.Add(droppedItem);
            }
        };
        animalShape.WhenExpires += qfThis =>
        {
            RestorePreviouslyHeldItems();
        };
        animalShape.EndOfCombat = async (_, _) =>
        {
            RestorePreviouslyHeldItems();
        };
        
        return animalShape;
        
        void RestorePreviouslyHeldItems()
        {
            foreach (Item item in owner.HeldItems.ToList())
                owner.DropItem(item);
            foreach (Item item in previouslyHeldItems)
            {
                if (owner.CarriedItems.Contains(item))
                {
                    owner.CarriedItems.Remove(item);
                    owner.AddHeldItem(item);
                }
            }
        }
    }
    
    public static QEffect HybridShapeEffect(Creature owner, WereShape wereShape, string? benefits)
    {
        return WereShapeEffect(
            owner,
            "Hybrid Shape",
            WERECREATURE_SHAPE_HYBRID,
            wereShape,
            CreateHybridIcon(owner, wereShape),
            benefits);
    }

    public static Illustration QuickCustomToken(Illustration baseIcon)
    {
        return new SuperimposedIllustration(
            new SuperimposedIllustration(
                IllustrationName.TooltipCircleMark,
                IllustrationName.GoldTokenBorder256),
            baseIcon);
    }

    public static Illustration CreateHybridIcon(Creature self, WereShape wereShape)
    {
        if (wereShape.HybridIcon is not null)
            return wereShape.HybridIcon;

        return CreateTwoFaceHybridToken(self, wereShape) ?? CreateCornerHybridToken(self, wereShape);
    }

    public static Illustration? CreateTwoFaceHybridToken(Creature self, WereShape wereShape)
    {
        if (wereShape.AnimalIcon is null)
            return null;
        
        TwoFaceIllustration hybrid = new TwoFaceIllustration(self.Illustration, wereShape.AnimalIcon, self.Illustration);

        return hybrid;
    }

    public static Illustration CreateCornerHybridToken(Creature self, WereShape wereShape)
    {
        return new CornerIllustration(
            wereShape.AnimalIcon ?? wereShape.ActionIcon,
            self.Illustration,
            Direction.Northeast);
    }

    public static TrueFeat WithWereShapePrerequisite(this TrueFeat feat, string shapeId)
    {
        shapeId = shapeId.ToLower().Capitalize();
        return (feat.WithPrerequisite(
                values => WereShapeTag.GetTag(values)?.WereShape.Id == shapeId,
                $"You must be a {shapeId} werecreature.")
            as TrueFeat)!;
    }

    public static bool IsInWereShape(
        Creature self,
        bool allowAnimalShape = true,
        bool allowHybridShape = true,
        string? specificId = null)
    {
        return self.QEffects.Any(qf =>
            qf.Id == ModData.QEffectIds.WereShape
            && ((allowAnimalShape
                 && qf.Key is WERECREATURE_SHAPE_ANIMAL)
                || (allowHybridShape
                && qf.Key is WERECREATURE_SHAPE_HYBRID))
            && (specificId is null
                || (qf.Tag as WereShape)?.Id == specificId));
    }

    public static QEffect? GetWereShapeEffect(Creature self, bool allowAnimalShape = true, bool allowHybridShape = true, string? specificId = null)
    {
        return self.QEffects.FirstOrDefault(qf =>
            qf.Id == ModData.QEffectIds.WereShape
            && ((allowAnimalShape
                 && qf.Key is WERECREATURE_SHAPE_ANIMAL)
                || (allowHybridShape
                    && qf.Key is WERECREATURE_SHAPE_HYBRID))
            && (specificId is null
                || (qf.Tag as WereShape)?.Id == specificId));
    }

    public static List<Item>? GetWereShapeUnarmeds(Creature self, string? requiredShapeId = null)
    {
        requiredShapeId = requiredShapeId?.ToLower().Capitalize();
        List<Item> unarmeds = self.QEffects
            .Where(qf =>
                qf.AdditionalUnarmedStrike is not null
                && qf.Supereffect?.Id == ModData.QEffectIds.WereShape
                && (requiredShapeId is null
                    || (qf.Supereffect.Tag as WereShape)?.Id == requiredShapeId))
            .Select(qf =>
                qf.AdditionalUnarmedStrike!)
            .ToList();

        if (unarmeds.Count == 0)
            return null;

        return unarmeds;
    }

    public static Item? GetWereShapeUnarmed(Creature self, string unarmedName, string? requiredShapeId = null)
    {
        unarmedName = unarmedName.ToLower();
        return GetWereShapeUnarmeds(self, requiredShapeId)
            ?.FirstOrDefault(item =>
                item.Name.ToLower() == unarmedName);
    }

    public class WereShapeTag(WereShape wereShape)
    {
        public WereShape WereShape { get; } = wereShape;
        
        public Action<QEffect>? AdjustShape { get; set; }

        public static WereShapeTag? GetTag(Creature owner) =>
            owner.PersistentCharacterSheet?.Calculated.GetTag<WereShapeTag>(TAG_WERECREATURE);

        public static WereShapeTag? GetTag(CalculatedCharacterSheetValues values) =>
            values.GetTag<WereShapeTag>(TAG_WERECREATURE);
    }

    public class WereShape
    {
        public string Id
        {
            get;
            // ReSharper disable once PropertyCanBeMadeInitOnly.Global
            set => field = value.ToLower().Capitalize();
        }

        public string Name { get; set; }
        public FeatName FeatName { get; set; }
        
        public Illustration ActionIcon { get; set; }
        public Illustration? HybridIcon { get; set; }
        public Illustration? AnimalIcon { get; set; }

        public int Speed { get; set; }
        public bool CanSwim { get; set; }
        public bool CanFly { get; set; }
        public Func<Item> AttackOne { get; set; }
        public Func<Item>? AttackTwo { get; set; }
        public string? SpecialEntry { get; set; }
        public Size AnimalShapeSize { get; set; } = Size.Medium;
        public Action<QEffect>? AdjustShape { get; set; }

        public WereShape(
            string id,
            Illustration actionIcon,
            Illustration? hybridIcon,
            Illustration? animalIcon,
            int speed,
            Func<Item> firstAttack,
            Func<Item>? secondAttack = null,
            Action<QEffect>? adjustShape = null)
        {
            this.Id = id.Capitalize();
            this.Name = this.Id;
            this.FeatName = IdToFeatName(this.Id, this.Name);
            this.ActionIcon = actionIcon;
            this.HybridIcon = hybridIcon;
            this.AnimalIcon = animalIcon;
            this.Speed = speed;
            this.AttackOne = firstAttack;
            this.AttackTwo = secondAttack;
            this.AdjustShape = adjustShape;
        }

        public WereShape WithSwimming()
        {
            this.CanSwim = true;
            return this;
        }

        public WereShape WithFlying()
        {
            this.CanFly = true;
            return this;
        }

        public WereShape WithSpecialEntry(string? specialEntry = null)
        {
            this.SpecialEntry = specialEntry?.TrimEnd('.').AddIfNotNull(null, ".");
            return this;
        }

        public WereShape WithAnimalShapeSize(Size size)
        {
            this.AnimalShapeSize = size;
            return this;
        }

        public Feat ToFeat()
        {
            return WereShapes.FirstOrDefault(feat =>
                feat.FeatName.ToStringOrTechnical().Contains(this.Id))
                   ?? new Feat(
                           this.FeatName, 
                           null, 
                           $"You are a {this.Name.ToLower()}. While in your {this.AnimalIcon?.IllustrationAsIconString}animal or {this.HybridIcon?.IllustrationAsIconString}hybrid shape, you gain the following benefits:\n\n{this.DescribeBenefits()}", 
                           [],
                           null)
                       .WithIllustration(this.ActionIcon)
                       .WithTag(this)
                       .WithOnSheet(values =>
                       {
                           values.Tags.TryAdd(TAG_WERECREATURE, new WereShapeTag(this));
                           values.AddSelectionOption(new LimitedTextSelectionOption(
                                   "WerecreaturePrecombatShape",
                                   "Choose a default shape",
                                   SelectionOption.PRECOMBAT_PREPARATIONS_LEVEL,
                                   [
                                       .. ((string[]) [
                                           PRECOMBAT_SHAPE_NO_SHAPE,
                                           PRECOMBAT_SHAPE_ANIMAL_SHAPE,
                                           PRECOMBAT_SHAPE_HYBRID_SHAPE
                                       ])
                                       .Select(shapeValue =>
                                       {
                                           string humanizedShape = shapeValue.Replace("_", " ").Replace("PRECOMBAT_", "").ToLower();
                                           return new FeatlikeChoice(
                                               $"WerecreaturePrecombatShape:{shapeValue}",
                                               humanizedShape.Capitalize())
                                           {
                                               Illustration = shapeValue is PRECOMBAT_SHAPE_NO_SHAPE ? IllustrationName.SepiaFeat : shapeValue is PRECOMBAT_SHAPE_ANIMAL_SHAPE ? this.AnimalIcon : this.HybridIcon,
                                               TextCreator = () =>
                                                   $"You will begin combat in {(shapeValue switch { PRECOMBAT_SHAPE_ANIMAL_SHAPE => this.AnimalIcon, PRECOMBAT_SHAPE_HYBRID_SHAPE => this.HybridIcon, _ => null })?.IllustrationAsIconString}{humanizedShape.Replace("no", "no werecreature")}.",
                                               //Apply = values2 => values2.Tags.TryAdd(PRECOMBAT_SHAPE_KEY, shapeValue),
                                               Apply = values2 => values2.OnCreature += (values3, self) =>
                                               {
                                                   CombatAction? enterShape = shapeValue switch
                                                   {
                                                       PRECOMBAT_SHAPE_ANIMAL_SHAPE => AnimalShape(self, this),
                                                       PRECOMBAT_SHAPE_HYBRID_SHAPE => HybridShape(self, this),
                                                       _ => null
                                                   };

                                                   if (enterShape != null)
                                                       self.AddQEffect(new QEffect()
                                                       {
                                                           Name = "[MORE ARCHETYPES (WERECREATURE): START OF COMBAT SHAPE]",
                                                           StartOfCombat = async qfThis =>
                                                           {
                                                               //await self.Battle.GameLoop.FullCast(enterShape);
                                                               await enterShape.EffectOnChosenTargets!(enterShape, qfThis.Owner, enterShape.ChosenTargets);
                                                               qfThis.ExpiresAt = ExpirationCondition.Immediately;
                                                               await self.Battle.GameLoop.StateCheck();

                                                           }
                                                       });
                                               },
                                           };
                                       })
                                   ])
                               .WithIsOptional());
                       })
                       // Extra prevention against multiple werecreature types, and the errors that could induce.
                       /*.WithEquivalent(values =>
                           values.AllFeatNames.Any(ftName => ftName.ToStringOrTechnical().Contains("WerecreatureType")))*/
                       .WithPermanentQEffect(
                           $"You can Change Shape {{icon:Action}} into or out of your {this} hybrid or animal shape.",
                           qfFeat =>
                            {
                                qfFeat.Name = $"Werecreature ({this.Name})";
                                qfFeat.ProvideMainAction = qfThis =>
                                {
                                    PossibilitySection shapeSection = new PossibilitySection("Change Shape")
                                    {
                                        PossibilitySectionId = ModData.PossibilitySectionIds.WereShape,
                                        Possibilities = [
                                            new ActionPossibility(HybridShape(qfThis.Owner, this)),
                                            new ActionPossibility(AnimalShape(qfThis.Owner, this)),
                                            new ActionPossibility(HumanShape(qfThis.Owner, this)),
                                        ],
                                    };
                                    
                                    SubmenuPossibility wereShapeOptions = new SubmenuPossibility(
                                        this.ActionIcon,
                                        "Change Shape (werecreature)")
                                    {
                                        SpellIfAny = ChangeShapeMenuAction(qfThis.Owner, this, this.DescribeBenefits(qfFeat.Owner)),
                                        SubmenuId = ModData.SubmenuIds.WereShape,
                                        Subsections = [ shapeSection ],
                                    };
                                    
                                    return wereShapeOptions;
                                };
                            });
        }

        public string DescribeBenefits(Creature? owner = null, bool isAnimalShape = false)
        {
            bool hasAnimalFleetness =
                owner?.HasFeat(ModData.FeatNames.AnimalFleetness) is true
                && isAnimalShape;
            bool hasFeralSenses = owner?.HasFeat(ModData.FeatNames.FeralSenses) is true;
            Item attack1 = this.AttackOne.Invoke();
            Item? attack2 = this.AttackTwo?.Invoke();
            string shapeBenefits =
                $"{{b}}Speed{{/b}} {$"{(this.Speed + (hasAnimalFleetness ? 2 : 0)) * 5} feet".WithColor(hasAnimalFleetness ? "Blue": null)}{(this.CanFly ? ", flying" : this.CanSwim ? ", swimming" : null)}."
                + $"\n{{b}}Unarmed attacks{{/b}} You gain {(attack2 != null ? "two" : "one")} attack{(attack2 != null ? "s" : null)}:"
                + DescribeAttack(attack1)
                + (attack2 != null ? DescribeAttack(attack2) : null)
                + this.SpecialEntry?.AddIfNotNull("\n{b}Special{/b} ", null)
                + (hasFeralSenses
                    ? "\n{b}Feral Senses{/b} You have low-light vision and imprecise scent (30 feet)."
                    : null);
            
            return shapeBenefits;
            
            string DescribeAttack(Item attack)
            {
                string icon = attack.Illustration.IllustrationAsIconString;
                string attackName = attack.Name.ToLower();
                string attackDamage = attack.WeaponProperties!.Damage;
                string attackKind = attack.WeaponProperties!.DamageKind.HumanizeLowerCase2();
                var processedTraits = attack.Traits.ToList();
                processedTraits.Remove(Trait.Polymorph);
                processedTraits.Remove(Trait.Weapon);
                processedTraits.Remove(Trait.Melee);
                string attackTraits = string.Join(", ", processedTraits).ToLower();
                //attackTraits = attackTraits.Remove(attackTraits.Length - 1); // Remove trailing comma
                return $"\n{icon} {attackName}: {attackDamage} {attackKind}, {attackTraits}.";
            }
        }

        public override string ToString()
        {
            return this.ActionIcon.IllustrationAsIconString + this.Name.WithColor("Blue");
        }

        public static FeatName IdToFeatName(string id, string name)
        {
            return ModManager.SafelyRegisterEnumMember<FeatName>(
                $"Werecreature.{id}",
                [name]);
        }
    }
}