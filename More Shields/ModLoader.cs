using Dawnsbury.Core.Mechanics.Enumerations;
using Dawnsbury.Core.Mechanics.Treasure;
using Dawnsbury.Display.Controls.Statblocks;
using Dawnsbury.IO;
using Dawnsbury.Modding;
using HarmonyLib;

namespace Dawnsbury.Mods.MoreShields;
public class ModLoader
{
    [DawnsburyDaysModMainMethod]
    public static void LoadMod()
    {
        Harmony shieldsHarmony = new Harmony("MoreShields");
        shieldsHarmony.PatchAll();
        
        ModData.LoadData();
        ShieldModifications.LoadModifications();
        OldShields.Load();
        NewShields.LoadShields();

        // Update the items shop
        // PETR: This might not be necessary in the future.
        LoadOrder.AtEndOfLoadingSequence += () =>
        {
            // Adjust shop shields
            Items.ShopItems = Items.ShopItems
                .Select(OldShields.ShieldAlterations)
                .ToList();
            List<Item> allShields = Items.ShopItems
                .Where(item => item.HasTrait(Trait.Shield) && !item.Name.Contains("sturdy shield"))
                .ToList();
            List<Item> allPlatedShields = [];
            allShields.ForEach(shield =>
            {
                ShieldModifications.AllShieldPlates.ForEach(plate =>
                {
                    if (Items.CreateNew(plate) is not { } plating
                        || plating.RuneProperties?.CanBeAppliedTo is null
                        || plating.RuneProperties.CanBeAppliedTo.Invoke(plating, shield) is not null)
                        return;
                    
                    Item platedShield = ShieldModifications
                        .CreatePlatedShield(shield.ItemName, plate)
                        .WithItemGreaterGroup(ModData.ItemGreaterGroups.PlatedShields);
                    allPlatedShields.Add(platedShield);
                });
            });
            // Add plated variants to the shop
            Items.ShopItems.InsertRange(
                Items.ShopItems.FindIndex(item =>
                    item.ItemName is ItemName.SturdyShield20),
                allPlatedShields);
            // Remove sturdy shields
            Items.ShopItems.RemoveAll(item =>
                item.Name.Contains("sturdy shield"));
        };
        
        // Display shield HPs on character sheet.
        // Get shield properties generator
        int defenseIndex =
            CreatureStatblock.CreatureStatblockSectionGenerators.FindIndex(block => block.Name == "Defense");
        if (defenseIndex != -1
            && CreatureStatblock.CreatureStatblockSectionGenerators[defenseIndex] is {} oldDefense)
        {
            CreatureStatblock.CreatureStatblockSectionGenerators[defenseIndex] = new CreatureStatblockSectionGenerator(
                "Defense",
                cr =>
                {
                    string? oldOutput = oldDefense.GenerateText(cr)?.Text;
                    if (PlayerProfile.Instance.IsBooleanOptionEnabled(
                            ModData.BooleanOptions.ShieldsDontTakeDamage)
                        || CommonShieldRules.GetWieldedShields(cr)
                                .Where(shield => shield.GetShieldProperties() is not null)
                                .ToList()
                            is not { Count: > 0 } shields)
                        return oldOutput;
                    
                    string shieldHP = $"{{b}}Shield HP{{/b}} {string.Join(", ",
                        shields
                            .Select((Item Shield, CommonShieldRules.ShieldProperties Properties) (shield) =>
                                (shield, shield.GetShieldProperties()!))
                            .Select(pair =>
                                $"{pair.Shield.Illustration.IllustrationAsIconString}{pair.Properties.HP}/{pair.Properties.MaxHP}"))}";
                    return shieldHP.AddIfNotNull(null, "\n".AddIfNotNull(null, oldOutput));
                });
        }
    }
}