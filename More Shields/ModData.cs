using System;
using Dawnsbury.Audio;
using Dawnsbury.Core;
using Dawnsbury.Core.CombatActions;
using Dawnsbury.Core.Mechanics;
using Dawnsbury.Core.Mechanics.Enumerations;
using Dawnsbury.Core.Mechanics.Treasure;
using Dawnsbury.Display.Illustrations;
using Dawnsbury.IO;
using Dawnsbury.Modding;
using Microsoft.Xna.Framework;

namespace Dawnsbury.Mods.MoreShields;

public static class ModData
{
    public const string ID_PREPEND = "MoreShields.";

    public static Trait ModTrait;
    
    public static void LoadData()
    {
        ModTrait = ModManager.ModBeingLoadedTrait!.Value; // Cannot be null at this time
        
        BooleanOptions.Initialize();
        ItemGreaterGroups.Initialize();
        QEffectIds.Initialize();
        RuneKinds.Initialize();
        
        // Trait Modification //
        TraitProperties tShieldProperties = Trait.TowerShield.GetTraitProperties();
        TraitExtensions.TraitProperties[Trait.TowerShield] = new TraitProperties(
            tShieldProperties.HumanizedName,
            false, /*tShieldProperties.Relevant,*/
            null,
            tShieldProperties.RelevantForShortBlock);
        
        TraitProperties shieldProperties = Trait.Shield.GetTraitProperties();
        TraitExtensions.TraitProperties[Trait.Shield] = new TraitProperties(
            shieldProperties.HumanizedName,
            shieldProperties.Relevant,
            $"You can use this item to {Tooltips.ActionRaiseAShield("Raise a Shield {icon:Action}")}. If you score a crit and have unlocked {{tooltip:criteffect}}critical specialization effects{{/}} for this weapon: Push the target 5 feet.",
            shieldProperties.RelevantForShortBlock,
            shieldProperties.BackgroundColor,
            shieldProperties.WhiteForeground,
            shieldProperties.IsFeatOnlyTrait);
    }

    /// <summary>
    /// Keeps the options registered with <see cref="ModManager.RegisterBooleanSettingsOption"/>. To read the registered options, use <see cref="PlayerProfile.IsBooleanOptionEnabled(string)"/>.
    /// </summary>
    public static class BooleanOptions
    {
        public static string ShieldsDontTakeDamage = null!;
        public static string PerformAugmentationCheck = null!;
        
        internal static void Initialize()
        {
            ShieldsDontTakeDamage = RegisterBooleanOption(
                ID_PREPEND+"ShieldsDontTakeDamage",
                "More Shields: Shields Don't Take Damage",
                "Enabling this option prevents shields from taking damage and being broken by {b}Shield Block {icon:Reaction}{/b}.",
                false);
            PerformAugmentationCheck = RegisterBooleanOption(
                ID_PREPEND+"PerformAugmentationCheck",
                "More Shields: Perform Obsolete Augmentation Check",
                """
                (Requires Restart)
                
                Every player character has their items searched to find obsolete Shield Augmentation items and warn the user to update their character sheet.

                Once you've corrected your characters to no longer possess out-dated Shield Augmentations, you can disable this to (slightly) improve performance.
                """,
                true);
        }
        
        /// <summary>
        /// Functions as <see cref="ModManager.RegisterBooleanSettingsOption"/>, but also returns the technicalName.
        /// </summary>
        /// <returns>(string) The technical name for the option.</returns>
        private static string RegisterBooleanOption(
            string technicalName,
            string caption,
            string longDescription,
            bool defaultValue)
        {
            ModManager.RegisterBooleanSettingsOption(technicalName, caption, longDescription, defaultValue);
            return technicalName;
        }
    }

    public static class Illustrations
    {
        public const string MOD_FOLDER = "MoreShieldsAssets/";
        
        public static readonly Illustration DdSun = new ModdedIllustration(MOD_FOLDER+"PatreonSunTransparent.png");
        public static readonly Illustration Skyrider = new ModdedIllustration(MOD_FOLDER+"Koba Skyrider x20 (Head Square).png");
        
        public static readonly Illustration ShieldBlock = new ModdedIllustration(MOD_FOLDER+"shield_block.png");
        public static readonly Illustration ReactiveShield = new ModdedIllustration(MOD_FOLDER+"reactive_shield.png");
        
        public static readonly Illustration Buckler = new ModdedIllustration(MOD_FOLDER+"buckler.png");
        public static readonly Illustration MeteorShield = new ModdedIllustration(MOD_FOLDER+"frisbee2.png");
        public static readonly Illustration FortressShield = new ModdedIllustration(MOD_FOLDER+"shield.png");
        public static readonly Illustration HeavyRondache = new ModdedIllustration(MOD_FOLDER+"buckler 2.png");
        public static readonly Illustration CastersTarge = new ModdedIllustration(MOD_FOLDER+"shield (2).png");
        public static readonly Illustration ShieldPlating = new ModdedIllustration(MOD_FOLDER+"steel.png");
        public static readonly Illustration ShieldAugmentation = new ModdedIllustration(MOD_FOLDER+"repair.png");
    }

