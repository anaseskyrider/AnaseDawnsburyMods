using System.Reflection;
using Dawnsbury.Auxiliary;
using Dawnsbury.Core;
using Dawnsbury.Core.CharacterBuilder;
using Dawnsbury.Core.CharacterBuilder.Library;
using Dawnsbury.Core.Creatures;
using Dawnsbury.Core.Mechanics;
using Dawnsbury.Core.Mechanics.Enumerations;
using Dawnsbury.Core.Mechanics.Rules;
using Dawnsbury.Core.Mechanics.Treasure;
using Dawnsbury.Display;
using Dawnsbury.Display.Illustrations;
using Dawnsbury.IO;
using Dawnsbury.Modding;

namespace Dawnsbury.Mods.MoreShields;

public static class ShieldModifications
{
    public static readonly List<ItemName> AllShieldPlates = [
        ModData.ItemNames.SturdyShieldPlatingMinor,
        ModData.ItemNames.SturdyShieldPlatingLesser,
        ModData.ItemNames.SturdyShieldPlatingModerate,
        ModData.ItemNames.SturdyShieldPlatingGreater,
        ModData.ItemNames.SturdyShieldPlatingMajor,
        ModData.ItemNames.SturdyShieldPlatingSupreme,
    ];
    
    public static void LoadModifications()
    {
        #region Shield Plating
        
        // Bonus amounts are equivalent to the amount it takes to
        // raise a steel shield's hardness and HP to an equivalent
        // level sturdy shield.
        (ModData.ItemNames.SturdyShieldPlatingMinor, var minorFactory) = RegisterNewShieldPlating(
            "SturdyShieldPlatingMinor",
            "minor",
            4, 75, 3, 22, 1,
            null);
        (ModData.ItemNames.SturdyShieldPlatingLesser, var lesserFactory) = RegisterNewShieldPlating(
            "SturdyShieldPlatingLesser",
            "lesser",
            7, 300, 5, 30, 2,
            ModData.ItemNames.SturdyShieldPlatingMinor); // If OP: +4 or +3
        (ModData.ItemNames.SturdyShieldPlatingModerate, var moderateFactory) = RegisterNewShieldPlating(
            "SturdyShieldPlatingModerate",
            "moderate",
            10, 900, 8, 42, 3,
            ModData.ItemNames.SturdyShieldPlatingLesser); // If OP: +6 or +5
        (ModData.ItemNames.SturdyShieldPlatingGreater, var greaterFactory) = RegisterNewShieldPlating(
            "SturdyShieldPlatingGreater",
            "greater",
            13, 2500, 10, 50, 4,
            ModData.ItemNames.SturdyShieldPlatingModerate); // If OP: +7 or +6
        (ModData.ItemNames.SturdyShieldPlatingMajor, var majorFactory) = RegisterNewShieldPlating(
            "SturdyShieldPlatingMajor",
            "major",
            16, 8000, 12, 58, 5,
            ModData.ItemNames.SturdyShieldPlatingGreater); // If OP: +8 or +7
        (ModData.ItemNames.SturdyShieldPlatingSupreme, var supremeFactory) = RegisterNewShieldPlating(
            "SturdyShieldPlatingSupreme",
            "supreme",
            19, 32000, 15, 70, 6,
            ModData.ItemNames.SturdyShieldPlatingMajor); // If OP: +10 or +9
        
        Func<ItemName, Item>[] factories = [minorFactory, lesserFactory, moderateFactory, greaterFactory, majorFactory, supremeFactory];

        // Replace plates from other mods
        // (just benefits local instances of MoreShields mod, not workshop installs due to optional-depts)
        var itemFactories = typeof(ModManager)
                .GetProperty("ModdedItemFactories", BindingFlags.NonPublic | BindingFlags.Static)
                ?.GetMethod
                ?.Invoke(null, null)
            as Dictionary<ItemName, Func<ItemName, Item>>;
        if (itemFactories is not null)
        {
            foreach (ItemName plate in AllShieldPlates)
            {
                if (!itemFactories.TryGetValue(plate, out var factory))
                    continue;
                
                itemFactories[plate] = factories[AllShieldPlates.IndexOf(plate)];
            }
        }

        #endregion

        #region Shield Augmentations

        ModData.ItemNames.ShieldAugmentationBackswing = RegisterNewShieldAugmentation(
            "ShieldAugmentationBackswing",
            ModData.RuneKinds.ShieldAugmentationOneTraitOnly,
            IllustrationName.Fauchard,
            Trait.Backswing);
        ModData.ItemNames.ShieldAugmentationForceful = RegisterNewShieldAugmentation(
            "ShieldAugmentationForceful",
            ModData.RuneKinds.ShieldAugmentationOneTraitOnly,
            IllustrationName.Greatclub,
            Trait.Forceful);
        ModData.ItemNames.ShieldAugmentationDisarm = RegisterNewShieldAugmentation(
            "ShieldAugmentationDisarm",
            ModData.RuneKinds.ShieldAugmentationDisarm,
            IllustrationName.Disarm,
            Trait.Disarm);
        ModData.ItemNames.ShieldAugmentationShove = RegisterNewShieldAugmentation(
            "ShieldAugmentationShove",
            ModData.RuneKinds.ShieldAugmentationShove,
            IllustrationName.Shove,
            Trait.Shove);
        ModData.ItemNames.ShieldAugmentationTrip = RegisterNewShieldAugmentation(
            "ShieldAugmentationTrip",
            ModData.RuneKinds.ShieldAugmentationTrip,
            IllustrationName.Trip,
            Trait.Trip);
        ModData.ItemNames.ShieldAugmentationVersatileP = RegisterNewShieldAugmentation(
            "ShieldAugmentationVersatileP",
            ModData.RuneKinds.ShieldAugmentationVersatileP,
            IllustrationName.Ranseur,
            Trait.VersatileP);
        ModData.ItemNames.ShieldAugmentationVersatileS = RegisterNewShieldAugmentation(
            "ShieldAugmentationVersatileS",
            ModData.RuneKinds.ShieldAugmentationVersatileS,
            IllustrationName.Shuriken,
            Trait.VersatileS);
        
        // Old Augmentations, kept for backwards compatibility
        ModData.ItemNames.ShieldAugmentationManeuverable = RegisterNewShieldAugmentation(
            "ShieldAugmentationManeuverable",
            ModData.RuneKinds.ShieldAugmentationOneTraitOnly,
            null, Trait.None);
        ModData.ItemNames.ShieldAugmentationVersatile = RegisterNewShieldAugmentation(
            "ShieldAugmentationVersatile",
            ModData.RuneKinds.ShieldAugmentationOneTraitOnly,
            null, Trait.None);
        
        // Replace old augmentations
        if (PlayerProfile.Instance.IsBooleanOptionEnabled(
                ModData.BooleanOptions.PerformAugmentationCheck))
        {
            ModManager.RegisterActionOnEachCreature(cr =>
            {
                if (cr.PersistentCharacterSheet is null)
                    return;
                ItemName? foundAugmentation = IllegalAugmentationExists(cr.HeldItems);
                if (foundAugmentation is not null)
                    cr.AddQEffect(new QEffect()
                    {
                        StartOfCombatBeforeOpeningCutscene = async qfThis =>
                        {
                            await qfThis.Owner.AskForChoiceAmongButtons(
                                ModData.Illustrations.Skyrider,
                                $$"""
                                {b}More Shields – obsolete shield augmentation found{/b}
                                One of your shields contains an obsolete shield augmentation: {b}{{foundAugmentation.Value.ToStringOrTechnical().Replace("ShieldAugmentation","").ToLower()}}{/b}. Shield augmentations now allow combinations of traits, instead of using presets.
                                
                                Please return to the shop to {b}{Green}receive a full refund{/Green}{/b}, as this augmentation has limited functionality. You can disable this check in {b}Settings / Mod Settings{/b} to (slightly) improve performance.
                                """,
                                "I understand");
                        }
                    });
            });
        }
        
        ItemName? IllegalAugmentationExists(IEnumerable<Item> items)
        {
            return items
                .SelectMany(held => held.Runes)
                .FirstOrDefault(rune =>
                    rune.ItemName == ModData.ItemNames.ShieldAugmentationManeuverable
                    || rune.ItemName == ModData.ItemNames.ShieldAugmentationVersatile)
                ?.ItemName;
        }

        #endregion
    }
    
