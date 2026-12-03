using Dawnsbury.Audio;
using Dawnsbury.Auxiliary;
using Dawnsbury.Core;
using Dawnsbury.Core.CharacterBuilder.Feats;
using Dawnsbury.Core.CharacterBuilder.FeatsDb;
using Dawnsbury.Core.CharacterBuilder.FeatsDb.Champion;
using Dawnsbury.Core.CharacterBuilder.FeatsDb.Common;
using Dawnsbury.Core.CharacterBuilder.FeatsDb.TrueFeatDb;
using Dawnsbury.Core.CharacterBuilder.Spellcasting;
using Dawnsbury.Core.CombatActions;
using Dawnsbury.Core.Coroutines.Options.Reactive;
using Dawnsbury.Core.Creatures;
using Dawnsbury.Core.Mechanics;
using Dawnsbury.Core.Mechanics.Core;
using Dawnsbury.Core.Mechanics.Enumerations;
using Dawnsbury.Core.Mechanics.Targeting;
using Dawnsbury.Core.Mechanics.Targeting.Targets;
using Dawnsbury.Core.Mechanics.Treasure;
using Dawnsbury.Core.Possibilities;
using Dawnsbury.Display;
using Dawnsbury.Display.Controls.Statblocks;
using Dawnsbury.Display.Illustrations;
using Dawnsbury.IO;
using Dawnsbury.Modding;
using Microsoft.Xna.Framework;

namespace Dawnsbury.Mods.MoreShields;

public static class OldShields
{
    public static void Load()
    {
        ModifyBaseActions();
        ModifyOldFeats();
        ModifyOldShields();
        UpdateDescriptions();
        AddHPTracking();
    }

    public static void ModifyBaseActions()
    {
        /*ModManager.RegisterActionOnEachActionPossibility(ca =>
        {
            if (ca.ActionId is ActionId.RaiseShield
                && !ca.Name.ToLower().Contains("devoted guardian"))
            {
                
            }
        });*/
    }
    