    public static class ItemGreaterGroups
    {
        public static ItemGreaterGroup ShieldModifications;
        public static ItemGreaterGroup PlatedShields;
        
        internal static void Initialize()
        {
            ShieldModifications = ModManager.SafelyRegisterEnumMember<ItemGreaterGroup>("Shield modifications");
            PlatedShields = ModManager.SafelyRegisterEnumMember<ItemGreaterGroup>("Plated shields");
        }
    }

    public static class ItemNames
    {
        #region Shields
        
        public static ItemName Buckler;
        public static ItemName CastersTarge; // TV
        public static ItemName HeavyRondache; // TV
        public static ItemName MeteorShield; // TV
        public static ItemName FortressShield; // TV
        
        #endregion
        
        #region Item Modifications
        
        public static ItemName SturdyShieldPlatingMinor;
        public static ItemName SturdyShieldPlatingLesser;
        public static ItemName SturdyShieldPlatingModerate;
        public static ItemName SturdyShieldPlatingGreater;
        public static ItemName SturdyShieldPlatingMajor;
        public static ItemName SturdyShieldPlatingSupreme;

        public static ItemName ShieldAugmentationBackswing; // GB
        public static ItemName ShieldAugmentationForceful; // GB
        public static ItemName ShieldAugmentationDisarm; // GB
        public static ItemName ShieldAugmentationShove; // GB
        public static ItemName ShieldAugmentationTrip; // GB
        public static ItemName ShieldAugmentationVersatileP; // GB
        public static ItemName ShieldAugmentationVersatileS; // GB
        
        // Old Augmentations
        public static ItemName ShieldAugmentationManeuverable; // GB
        public static ItemName ShieldAugmentationVersatile; // GB

        #endregion
    }

    public static class QEffectIds
    {
        public static QEffectId BonusToHardness;
        public static QEffectId CastersTargeUsed;
        public static QEffectId BrokenShield;
        public static QEffectId CanRaiseBrokenShields;
        
        internal static void Initialize()
        {
            BonusToHardness = ModManager.SafelyRegisterEnumMember<QEffectId>("BonusToHardness");
            CastersTargeUsed = ModManager.SafelyRegisterEnumMember<QEffectId>("CastersTargeUsed");
            BrokenShield = ModManager.SafelyRegisterEnumMember<QEffectId>("BrokenShield");
            CanRaiseBrokenShields = ModManager.SafelyRegisterEnumMember<QEffectId>("CanRaiseBrokenShields");
        }
    }

    public static class RuneKinds
    {
        public static RuneKind ShieldPlating;
        public static RuneKind ShieldAugmentation;
        public static RuneKind ShieldAugmentationOneTraitOnly;
        public static RuneKind ShieldAugmentationDisarm;
        public static RuneKind ShieldAugmentationShove;
        public static RuneKind ShieldAugmentationTrip;
        public static RuneKind ShieldAugmentationVersatileP;
        public static RuneKind ShieldAugmentationVersatileS;
        
        internal static void Initialize()
        {
            ShieldPlating = ModManager.SafelyRegisterEnumMember<RuneKind>("ShieldPlating");
            ShieldAugmentation = ModManager.SafelyRegisterEnumMember<RuneKind>("ShieldAugmentation");
            ShieldAugmentationOneTraitOnly = ModManager.SafelyRegisterEnumMember<RuneKind>("ShieldAugmentationOneTraitOnly");
            ShieldAugmentationDisarm = ModManager.SafelyRegisterEnumMember<RuneKind>("ShieldAugmentationDisarm");
            ShieldAugmentationShove = ModManager.SafelyRegisterEnumMember<RuneKind>("ShieldAugmentationShove");
            ShieldAugmentationTrip = ModManager.SafelyRegisterEnumMember<RuneKind>("ShieldAugmentationTrip");
            ShieldAugmentationVersatileP = ModManager.SafelyRegisterEnumMember<RuneKind>("ShieldAugmentationVersatileP");
            ShieldAugmentationVersatileS = ModManager.SafelyRegisterEnumMember<RuneKind>("ShieldAugmentationVersatileS");
        }
    }
    
    public static class SfxNames
    {
        public static readonly SfxName ShieldBlockWoodenImpact = ModManager.RegisterNewSoundEffect("MoreShieldsAssets/impactwood14 (quieter).mp3.flac");
    }

    public static class Tooltips
    {
        public static readonly Func<string, string> ActionRaiseAShield = RegisterTooltipInserter(
            ID_PREPEND+"Actions.RaiseAShield",
            """
            {b}Raise a Shield {icon:Action}{/b}
            (Requires you wield a shield)
            You position your shield to protect yourself. When you have Raised a Shield, you gain its listed circumstance bonus to AC. Your shield remains raised until the start of your next turn.
            """);