    public static (ItemName, Func<ItemName,Item>) RegisterNewShieldPlating(string technicalName, string tier, int level, int price, int bonusHardness, int bonusHP, int fundamentalLevel, ItemName? upgradesFrom, params Trait[] traits)
    {
        Func<ItemName, Item> factory = iName => new Item(
                iName,
                ModData.Illustrations.ShieldPlating,
                "shield plating (" + tier + ")",
                level, price,
                [Trait.Runestone, ..traits])
            .WithRuneProperties(new RuneProperties(
                    tier + " plated",
                    ModData.RuneKinds.ShieldPlating,
                    "Magically enchanted plating makes the shield much sturdier.",
                    $"The enchanted shield's hardness increases by {bonusHardness} {{i}}(up to {bonusHardness + 6}){{/i}}, and its HP increases by {bonusHP} {{i}}(up to {bonusHP + 12}){{/i}}. For example, a {tier} plated steel shield has a hardness of {5 + bonusHardness} and {10 + bonusHardness} HP instead of 5 and 10.",
                    item1 =>
                    {
                        // Bonus hardness.
                        // Final amount cannot exceed whatever its base value is (specific shields),
                        // or up to what a Fortress Shield with this bonus can achieve.
                        item1.Hardness = Math.Min(
                            item1.Hardness + bonusHardness,
                            Math.Max(item1.Hardness, 6 + bonusHardness));
                        
                        // Bonus max HP.
                        // Amount is based on how many points it takes to raise a Steel Shield
                        // up to an equivalent Sturdy Shield value. The cap is what a Fortress
                        // Shield with this plating would equal (12 + the bonus), if its base
                        // maxHP wasn't already higher (due to being a specific shield).
                        CommonShieldRules.ShieldProperties? shieldProps = item1.GetShieldProperties();
                        if (shieldProps is not null)
                        {
                            const int hpCeiling = 12; // Fortress Shield
                            int newMaxHP = Math.Min(
                                shieldProps.MaxHP + bonusHP,
                                Math.Max(hpCeiling + bonusHP, shieldProps.MaxHP));
                            shieldProps.MaxHP = newMaxHP;
                            // This is safe because of set;gets that clamp this value,
                            // and so this can prevent rune duplication and removal from
                            // resetting its HP.
                            shieldProps.HP += bonusHP;
                        }
                    },
                    fundamentalLevel)
                .WithCanBeAppliedTo((_, shield) =>
                {
                    if (shield.Name.Contains("sturdy shield"))
                        return "Shield plating cannot be applied to sturdy shields";
                    if (!shield.HasTrait(Trait.Shield))
                        return "Shield plating can only be applied to shields.";
                    if (shield.Hardness >= 5 + bonusHardness
                        && (shield.GetShieldProperties()?.MaxHP ?? CommonShieldRules.GetShieldMaxHP(shield)) >= 12 + bonusHP)
                        return "This item has higher hardness and HP.";
                    return null;
                })
                .WithUpgradesFrom(upgradesFrom))
            .WithItemGreaterGroup(ModData.ItemGreaterGroups.ShieldModifications)
            .WithItemGroup(ModData.Illustrations.ShieldPlating.IllustrationAsIconString + "Plating");
        return (ModManager.RegisterNewItemIntoTheShop(technicalName, factory), factory);
    }
    