    public static void ModifyOldFeats()
    {
        // Aggressive Block
        // Patches alter this ability's associated QEffects.
        AdjustFeatByEnum(FeatName.AggressiveBlock, aggroBlock =>
        {
            aggroBlock.RulesText = aggroBlock.RulesText
                .Replace(
                    "adjacent enemy",
                    "adjacent enemy of your size or smaller")
                .Replace(
                    "to push",
                    "to automatically Shove");
        });
        
        // Shield Warden
        // The feat now independently handles defending allies.
        /*AdjustFeatByEnum(FeatName.ShieldWarden, shieldWarden =>
        {
            shieldWarden.OnCreature = null;
            shieldWarden.WithPermanentQEffect(
                "You can use Shield Block to prevent damage to an adjacent ally.",
                qfFeat =>
                {
                    qfFeat.Id = QEffectId.ShieldWarden;
                    qfFeat.AfterYouAcquireEffect = async (qfFeat2, qfNew) =>
                    {
                        // When you raise a shield,
                        if (qfNew.Id is not QEffectId.RaisingAShield)
                            return;
                        // Add the technical effect.
                        qfNew.AddGrantingOfTechnical(
                            cr =>
                                cr.FriendOfAndNotSelf(qfFeat2.Owner) && cr.IsAdjacentTo(qfFeat2.Owner),
                            qfTech =>
                            {
                                qfTech.YouAreDealtDamageReaction = (qfTech2, dEvent) =>
                                {
                                    DamageStuff damageStuff = new DamageStuff(
                                        dEvent.TotalResolvedDamage,
                                        dEvent.CombatAction,
                                        dEvent.KindedDamages.First().DamageKind);
                            
                                    // Uses normal triggers for Shield Block
                                    if (!CommonShieldRules.DoesShieldBlockApply(qfFeat2.Owner, damageStuff))
                                        return null;
                                    
                                    return CommonShieldRules.ShieldBlockYouAreDealtDamageReaction2(
                                        dEvent,
                                        qfTech2.Owner,
                                        qfFeat2.Owner,
                                        (Item)qfNew.Tag!,
                                        react =>
                                            react.Caption = react.Caption.Replace("Shield Block", "Shield Warden"));
                                };
                            });
                    };
                });
        });*/
        
        // Devoted Guardian
        // The feat now independently inserts its own action, and (homebrew) works with a Fortress Shield too. Description is also much more dynamic.
        AdjustFeatByEnum(Champion.DevotedGuardianFeatName, devGuard =>
        {
            devGuard.RulesText = devGuard.RulesText.Replace("was a tower shield", "has the Cover Shield trait");
            devGuard.OnCreature = null;
            devGuard.WithPermanentQEffect(
                "You can raise your shield so that it grants an AC bonus also to an adjacent ally.",
                qfFeat =>
                {
                    qfFeat.Id = QEffectId.DevotedGuardian;
                    // The 2-action submenu option.
                    // Unchanged from base game.
                    qfFeat.ProvideBonusRaiseShieldPossibility = (qfThis, shield) =>
                    {
                        CombatAction guardAction = Fighter.CreateRaiseShieldCore(qfThis.Owner, shield, true);
                        return new ActionPossibility(guardAction)
                        {
                            Caption = "Devoted Guardian"
                        };
                    };
                    // The 1-action option you can take just after raising it.
                    qfFeat.ProvideActionIntoPossibilitySection = (qfThis, section) =>
                    {
                        if (section.PossibilitySectionId != PossibilitySectionId.ItemActions)
                            return null; 
                        
                        Item? shield = null;
                        // Create this action only for the last shield that was raised with my last action
                        if (qfThis.Owner.HasEffect(QEffectId.RaisingAShield)
                            && qfThis.Owner.Actions.ActionHistoryThisTurn.LastOrDefault() is
                                { ActionId: ActionId.RaiseShield } raise
                            && !raise.Name.ToLower().Contains("devoted guardian"))
                        {
                            shield = raise.Item;
                        }

                        if (shield is null)
                            return null;

                        CombatAction raiseGuardian = Fighter.CreateRaiseShieldCore(qfThis.Owner, shield, true);
                        raiseGuardian.ActionCost = Math.Max(1, raiseGuardian.ActionCost-1); // Reduce by 1

                        return new ActionPossibility(raiseGuardian);
                    };
                });
        });
        
        // Sparkling Targe
        // The subclass now adds a bonus to hardness that the game can broadly detect.
        AdjustFeatByEnum(FeatName.SparklingTarge, targe =>
        {
            targe.OnCreature += (_, self) =>
            {
                if (self.Level < 15)
                    return;
                
                self.AddQEffect(CommonShieldRules.BonusToShieldHardness((Creature _, DamageStuff stuff, Creature _, Creature blocker, Item _) =>
                {
                    if (!Magus.DoesSparklingTargeShieldBlockApply(stuff, blocker))
                        return null;
                    return new Bonus(
                        blocker.Level >= 15 ? 3 : blocker.Level >= 7 ? 2 : 1,
                        BonusType.Untyped,
                        "Sparkling targe");
                }));
            };
        });

        AdjustFeatByEnum(FeatName.EmergencyTarge, eTarge =>
        {
            eTarge.FlavorText = "Your targe comes readily in times of danger to avoid blows and spells.";
            eTarge.OnCreature = null;
            eTarge.WithPermanentQEffect(
                "You can Raise a Shield or cast {i}shield{/i} when you'd be hit by a melee attack, or if you fail an enemy's spell save while you are in Arcane Cascade.",
                qfFeat =>
                {
                    qfFeat.YouAreTargetedByARoll = async (qfThis, action, breakdown) =>
                    {
                        bool isSavingThrow;
                        bool isSpell = action.CountsAsSpell;
                        // is melee (spell?) attack
                        if ((isSpell || action.HasTrait(Trait.Strike))
                            && action.HasTrait(Trait.Melee)
                            && action.ActiveRollSpecification != null)
                        {
                            if (breakdown.CheckResult < CheckResult.Success)
                                return false;
                            isSavingThrow = false;
                        }
                        // is saving throw
                        else if (action.CountsAsMagical && action.SavingThrow is not null)
                        {
                            if (breakdown.CheckResult > CheckResult.Failure)
                                return false;
                            isSavingThrow = true;
                        }
                        // neither
                        else
                            return false;

                        return await AskToEmergencyTarge(qfThis.Owner, action, breakdown, isSavingThrow);
                    };

                    return;

                    async Task<bool> AskToEmergencyTarge(Creature defender, CombatAction action, CheckBreakdownResult breakdown, bool isSavingThrow = false)
                    {
                        List<Item> shields = CommonShieldRules
                            .GetWieldedShields(defender)
                            .Union(defender.Spellcasting!.Sources
                                .SelectMany(src => src.Spells
                                    .Where(spell => spell.SpellId is SpellId.Shield)
                                    .Select(spell =>
                                        new Item(spell.Illustration, spell.Name)
                                        {
                                            Tag = spell
                                        }))
                                .ToList())
                            .ToList();
                        // Add shield spell as a dummy item.
                        Item? shieldSpell = null;
                        if (defender.Spellcasting?.Sources.Any(src =>
                                src.Cantrips.Any(spell =>
                                    spell.SpellId is SpellId.Shield))
                            ?? false)
                        {
                            shieldSpell = CreateShieldSpellItem();
                            shields.Add(shieldSpell);
                        }
                        if (shields.Count == 0)
                            return false;

                        List<Item> raisableShields = shields
                            .Except(CommonShieldRules.GetRaisedShields(defender))
                            .ToList();
                        if (shieldSpell is not null && defender.HasEffect(QEffectId.ShieldSpell))
                            raisableShields.Remove(shieldSpell);

                        int? threshold = null;
                        List<Item> downgradeShields = [];
                        if (isSavingThrow)
                        {
                            // If targe can handle it, then it's fine
                            if (CommonShieldRules.DoesSparklingTargeShieldBlockApply(action, defender))
                                threshold = breakdown.DetermineCircumstanceBonusThresholdNeededToUpgrade();
                            // But if it's only because of Reflexive Shield, then the shield spell can't
                            // actually block it, so remove it as a legal option.
                            else if (CommonShieldRules.DoesReflexiveShieldApply(action)
                                     && (defender.PersistentCharacterSheet?.Calculated.AllFeatNames
                                         .Any(fn => fn.ToStringOrTechnical().Contains("ReflexiveShield")) ?? false))
                            {
                                threshold = breakdown.DetermineCircumstanceBonusThresholdNeededToUpgrade();
                                if (shieldSpell is not null)
                                    raisableShields.Remove(shieldSpell);
                            }
                        }
                        else // is melee attack
                            threshold = breakdown.GetCircumstanceBonusThresholdNeededToDowngrade();
                        
                        if (threshold.HasValue)
                            downgradeShields = raisableShields
                                .Where(shield =>
                                    threshold <= CommonShieldRules.GetAC(shield))
                                .ToList();
                        bool canBeDowngraded = downgradeShields.Count > 0;
                        List<Item> shieldOptions = canBeDowngraded
                            ? downgradeShields
                            : raisableShields;

                        if (shieldOptions.Count == 0)
                            return false;
                        
                        // Prettied text
                        string question = 
                            $$"""
                              {b}Emergency Targe{/b} {icon:Reaction}
                              {{(action.Owner == defender.Battle.Pseudocreature ? "You're about to be hit by" : $"{action.Owner.ToColoredName()} is about to hit you with")}} {{action.Name.WithColor("Blue")}}.
                              Raise a Shield{{(canBeDowngraded ? $" and {(isSavingThrow ? "upgrade your" : "downgrade their")} {breakdown.CheckResult.Greenify()} into a {(breakdown.CheckResult + (isSavingThrow ? 1 : -1)).Greenify()}?" : null)}}
                              """;
                        
                        // If it can't be downgraded, check if there's still a reason to raise it.
                        if (!canBeDowngraded)
                        {
                            const string bonusString = "? {i}(You will still be hit but you'll be able to Shield Block.){/i}";
                            if (defender.Actions.DetermineReactionToUse(
                                    question + bonusString,
                                    [Trait.ShieldBlock]) is not null)
                                question += bonusString;
                            // Otherwise, do not ask to react.
                            else
                                return false;
                        }
                        
                        string[] stringOptions = shieldOptions
                            .Select(shield =>
                                shield.Illustration.IllustrationAsIconString + shield.Name)
                            .ToArray();
                        
                        if (await defender.Battle.AskToUseReaction(
                                defender,
                                question,
                                ModData.Illustrations.ReactiveShield, // New icon
                                stringOptions) is not {} chosenIndex) // Lets you choose which shield to raise
                            return false;
                        
                        Item chosenShield = shieldOptions[chosenIndex];
                            
                        // Custom overhead
                        defender.Overhead(
                            "emergency targe",
                            Color.Lime,
                            defender + " uses {b}Emergency Targe{/b}.",
                            "Emergency Targe {icon:Reaction}",
                            "{i}Your targe comes readily in times of danger to avoid blows and spells.{/i}\n\nWhen an enemy would hit you with a melee Strike or a melee spell attack roll, or you would fail a save against an enemy's spell, as {icon:Reaction}a reaction, you can immediately raise a shield or cast {i}shield{/i} (its circumstance bonus applies to the triggering attack or spell).",
                            new Traits([..AllFeats.GetFeatByFeatName(FeatName.EmergencyTarge).Traits.ToList(), ModData.Traits.ReactiveAction]));

                        if (chosenShield.Tag is SpellId.Shield)
                            await defender.OfferOptions2(ap => ap.CombatAction.SpellId is SpellId.Shield);
                        else
                            Fighter.RaiseShield(defender, chosenShield, defender, false);

                        return true;

                        Item CreateShieldSpellItem() =>
                            new Item(
                                IllustrationName.ShieldSpell, "Shield",
                                [Trait.Shield, ModData.Traits.LightShield])
                            {
                                Tag = SpellId.Shield
                            };
                    }
                });
        });
        
        // Defensive Advance (Defensive Advance, modded)
        AdjustFeatByName("Defensive Advance", defAdv =>
        {
            Illustration defAdvIcon = new ModdedIllustration("RDAssets/Advance.png");
            defAdv.OnCreature = null;
            (defAdv as TrueFeat)?.WithPermanentQEffect(
                qfFeat =>
                {
                    qfFeat.AddToOffenseBlock = qfThis =>
                        qfThis.Name!.WithTag("b") + " [flourish] Raise a Shield, Stride, then make a melee Strike.";
                    
                    qfFeat.ProvideBonusRaiseShieldPossibility += (qfThis, shield) =>
                    {
                        return new ActionPossibility(Fighter.CreateRaiseShieldCore(qfThis.Owner, shield, false)
                            .With(ca =>
                            {
                                // Art path for Defensive Advance mod
                                ca.Illustration = defAdvIcon;
                                var oldRestriction = (ca.Target as SelfTarget)?.AdditionalRestriction;
                                ca.Target = Target.Self().WithAdditionalRestriction(self =>
                                {
                                    // Make sure you're allowed to move
                                    CombatAction move = CombatAction.CreateSimple(
                                        self, "[DEFENSIVE ADVANCE, TEST MOVE]", Trait.Move);
                                    string? moveReason = null;
                                    foreach (QEffect qf in self.QEffects)
                                        if ((moveReason = qf.PreventTakingAction?.Invoke(move)) != null)
                                            break;
                                    if (moveReason is not null)
                                        return moveReason;

                                    // Make sure you're allowed to strike
                                    CombatAction attack = CombatAction.CreateSimple(
                                        self, "[DEFENSIVE ADVANCE, TEST STRIKE]", Trait.Attack, Trait.Strike);
                                    string? strikeReason = null;
                                    foreach (QEffect qf in self.QEffects)
                                        if ((strikeReason = qf.PreventTakingAction?.Invoke(attack)) != null)
                                            break;
                                    if (strikeReason is not null)
                                        return strikeReason;

                                    return oldRestriction?.Invoke(self);
                                });
                            })
                            .WithName("Defensive Advance (" + shield.Name.ToLower().Capitalize() + ")")
                            .WithDescription("You Raise your Shield and Stride. If you end your movement within melee reach of at least one enemy, you can make a melee Strike against that enemy.")
                            .WithActionCost(2)
                            .WithActionId(ActionId.None) // So that you can't use this when offered to raise a shield
                            .WithExtraTrait(Trait.Flourish)
                            .WithEffectOnEachTarget(async (action, caster, _, _) =>
                            {
                                Sfxs.Play(SfxName.Footsteps);
                                if (!await caster.StrideAsync(
                                        "Choose where to Stride with Defensive Advance. You should end your movement within melee reach of an enemy.",
                                        allowCancel: true))
                                {
                                    action.RevertRequested = true;
                                    caster.RemoveAllQEffects(qf =>
                                        qf.Id == QEffectId.RaisingAShield && qf.Tag == shield);
                                }
                                else
                                    await CommonCombatActions.StrikeAdjacentCreature(caster, null);
                            }));
                    };
                });
        });

        // Emblazon Shield
        // The feat now adds a bonus to hardness that the game can broadly detect.
        AdjustFeatByEnum(FeatName.EmblazonShield, emblazonShield =>
        {
            emblazonShield.WithOnCreature(self =>
            {
                QEffect emblazonQf = CommonShieldRules.BonusToShieldHardness(
                        1, "Emblazon shield", BonusType.Status)
                    .WithName("Emblazon Shield");
                emblazonQf.Description = "Your Shield Block with a physical shield prevents 1 more damage."; // Original description
                self.AddQEffect(emblazonQf);
            });
        });
        
        // Shield Ally
        // The feat now mentions that it increases a shield's HP.
        AdjustFeatByEnum(Champion.ShieldAllyFeatName, shieldAlly =>
        {
            shieldAlly.RulesText += " Shields in your hands have 50% additional HP.";
            shieldAlly.OnCreature = null;
            shieldAlly.WithPermanentQEffect(
                "Your shields prevent 2 more damage with Shield Block and have 50% more HP.",
                qfFeat =>
                {
                    qfFeat.Id = QEffectId.ShieldAlly;
                    qfFeat.Owner.AddQEffect(CommonShieldRules.BonusToShieldHardness(2, "Shield ally"));
                });
        });
        
        AdjustFeatByEnum(Champion.AgileShieldGripFeatName, agileGrip =>
        {
            var cached = agileGrip.InappropriateBecauseOfBadInventory;
            agileGrip.WithInappropriateBecauseOfBadInventory((values, inventory) =>
            {
                if (cached?.Invoke(values, inventory) is { } firstReason)
                    return firstReason;
                return FeatInventoryRequirements.RequiresOne(
                    inventory,
                    item => item.Runes.All(rune =>
                        rune.RuneProperties!.RuneKind != ModData.RuneKinds.ShieldAugmentation),
                    "a shield without a shield augmentation");
            });
            agileGrip.RulesText = $"{{b}}Requirements{{/b}} ({ModData.Illustrations.DdSun.IllustrationAsIconString} More Shields) You're wielding a shield that doesn't have a shield augmentation.\n\n" + agileGrip.RulesText;
        });

        return;

        void AdjustFeatByName(string featName, Action<Feat> adjustFeat)
        {
            Feat? feat = AllFeats.All.FirstOrDefault(feat => feat.Name.Contains(featName));
            if (feat is not null)
                AdjustFeat(feat, adjustFeat);
        }

        void AdjustFeatByEnum(FeatName featName, Action<Feat> adjustFeat)
        {
            Feat feat = AllFeats.GetFeatByFeatName(featName);
            AdjustFeat(feat, adjustFeat);
        }

        void AdjustFeat(Feat feat, Action<Feat> adjustFeat)
        {
            if (!feat.Traits.Contains(ModData.ModTrait))
                feat.Traits.Insert(0, ModData.ModTrait);
            adjustFeat(feat);
        }
    }
    
