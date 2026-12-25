using System.ComponentModel;
using System.Reflection;
using Dawnsbury.Audio;
using Dawnsbury.Auxiliary;
using Dawnsbury.Core;
using Dawnsbury.Core.CharacterBuilder;
using Dawnsbury.Core.CharacterBuilder.Feats;
using Dawnsbury.Core.CharacterBuilder.FeatsDb.Common;
using Dawnsbury.Core.CharacterBuilder.FeatsDb.TrueFeatDb;
using Dawnsbury.Core.CharacterBuilder.Selections;
using Dawnsbury.Core.CharacterBuilder.Selections.Options;
using Dawnsbury.Core.CombatActions;
using Dawnsbury.Core.Creatures;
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
using Dawnsbury.Display;
using Dawnsbury.Display.ContextMenu;
using Dawnsbury.Display.Controls;
using Dawnsbury.Display.Controls.Statblocks;
using Dawnsbury.Display.Illustrations;
using Dawnsbury.Display.Text;
using Dawnsbury.Modding;
using Microsoft.Xna.Framework;
using SpiritDamage;

namespace Dawnsbury.Mods.SlayerClass;

public static class HuntingTools
{
    #region Static Data

    public static readonly List<HuntingTool> AllTools = []; 
    
    /// <summary>
    /// Character sheet tag key to find the chosen ItemName runestone from your 7th-level bloodseeking blade specialized arsenal feature.
    /// </summary>
    public const string BLOODSEEKING_BLADE_RUNESTONE_KEY = "BLOODSEEKING_BLADE_SPECIALIZED_ARSENAL_RUNESTONE";
    /// <summary>
    /// Character sheet tag key to find the chosen ItemName runestone from your paired bloodseeker, which also has the bloodseeking blade's specialized arsenal feature.
    /// </summary>
    public const string PAIRED_BLOODSEEKER_RUNESTONE_KEY = "PAIRED_BLOODSEEKER_SPECIALIZED_ARSENAL_RUNESTONE";
    /// <summary>
    /// Character sheet tag key to find the chosen consecration Trait from your consecrated panoply.
    /// </summary>
    public const string HUNTING_SPIKE_CONSECRATION_KEY = "HUNTING_SPIKE_CONSECRATION_KEY";
    /// <summary>
    /// Character sheet tag key to find the chosen material Trait from your 7th-level consecrated panoply specialized arsenal feature.
    /// </summary>
    public const string HUNTING_SPIKE_MATERIAL_KEY = "HUNTING_SPIKE_SPECIALIZED_ARSENAL_MATERIAL";

    #region ToolId

    public enum ToolId
    {
        None = 0,
        [Description("Bloodseeking Blade")]
        BloodseekingBlade = 1,
        [Description("Chymist's Vials")]
        ChymistsVials = 2,
        [Description("Consecrated Panoply")]
        ConsecratedPanoply = 3,
        [Description("Warded Mail")]
        WardedMail = 4,
        [Description("Adaptation Serums")]
        AdaptationSerums = 5,
        [Description("Repelling Shield")]
        RepellingShield = 6,
        [Description("Spiked Surcoat")]
        SpikedSurcoat = 7,
        [Description("Paired Bloodseeker")]
        PairedBloodseeker = 8,
        [Description("Spirit Oil")]
        SpiritOil = 9,
        [Description("Cure-all")]
        CureAll = 10,
        [Description("Spell Slates")]
        SpellSlates = 11,
        [Description("Catalyzing Flask")]
        CatalyzingFlask = 12,
        [Description("Spectral Lenses")]
        SpectralLenses = 13,
        [Description("Bloodburst Phial")]
        BloodburstPhial = 14,
    }
    
    public static string GetNameFromToolId(this ToolId value)
    {
        Type type = value.GetType();
        FieldInfo? fieldInfo = type.GetField(value.ToString());
        if (fieldInfo == null)
            return value.ToString();
        DescriptionAttribute? attribute = Attribute.GetCustomAttribute(fieldInfo, typeof(DescriptionAttribute)) as DescriptionAttribute;
        return attribute == null ? value.ToString() : attribute.Description;
    }

    #endregion

    /// <summary>
    /// Hunting tools are either signature tools or are secondary tools. Kind is mostly used to filter choices like your signature tools at levels 1 and 11, as well as for granting the specialized arsenal features based on order of chosen tool.
    /// </summary>
    public enum ToolKind
    {
        None = 0,
        Signature = 1,
        Secondary = 2,
    }

    /// <summary>
    /// An item with this modification has been designated as a specific hunting tool, as determined by its tag data.
    /// </summary>
    public static ItemModificationKind ToolDesignation;

    #region Base Tool Items

    public static ItemName ChymistsVials;
    public static ItemName ConsecratedPanoply;
    //public static ItemName AdaptationSerums;
    //public static ItemName SpikedSurcoat;
    //public static ItemName SpiritOil;
    //public static ItemName Cureall;
    public static ItemName SpellSlates;
    public static ItemName BloodburstPhial;

    #endregion

    #endregion

