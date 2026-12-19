using Dawnsbury.Core;
using Dawnsbury.Core.CharacterBuilder.Feats;
using Dawnsbury.Core.CombatActions;
using Dawnsbury.Core.Mechanics;
using Dawnsbury.Core.Mechanics.Enumerations;
using Dawnsbury.Core.Possibilities;
using Dawnsbury.Display.Illustrations;
using Dawnsbury.IO;
using Dawnsbury.Modding;

namespace Dawnsbury.Mods.MoreBasicActions;

public static class ModData
{
    public const string ID_PREPEND = "MoreBasicActions.";
    
    public static Trait ModTrait;
    
    public static void LoadData()
    {
        ModTrait = ModManager.ModBeingLoadedTrait!.Value;
        ActionIds.Initialize();
        BooleanOptions.Initialize();
        PossibilitySectionIds.Initialize();
        QEffectIds.Initialize();
        SubmenuIds.Initialize();
    }

    public static class ActionIds
    {
        public static ActionId PrepareToAid;
        public static ActionId AidReaction;
        public static ActionId Ready;
        public static ActionId HelpUp;
        public static ActionId Repair;
        public static ActionId LongJump;
        public static ActionId Reposition;
        public static ActionId Refocus;
        
        public static void Initialize()
        {
            PrepareToAid = ModManager.SafelyRegisterEnumMember<ActionId>("PrepareToAid");
            AidReaction = ModManager.SafelyRegisterEnumMember<ActionId>("AidReaction");
            Ready = ModManager.SafelyRegisterEnumMember<ActionId>("Ready");
            HelpUp = ModManager.SafelyRegisterEnumMember<ActionId>("HelpUp");
            Repair = ModManager.SafelyRegisterEnumMember<ActionId>("Repair");
            LongJump = ModManager.SafelyRegisterEnumMember<ActionId>("LongJump");
            Reposition = ModManager.SafelyRegisterEnumMember<ActionId>("Reposition");
            Refocus = ModManager.SafelyRegisterEnumMember<ActionId>("Refocus");
        }
    }
    
    /// <summary>
    /// Keeps the options registered with <see cref="ModManager.RegisterBooleanSettingsOption"/>. To read the registered options, use <see cref="PlayerProfile.Instance.IsBooleanOptionEnabled(string)"/>.
    /// </summary>
    public static class BooleanOptions
    {
        /// <summary>Allow untrained Prepare to Aid actions.</summary>
        public static string UntrainedAid = null!;
        /// <summary>Lower the DC for the Aid reaction.</summary>
        public static string AidDCIs15 = null!;
        /// <summary>Add the Drop Prone action to the action bar.</summary>
        public static string AllowDropProne = null!;
        /// <summary>Makes the Help Up action not treat the target as moving.</summary>
        public static string HelpUpIsNotMove = null!;
        /// <summary>Move the Aid and Ready actions into submenus.</summary>
        public static string AidAndReadyInSubmenus = null!;
        
        public static void Initialize()
        {
            UntrainedAid = RegisterBooleanOption(
                ID_PREPEND+"UntrainedAid",
                "More Basic Actions: Untrained Prepare to Aid",
                "Enable untrained Prepare to Aid options when choosing what skills to prepare to aid.",
                false);
            AidDCIs15 = RegisterBooleanOption(
                ID_PREPEND+"AidDCIs15",
                "More Basic Actions: Reduce Aid DC",
                "The DC to Aid is normally 20. If enabled, the DC is reduced to 15 instead.",
                false);
            AllowDropProne = RegisterBooleanOption(
                ID_PREPEND+"AllowDropProne",
                "More Basic Actions: Allow Drop Prone",
                "Enabling this option will add the Drop Prone action to the action bar.",
                false);
            HelpUpIsNotMove = RegisterBooleanOption(
                ID_PREPEND+"HelpUpIsNotMove",
                "More Basic Actions: Help Up Doesn't Move Ally",
                "Helping an ally up from prone counts as you taking a manipulate action and the ally taking a move action. Enabling this action means the ally doesn't actually take the Stand Up action.",
                false);
            AidAndReadyInSubmenus = RegisterBooleanOption(
                ID_PREPEND+"AidAndReadyInSubmenus",
                "More Basic Actions: Move Aid and Ready to Other Actions",
                "Enabling this option will move the Aid and Ready menus to the Other Actions submenu.",
                false);
        }
        
        /// <summary>
        /// Functions as <see cref="ModManager.RegisterBooleanSettingsOption"/>, but also returns the technicalName.
        /// </summary>
        /// <returns>(string) The technical name for the option.</returns>
        public static string RegisterBooleanOption(
            string technicalName,
            string caption,
            string longDescription,
            bool defaultValue)
        {
            ModManager.RegisterBooleanSettingsOption(technicalName, caption, longDescription, defaultValue);
            return technicalName;
        }
    }
    