    public static void ModifyOldShields()
    {
        // Modify items when created
        ModManager.RegisterActionOnEachItem(item =>
        {
            Item modified = ShieldAlterations(item);
            Item replaced = ReplaceSturdyShield(modified);
            return replaced;
        });
    }

    public static void UpdateDescriptions()
    {
        // Get shield properties generator
        int shieldPropsIndex =
            ItemStatblock.ItemStatblockSectionGenerators.FindIndex(block => block.Name == "Shield properties");
        
        if (shieldPropsIndex == -1) // Exit func if not found
            return;
        
        // Replace with new generator
        ItemStatblock.ItemStatblockSectionGenerators[shieldPropsIndex] = new ItemStatblockSectionGenerator(
            "Shield properties",
            item =>
            {
                List<string> details = [];

                // AC
                if (CommonShieldRules.GetAC(item) is { } acBonus)
                    details.Add("{b}AC{/b} +" + acBonus + " {i}(Only when you " + ModData.Tooltips.ActionRaiseAShield("Raise this Shield") + "){/i}"); //+ (item.HasTrait(ModData.Traits.CoverShield) ? " (+4, {i}if you Take Cover behind it{/i})" : null));
                else
                    return null;
                
                // Hardness
                if (item.Hardness > 0)
                    details.Add($"{{b}}Hardness{{/b}} {item.Hardness.ToString()} {{i}}(Used for {ModData.Tooltips.ActionShieldBlock("Shield Block {icon:Reaction}")}){{/i}}");
                else
                    return null;
                
                // Current and max HP
                CommonShieldRules.ShieldProperties? shieldProps = item.GetShieldProperties();
                string hp = "{b}HP{/b} ";
                int maxHP = shieldProps?.MaxHP ?? GetShieldMaxHP(item);
                int? curHP = shieldProps?.HP;
                if (curHP is null && maxHP > 0)
                    curHP = maxHP;
                if (maxHP > 0
                    && !PlayerProfile.Instance.IsBooleanOptionEnabled(
                        ModData.BooleanOptions.ShieldsDontTakeDamage))
                {
                    hp += $"{curHP}/{maxHP} {{i}}(Broken at 0 HP){{/i}}";
                    details.Add(hp);
                }
        
                // Speed penalty
                int speedPenalty = item.HasTrait(ModData.Traits.FortressShield)
                    ? -2
                    : item.HasTrait(Trait.TowerShield)
                        ? -1
                        : 0;
                if (speedPenalty < 0)
                    details.Add("{b}Speed Penalty{/b} " + speedPenalty * 5 + " feet");
                
                // Hefty
                if (item.HasTrait(ModData.Traits.Hefty14))
                    details.Add("{b}Minimum Strength{/b} 14 {i}(if not met, Raise a Shield takes +1 action){/i}");

                string shieldPropertiesBlock = string.Join("\n", details);

                if (string.IsNullOrEmpty(shieldPropertiesBlock))
                    return null;
                
                return new StatblockGeneratedSection(
                    "SHIELD PROPERTIES",
                    shieldPropertiesBlock);
            });
    }