        public static readonly Func<string, string> ActionShieldBlock = RegisterTooltipInserter(
            ID_PREPEND+"Actions.ShieldBlock",
            """
            {b}Shield Block {icon:Reaction}{/b}
            {i}Level 1 General feat{/i}
            {b}Trigger{/b} While you have your shield raised, you would take damage from a physical attack.
            {b}Effect{/b} Your shield prevents you from taking an amount of damage up to the shield’s Hardness. You and the shield take any remaining damage, possibly breaking the shield.

            {icon:YellowWarning} You must learn this feat to use Shield Block. Some characters, such as fighters, start with it for free.
            """);
        
        /// <summary>
        /// Registers a tooltip, then returns a function that can be used to insert the tooltip with any arbitrary text.
        /// </summary>
        /// <param name="tooltipName">The registered name of the tooltip.</param>
        /// <param name="tooltipDescription">The body text of the tooltip.</param>
        /// <returns>(Func[string, string]) A function which takes in the text to insert, and returns a tooltip with the passed text.</returns>
        public static Func<string, string> RegisterTooltipInserter(string tooltipName, string tooltipDescription)
        {
            ModManager.RegisterInlineTooltip(tooltipName, tooltipDescription);
            return input => "{tooltip:" + tooltipName + "}" + input + "{/}";
        }
    }
    
    public static class Traits
    {
        /// Hidden technical trait. A light shield grants +1 to AC when raised.
        public static readonly Trait LightShield = ModManager.RegisterTrait(
            "LightShield",
            new TraitProperties("Light Shield", false));
        
        /// Hidden technical trait. A medium shield grants a +2 to AC when raised.
        public static readonly Trait MediumShield = ModManager.RegisterTrait(
            "MediumShield",
            new TraitProperties("Medium Shield", false));
        
        /// Hidden technical trait. A heavy shield grants a +3 to AC when raised.
        public static readonly Trait HeavyShield = ModManager.RegisterTrait(
            "HeavyShield",
            new TraitProperties("Heavy Shield", false));
        
        /// A cover shield allows you to take cover behind it to gain a +4 to AC.
        public static readonly Trait CoverShield = ModManager.RegisterTrait(
            "CoverShield",
            new TraitProperties(
                "Cover Shield", true,
                "While this shield is raised, you can Take Cover to increase its bonus to AC to +4.")
            {
                RelevantForItemBlock = true
            });
        
        /// A worn shield doesn't occupy a hand, but is usually also a light shield and cannot always be raised.
        public static readonly Trait WornShield = ModManager.RegisterTrait(
            "WornShield",
            new TraitProperties(
                "Worn Shield", true,
                "This shield doesn't occupy your hands, but you can't raise it unless you have a free hand or have a hand that's not wielding a weapon.")
                {
                    BackgroundColor = Color.BurlyWood
                });
            
        public static readonly Trait Hefty14 = ModManager.RegisterTrait(
            "Hefty14", 
            new TraitProperties(
                "Hefty 14",
                true,
                "Raising a Shield with the Hefty trait takes more effort, costing an extra action if your Strength score is below the number with the trait."/*,
                false,
                Color.BurlyWood,
                false,
                false*/));

        /// <summary>
        /// Hidden technical trait. An item with this trait has been modified with a shield augmentation and shouldn't reduce its damage die size more than once.
        /// </summary>
        public static readonly Trait AugmentedShield = ModManager.RegisterTrait(
            "AugmentedShield",
            new TraitProperties(
                "AugmentedShield", false));

        /// <summary>
        /// An item with RunestoneProperties that possesses this trait should use <see cref="ShieldModifications.WithAttachedItemCanBeAppliedTo"/> to prevent multiple attachments from being applied to the same item.
        /// </summary>
        public static readonly Trait Attachment = ModManager.RegisterTrait(
            "Attachment",
            new TraitProperties(
                "Attachment", true,
                "This item isn't used on its own, but instead is attached to another item.\n\nDrag this over the required item to attach this onto that item.",
                false,
                Color.BurlyWood,
                false,
                false));
        
        #region Items
        public static readonly Trait FortressShield = ModManager.RegisterTrait("FortressShield",
            new TraitProperties("Fortress Shield", false/*true, "You have an additional -10 speed penalty when wielding this shield."*/));
        public static readonly Trait Buckler = ModManager.RegisterTrait("Buckler",
            new TraitProperties("Buckler", false/*true, "This shield doesn't occupy your hands, but you can't raise it unless you have a free hand or have a hand that's not wielding a weapon."*/));
        public static readonly Trait MeteorShield = ModManager.RegisterTrait("MeteorShield",
            new TraitProperties("Meteor Shield", false/*true, "This shield compromises some of its sturdiness to gain the Thrown 30 ft. trait."*/));
        public static readonly Trait HeavyRondache = ModManager.RegisterTrait("HeavyRondache",
            new TraitProperties("Heavy Rondache", false/*true, "This shield compromises some of its sturdiness to gain the Thrown 30 ft. trait."*/));
        public static readonly Trait CastersTarge = ModManager.RegisterTrait("CastersTarge",
            new TraitProperties("Caster's Targe", false/*true, "This shield compromises some of its sturdiness to gain the Thrown 30 ft. trait."*/));
        #endregion
    }
}