    public static Item CreatePlatedShield(ItemName item, ItemName plate)
    {
        ItemModification modificationRune = ItemModification.Create("rune_" + plate.ToStringOrTechnical());
        return Items.CreateNew(item)
            .WithItemGroup($"Plated ({plate.ToStringOrTechnical().Replace("SturdyShieldPlating", "").Replace("2", "").ToLower()}) shields")
            .WithModification(modificationRune);
    }

    /// <summary>
    /// Registers a shield augmentation.
    /// </summary>
    /// <param name="technicalName">The technical name for the <see cref="ItemName"/>.</param>
    /// <param name="augmentationKind">Augmentations need different kinds to allow more than 1 to apply. This is that kind.</param>
    /// <param name="bonusIcon">A bonus illustration to add to differentiate the augmentation.</param>
    /// <param name="bonusTrait"></param>
    /// <exception cref="ArgumentException">The addedTraits array is empty.</exception>
    public static ItemName RegisterNewShieldAugmentation(string technicalName, RuneKind augmentationKind, Illustration? bonusIcon, Trait bonusTrait)
    {
        string humanizedTrait = technicalName.Contains("Maneuverable")
            ? "maneuverable"
            : technicalName.EndsWith("Versatile")
                ? "versatile"
                : bonusTrait.HumanizeLowerCase2();

        string baseRulesText = $"The shield this is attached to gains the {humanizedTrait} trait, and {{Red}}its damage die is reduced{{/Red}} from a d6 to a d4.";

        string bonusRulesText =
            bonusTrait is Trait.Backswing or Trait.Forceful
                ? $"{{b}}{humanizedTrait.Capitalize()}{{/b}} This augmentation {{Red}}prevents additional augmentations{{/Red}} due to this trait's power."
                : "You can have up to {Green}two augmentations{/Green} attached to a shield.";
        if (humanizedTrait.Contains("versatile"))
            bonusRulesText +=
                "\n\n{b}Versatile{/b} If this is the only augmentation present, the shield's damage die is not reduced.";
        return ModManager.RegisterNewItemIntoTheShop(
            technicalName,
            iName =>
            {
                Action<Creature, Item> whenWielded = (cr, item1) =>
                {
                    // If you have a d6 weapon, reduce it to a d4 with an augmentation,
                    // and increase it to a d6 with a feature, then you can have agile
                    // shield grip.

                    // Agile Shield Grip doesn't modify the item, it sets a flag that
                    // Strike construction reads, so the item will read as a d6 in its
                    // properties while Striking with d4 agile.
                    if (item1.WeaponProperties!.DamageDieSize < 6
                        /*&& item1.ActiveRunes.Count(rune =>
                            rune.HasTrait(ModData.Traits.AugmentedShield)
                            && rune.RuneProperties!.RuneKind.ToStringOrTechnical().Contains("Versatile"))
                        > 1*/)
                        cr.AddQEffect(new QEffect()
                        {
                            Key = "ShieldAugmentationAgileShieldGripRemover",
                            ImmuneToCondition = QEffectId.AgileShieldGrip,
                            PreventTakingAction = action =>
                                action.Name.ToLower().Contains("agile grip")
                                    ? "Your shield already does 1d4 damage"
                                    : null,
                        });

                    /*if (cr.HasEffect(QEffectId.AgileShieldGrip)
                        && item1.WeaponProperties!.DamageDieSize < 6)
                        cr.AddQEffect(new QEffect(ExpirationCondition.Ephemeral)
                        {
                            Key = "ShieldAugmentationAgileShieldGripRemover",
                            AdjustStrikeAction = (qfThis, action) =>
                            {
                                // Don't adjust shields
                                if (action.Item?.Traits.Contains(Trait.Shield) != true
                                    || action.Item.WeaponProperties?.DamageDieSize > 4)
                                    return;

                                // Remove the agile trait from Agile Shield Grip.
                                if (action.HasTrait(Trait.Agile)
                                    && !action.Item.HasTrait(Trait.Agile))
                                    action.Traits.Remove(Trait.Agile);
                            }
                        });*/
                };
                /*Action<Item, Creature> whenWorn = (item1, cr) =>
                {
                    if (item1.WeaponProperties!.DamageDieSize < 6)
                        cr.AddQEffect(new QEffect()
                        {
                            Key = "ShieldAugmentationAgileShieldGripRemover",
                            ImmuneToCondition = QEffectId.AgileShieldGrip,
                            PreventTakingAction = action =>
                                action.Name.ToLower().Contains("agile grip")
                                    ? "Your shield already does 1d4 damage"
                                    : null,
                        });
                };*/

                ItemModification itemMod = new ItemModification(ItemModificationKind.CustomPermanent)
                {
                    ClearsAtEndOfEncounter = true,
                    ModifyItem = item1 =>
                    {
                        item1.StateCheckWhenWielded += whenWielded;
                        //item1.OnCreatureWhenWorn += whenWorn;
                    },
                    UnmodifyItem = item1 =>
                    {
                        item1.StateCheckWhenWielded -= whenWielded;
                        //item1.OnCreatureWhenWorn -= whenWorn;
                    }
                };
                
                Item shieldAugmentation = new Item(
                        iName,
                        bonusIcon is null
                            ? ModData.Illustrations.ShieldAugmentation
                            : new CornerIllustration(
                                ModData.Illustrations.ShieldAugmentation,
                                bonusIcon,
                                Direction.Northeast),
                        $"shield augmentation ({humanizedTrait})",
                        0, bonusTrait == Trait.None ? 2 : 1,
                        Trait.Runestone, ModData.Traits.Attachment, ModData.Traits.AugmentedShield)
                    .WithRuneProperties(new RuneProperties(
                            "augmented",
                            augmentationKind,
                            null,
                            bonusTrait == Trait.None
                                ? "{Red}{b}This item now has partial functionality. Sell this item and use a different shield augmentation instead.{/b}{/Red}"
                                : baseRulesText,
                            (rune, item) =>
                            {
                                // This is applied before the name is modified, so if you see this name,
                                // it means there's another augmentation.
                                if (item.ProsaicName.Contains("augmented"))
                                {
                                    item.ProsaicName = item.ProsaicName.Replace("augmented augmented", "augmented");
                                    var cachedAfterMod = item.AfterModifiedWithModification;
                                    item.AfterModifiedWithModification = (item1, mod) =>
                                    {
                                        cachedAfterMod?.Invoke(item1, mod);
                                        item1.ProsaicName = item.ProsaicName.Replace("augmented augmented", "augmented");
                                    };
                                }
                                
                                // Backwards compatibility with old augmentations.
                                if (bonusTrait == Trait.None)
                                {
                                    if (technicalName.Contains("maneuverable"))
                                        item.Traits.Add(Trait.Trip);
                                    else if (technicalName.Contains("versatile"))
                                        item.Traits.Add(Trait.VersatileS);
                                }
                                else
                                    // Apply bonus trait.
                                    item.Traits.Add(bonusTrait);

                                // Do not reduce damage multiple times, and prevent a singular versatile
                                // from reducing it at all
                                if (item.HasTrait(ModData.Traits.AugmentedShield)
                                    || (humanizedTrait.Contains("versatile")
                                        && item.Runes.Count(otherRune => otherRune.HasTrait(ModData.Traits.AugmentedShield)) < 2))
                                    return;
                                else
                                    item.Traits.Add(ModData.Traits.AugmentedShield);
                                
                                //
                                // You have at least one augmentation that is allowed to reduce the
                                // damage size from 6 to 4.
                                //
                                
                                // Reduce the item's size.
                                item.WeaponProperties?.DamageDieSize =
                                    DamageDiceUtils.DecreaseDamageDiceByOneStep(item.WeaponProperties.DamageDieSize);

                                
                                // You can't benefit from Agile Shield Grip if the die size was already a d4.
                                //item.StateCheckWhenWielded += whenWielded;
                                //item.OnCreatureWhenWorn += whenWorn;
                                item.WithModification(itemMod);
                            })
                        .WithUnapplyToItem((rune, item) =>
                        {
                            //item.StateCheckWhenWielded -= whenWielded;
                            //item.OnCreatureWhenWorn -= whenWorn;
                            item.WithoutModification(itemMod);
                            item.WeaponProperties?.DamageDieSize =
                                DamageDiceUtils.IncreaseDamageDiceByOneStep(item.WeaponProperties.DamageDieSize);
                            item.Traits.Remove(ModData.Traits.AugmentedShield);
                            item.Traits.Remove(bonusTrait);
                        })
                        .WithCanBeAppliedTo((rune, shield) => shield.HasTrait(Trait.Shield)
                                ? null : "This must be attached to a shield.")
                        .WithAttachedItemCanBeAppliedTo())
                    .WithDescriptionProducer(item => $"{{i}}There are numerous methods to modify shields — snarling rods to catch weapons, bladed edges, padding for nonlethal strikes, and so on — but all share basic functionality.{{/i}}\n\n{baseRulesText}\n\n{bonusRulesText}")
                    .WithItemGreaterGroup(ModData.ItemGreaterGroups.ShieldModifications)
                    .WithItemGroup(ModData.Illustrations.ShieldAugmentation.IllustrationAsIconString + "Augmentations");
                
                if (bonusTrait == Trait.None)
                    shieldAugmentation.WithExtraTrait(Trait.DoNotAddToShop);
                
                return shieldAugmentation;
            });
    }