    public static void AddHPTracking()
    {
        // Modify items when created
        ModManager.RegisterActionOnEachItem(item =>
        {
            if (!item.HasTrait(Trait.Shield))
                return item;

            if (item.HasTrait(Trait.Worn))
            {
                var cached = item.OnCreatureWhenWorn;
                item.OnCreatureWhenWorn = (shield, cr) =>
                {
                    // Call the original
                    cached?.Invoke(shield, cr);
                    
                    cr.AddQEffect(new QEffect()
                    {
                        StateCheck = qfThis =>
                        {
                            // Add the HP-tracking properties
                            // (this is a TryAdd underneath)
                            shield.AddShieldProperties(GetShieldMaxHP(shield));
                            CommonShieldRules.ShieldProperties? shieldProps = shield.GetShieldProperties();

                            // If successfully created, apply Shield Ally.
                            shieldProps?.IsShieldAlly = cr.HasEffect(QEffectId.ShieldAlly);

                            // If successfully created, and broken,
                            if (shieldProps?.HP is <= 0
                                // and this feature isn't disabled,
                                && !PlayerProfile.Instance.IsBooleanOptionEnabled(
                                    ModData.BooleanOptions.ShieldsDontTakeDamage))
                                // Apply broken effect
                                cr.AddQEffect(CommonShieldRules.BrokenShield(shield));
                        }
                    });
                };
            }
            else
            {
                // Cache the original state check so that this can be added on top.
                var cached = item.StateCheckWhenWielded;

                // Add a new state check.
                item.StateCheckWhenWielded = (cr, shield) =>
                {
                    // Call the original
                    cached?.Invoke(cr, shield);

                    // Add the HP-tracking properties
                    // (this is a TryAdd underneath)
                    shield.AddShieldProperties(GetShieldMaxHP(shield));
                    CommonShieldRules.ShieldProperties? shieldProps = shield.GetShieldProperties();

                    // If successfully created, apply Shield Ally.
                    shieldProps?.IsShieldAlly = cr.HasEffect(QEffectId.ShieldAlly);

                    // If successfully created, and broken,
                    if (shieldProps?.HP is <= 0
                        // and this feature isn't disabled,
                        && !PlayerProfile.Instance.IsBooleanOptionEnabled(
                            ModData.BooleanOptions.ShieldsDontTakeDamage))
                        // Apply broken effect
                        cr.AddQEffect(CommonShieldRules.BrokenShield(shield));
                };
            }

            return item;
        });
    }