    public static void Load()
    {
        // Construct enum data
        ToolDesignation = ItemModifications.RegisterItemModification(
            "huntingToolDesignation",
            mod => "huntingToolDesignation_" + mod.Tag,
            (tag, kind) =>
            {
                // Not my modification
                if (!tag.StartsWith("huntingToolDesignation_"))
                    return null;
                string subTag = tag["huntingToolDesignation_".Length..];
                ToolId toolId = Enum.Parse<ToolId>(subTag);
                HuntingTool? tool = AllTools.FirstOrDefault(tool => tool.Id == toolId);
                bool parenthetical = tool?.ParentheticalNickname == true;
                string lowercase = toolId.GetNameFromToolId().ToLower();
                string nickname = parenthetical
                    ? $"({lowercase})"
                    : lowercase;
                return new ItemModification(kind)
                {
                    Tag = subTag,
                    ModifyItem = item =>
                    {
                        // Do not modify if the nickname is not null
                        if (item.Nickname is not null)
                            return;
                        item.Nickname = parenthetical
                            ? item.ProsaicName.Replace("reinforced ", "") + " " + nickname
                            : nickname;
                        tool?.ModifyItem?.Invoke(item); // Prone to not working if a tool were temporary and not stored
                    },
                    UnmodifyItem = item =>
                    {
                        // If the nickname was set to or includes the parenthetical, remove the nickname
                        if (item.Nickname == nickname
                            || item.Nickname == item.ProsaicName.Replace("reinforced ", "") + " " + nickname)
                            item.Nickname = null;
                        tool?.UnmodifyItem?.Invoke(item); // Prone to not working if a tool were temporary and not stored
                    }
                };
            });

        CreateBasicToolItems();
        
        // Hunting Tool designations
        InventoryContextMenu.Options.Add(new InventoryContextMenuOption((slot, item, inv) =>
        {
            if (slot.Item is null || item is null)
                return null;
            if (slot.CharacterSheet is null
                || HuntingToolsTag.GetTools(slot.CharacterSheet.Calculated) is not { } tools)
                return null;

            List<ContextMenuItem> options = [];
            
            foreach (HuntingTool tool in tools)
            {
                if (!tool.LegalItem.HasValue
                    || !tool.LegalItem.Value.ItemValidator.Invoke(slot.CharacterSheet.Calculated, item))
                    continue;
                ToggleDesignation(tool, tool.LegalItem.Value.LegalityDescription);
            }
            
            return options.Count > 0
                ? options.ToArray()
                : null;

            void ToggleDesignation(HuntingTool tool, string thisWhat)
            {
                Item? previousDesignation = inv?.AllItems.FirstOrDefault(tool.IsMyTool);

                string designate = $"{(previousDesignation == item ? "Und" : "D")}esignate";
                
                options.Add(new ContextMenuItem(
                    tool.Icon,
                    designate + " as " + tool.Name,
                    $"{(previousDesignation is not null && previousDesignation != item
                        ? "{i}(This will undesignate " + previousDesignation.Name + ".){/i}\n\n"
                        : null)}{designate} this {thisWhat} as your {tool.Name}, granting you special benefits when using it. Only one item can be designated as your {tool.Name} at a time.",
                    () =>
                    {
                        if (tool.IsMyTool(item))
                            tool.UndesignateAsTool(item);
                        else
                        {
                            foreach (Item otherItem in inv?.AllItems ?? [])
                                tool.UndesignateAsTool(otherItem);
                            tool.DesignateAsTool(item);
                        }
                    }));
            }
        }));
        
        // Stat block display of hunting tools
        var generators = CreatureStatblock.CreatureStatblockSectionGenerators;
        if (generators.FindIndex(blockGen =>
                blockGen.Name == "Spellcasting")
            is var casting)
            CreatureStatblock.CreatureStatblockSectionGenerators.Insert(
                casting,
                new CreatureStatblockSectionGenerator(
                    "Hunting tools",
                    self =>
                    {
                        if (HuntingToolsTag.GetTools(self) is not {} tools
                            || tools.Count == 0)
                            return null;
                        tools.Sort((x, y) => x.Kind.CompareTo(y.Kind));
                        
                        return string.Join("\n\n", tools.Select(tool =>
                        {
                            //var inventory = self.PersistentCharacterSheet?.Inventory.AllItems;
                            var inventory = self.HeldItems
                                .Concat(self.CarriedItems)
                                .Append(self.BaseArmor ?? self.Armor.Item ?? null)
                                .WhereNotNull()
                                .ToList();
                            
                            Item? iTool = inventory.FirstOrDefault(item =>
                                GetToolIdOnItemTool(item) == tool.Id);
                            Item? trophy = iTool is not null ? Trophies.GetTrophy(iTool) : null;
                            TrophyData? data = trophy;
                            bool isSpecialized = tool.IsSpecialized(self);
                            
                            return $$"""
                                     {b}{{tool.Name}}{/b} {{tool.Icon.IllustrationAsIconString}} ({{tool.Kind.ToStringOrTechnical().ToLower()}} tool)
                                         {{tool.ShortDescription.Invoke(self, tool, iTool, trophy, data, isSpecialized).Replace("\n", "\n    ")}}
                                     """;
                        }));
                    }));
        
        // All hunting tools
        foreach (Feat ft in CreateSignatureTools())
            ModManager.AddFeat(ft);
    }

    public static void CreateBasicToolItems()
    {
        /*ChymistsVials = ModManager.RegisterNewItemIntoTheShop(
            "")*/

        ConsecratedPanoply = Items.CreateBasicToolItem(
            "ConsecratedPanoply",
            ModData.Illustrations.ConsecratedPanoply,
            ToolId.ConsecratedPanoply,
            ToolKind.Signature,
            "This harness or coat contains a seemingly endless array of charms and consecrated weapons, whether worn openly or in hidden pockets, and their blessings protect you and skewer your prey in equal measure.",
            "You gain a +1 status bonus to saving throws against creatures with any of the trophy's traits and against spells of any of the trophy's traditions. This increases to +2 against your quarry.");
        
        // AdaptationSerums =;
        // SpikedSurcoat =;
        // SpiritOil =;
        // Cureall =;

        SpellSlates = Items.CreateBasicToolItem(
            "SpellSlates",
            ModData.Illustrations.SpellSlates,
            ToolId.SpellSlates,
            ToolKind.Secondary,
            "With a set of specially prepared charms or runes, you can expand your magical tricks.",
            $"You gain an additional common innate spell of a rank equal to or less than the highest-rank innate spell you have from slayer feats, which you can cast once per day. This additional spell must be of the trophy's traditions{ModData.Tooltips.SpellSlatesTraditions}, and you can swap it for a different spell with the same restrictions when you Reinforce your Arsenal. {{i}}(This swap doesn't affect the restriction on casting the spell once per day.){{/i}}");
        
        BloodburstPhial = Items.CreateBasicToolItem(
            "BloodburstPhial",
            ModData.Illustrations.BloodburstPhial,
            ToolId.BloodburstPhial,
            ToolKind.Secondary,
            "This ampoule of volatile monster blood is designed to detonate when attached to a weapon.",
            "Your bloodburst phial deals an additional 1d6 damage and 1 splash damage of one of the trophy’s nonphysical damage types.");
    }

    public static IEnumerable<Feat> CreateSignatureTools()
    {
        // Bloodseeking Blade
        yield return new HuntingTool(
                "Bloodseeking Blade",
                ToolId.BloodseekingBlade,
                ToolKind.Signature,
                ModData.Illustrations.BloodseekingBlade,
                (self, tool, iTool, trophy, data, isSpecialized) =>
                {
                    string? ignoreAmount = iTool is not null ? (1 + iTool.WeaponProperties!.DamageDieCount).WithColor("Blue") : null;
                    DamageKind? chosenDk = trophy is not null ? Trophies.GetChosenDamageKind(trophy) : null;
                    string damageType = chosenDk is not null
                        ? (" " + chosenDk.Value.ToStringOrTechnical().WithColor(chosenDk.Value.DamageKindToColor() ) + " ")
                        : " ";
                    return $$"""
                             {b}Bloody Fuller{/b} Against your quarry, you ignore {{(ignoreAmount is null ? "an amount" : ignoreAmount + " points")}} of {{(isSpecialized ? "{Blue}any{/Blue}" : "physical")}} resistance to this tool's damage{{(ignoreAmount is null ? " equal to 1 + the number of weapon damage dice" : null)}}.
                             {b}Reinforced{/b} Your first Strike with this tool deals {Blue}{{(self.Level >= 19 ? 3 : self.Level >= 11 ? 2 : 1)}}d6{/Blue} additional{{damageType}}damage.{{(chosenDk is null ? " The type is chosen from the reinforcing trophy." : null)}}
                             {b}Honed Strike {icon:TwoActions}{/b} [concentrate, {{ModData.Tooltips.Relentless("relentless")}}] Strike using this tool with a +2 circumstance bonus and ignore the Concealed condition.
                             """
                           + (isSpecialized
                               ? $"\n{{b}}Specialized{{/b}} This tool has {{tooltip:criteffect}}critical specialization effects{{/}}, and gains the effects of a {(self.PersistentCharacterSheet?.Calculated.GetTagOrNull<ItemName>(BLOODSEEKING_BLADE_RUNESTONE_KEY) is {} rune ? $"{{i}}{rune.ToLink(Items.GetItemTemplate(rune).RuneProperties!.Prefix)}{{/i}} property rune" : "property rune you choose when you Reinforce your Arsenal")}."
                               : null);
                },
                (
                    "simple or martial weapon",
                    (values, item) => item.HasAnyTraits([Trait.Simple, Trait.Martial]) || (values.HasFeat(ModData.FeatNames.PeculiarWeaponry) && item.HasTrait(Trait.Advanced))
                ))
            .WithItemModification(
                item =>
                    item.Traits.Add(ModData.Traits.BloodseekingBlade),
                item =>
                    item.Traits.Remove(ModData.Traits.BloodseekingBlade))
            .ToSignatureToolFeat(
                "You have an even closer connection to your weapon than most slayers.",
                "You can designate a simple or martial weapon as a bloodseeking blade when you Reinforce your Arsenal, gaining the following benefits.",
                "{b}Bloody Fuller{/b} If your quarry is resistant to physical damage dealt by this tool, you ignore an amount of that resistance equal to 1 + the number of weapon damage dice.",
                "Your first Strike with this tool each turn deals 1d6 additional damage of one of the trophy’s damage types, chosen when you Reinforce your Arsenal. The extra damage increases to 2d6 at 11th level and to 3d6 at 19th level.",
                $"{{b}}Honed Strike {{icon:TwoActions}}{{/b}} (concentrate, {ModData.Tooltips.Relentless("relentless")}) You center yourself and calm your breathing, then strike. Make a Strike with your bloodseeking blade signature tool. You gain a +2 circumstance bonus to your attack roll and ignore the target’s Concealed condition (but not the Hidden condition).",
                "You gain {tooltip:criteffect}critical specialization effects{/tooltip} with this tool. Bloody Fuller's ignored-resistances applies to all damage from this tool. You also gain an extra {i}fearsome{/i}, {i}returning{/i}, or {i}shifting{/i} rune, chosen when you Reinforce your Arsenal.")
            .WithOnSheet(values =>
            {
                values.AtEndOfRecalculationBeforeMorningPreparations += values2 =>
                {
                    HuntingToolsTag tag = HuntingToolsTag.GetTag(values2)!;
                    if (tag.GetTool(ToolId.BloodseekingBlade) is not { } blade
                        || !blade.IsSpecialized(values2))
                        return;
                    
                    values.AddSelectionOption(new LimitedTextSelectionOption(
                        "BloodseekingBladePropertyRune",
                        "Bloodseeking Blade property rune",
                        SelectionOption.PRECOMBAT_PREPARATIONS_LEVEL,
                        BloodseekingRunes(
                            blade.Id,
                            BLOODSEEKING_BLADE_RUNESTONE_KEY)));

                    // Add specialized arsenal to Paired Bloodseeker too
                    if (tag.GetTool(ToolId.PairedBloodseeker) is { } paired)
                    {
                        tag.AddSpecialized(paired);
                        values.AddSelectionOption(new LimitedTextSelectionOption(
                            "PairedBloodseekerPropertyRune",
                            "Paired Bloodseeker property rune",
                            SelectionOption.PRECOMBAT_PREPARATIONS_LEVEL,
                            BloodseekingRunes(
                                paired.Id,
                                PAIRED_BLOODSEEKER_RUNESTONE_KEY)));
                    }
                };
            })
            .WithOnCreatureBloodseeking(
                ToolId.BloodseekingBlade,
                BLOODSEEKING_BLADE_RUNESTONE_KEY,
                Dice.D6);
        
        // Chymist's Vials
        // TODO: Finish chymist
        /*yield return new HuntingTool(
                "Chymist's Vials",
                ToolId.ChymistsVials,
                ToolKind.Signature,
                ModData.Illustrations.ChymistsVials,
                (self, isSpecialized) =>
                {
                    return "";
                },
                (
                    "alchemical toolkit",
                    item => false // Uses a specific item
                ))
            .ToSignatureToolFeat(
                "You believe that a battle is won well before it begins, and you use your knowledge of alchemy and herbalism to guarantee victory.",
                $"You gain a special toolkit which acts as your {ModData.Tooltips.ChymistPronunciation("chymist's vials")} and grants the following benefits.",
                "",
                "",
                "",
                "");*/

        // Consecrated Panoply, choose holy or unholy
        // TODO: Redesign into FeatlikeChoice
        List<Trait> consecrationTraits = [HolyTrait.Holy, UnholyTrait.Unholy];
        foreach (Trait trait in consecrationTraits)
        {
            string traitName = trait.ToStringOrTechnical();
            yield return new Feat(
                    ModManager.RegisterFeatName(
                        ModData.ID_PREPEND + "HuntingSpikeConsecration." + traitName,
                        traitName),
                    null,
                    $"Your hunting spikes gain the {traitName.ToLower()} trait.",
                    [ModData.Traits.HuntingSpikeConsecration, trait],
                    null)
                .WithOnSheet(values =>
                    values.Tags[HUNTING_SPIKE_CONSECRATION_KEY] = trait);
        }
        
        // Consecrated Panoply, specialized arsenal material
        // TODO: Redesign into FeatlikeChoice
        var spikeMaterials = new List<(ItemName Material, Trait Trait, int Level)>
        {
            (ItemName.ColdIron, Trait.ColdIron, 7),
            (ItemName.Silver, Trait.Silver, 7),
            (ItemName.Adamantine, Trait.Adamantine, 13),
        };
        foreach ((ItemName material, Trait trait, int level) in spikeMaterials)
        {
            Item itemTemplate = Items.GetItemTemplate(material);
            RuneProperties runeProperties = itemTemplate.RuneProperties!;
            yield return new Feat(
                    ModManager.RegisterFeatName(
                        ModData.ID_PREPEND + "HuntingSpikeMaterial." + itemTemplate.Name,
                        $"{{i}}{runeProperties.Prefix.Capitalize()}{{/i}} material"),
                    runeProperties.FlavorText,
                    $"Whenever you draw a hunting spike from your consecrated panoply, it gains the effects of the {material.ToLink(runeProperties.Prefix).WithTag("i")} material.",
                    [..itemTemplate.Traits, ModData.Traits.HuntingSpikeMaterial],
                    null)
                .WithIllustration(itemTemplate.Illustration)
                .WithLevel(level)
                .WithOnSheet(values =>
                    values.Tags[HUNTING_SPIKE_MATERIAL_KEY] = trait);
        }
        
        // Consecrated Panoply
        yield return new HuntingTool(
                "Consecrated Panoply",
                ToolId.ConsecratedPanoply,
                ToolKind.Signature,
                ModData.Illustrations.ConsecratedPanoply,
                (self, tool, iTool, trophy, data, isSpecialized) =>
                {
                    string worn = "worn".WithColor(iTool is null ? "Red" : "Green");
                    var traitsList = data?.Traits?
                        .Select(t => t.HumanizeLowerCase2().WithColor("Blue"))
                        .ToList() ?? [];
                    string traits = data?.Traits is null
                        ? "creatures with any of the trophy's traits"
                        : S.ConstructOrList(traitsList) + " creatures";
                    var traditionsList = data?.Traditions?
                        .Select(t =>
                            t.HumanizeLowerCase2().WithColor(t.TraditionTraitToColor()))
                        .ToList() ?? [];
                    string traditions = data?.Traditions is null
                        ? "spells of any of the trophy's traditions"
                        : S.ConstructOrList(traditionsList) + " spells";
                    int? potency = self.Level switch
                    {
                        >= 16 => 3,
                        >= 10 => 2,
                        >= 2 => 1,
                        _ => null
                    };
                    string? striking = self.Level switch
                    {
                        >= 19 => "major striking",
                        >= 12 => "greater striking",
                        >= 4 => "striking",
                        _ => null
                    };
                    int numDice = self.Level switch
                    {
                        >= 19 => 4,
                        >= 12 => 3,
                        >= 4 => 2,
                        _ => 1
                    };
                    string runeDescription = (potency is not null ? "+" + potency + " " : null) + striking;
                    if (!string.IsNullOrEmpty(runeDescription))
                        runeDescription = "{i}{Blue}" + runeDescription + "{/Blue}{/i} ";
                    Trait? consecration = self.PersistentCharacterSheet?.Calculated
                        .GetTagOrNull<Trait>(HUNTING_SPIKE_CONSECRATION_KEY);
                    Trait? material = self.PersistentCharacterSheet?.Calculated
                        .GetTagOrNull<Trait>(HUNTING_SPIKE_MATERIAL_KEY);
                    string traitDescription =
                        consecration?.ToStringOrTechnical().ToLower()
                        + (consecration is not null && material is not null ? ", " : null)
                        + material?.HumanizeLowerCase2();
                    if (!string.IsNullOrEmpty(traitDescription))
                        traitDescription = " {Blue}(" + traitDescription + "){/Blue}";
                    string? arsenal = null;
                    if (isSpecialized)
                    {
                        arsenal += $"\n{{b}}Specialized{{/b}} Your hunting spikes deal {numDice} persistent {"bleed".WithColor(DamageKind.Bleed.DamageKindToColor())} damage, and can be cold iron or silver.";
                        if (self.Level >= 13)
                            arsenal = arsenal
                                .Replace("damage,", $" and {numDice} {"spirit".WithColor(DamageSpirit.Spirit.DamageKindToColor())} damage;")
                                .Replace("cold iron or silver", "cold iron, silver, or adamantine");
                        if (self.Level >= 19)
                            arsenal += " You draw and Strike twice with Hunting Spike.";
                    }
                    
                    return $$"""
                             {b}Safeguard Charms{/b} If {{worn}}, you gain a +1 status bonus to saves against your quarry.
                             {b}Reinforced{/b} You also gain this bonus (+2 for your quarry) against {{traits}}, and against {{traditions}}.
                             {b}Hunting Spike {icon:Action}{/b} [manipulate, relentless] If you have a free hand, draw and Strike with one of your {{runeDescription}}hunting spikes{{traitDescription}}.
                             """ + arsenal;
                },
                (
                    "harness or coat",
                    (_, item) => item.ItemName == ConsecratedPanoply
                ))
            .ToSignatureToolFeat(
                "Whether you worship a deity or not, you know that their trappings are anathema to many of the creatures you hunt.",
                "You gain an item you can designate as your consecrated panoply when you Reinforce your Arsenal, gaining the following benefits while worn.",
                "{b}Safeguard Charms{/b} While wearing this signature tool, the consecrated charms within protect you from harm. You gain a +1 status bonus to saving throws against your quarry.",
                "You also gain this bonus against creatures with any of the trophy's traits and against spells of any of the trophy's traditions. This increases to +2 against your quarry.",
                $"{{b}}Hunting Spike {{icon:Action}}{{/b}} (manipulate, {ModData.Tooltips.Relentless("relentless")}) {{b}}Requirements{{/b}} You have a free hand; {{b}}Effect{{/b}} You draw and Strike with one of your endless {ModData.Illustrations.HuntingSpike.IllustrationAsIconString} hunting spikes (these function as {ItemName.Dagger.ToLink("daggers")}). Your hunting spikes have either the holy or unholy trait, chosen when you Reinforce your Arsenal. Your panoply imbues the effects of the best fundamental runes for your level onto your spikes.",
                $"Your hunting spikes deal an additional 1 persistent {"bleed".WithColor(DamageKind.Bleed.DamageKindToColor())} damage per weapon damage die. In addition, they are treated as either cold iron or silver, chosen when you Reinforce your Arsenal. At 13th level, your spikes deal 1 additional {"spirit".WithColor(DamageSpirit.Spirit.DamageKindToColor())} damage per weapon damage die, and you can choose adamantine instead of cold iron or silver. At 19th level, you can draw and Strike twice when you use the Hunting Spike activity.")
            .WithExtraTrait(Trait.Rebalanced)
            .WithFreeInventoryItem(ConsecratedPanoply)
            .WithOnSheet(values =>
            {
                values.AtEndOfRecalculationBeforeMorningPreparations += values2 =>
                {
                    if (HuntingToolsTag.GetTool(values2, ToolId.ConsecratedPanoply) is not { } panoplyTool)
                        return;
                    
                    // Slaying Technique, technically
                    values.AddSelectionOption(new SingleFeatSelectionOption(
                        "HuntingSpikeConsecration",
                        "Hunting Spike consecration",
                        SelectionOption.PRECOMBAT_PREPARATIONS_LEVEL,
                        ft => ft.HasTrait(ModData.Traits.HuntingSpikeConsecration)));
                    
                    // Specialized benefit
                    if (panoplyTool.IsSpecialized(values2))
                    {
                        values.AddSelectionOption(new SingleFeatSelectionOption(
                            "HuntingSpikeMaterial",
                            "Hunting Spike special material",
                            SelectionOption.PRECOMBAT_PREPARATIONS_LEVEL,
                            ft => ft.HasTrait(ModData.Traits.HuntingSpikeMaterial) && ft.LevelIfAny <= values2.CurrentLevel));
                    }
                };
            })
            .WithOnCreatureHuntingTool(
                ToolId.ConsecratedPanoply,
                (panop, iPanop, _, data, qfTool) =>
                {
                    // The panoply is worn and can't move around or be destroyed,
                    // so it's safe to return if the item isn't found.
                    // Consequently, it's also safe to reuse all of the above data references.
                    if (iPanop is null)
                        return null;
                    
                    // Initial Benefit
                    qfTool.BonusToDefenses = (qfThis, action, def) =>
                    {
                        if (action?.Owner is null
                            || !def.IsSavingThrow())
                            return null;

                        int bonus = 0;
                        string subtitle = "";
                            
                        // Quarry
                        if (Slayer.IsMyQuarry(qfThis.Owner, action.Owner))
                        {
                            bonus++;
                            subtitle += "quarry";
                        }
                            
                        // Reinforced Benefit
                        if (data?.Traits is not null
                            && data?.Traditions is not null
                            && action.Owner.Traits.ContainsOneOf([..data.Traits, ..data.Traditions])
                            || (action.HasTrait(Trait.Spell) &&
                                (data?.Traditions?.Contains(action.SpellcastingSource!.SpellcastingTradition) ?? false)))
                        {
                            bonus++;
                            if (subtitle is not "")
                                subtitle += ", ";
                            subtitle += "reinforced";
                        }

                        return bonus > 0
                            ? new Bonus(bonus, BonusType.Status, $"Consecrated panoply ({subtitle})")
                            : null;
                    };
                    // Slaying Technique
                    qfTool.ProvideMainAction = qfThis =>
                    {
                        Trait? consecration = qfThis.Owner.PersistentCharacterSheet?.Calculated
                            .GetTagOrNull<Trait>(HUNTING_SPIKE_CONSECRATION_KEY);
                        Trait? material = qfThis.Owner.PersistentCharacterSheet?.Calculated
                            .GetTagOrNull<Trait>(HUNTING_SPIKE_MATERIAL_KEY);
                        Item displaySpike = Items.CreateHuntingSpike(qfThis.Owner, ItemName.Dagger, consecration, material, panop.IsSpecialized(qfThis.Owner));
                        string? striking = displaySpike.WeaponProperties!.DamageDieCount switch
                        {
                            >= 4 => "major striking",
                            >= 3 => "greater striking",
                            >= 2 => "striking",
                            _ => null
                        };
                        string runeDescription = (displaySpike.WeaponProperties!.ItemBonus > 0 ? "+" + displaySpike.WeaponProperties!.ItemBonus + " " : null) + striking;
                        if (!string.IsNullOrEmpty(runeDescription))
                            runeDescription = " {i}{Blue}" + runeDescription + "{/Blue}{/i} ";
                        string traitDescription =
                            consecration?.ToStringOrTechnical().ToLower()
                            + (consecration is not null && material is not null ? ", " : null)
                            + material?.HumanizeLowerCase2();
                        if (!string.IsNullOrEmpty(traitDescription))
                            traitDescription = " {Blue}(" + traitDescription + "){/Blue}";

                        return qfThis.Owner.HasFeat(ModData.FeatNames.ExpansivePanoply)
                            ? new SubmenuPossibility(
                                ModData.Illustrations.HuntingSpike,
                                "Hunting Spike")
                            {
                                SpellIfAny = HuntingSpikeAction(null, null),
                                Subsections =
                                [
                                    new PossibilitySection("Base Items")
                                    {
                                        Possibilities = new List<ItemName>([ItemName.Dagger, ItemName.Shortsword, ItemName.Club])
                                            .Select(Possibility (iName) =>
                                                new ActionPossibility(HuntingSpikeAction(iName,
                                                    iName.ToStringOrTechnical())))
                                            .ToList(),
                                    }
                                ]
                            }
                            : new ActionPossibility(HuntingSpikeAction(ItemName.Dagger, "Dagger"));
                            
                        CombatAction HuntingSpikeAction(ItemName? weapon, string? subtitle)
                        {
                            bool isThrowable = weapon is ItemName.Dagger or ItemName.Club;

                            string? itemDescription = weapon is not null
                                ? $"\n\n{{b}}{subtitle}{{/b}} {Monk.DescribeAttack(Items.CreateNew(weapon.Value)).Replace("wizardweapon", null).Replace("rogueweapon", null).Replace("bardweapon", null).Replace(", ,", ",").Replace(", ,", ",")}"
                                : null;
                                
                            return new CombatAction(
                                    qfThis.Owner,
                                    ModData.Illustrations.HuntingSpike,
                                    "Hunting Spike" + (subtitle is not null ? " (" + subtitle + ")" : null),
                                    [ModData.ModTrait, Trait.Manipulate, ModData.Traits.Relentless, Trait.Basic],
                                    $$"""
                                      {b}Requirements{/b} You have a free hand

                                      You draw and Strike with one of your{{runeDescription}}hunting spikes{{traitDescription}}.{{(panop.IsSpecialized(qfThis.Owner) && qfThis.Owner.Level >= 19 ? " {Blue}You can do this twice.{/Blue}" : null)}}{{itemDescription}}
                                      """,
                                    Target.Self()
                                        .WithAdditionalRestriction(self2 =>
                                            self2.HasFreeHand
                                            || (isThrowable 
                                                && self2.QEffects.Any(qf =>
                                                    qf.Id == ModData.QEffectIds.CrossbowSlayer &&
                                                    self2.HeldItems.Any(item => item == qf.Tag)))
                                                ? null
                                                : "No free hand"))
                                .WithActionCost(1)
                                .WithActionId(ModData.ActionIds.HuntingSpike)
                                .WithEffectOnSelf(async self2 =>
                                {
                                    if (weapon is null)
                                        return;

                                    await DoActivity();
                                        
                                    if (panop.IsSpecialized(self2) && qfThis.Owner.Level >= 19)
                                        await DoActivity();

                                    return;
                                        
                                    async Task DoActivity()
                                    {
                                        Item huntingSpike = Items.CreateHuntingSpike(self2, weapon.Value, consecration, material, panop.IsSpecialized(self2));
                                            
                                        // Increase its thrown range, if any
                                        if (self2.FindQEffect(ModData.QEffectIds.CrossbowSlayer) is var xbs
                                            && xbs is not null
                                            && huntingSpike.WeaponProperties!.Throwable)
                                            huntingSpike.WeaponProperties!
                                                .WithThrownXFeet(Math.Max(
                                                    ((Item)xbs.Tag!).WeaponProperties!.RangeIncrement,
                                                    huntingSpike.WeaponProperties!.RangeIncrement));

                                        // Cache helds and add the spike
                                        List<Item> helds = self2.HeldItems.ToList();
                                        if (xbs is not null)
                                        {
                                            self2.HeldItems.Clear();
                                        }
                                        self2.AddHeldItem(huntingSpike);
                                            
                                        await self2.Battle.GameLoop.StateCheck();
                                            
                                        await CommonCombatActions.StrikeCreature(
                                            self2,
                                            strike =>
                                            {
                                                if (!(strike.Item?.Name.ToLower().Contains("hunting spike") ?? false))
                                                    return false;
                                                if (xbs is not null && strike.StrikeModifiers.CalculatedRangeKind is RangeKind.Melee)
                                                    return false;
                                                return true;
                                            },
                                            strike =>
                                            {
                                                // This is a thrown strike
                                                if (strike.Item!.WeaponProperties!.Throwable
                                                    && strike.StrikeModifiers.CalculatedRangeKind is RangeKind.Ranged)
                                                {
                                                    // End it early if possible
                                                    strike.WithEffectOnSelf(async _ =>
                                                    {
                                                        xbs?.ExpiresAt = ExpirationCondition.Immediately;
                                                    });
                                                }
                                            },
                                            null,
                                            ModData.Illustrations.HuntingSpike,
                                            null, true, "Pass");

                                        // Restore helds if necessary
                                        if (xbs is not null)
                                            self2.HeldItems.AddRange(helds);
                                        // End later if necessary
                                        xbs?.ExpiresAt = ExpirationCondition.Immediately;
                                    }
                                });
                        }
                    };

                    return qfTool;
                });
        
        // Warded Mail
        yield return new HuntingTool(
                "Warded Mail",
                ToolId.WardedMail,
                ToolKind.Signature,
                ModData.Illustrations.WardedMail,
                (self, tool, iTool, trophy, data, isSpecialized) =>
                {
                    // Initial Benefit
                    int? quarryResistance = 2 + iTool?.ArmorProperties?.ItemBonus;
                    string resistWhat = isSpecialized ? "{Blue}all{/Blue} your quarry's damage" : "your quarry's physical damage";
                    string iB =
                        $"{{b}}Fortified Plate{{/b}} {"Wearing".WithColor(iTool is not null && (iTool == self.BaseArmor || iTool == self.Armor.Item) ? "Green" : "Red")} this tool grants " + (quarryResistance is null
                            ? $"resistance to {resistWhat} equal to 2 + the armor's potency rune value."
                            : $"{quarryResistance.Value.WithColor("Blue")} resistance to {resistWhat}.");
                    
                    // Reinforced
                    DamageKind? chosenDk = trophy is not null ? Trophies.GetChosenDamageKind(trophy) : null;
                    string reinf = $"{{b}}Reinforced{{/b}} You gain {(1 + self.Level / 2).WithColor("Blue")} resistance to " + (chosenDk is null
                        ? "a damage type you choose from the reinforcing trophy."
                        : $"{chosenDk.Value.ToStringOrTechnical().WithColor(chosenDk.Value.DamageKindToColor())} damage.");
                    
                    // Slaying Technique
                    string slayTech =
                        $"{{b}}Armored Shelter {{icon:Action}}{{/b}} [{ModData.Tooltips.Relentless("relentless")}] Position your worn warded mail to gain a +2 circumstance bonus to AC as well as Reflex against area effects. Lasts until the end of your next turn, you move, or you make an attack.";
                    
                    // Specialized Arsenal
                    Trait? armorCat = iTool?.Traits.FirstOrDefault(trait =>
                        trait is Trait.HeavyArmor or Trait.MediumArmor);
                    Trait? armorGrp = iTool?.Traits.FirstOrDefault(trait =>
                        trait is Trait.Composite or Trait.Leather or Trait.Plate or Trait.Chain);
                    string? armorString = armorCat is not null && armorGrp is not null
                        ? (armorCat.Value.ToStringOrTechnical().Replace("Armor", "").ToLower() + " " +
                           armorGrp.Value.ToStringOrTechnical().ToLower()).WithColor("Blue") + " "
                        : null;
                    string specArs = $"{{b}}Specialized{{/b}} This tool has {armorString}{{tooltip:armoreffect}}armor specialization effects{{/}}.";
                    
                    return $"""
                             {iB}
                             {reinf}
                             {slayTech}{(isSpecialized ? "\n" + specArs : null)}
                             """;
                },
                (
                    "armor",
                    (_, item) => item.HasTrait(Trait.Armor)
                ))
            .ToSignatureToolFeat(
                "Your armor isn’t just protection: it fits you perfectly, matching your movements and warding off your quarry.",
                "You become trained in heavy armor, and its proficiency increases when your proficiency with medium armor does. You can designate a suit of armor as your warded mail when you Reinforce your Arsenal, gaining the following benefits.",
                "{b}Fortified Plate{/b} While wearing this signature tool, you gain resistance to physical damage dealt by your quarry equal to 2 + the value of the armor's potency rune.",
                "You also gain resistance equal to 1 + half your level to one of the trophy’s damage types, chosen when you Reinforce your Arsenal.",
                $"{{b}}Armored Shelter {{icon:Action}}{{/b}} ({ModData.Tooltips.Relentless("relentless")}) {{b}}Requirements{{/b}} You are wearing your warded mail; {{b}}Effect{{/b}} You position your armor to better protect you. You gain a +2 circumstance bonus to your AC as well as Reflex saves against area effects until the end of your next turn or until you move from your current space or use an attack action, whichever comes first.",
                "You gain access to the {tooltip:armoreffect}armor specialization effects{/} of this signature tool, and the initial benefit grants resistance to all damage dealt by your quarry.")
            .WithOnSheet(values =>
            {
                values.SetProficiency(Trait.HeavyArmor, Proficiency.Trained);
                values.Proficiencies.Autoupgrade(
                [
                    Trait.MediumArmor,
                    Trait.Armor
                    ],
                [Trait.HeavyArmor]);
            })
            .WithOnCreatureHuntingTool(
                ToolId.WardedMail,
                (mail, iMail, trophy, _, qfTool) =>
                {
                    // The warded mail is worn and can't move around or be destroyed,
                    // so it's safe to return if the item isn't found.
                    // Consequently, it's also safe to reuse all of the above data references.
                    if (iMail is null)
                        return null;

                    DamageKind? chosenKind = trophy is not null
                        ? Trophies.GetChosenDamageKind(trophy)
                        : null;
                    
                    // Resistances; Initial Benefit, Reinforced, Specialized Arsenal
                    qfTool.StateCheck = qfThis =>
                    {
                        if (qfThis.Owner.Armor.Item is not { } armor
                            || iMail != armor)
                            return;
                            
                        // Initial Benefit, Specialized Arsenal
                        int ibAmount = 2 + armor.ArmorProperties!.ItemBonus;
                        if (mail.IsSpecialized(qfThis.Owner))
                        {
                            // Resist All to quarry
                            qfThis.Owner.WeaknessAndResistance.AddSpecialResistance(
                                new ResistanceToAllQuarry(ibAmount, qfThis.Owner));

                            #region Armor Specialization

                            if (armor.HasTrait(Trait.MediumArmor) || armor.HasTrait(Trait.HeavyArmor))
                            {
                                if (armor.HasTrait(Trait.Composite))
                                    qfThis.Owner.WeaknessAndResistance.AddResistance(DamageKind.Piercing, 1 + armor.ArmorProperties.ItemBonus);
                                if (armor.HasTrait(Trait.Leather))
                                    qfThis.Owner.WeaknessAndResistance.AddResistance(
                                        DamageKind.Bludgeoning,
                                        1 + armor.ArmorProperties.ItemBonus);
                                if (armor.HasTrait(Trait.Plate))
                                    qfThis.Owner.WeaknessAndResistance.AddResistance(
                                        DamageKind.Slashing,
                                        (armor.HasTrait(Trait.HeavyArmor) ? 2 : 1) + armor.ArmorProperties.ItemBonus);
                                if (armor.HasTrait(Trait.Chain))
                                    qfThis.Owner.AddQEffect(new QEffect()
                                    {
                                        YouAreDealtDamageEvent = async (_, dEvent) =>
                                        {
                                            if (dEvent.CheckResult != CheckResult.CriticalSuccess)
                                                return;
                                            dEvent.ReduceBy(4 + armor.ArmorProperties.ItemBonus,
                                                "Chain armor specialization effect");
                                        }
                                    });
                            }

                            #endregion
                        }
                        else
                            qfThis.Owner.WeaknessAndResistance.AddSpecialResistance(
                                new SpecialResistanceQuarry(
                                    "physical",
                                    (_, kind) => kind.IsPhysical(),
                                    ibAmount,
                                    null,
                                    qfThis.Owner));
                            
                        // Reinforced 
                        if (trophy is not null && chosenKind is not null)
                        {
                            int reinfAmount = 1 + (qfThis.Owner.Level / 2);
                            qfThis.Owner.WeaknessAndResistance.AddResistance(chosenKind.Value, reinfAmount);
                        }
                    };
                    // Slaying Technique
                    qfTool.ProvideActionIntoPossibilitySection = (qfThis, section) =>
                    {
                        if (section.PossibilitySectionId != PossibilitySectionId.ItemActions
                            || qfThis.Owner.Armor.Item is not { } armor
                            || armor != iMail
                            || (qfThis.Owner.FindQEffect(ModData.QEffectIds.ArmoredShelter)
                                is {} shelterQf 
                                && shelterQf.CannotExpireThisTurn))
                            return null;
                            
                        return (ActionPossibility) new CombatAction(
                                qfThis.Owner,
                                ModData.Illustrations.WardedMail,
                                "Armored Shelter",
                                [ModData.ModTrait, ModData.Traits.Relentless],
                                """
                                {i}You position your armor to better protect you.{/i}

                                You gain a +2 circumstance bonus to your AC as well as Reflex saves against area effects until the end of your next turn or until you move from your current space or use an attack action, whichever comes first.
                                """,
                                Target.Self())
                            .WithActionId(ModData.ActionIds.ArmoredShelter)
                            .WithActionCost(1)
                            .WithSoundEffect(SfxName.RaiseShield)
                            .WithEffectOnSelf(async self2 =>
                            {
                                QEffect shelter = new QEffect(
                                        "Armored Shelter",
                                        "You have a +2 circumstance bonus to your AC as well as Reflex saves against area effects.\n\nEnds early if you move from your current space or use an attack action.\n",
                                        ExpirationCondition.Never,
                                        self2,
                                        ModData.Illustrations.WardedMail)
                                    {
                                        Key = "ArmoredShelter",
                                        Tag = self2.Space.TopLeftTile,
                                        Id = ModData.QEffectIds.ArmoredShelter,
                                        BonusToDefenses = (_, action, def) =>
                                        {
                                            if (def is Defense.AC)
                                                return ShelterBonus();
                                            if (def is Defense.Reflex && action?.Target is AreaTarget)
                                                return ShelterBonus();
                                            return null;
                                                
                                            Bonus ShelterBonus () => new Bonus(2, BonusType.Circumstance, "Armored shelter", true);
                                        },
                                        AfterYouTakeAction = async (qfShelter, action) =>
                                        {
                                            if (action.HasTrait(Trait.Attack))
                                                qfShelter.ExpiresAt = ExpirationCondition.Immediately;
                                        },
                                        StateCheck = qfShelter =>
                                        {
                                            if (!ReferenceEquals(qfShelter.Tag, qfShelter.Owner.Space.TopLeftTile))
                                                qfShelter.ExpiresAt = ExpirationCondition.Immediately;
                                        }
                                    }
                                    .WithExpirationAtEndOfSourcesNextTurn(self2, true);
                                self2.AddQEffect(shelter);
                            });
                    };

                    return qfTool;
                },
                [
                    (_, tool, _, trophy, _) =>
                    {
                        if (trophy is null)
                            return null;
                        if (Trophies.GetChosenDamageKind(trophy) is null)
                            return ToolWarning(
                                false,
                                "TROPHY DAMAGE TYPE",
                                $"""
                                 Your {tool.Id.GetNameFromToolId().WithTag("b")} has a trophy reinforcing it, but no damage type was chosen.

                                 This might have been an accident. Ensure that you have reinforced the tool with a damage type. To do so, while in the inventory screen, right-click the designated item with an attached trophy, and click the damage type you want to gain its reinforced benefits for.
                                 """);
                        return null;
                    }
                ]);
    }

    public static FeatlikeChoice[] BloodseekingRunes(ToolId toolId, string key)
    {
        // Bloodseeking Blade, specialized arsenal free rune
        List<ItemName> bladeRunes =
        [
            ItemName.FearsomeRunestone,
            ItemName.ReturningRunestone,
            ItemName.ShiftingRunestone
        ];
        FeatlikeChoice[] choices = bladeRunes
            .Select(RuneToChoice)
            .ToArray();

        return choices;

        FeatlikeChoice RuneToChoice(ItemName rune)
        {
            Item itemTemplate = Items.GetItemTemplate(rune);
            RuneProperties runeProperties = itemTemplate.RuneProperties!;
            
            return new FeatlikeChoice(
                // Technical is just the rune, since this technical seems to not need to
                // be wholly unique from ALL other FeatlikeChoice or selection option.
                // E.g. "FearsomeRunestone"
                toolId.GetNameFromToolId().Replace(" ", "") + rune.ToStringOrTechnical(),
                $"{runeProperties.Prefix.Capitalize().WithTag("i")} property rune")
            {
                Illustration = itemTemplate.Illustration,
                TextCreator = () => $"{{i}}{runeProperties.FlavorText}{{/i}}\n\nAt the start of an encounter, your bloodseeking blade gains the effects of the {rune.ToLink(runeProperties.Prefix).WithTag("i")} property rune. This doesn't count against the number of property runes the weapon may have.",
                Apply = values =>
                {
                    values.Tags.TryAdd(key, rune);
                }
            };
        }
    }

    extension(Items)
    {
        internal static Item CreateHuntingSpike(Creature slayer, ItemName baseWeapon, Trait? consecration = null, Trait? material = null, bool isSpecialized = false)
        {
            Item spike = Items.CreateNew(baseWeapon);
            spike.ProsaicName = "hunting spike (" + spike.BaseItemName.ToStringOrTechnical().ToLower() + ")";
            spike.Illustration = ModData.Illustrations.HuntingSpike;
            spike.Price = 0;
            spike
                .WithExtraTrait(ModData.Traits.HuntingSpike)
                .WithExtraTrait(Trait.EncounterEphemeral)
                .WithExtraTrait(Trait.HandEphemeral);
            if (consecration is not null)
                spike.WithExtraTrait(consecration.Value);
            if (material is not null)
                spike.WithExtraTrait(material.Value);
            spike.WeaponProperties!.ItemBonus = slayer.Level switch
            {
                >= 16 => 3,
                >= 10 => 2,
                >= 2 => 1,
                _ => 0
            };
            spike.WeaponProperties!.DamageDieCount = slayer.Level switch
            {
                >= 19 => 4,
                >= 12 => 3,
                >= 4 => 2,
                _ => 1
            };
            if (isSpecialized)
            {
                if (slayer.Level >= 7)
                    spike.WeaponProperties!.WithAdditionalPersistentDamage(spike.WeaponProperties!.DamageDieCount.ToString(), DamageKind.Bleed);
                if (slayer.Level >= 13)
                    spike.WeaponProperties!.WithAdditionalDamage(spike.WeaponProperties!.DamageDieCount.ToString(), DamageSpirit.Spirit);
            }
            return spike;
        }

        /// <summary>
        /// A helper that creates a basic item for slayer tools.
        /// </summary>
        /// <remarks>
        /// This calls <see cref="ModManager.RegisterNewItemIntoTheShop"/>.
        /// </remarks>
        /// <param name="technicalName">The PascalCase item name without mod-identifying qualifiers. E.g. "ConsecratedPanoply".</param>
        /// <param name="icon">The illustration for the item.</param>
        /// <param name="toolId">The tool ID this item is for.</param>
        /// <param name="kind">The kind of tool this item is for.</param>
        /// <param name="flavorText">The flavor text of the item, if any. Usually derived from the feat or feature that adds the item.</param>
        /// <param name="reinforcedText">The Reinforced entry of the feat or feature associated with this item.</param>
        /// <param name="isWorn">Whether the unique item is a worn item.</param>
        /// <param name="adjustItem">Final adjustments to make to the item, if any.</param>
        /// <returns>The ItemName that was registered with <see cref="ModData.ID_PREPEND"/>+technicalName.</returns>
        internal static ItemName CreateBasicToolItem(
            string technicalName,
            Illustration icon,
            ToolId toolId,
            ToolKind kind,
            string? flavorText,
            string reinforcedText,
            bool isWorn = true,
            Action<Item>? adjustItem = null)
        {
            return ModManager.RegisterNewItemIntoTheShop(
                ModData.ID_PREPEND + technicalName,
                iName =>
                {
                    List<Trait> traits = [ModData.Traits.Slayer];
                    if (isWorn)
                        traits.Add(Trait.Worn);

                    string humanizedName = toolId.GetNameFromToolId().ToLower();
                    
                    Item iTool = new Item(
                            iName, icon, humanizedName.ToLower(),
                            0, 0,
                            traits.ToArray())
                        .WithCanUse((values, item) =>
                            HuntingToolsTag.GetTag(values)?.IsKnown(toolId) == true)
                        .WithItemGreaterGroup(ModData.ItemGreaterGroups.ClassItems)
                        .WithItemGroup("Slayer");

                    if (!reinforcedText.EndsWith('.'))
                        reinforcedText += ".";
                    string rulesText = $"A slayer can designate this item as their {humanizedName} {kind.ToStringOrTechnical()} tool and reinforce it with trophies to gain the following benefits.\n\n{{b}}Reinforced{{/b}} {reinforcedText}";
                    
                    if (flavorText is not null)
                        iTool.WithDescription(flavorText, rulesText);
                    else
                        iTool.WithDescription(rulesText);

                    adjustItem?.Invoke(iTool);

                    return iTool;
                });
        }
    }
    
    extension(Feat toolFeat)
    {
        internal Feat WithExtraTrait(Trait trait)
        {
            toolFeat.Traits.Add(trait);
            return toolFeat;
        }
        
        /// <summary>
        /// Appends OnSheet behavior which adds the given item to your inventory if it doesn't exist.
        /// </summary>
        internal Feat WithFreeInventoryItem(ItemName freeItem)
        {
            return toolFeat
                .WithOnSheet(values =>
                {
                    // Create collection of all inventories, campaign and free play
                    var inventories = new Dictionary<int, Inventory>(values.Sheet.InventoriesByLevel)
                    {
                        { 0, values.Sheet.CampaignInventory }
                    };
                    foreach ((int level, Inventory inv) in inventories)
                    {
                        // Skip inventories that are lower than when you got this feat.
                        if (level < values.CurrentLevel)
                            continue;
                        
                        // Check if you already have the item
                        Item? firstFreeItem = inv.AllItems.FirstOrDefault(item => item.ItemName == freeItem);
                        if (firstFreeItem is not null)
                            continue;
                    
                        // If you don't have the free item, create it
                        firstFreeItem = Items.CreateNew(freeItem);
                        
                        // If your inventory is empty, copy from previous level
                        /*if (inv.IsEmpty
                            && inventories
                                    .Where(kvp => kvp.Key >= 1 && kvp.Key < level && !kvp.Value.IsEmpty)
                                    .Select(kvp => kvp.Value)
                                    .LastOrDefault()
                                is {} prevInv)
                        {
                            inv.BecomeFrom(prevInv);
                        }*/
                        
                        // Only add the item if your inventory isn't empty. This lets
                        // you clear your inventory and copy from previous levels.
                        // Also ensure that if your inventory only contains free items
                        // from slayer, that you can still empty it.
                        if (inv.IsEmpty
                            || inv.AllItems.All(item => item.HasTrait(ModData.Traits.Slayer)))
                            continue;
                        
                        inv.AddAtEndOfBackpack(firstFreeItem);
                    }
                });
        }

        /// <summary>
        /// Add a validation procedure to this tool <see cref="Feat"/>.
        /// </summary>
        /// <remarks>This is performed on spawn using OnCreature. This includes overhead warnings with combat log text if something wasn't found.</remarks>
        /// <param name="toolId">The ID of the tool being validated.</param>
        /// <param name="additionalWarnings">Any additional checks to make, such as the presence of a choice made as part of a trophy. The parameters of these lambdas are: (creature) the slayer with this feat, (tool) the <see cref="HuntingTool"/> linked to this feat, the (iTool?) <see cref="Item"/> designated as that tool, (trophy?) the <see cref="Item"/> that is the tool's reinforced Trophy, (data?) the <see cref="TrophyData"/> of that trophy. If an error is found, return a <see cref="ToolWarning"/> <see cref="QEffect"/>. You can include multiple warnings.</param>
        private Feat WithHuntingToolWarnings(
            ToolId toolId,
            IEnumerable<Func<Creature, HuntingTool, Item?, Item?, TrophyData?,QEffect?>>? additionalWarnings = null)
        {
            return toolFeat.WithOnCreature(self =>
            {
                string toolName = toolId.GetNameFromToolId();
                HuntingTool? tool = HuntingToolsTag.GetTool(self, toolId);
                Item? iTool = tool is not null
                    // PETR: BaseArmor is not included in AllItems
                    ? self.AllItems.Union([self.BaseArmor]).WhereNotNull().FirstOrDefault(tool.IsMyTool)
                    : null;
                Item? trophy = iTool is not null
                    ? Trophies.GetTrophy(iTool)
                    : null;
                TrophyData? data = trophy; // Implicit conversion
                
                // These errors are logically sequential. If one is found,
                // there is no reason to overhead nor log the others.
                // The last three aren't, but getting any one warning is
                // useful as I will end up finding out the bug that is causing
                // the others for the same trophy, if any are found.
                if (tool == null)
                {
                    self.AddQEffect(ToolWarning(
                        true,
                        toolName,
                        $$"""
                          Your {{toolName.WithTag("b")}} Hunting Tool was not found on your character sheet.

                          This error means that even though you have the signature tool choice or the class feat that grants this tool, it's not being properly saved and wasn't found.

                          This isn't supposed to be possible. If you see this error, please report it immediately to the {link:https://steamcommunity.com/sharedfiles/filedetails/?id=3715781137}Slayer Class{/} mod page.
                          """));
                }
                else if (iTool == null)
                {
                    self.AddQEffect(ToolWarning(
                        false,
                        toolName,
                        $"""
                         The Item designated as your {toolName.WithTag("b")} was not found in your hands or in your inventory at the start of combat.

                         This might have been an accident. You can designate a tool by right-clicking an item that is appropriate to the tool, then clicking the designate option.
                         """));
                }
                else if (trophy == null)
                {
                    self.AddQEffect(ToolWarning(
                        false,
                        "TROPHY",
                        $"""
                         Your {toolName.WithTag("b")} Item does not have a Trophy Item reinforcing it at the start of combat.

                         This might have been an accident. Ensure you have a trophy attached to the item which is designated as your {toolName.WithTag("b")}. You can reinforce your hunting tool (attach a trophy to it) by clicking and dragging a trophy onto the item.

                         If your hunting tool requires you to make certain choices (such as choosing a damage type from the trophy), be sure to right-click the item after attaching it to do so.
                         """));
                }
                else if (data == null)
                {
                    self.AddQEffect(ToolWarning(
                        true,
                        "TROPHY DATA",
                        $$"""
                          The Item representing your {{toolName.WithTag("b")}} Hunting Tool has a Trophy ({{trophy.Name}}) Item attached, but no trophy data was found.

                          This isn't supposed to be possible. If you see this error, please report it immediately to the {link:https://steamcommunity.com/sharedfiles/filedetails/?id=3715781137}Slayer Class{/} mod page.
                          """));
                }
                else if (data.Kinds.Count == 0)
                {
                    self.AddQEffect(ToolWarning(
                        true,
                        "TROPHY DAMAGE TYPE",
                        $$"""
                          Your {{toolName.WithTag("b")}} has a trophy reinforcing it, but the trophy contains no damage types.

                          This isn't supposed to be possible, as any creature incapable of dealing any damage shouldn't be a valid creature to mark (because it would be something like an inanimate object or hazard); and if it can deal any damage, it should have been found. If you see this error, please report it immediately to the {link:https://steamcommunity.com/sharedfiles/filedetails/?id=3715781137}Slayer Class{/} mod page.
                          """));
                }
                else if (data.Traits.Count == 0)
                {
                    self.AddQEffect(ToolWarning(
                        true,
                        "TROPHY TRAITS",
                        $$"""
                          Your {{toolName.WithTag("b")}} has a trophy reinforcing it, but the trophy contains no traits.

                          This isn't supposed to be possible, as it's virtually impossible for a creature to not have a single valid trait. If you see this error, please report it immediately to the {link:https://steamcommunity.com/sharedfiles/filedetails/?id=3715781137}Slayer Class{/} mod page.
                          """));
                }
                else if (data.Traditions.Count == 0)
                {
                    self.AddQEffect(ToolWarning(
                        true,
                        "TROPHY TRADITIONS",
                        $$"""
                          Your {{toolName.WithTag("b")}} has a trophy reinforcing it, but the trophy contains no traditions.

                          This isn't supposed to be possible, as the default tradition is Occult. If you see this error, please report it immediately to the {link:https://steamcommunity.com/sharedfiles/filedetails/?id=3715781137}Slayer Class{/} mod page.
                          """));
                }

                // Don't call the additional warnings if you can't even find the tool.
                if (tool is null || additionalWarnings is null)
                    return;

                foreach (var warning in additionalWarnings)
                {
                    if (warning.Invoke(self, tool, iTool, trophy, data) is { } qfWarn)
                        self.AddQEffect(qfWarn);
                }
            });
        }

        /// <summary>
        /// Adds a standard QEffect to apply the effects of a hunting tool.
        /// </summary>
        /// <remarks>
        /// This calls <see cref="WithHuntingToolWarnings"/> first. If the <see cref="HuntingTool"/> is not found, no effect is applied. With the adjustment function, you can safely reuse the instance of <see cref="HuntingTool"/>. However, depending on the tool, you may need to return null if the item (or trophy, or trophy data) isn't found or constantly check for their presence in various QEffect functions.
        /// </remarks>
        /// <param name="toolId">The ID of the tool being validated.</param>
        /// <param name="adjustQf">Adjustments to make to the QEffect being applied to the slayer. <see cref="QEffect.Owner"/> is already set. Arguments in order: the slayer CREATURE, the HUNTING TOOL from this feat, the designated ITEM tool, the trophy ITEM on that tool, the TROPHYDATA from that trophy, and the QEffect being to adjust. Return this QEffect after adjusting it, or return null if there's an error to avoid.</param>
        /// <param name="additionalWarnings">This parameter is passed into <see cref="WithHuntingToolWarnings"/>. See explanation there.</param>
        internal Feat WithOnCreatureHuntingTool(
            ToolId toolId,
            Func<HuntingTool, Item?, Item?, TrophyData?, QEffect, QEffect?> adjustQf,
            IEnumerable<Func<Creature, HuntingTool, Item?, Item?, TrophyData?,QEffect?>>? additionalWarnings = null)
        {
            return toolFeat
                .WithHuntingToolWarnings(toolId, additionalWarnings)
                .WithOnCreature(self =>
                {
                    (HuntingTool? tool, Item? iTool, Item? trophy, TrophyData? data) = GetFullHuntingToolData(self, toolId);
                    if (tool is null)
                        return;
                    
                    QEffect? toolQf = adjustQf(
                        tool, iTool, trophy, data,
                        new QEffect()
                        {
                            // Debugging identifier
                            Name = $"[HUNTING TOOL: {toolId.GetNameFromToolId().ToUpper()}]",
                            Owner = self,
                        });
                    
                    self.AddQEffect(toolQf);
                });
        }

        /// <summary>
        /// Appends Bloodseeking Blade effect logic. Used for both Bloodseeking Blade and Paired Bloodseeker.
        /// </summary>
        /// <param name="toolId">The specific tool gaining these benefits.</param>
        /// <param name="runestoneValuesKey">The unique CalculatedCharacterSheetValues.Tags key for the rune you get with the specialized arsenal benefits.</param>
        /// <param name="fullerDie">The damage die size to use for the Bloody Fuller reinforced benefits.</param>
        internal Feat WithOnCreatureBloodseeking(ToolId toolId, string runestoneValuesKey, Dice fullerDie)
        {
            return toolFeat
                .WithOnCreatureHuntingTool(
                    toolId,
                    (bloodTool, _,_,_, qfTool) =>
                    {
                        string toolName = toolId.GetNameFromToolId();
                        
                        // Initial Benefit:
                        // Bypassing resistances doesn't have access to the calculated damage event.
                        // As a result, it's not possible to only apply once to the greatest resistance.
                        // This implementation only ever bypasses at most the amount you can bypass for
                        // a single action that's getting resisted.

                        // Use the value to track the amount resisted so far
                        qfTool.HideValue = true;
                        qfTool.IgnoreAmountOfResistanceAgainstYourActions = (qfBlood, action, dk, defender, resist) =>
                        {
                            // Damage dealt by Strikes with my bloodseeking blade
                            if (!action.HasTrait(Trait.Strike)
                                || action.Item is null
                                || !Slayer.IsMyQuarry(qfBlood.Owner, defender)
                                || HuntingTools.GetMyItemTool(qfBlood.Owner, toolId)
                                    is not { } iBlood
                                || iBlood == action.Item)
                                return 0;

                            // Must be physical if you don't have the specialized benefit
                            if (!bloodTool.IsSpecialized(qfBlood.Owner) && !dk.IsPhysical())
                                return 0;

                            // The amount I want to bypass
                            int bypass = 1 + action.Item.WeaponProperties!.DamageDieCount;

                            // The Tag stores the action being processed so that it doesn't over-apply
                            if (qfBlood.Tag is not CombatAction taggedAction
                                || taggedAction != action)
                            {
                                qfBlood.Tag = action; // Start resisting this action
                                qfBlood.Value = 0; // None resisted so far
                            }
                            else
                                // Reduced by the amount bypassed so far
                                bypass = Math.Max(bypass - qfBlood.Value, 0);

                            // Increment the total resisted, capped to the most that was resisted this time
                            qfBlood.Value += Math.Min(bypass, resist);

                            return bypass;
                        };
                        // Slaying technique
                        qfTool.ProvideStrikeModifierIncludingForThrownStrike = (item, thrown) =>
                        {
                            if (GetMyItemTool(qfTool.Owner, toolId) is not { } iBlood
                                || item != iBlood)
                                return null;

                            CombatAction honedStrike = StrikeRules.CreateStrike(
                                    qfTool.Owner,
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
                                //.WithIllustration(ModData.Illustrations.BloodseekingBlade)
                                .WithStrikeNameAndIllustrationChange2(
                                    "Honed Strike",
                                    IllustrationName.TargetSheet,
                                    thrown,
                                    item)
                                .WithActionCost(2)
                                .With(ca =>
                                {
                                    ca.Description = StrikeRules.CreateBasicStrikeDescription2(ca.StrikeModifiers,
                                        "You gain a +2 circumstance bonus to the attack roll and ignore your target's Concealed condition (but not the Hidden condition).");
                                    ca.ShortDescription += ", and ignore the Concealed condition";
                                    ca.Traits = new Traits([ModData.ModTrait, ..ca.Traits.ToList()], ca);
                                });

                            return honedStrike;
                        };
                        // Reinforced benefit
                        qfTool.StartOfYourPrimaryTurn = async (qfBlood, me) =>
                        {
                            if (GetMyItemTool(qfBlood.Owner, toolId) is not { } iBlood
                                || Trophies.GetTrophy(iBlood) is not { } trophy
                                || Trophies.GetChosenDamageKind(trophy) is not { } chosenKind)
                                return;

                            int numDice = qfBlood.Owner.Level >= 19 ? 3 : qfBlood.Owner.Level >= 11 ? 2 : 1;
                            string dieSize = fullerDie.ToString().ToLower();
                            me.AddQEffect(new QEffect(
                                $"Reinforced Fuller ({toolName})",
                                $"The first Strike with your {toolName.ToLower()} deals an extra {numDice + dieSize} damage.",
                                ExpirationCondition.ExpiresAtStartOfYourTurn,
                                me,
                                ModData.Illustrations.BloodseekingBlade)
                            {
                                AddExtraKindedDamageOnStrike = (action, target) =>
                                {
                                    if (action.Item is null || iBlood != action.Item)
                                        return null;
                                    return new KindedDamage(
                                        DiceFormula.FromText(numDice + dieSize, "Bloody fuller—Reinforced trophy"),
                                        chosenKind);
                                },
                                AfterYouTakeAction = async (qfFuller, action) =>
                                {
                                    if (action.HasTrait(Trait.Strike)
                                        && iBlood == action.Item)
                                        qfFuller.ExpiresAt = ExpirationCondition.Immediately;
                                }
                            });
                        };
                        // Specialized Arsenal, critical specialization
                        qfTool.YouHaveCriticalSpecialization = (qfBlood, item, _, _) =>
                            bloodTool.IsMyTool(item)
                            && bloodTool.IsSpecialized(qfBlood.Owner);
                        // Specialized Arsenal, free rune
                        qfTool.StartOfCombat = async qfBlood =>
                        {
                            if (!(qfBlood.Owner.PersistentCharacterSheet?.Calculated.Tags.TryGetValue(
                                    runestoneValuesKey, out object? tryRune) ?? false)
                                || tryRune is not ItemName iRune)
                                return;

                            foreach (Item heldItem in qfBlood.Owner.HeldItems)
                            {
                                Item rune = Items.CreateNew(iRune);
                                RuneProperties runeProperties = rune.RuneProperties!;
                                if (runeProperties.CanBeAppliedTo?.Invoke(rune, heldItem) == null)
                                {
                                    heldItem.Runes.Add(rune);
                                    runeProperties.ApplyRuneOntoItem(rune, heldItem);
                                }
                            }
                        };

                        return qfTool;
                    },
                    [
                        (_, tool, _, trophy, _) =>
                        {
                            if (trophy is null)
                                return null;
                            if (Trophies.GetChosenDamageKind(trophy) is null)
                                return HuntingTools.ToolWarning(
                                    false,
                                    "TROPHY DAMAGE TYPE",
                                    $"""
                                     Your {tool.Id.GetNameFromToolId().WithTag("b")} has a trophy reinforcing it, but no damage type was chosen.

                                     This might have been an accident. Ensure that you have reinforced the tool with a damage type. To do so, while in the inventory screen, right-click the designated item with an attached trophy, and click the damage type you want to gain its reinforced benefits for.
                                     """);
                            return null;
                        }
                    ]);
        }
    }

    /// <summary>
    /// Find the Item on a slayer that they have designated as the given hunting tool.
    /// </summary>
    /// <remarks>
    /// Also returns null if the tool can't be found on the Creature. Use <see cref="GetMyItemTool(Creature, HuntingTool)"/> if you have a known non-null HuntingTool reference.
    /// </remarks>
    public static Item? GetMyItemTool(Creature slayer, ToolId toolId)
    {
        // Verify that you actually know the tool with this ID.
        HuntingTool? tool = HuntingToolsTag.GetTool(slayer, toolId);
        return tool is null
            ? null
            : GetMyItemTool(slayer, tool);
    }

    /// <summary>
    /// Find the Item on a slayer that they have designated as the given hunting tool.
    /// </summary>
    public static Item? GetMyItemTool(Creature slayer, HuntingTool tool)
    {
        // Find an item you possess with this designation.
        Item? iTool = slayer.AllItems.FirstOrDefault(tool.IsMyTool);
        return iTool;
    }

    /// <summary>
    /// Gets <see cref="TrophyData"/> from an <see cref="Item"/> that is a potential designated <see cref="HuntingTool"/>.
    /// </summary>
    public static TrophyData? GetTrophyDataOnItemTool(Item? iTool)
    {
        if (iTool is null)
            return null;
        Item? trophy = Trophies.GetTrophy(iTool);
        TrophyData? data = trophy;
        return data;
    }

    /// <summary>
    /// Gets a Hunting Tool, its associated Item, its reinforced Trophy, and the Trophy's data on a slayer Creature.
    /// </summary>
    public static (HuntingTool? Tool, Item? iTool, Item? Trophy, TrophyData? TrophyData)
        GetFullHuntingToolData(Creature slayer, ToolId toolId)
    {
        HuntingTool? tool = HuntingToolsTag.GetTool(slayer, toolId);
        Item? iTool = tool is not null
            // PETR: BaseArmor is not included in AllItems
            ? slayer.AllItems.Union([slayer.BaseArmor]).WhereNotNull().FirstOrDefault(tool.IsMyTool)
            : null;
        Item? trophy = iTool is not null
            ? Trophies.GetTrophy(iTool)
            : null;
        TrophyData? data = trophy;
        
        if (data is not null
            && (data.Kinds.Count == 0
                || data.Traits.Count == 0
                || data.Traditions.Count == 0))
            data = null;
        
        return (tool, iTool, trophy, data);
    }

    /// <summary>
    /// Gets a Hunting Tool, its associated Item, its reinforced Trophy, and the Trophy's data on a slayer character sheet from the given inventory.
    /// </summary>
    /// <seealso cref="GetFullHuntingToolData(Creature, ToolId)"/>
    public static (HuntingTool? Tool, Item? iTool, Item? Trophy, TrophyData? TrophyData)
        GetFullHuntingToolData(CalculatedCharacterSheetValues values, Inventory inventory, ToolId toolId)
    {
        HuntingTool? tool = HuntingToolsTag.GetTool(values, toolId);
        Item? iTool = tool is not null
            ? inventory.AllItems.FirstOrDefault(item => tool.IsMyTool(item))
            : null;
        Item? trophy = iTool is not null
            ? Trophies.GetTrophy(iTool)
            : null;
        TrophyData? data = trophy;
        
        if (data is not null
            && (data.Kinds.Count == 0
                || data.Traits.Count == 0
                || data.Traditions.Count == 0))
            data = null;

        return (tool, iTool, trophy, data);
    }

    /// <summary>
    /// Gets whether the given <see cref="Item"/> is a <see cref="HuntingTool"/> of any kind.
    /// </summary>
    public static bool IsATool(Item item)
    {
        return item.ItemModifications.Any(mod =>
            mod.Kind == HuntingTools.ToolDesignation);
    }

    /// <summary>
    /// Gets the <see cref="ToolId"/> of the given item, if any.
    /// </summary>
    public static ToolId? GetToolIdOnItemTool(Item iTool)
    {
        return iTool.ItemModifications
            .FirstOrDefault(mod =>
                mod.Kind == HuntingTools.ToolDesignation)
            ?.Tag is string tag
            ? Enum.Parse<ToolId>(tag)
            : null;
    }

    /// <summary>
    /// This QEffect triggers a logged overhead message at the start of combat.
    /// </summary>
    /// <remarks>
    /// Add this to a slayer when something isn't found during the character-building process that should be there for proper function of the class.
    /// </remarks>
    /// <param name="isError">Whether the warning is actually an error for a situation that shouldn't occur.</param>
    /// <param name="notFoundWhat">A brief title of what wasn't found. This fills in the blank part of: the "*__ NOT FOUND*" overhead, the "ERROR/WARNING: __ not found on [character name]." log description, and the "ERROR/WARNING: __ NOT FOUND" log title.</param>
    /// <param name="details">A full description of the warning. If this is an error, you might want to include a paragraph at the end that reads, "This isn't supposed to be possible. If you see this error, please report it immediately."</param>
    public static QEffect ToolWarning(bool isError, string notFoundWhat, string details)
    {
        return new QEffect()
        {
            StartOfCombat = async qfThis =>
            {
                qfThis.Owner.Overhead(
                    $"*{notFoundWhat.Capitalize()} NOT FOUND*",
                    Color.Red,
                    $"{(isError ? "ERROR".WithColor("Red") : "WARNING".WithColor("Orange"))}: {notFoundWhat.WithTag("b")} not found on {qfThis.Owner.ToColoredName()}.",
                    $"{(isError ? "ERROR" : "WARNING")}: {notFoundWhat.Capitalize()} NOT FOUND",
                    details);
                qfThis.ExpiresAt = ExpirationCondition.Immediately;
            }
        };
    }
}