    /// <summary>
    /// Adds (and does not replace) new <see cref="RuneProperties.CanBeAppliedTo"/> logic that restricts allowing this attached item alongside other runes with the <see cref="ModData.Traits.Attachment"/> trait.
    /// </summary>
    /// <param name="runeProperties">The RuneProperties to modify. This is an extension function.</param>
    /// <param name="applyAfter">(Default: true) If false, then the original CanBeAppliedTo functionality is executed before the Attachment requirements instead.</param>
    public static RuneProperties WithAttachedItemCanBeAppliedTo(this RuneProperties runeProperties, bool applyAfter = true)
    {
        Func<Item, Item, string?>? cached = runeProperties.CanBeAppliedTo;
        runeProperties.CanBeAppliedTo = (rune, item) =>
        {
            string? oldWhyNot = cached?.Invoke(rune, item);
            // If applying before, immediately return it if not null.
            if (!applyAfter && oldWhyNot is not null)
                return oldWhyNot;

            int attachments = 0;
            int augmentations = 0;
            bool hasGreaterAugment = false;
            foreach (Item otherRune in item.Runes.Where(otherRune => otherRune != rune))
            {
                if (otherRune.HasTrait(ModData.Traits.Attachment))
                    attachments++;
                else // Augmentations are always attachments, so short-circuit
                    continue;
                if (otherRune.HasTrait(ModData.Traits.AugmentedShield))
                    augmentations++;
                if (otherRune.RuneProperties?.RuneKind == ModData.RuneKinds.ShieldAugmentationOneTraitOnly)
                    hasGreaterAugment = true;
            }
            
            // Only do anything if there's another attachment
            if (attachments > 0)
            {
                // If this is an augmentation, only allow attachment if there is another augmentation.
                if (runeProperties.RuneKind.ToStringOrTechnical().Contains("ShieldAugmentation"))
                {
                    if (augmentations > 1)
                        return "You can't have more than 2 attached shield augmentations.";
                    if (augmentations == 1)
                    {
                        // If I'm the greater augment
                        if (rune.RuneProperties!.RuneKind == ModData.RuneKinds.ShieldAugmentationOneTraitOnly)
                            return "You can't attach a backswing or forceful augmentation while another augmentation is present.";
                        if (hasGreaterAugment)
                            return "You can't attach this augmentation while a backswing or forceful augmentation is present.";
                    }
                    if (attachments != augmentations)
                        return "This item already has an attachment.";
                }
                // This is a normal attachment, so only allow one attachment as normal.
                else
                    return "This item already has an attachment.";
            }
            
            if (applyAfter && oldWhyNot is not null)
                return oldWhyNot;
            return null;
        };
        return runeProperties;
    }

    public static RuneProperties WithUnapplyToItem(this RuneProperties runeProperties, Action<Item,Item>? unapplyRuneFromItem)
    {
        runeProperties.UnapplyRuneFromItem = unapplyRuneFromItem;
        return runeProperties;
    }
}