    public static int GetShieldMaxHP(Item shield, Creature? wielder = null)
    {
        // Base max.
        // For simplicity, a shield's max HP is its BT.
        int maxHP = 0;
        switch (shield.MainTrait)
        {
            case Trait.WoodenShield:
                maxHP = 6; // 12
                break;
            case Trait.SteelShield:
                maxHP = 10; // 20
                if (shield.ItemName == ItemName.ClockworkShield)
                    maxHP = 45; // 90 (45)
                else if (shield.ItemName == ItemName.ClockworkShieldGreater)
                    maxHP = 65; // 130 (65)
                break;
            case Trait.TowerShield:
                maxHP = 10; // 20
                break;
            default:
                if (shield.MainTrait == ModData.Traits.Buckler)
                    maxHP = 3; // 6
                else if (shield.MainTrait == ModData.Traits.FortressShield)
                    maxHP = 12; // 24
                else if (shield.MainTrait == ModData.Traits.MeteorShield)
                    maxHP = 8; // 16
                else if (shield.MainTrait == ModData.Traits.HeavyRondache)
                    maxHP = 12; // 24
                else if (shield.MainTrait == ModData.Traits.CastersTarge)
                    maxHP = 6; // 12
                break;
        }
        
        // Bonus max.
        // Amount is based on how many points it takes to raise a Steel Shield
        // up to an equivalent Sturdy Shield value. The cap is what a Fortress
        // Shield with this plating would equal (12 + the bonus), if its base
        // maxHP wasn't already higher (due to being a specific shield).
        if (shield.ItemName == ItemName.SturdyShield8
            || shield.Runes.Any(rune =>
                rune.ItemName == ModData.ItemNames.SturdyShieldPlatingMinor)) // Lv4 (Minor)
            maxHP = Math.Min(maxHP + 22, Math.Max(12 + 22, maxHP)); // 64 (32)
        else if (shield.ItemName == ItemName.SturdyShield10
                 || shield.Runes.Any(rune =>
                     rune.ItemName == ModData.ItemNames.SturdyShieldPlatingLesser)) // Lv7 (Lesser)
            maxHP = Math.Min(maxHP + 30, Math.Max(12 + 30, maxHP)); // 80 (40)
        else if (shield.ItemName == ItemName.SturdyShield13
                 || shield.Runes.Any(rune =>
                     rune.ItemName == ModData.ItemNames.SturdyShieldPlatingModerate)) // Lv10 (Moderate)
            maxHP = Math.Min(maxHP + 42, Math.Max(12 + 42, maxHP)); // 104 (52)
        else if (shield.ItemName == ItemName.SturdyShield15
                 || shield.Runes.Any(rune =>
                     rune.ItemName == ModData.ItemNames.SturdyShieldPlatingGreater)) // Lv13 (Greater)
            maxHP = Math.Min(maxHP + 50, Math.Max(12 + 50, maxHP)); // 120 (60)
        else if (shield.ItemName == ItemName.SturdyShield17
                 || shield.Runes.Any(rune =>
                     rune.ItemName == ModData.ItemNames.SturdyShieldPlatingMajor)) // Lv16 (Major)
            maxHP = Math.Min(maxHP + 58, Math.Max(12 + 58, maxHP)); // 136 (68)
        else if (shield.ItemName == ItemName.SturdyShield20
                 || shield.Runes.Any(rune =>
                     rune.ItemName == ModData.ItemNames.SturdyShieldPlatingSupreme)) // Lv19 (Supreme)
            maxHP = Math.Min(maxHP + 70, Math.Max(12 + 70, maxHP)); // 160 (80)

        return maxHP;
    }