    public static class FeatNames
    {
        public static readonly FeatName CooperativeNature = ModManager.SafelyRegisterEnumMember<FeatName>(
            ID_PREPEND+"Human.CooperativeNature",
            ["Cooperative Nature"]);
        public static readonly FeatName QuickRepair = ModManager.SafelyRegisterEnumMember<FeatName>(
            ID_PREPEND+"QuickRepair",
            ["Quick Repair"]);
        public static readonly FeatName QuickJump = ModManager.SafelyRegisterEnumMember<FeatName>(
            ID_PREPEND+"QuickJump",
            ["Quick Jump"]);
        public static readonly FeatName GracefulLeaper = ModManager.SafelyRegisterEnumMember<FeatName>(
            ID_PREPEND+"Acrobat.GracefulLeaper",
            ["Graceful Leaper"]);
    }

    public static class Illustrations
    {
        public const string MOD_FOLDER = "MoreBasicActionsAssets/";
        
        public static readonly Illustration DdSun = new ModdedIllustration(MOD_FOLDER + "PatreonSunTransparent.png");
        public static readonly Illustration Aid = new ModdedIllustration(MOD_FOLDER + "protection.png");
        public static readonly Illustration Ready = new ModdedIllustration(MOD_FOLDER + "chronometer.png");
        public static readonly Illustration HelpUp = new ModdedIllustration(MOD_FOLDER + "helping-hand.png");
        public static readonly Illustration Repair = new ModdedIllustration(MOD_FOLDER + "repair-tools.png");
        public static readonly Illustration LongJump = new ModdedIllustration(MOD_FOLDER + "jumping.png");
        public static readonly Illustration Reposition = new ModdedIllustration(MOD_FOLDER + "person (cropped).png");
    }
    
    public static class PossibilitySectionIds
    {
        public static PossibilitySectionId AidSkills;
        public static PossibilitySectionId AidAttacks;
        public static PossibilitySectionId ReadyTriggers;
        public static PossibilitySectionId ReadyResponses;
        public static PossibilitySectionId ExplorationActivities;
        
        public static void Initialize()
        {
            AidSkills = ModManager.SafelyRegisterEnumMember<PossibilitySectionId>("Aid Skills");
            AidAttacks = ModManager.SafelyRegisterEnumMember<PossibilitySectionId>("Aid Attacks");
            ReadyTriggers = ModManager.SafelyRegisterEnumMember<PossibilitySectionId>("Ready Triggers");
            ReadyResponses = ModManager.SafelyRegisterEnumMember<PossibilitySectionId>("Ready Responses");
            ExplorationActivities = ModManager.SafelyRegisterEnumMember<PossibilitySectionId>("Exploration Activities");
        }
    }
    
    public static class QEffectIds
    {
        public static QEffectId PreparedToAid;
        public static QEffectId AidPenalty;
        public static QEffectId Readied;
        
        public static void Initialize()
        {
            PreparedToAid = ModManager.SafelyRegisterEnumMember<QEffectId>("Prepared to Aid");
            AidPenalty = ModManager.SafelyRegisterEnumMember<QEffectId>("Aid Penalty");
            Readied = ModManager.SafelyRegisterEnumMember<QEffectId>("Readied");
        }
    }

    public static class SubmenuIds
    {
        public static SubmenuId PrepareToAid;
        public static SubmenuId Ready;
        public static SubmenuId ExplorationActivities;
        
        public static void Initialize()
        {
            PrepareToAid = ModManager.SafelyRegisterEnumMember<SubmenuId>("Prepare to Aid");
            Ready = ModManager.SafelyRegisterEnumMember<SubmenuId>("Ready");
            ExplorationActivities = ModManager.SafelyRegisterEnumMember<SubmenuId>("Exploration Activities");
        }
    }
    
    public static class Traits
    {
        public static readonly Trait AidReaction = ModManager.RegisterTrait(
            "AidReaction",
            new TraitProperties("Aid Reaction", false));
        
        public static readonly Trait Brace = ModManager.RegisterTrait(
            "Brace",
            new TraitProperties("Brace", true, "When you Ready to Strike an opponent that moves within your reach, until the start of your next turn Strikes made as part of a reaction with the brace weapon deal an additional 2 precision damage for each weapon damage die it has."));
        
        /// <summary>
        /// From SilchasRuin's Exploration Activities mod.
        /// </summary>
        public static readonly Trait ExplorationActivity = ModManager.RegisterTrait(
            "ExplorationActivity",
            new TraitProperties("Exploration", true));

        public static readonly Trait TreatWounds = ModManager.RegisterTrait(
            "TreatWounds",
            new TraitProperties("Treat Wounds", false));
    }
}