    public static Item ShieldAlterations(Item item)
    {
        // Shields only
        if (!item.HasTrait(Trait.Shield))
            return item;

        if (item.HasTrait(Trait.WoodenShield) || item.HasTrait(Trait.SteelShield) && !item.HasTrait(ModData.Traits.MediumShield))
            item.Traits.Add(ModData.Traits.MediumShield);
        if (item.HasTrait(Trait.TowerShield) && !item.HasTrait(ModData.Traits.MediumShield))
        {
            item.Traits.Add(ModData.Traits.MediumShield);
            item.Traits.Add(ModData.Traits.CoverShield);
        }

        return item;
    }

    public static Item ReplaceSturdyShield(Item item)
    {
        switch (item.ItemName)
        {
            case ItemName.SturdyShield8:
                return ShieldModifications.CreatePlatedShield(ItemName.SteelShield, ModData.ItemNames.SturdyShieldPlatingMinor);
            case ItemName.SturdyShield10:
                return ShieldModifications.CreatePlatedShield(ItemName.SteelShield, ModData.ItemNames.SturdyShieldPlatingLesser);
            case ItemName.SturdyShield13:
                return ShieldModifications.CreatePlatedShield(ItemName.SteelShield, ModData.ItemNames.SturdyShieldPlatingModerate);
            case ItemName.SturdyShield15:
                return ShieldModifications.CreatePlatedShield(ItemName.SteelShield, ModData.ItemNames.SturdyShieldPlatingGreater);
            case ItemName.SturdyShield17:
                return ShieldModifications.CreatePlatedShield(ItemName.SteelShield, ModData.ItemNames.SturdyShieldPlatingMajor);
            case ItemName.SturdyShield20:
                return ShieldModifications.CreatePlatedShield(ItemName.SteelShield, ModData.ItemNames.SturdyShieldPlatingSupreme);
            default:
                return item;
        }
    }
}