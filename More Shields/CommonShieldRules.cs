using Dawnsbury.Auxiliary;
using Dawnsbury.Core;
using Dawnsbury.Core.CharacterBuilder.FeatsDb.TrueFeatDb;
using Dawnsbury.Core.CombatActions;
using Dawnsbury.Core.Coroutines.Options;
using Dawnsbury.Core.Creatures;
using Dawnsbury.Core.Mechanics;
using Dawnsbury.Core.Mechanics.Core;
using Dawnsbury.Core.Mechanics.Damage;
using Dawnsbury.Core.Mechanics.Enumerations;
using Dawnsbury.Core.Mechanics.Targeting;
using Dawnsbury.Core.Mechanics.Treasure;
using Dawnsbury.Core.Possibilities;
using Dawnsbury.IO;
using Microsoft.Xna.Framework;

namespace Dawnsbury.Mods.MoreShields;

public static class CommonShieldRules
{
    public const string SHIELD_PROPERTIES_PREPEND = "_shieldProperties";
    public const char SHIELD_PROPERTIES_SEPARATOR = '/';
    public static ItemModificationKind ShieldPropertiesModification;

    public class ShieldProperties
    {
        private int _maxHP;
        private int _hp;
        
        public int HP
        {
            set => this._hp = Math.Clamp(value, 0, this.MaxHP);
            get => this._hp;
        }

        public int MaxHP
        {
            set => this._maxHP = Math.Max(0, value);
            get => this._maxHP + (this.IsShieldAlly ? this._maxHP / 2 : 0);
        }
        
        //public int Hardness => Shield.Hardness;
        //public int AC { set; get; }
        //public bool CanTakeCoverBehind { set; get; }

        /// <summary>
        /// If true, adds 50% to the shield's max HP.
        /// </summary>
        public bool IsShieldAlly
        {
            set
            {
                // Is set to true when it was not previously,
                // and isn't already broken (minimum of 2 due to
                // the next elif block)
                if (value && !field && this._hp > 1)
                {
                    // Add bonus HP
                    this._hp += this._maxHP / 2;
                }
                // Is set to false when it was not previously
                else if (!value && field && this._hp > 0)
                {
                    // Remove bonus HP, but not to the point of
                    // breaking it.
                    this._hp = Math.Max(this.HP - (this._maxHP / 2), 1);
                }
                
                // Update
                field = value;
            }
            get;
        }

        /// <summary>
        /// Creates a duplicate ShieldProperties using a given shield as the item attached to these properties.
        /// </summary>
        /// <param name="shield">Any shield, original or new, to attach to these properties.</param>
        /// <returns>A new ShieldProperties instance which has yet to be tracked. Use <see cref="CommonShieldRules.extension(Item).AddShieldProperties(ShieldProperties)"/> to add it after duplication.</returns>
        public ShieldProperties Duplicate()
        {
            ShieldProperties newProps = new ShieldProperties()
            {
                MaxHP = this.MaxHP,
                HP = this.HP,
            };
            return newProps;
        }

        public static ItemModification CreateModification(ItemModificationKind kind, ShieldProperties newProps)
        {
            // Cache the originals so that this can be added on top.
            Action<Item, Creature>? cachedWorn = null;
            Action<Creature, Item>? cachedWielded = null;
            
            return new ItemModification(kind)
            {
                Tag = newProps,
                ClearsAtEndOfEncounter = true,
                ModifyItem = item =>
                {
                    if (item.HasTrait(Trait.Worn))
                    {
                        cachedWorn = item.OnCreatureWhenWorn;
                        item.OnCreatureWhenWorn = (shield, cr) =>
                        {
                            // Call the original
                            cachedWorn?.Invoke(shield, cr);
                            
                            cr.AddQEffect(new QEffect()
                            {
                                StateCheck = qfThis =>
                                    ShieldStateCheck(qfThis.Owner, shield, null)
                            });
                        };
                    }
                    else
                    {
                        cachedWielded = item.StateCheckWhenWielded;
                        item.StateCheckWhenWielded = (cr, shield) =>
                            ShieldStateCheck(cr, shield, cachedWielded);
                    }
                },
                UnmodifyItem = item =>
                {
                    if (item.OnCreatureWhenWorn != null)
                        item.OnCreatureWhenWorn = cachedWorn;
                    if (item.StateCheckWhenWielded != null)
                        item.StateCheckWhenWielded = cachedWielded;
                }
            };
            
            void ShieldStateCheck(Creature cr, Item shield, Action<Creature,Item>? cached)
            {
                // Call the original
                cached?.Invoke(cr, shield);

                // If successfully created, apply Shield Ally.
                newProps.IsShieldAlly = cr.HasEffect(QEffectId.ShieldAlly);

                // If successfully created, and broken,
                if (newProps.HP <= 0
                    // and this feature isn't disabled,
                    && !PlayerProfile.Instance.IsBooleanOptionEnabled(
                        ModData.BooleanOptions.ShieldsDontTakeDamage))
                    // Apply broken effect
                    cr.AddQEffect(BrokenShield(shield));
            }
        }
    }

    extension(Item shield)
    {
        public Item AddShieldProperties(int maxHP)
        {
            ShieldProperties newProps = new ShieldProperties()
            {
                MaxHP = maxHP,
                HP = maxHP,
            };
            return shield.AddShieldProperties(newProps);
        }

        public Item AddShieldProperties(ShieldProperties newProps)
        {
            if (shield.GetShieldProperties() is null)
                shield.WithModification(ShieldProperties.CreateModification(ShieldPropertiesModification, newProps));
            return shield;
        }

        public ShieldProperties? GetShieldProperties()
        {
            return shield.ItemModifications.FirstOrDefault(mod =>
                    mod.Kind == ShieldPropertiesModification
                    && mod.Tag is ShieldProperties)
                ?.Tag as ShieldProperties;
        }

        public string? DescribeShieldProperties(bool withExtraDetails)
        {
            List<string> details = [];

            // AC
            if (GetAC(shield) is { } acBonus)
                details.Add("{b}AC{/b} +" + acBonus + (withExtraDetails ? $" {{i}}(Only when you {ModData.Tooltips.ActionRaiseAShield("Raise this Shield")}){{/i}}"
                    : null)); //+ (item.HasTrait(ModData.Traits.CoverShield) ? " (+4, {i}if you Take Cover behind it{/i})" : null));
            else
                return null;
            
            // Hardness
            if (shield.Hardness > 0)
                details.Add($"{{b}}Hardness{{/b}} {shield.Hardness.ToString()}" + (withExtraDetails ? $" {{i}}(Used for {ModData.Tooltips.ActionShieldBlock("Shield Block {icon:Reaction}")}){{/i}}" : null));
            else
                return null;
            
            // Current and max HP
            ShieldProperties? shieldProps = shield.GetShieldProperties();
            string hp = "{b}HP{/b} ";
            int maxHP = shieldProps?.MaxHP ?? GetShieldMaxHP(shield);
            int? curHP = shieldProps?.HP;
            if (curHP is null && maxHP > 0)
                curHP = maxHP;
            if (maxHP > 0
                && !PlayerProfile.Instance.IsBooleanOptionEnabled(
                    ModData.BooleanOptions.ShieldsDontTakeDamage))
            {
                hp += $"{curHP}/{maxHP}" + (withExtraDetails ? " {i}(Broken at 0 HP){/i}" : null);
                details.Add(hp);
            }
    
            // Speed penalty
            int speedPenalty = shield.HasTrait(ModData.Traits.FortressShield)
                ? -2
                : shield.HasTrait(Trait.TowerShield)
                    ? -1
                    : 0;
            if (speedPenalty < 0)
                details.Add("{b}Speed Penalty{/b} " + speedPenalty * 5 + " feet");
            
            // Hefty
            if (shield.HasTrait(ModData.Traits.Hefty14))
                details.Add("{b}Minimum Strength{/b} 14" + (withExtraDetails ? " {i}(if not met, Raise a Shield takes +1 action){/i}" : null));

            string shieldPropertiesBlock = string.Join("\n", details);

            return string.IsNullOrEmpty(shieldPropertiesBlock) ? null : shieldPropertiesBlock;
        }
    }

    public static void Load()
    {
        // An item is an object that you can hold in hand or have in inventory.
        // An item serializes as a registered base item, plus all item modifications. All other properties of the item are discarded during serialization.
        // When an item is deserialized from a save file or character library, to produce the final item, the item takes the base item, then applies all modifications.
        // An item serializes as [base_item] if it has no modifications or as [base_item]:[modification1],[modification2],[modification3],... if it has modifications.
        // When you serialize a modification, you must not use the characters : or , in the serialization or else you may break the item (so the suggestion with colon separators I made above would not work).
        // When you deserialize a modification, the game loops through all registered modifications and give them each a chance to recognize the serialized string as their own. If they do, they return the modification, otherwise they return null and the game tries a different registered modification type.
        
        ShieldPropertiesModification = ItemModifications.RegisterItemModification(
            "ShieldProperties",
            mod =>
            {
                ShieldProperties props = (ShieldProperties)mod.Tag!;
                return $"{SHIELD_PROPERTIES_PREPEND}{props.HP}{SHIELD_PROPERTIES_SEPARATOR}{props.MaxHP}";
            },
            (data, kind) =>
            {
                // Not my modification
                if (!data.StartsWith(SHIELD_PROPERTIES_PREPEND))
                    return null;
                string tag = data.Substring(SHIELD_PROPERTIES_PREPEND.Length);
                var split = tag.Split(SHIELD_PROPERTIES_SEPARATOR);
                
                ShieldProperties props = new ShieldProperties()
                {
                    MaxHP = int.TryParse(split[0], out int maxHP) ? maxHP : 0,
                    HP = int.TryParse(split[1], out int hp) ? hp : 0,
                };

                return ShieldProperties.CreateModification(kind, props);
            });
    }

    // These functions relate to shield items and their statistics.
    #region Shield Item Functions

    /// <summary>
    /// Creates a list of shields being wielded or worn by a creature.
    /// </summary>
    public static List<Item> GetWieldedShields(Creature owner)
    {
        List<Item> heldShields =
        [
            ..owner.HeldItems
                .Where(it => it.HasTrait(Trait.Shield))
        ];
        List<Item> wornShields =
        [
            ..owner.CarriedItems
                .Where(it => it.HasTrait(Trait.Shield) && it.IsWorn)
        ];
        // If you have a free hand or aren't holding a weapon/creature, include worn shields (if any).
        return owner.HasFreeHand
               || owner.HeldItems.Any(held =>
                   !held.HasTrait(Trait.Weapon) && !held.HasTrait(Trait.Grapplee))
            ? [..heldShields, ..wornShields]
            : heldShields;
    }

    /// <summary>Gets whether a given creature is holding or wearing this shield. Returns false if the shield is held but stowed, or worn but not worn correctly.</summary>
    public static bool IsShieldWielded(Creature owner, Item shield)
    {
        return GetWieldedShields(owner).Contains(shield);
    }

    /// <summary>Gets the circumstance bonus to AC of an item, if it's a shield.</summary>
    public static int? GetAC(Item shield)
    {
        if (!shield.HasTrait(Trait.Shield)/* && !shield.HasTrait(Trait.AlwaysOfferShieldBlock)*/)
            return null;
        if (shield.HasTrait(ModData.Traits.HeavyShield))
            return 3;
        if (shield.HasTrait(ModData.Traits.MediumShield))
            return 2;
        if (shield.HasTrait(ModData.Traits.LightShield))
            return 1;
        return 2; // Fallback value.
    }

    /// <summary>
    /// Creates a list of shields that can be raised due to being wielded, not already raised, and not broken.
    /// </summary>
    public static List<Item> GetRaisableShields(Creature owner)
    {
        return GetWieldedShields(owner)
            .Except(GetRaisedShields(owner))
            .Where(shield => !owner.QEffects.Any(qf => qf.Id == ModData.QEffectIds.BrokenShield && qf.Tag == shield))
            .ToList();
    }

    /// <summary>
    /// Creates a list of shields currently raised by this creature.
    /// </summary>
    public static List<Item> GetRaisedShields(Creature owner)
    {
        return owner.QEffects
            .Where(qf => qf.Id is QEffectId.RaisingAShield)
            .Select(qf => qf.Tag as Item)
            .WhereNotNull()
            .ToList();
    }
    
    /// <summary>
    /// Creates a list of shields that are legally usable for Shield Block.
    /// </summary>
    public static List<Item> GetBlockableShields(Creature owner)
    {
        List<Item> blockables = GetRaisedShields(owner);
        if (owner.HasEffect(QEffectId.ShieldBlock))
            return blockables;
        else
            return blockables.Where(shield =>
                shield.HasTrait(Trait.AlwaysOfferShieldBlock))
                .ToList();
    }
    
    /// <summary>
    /// Determine the max HP of this shield. For simplicity, there is no BT, and so is half of its normal max.
    /// </summary>
    /// <remarks>
    /// This function has an additive relationship with the engine. Rune-items do not modify the max HP. This should therefore be called after an item is fully constructed, ideally when wielded in combat.
    /// </remarks>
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

        return maxHP;
    }

    #endregion
    
    #region Shield Effects

    #region Hardness

    /// <summary>
    /// Adds an invisible QEffect which doesn't expire that adds the listed amount of bonus hardness to Shield Block reaction events.
    /// </summary>
    /// <param name="bonus">An untyped bonus to apply to all shield block events.</param>
    /// <param name="bonusSource">The bonus name.</param>
    /// <param name="type">(Default: untyped) The bonus type.</param>
    public static QEffect BonusToShieldHardness(int bonus, string bonusSource, BonusType type = BonusType.Untyped)
    {
        return BonusToShieldHardness((_, _, _, _, _) =>
            new Bonus(bonus, type, bonusSource));
    }

    /// <summary>
    /// Adds an invisible QEffect which doesn't expire that adds a Bonus to hardness to Shield Block reaction events.
    /// </summary>
    /// <param name="shouldApply">A lambda function which takes in the ATTACKER, the DAMAGESTUFF, the TARGET of the damage, and the one BLOCKING it. It returns the bonus to apply to the shield block event.</param>
    public static QEffect BonusToShieldHardness(Func<Creature,DamageStuff,Creature,Creature,Item,Bonus?> shouldApply)
    {
        return new QEffect()
        {
            Id = ModData.QEffectIds.BonusToHardness,
            Tag = shouldApply,
        };
    }

    /// <summary>
    /// Gets the total bonuses to hardness for Shield Block events.
    /// </summary>
    /// <param name="attacker"></param>
    /// <param name="dStuff"></param>
    /// <param name="target"></param>
    /// <param name="blocker"></param>
    /// <param name="shield"></param>
    /// <returns></returns>
    public static int GetShieldBlockHardnessBonuses(
        Creature attacker,
        DamageStuff dStuff,
        Creature target,
        Creature blocker,
        Item shield)
    {
        List<Bonus?> bonuses = [];
        foreach (QEffect qf in blocker.QEffects.Where(qf => qf.Id == ModData.QEffectIds.BonusToHardness))
        {
            if (qf.Tag is Func<Creature, DamageStuff, Creature, Creature, Item, Bonus?> bonusToHardness)
                bonuses.Add(bonusToHardness.Invoke(attacker, dStuff, target, blocker, shield));
        }

        return Bonus.Sum(bonuses, false).BonusTotal;
    }

    #endregion

    #region Logging

    /// <summary>
    /// Creates a combat log entry for damage applied to a shield.
    /// </summary>
    /// <param name="battle">The battle to log to.</param>
    /// <param name="blocker">The shield's owner, if any.</param>
    /// <param name="shield">The shield taking damage.</param>
    /// <param name="unblockedDamage">The final amount of damage taken.</param>
    /// <param name="shieldProps">The properties found during this function's execution, if any.</param>
    public static void LogShieldDamage(TBattle battle, Creature? blocker, Item shield, int unblockedDamage, out ShieldProperties? shieldProps)
    {
        shieldProps = shield.GetShieldProperties();
        // Log the shield's taken damage
        int? beforeHP = shieldProps?.HP;
        if (beforeHP is not null && unblockedDamage > 0)
        {
            battle.Log(
                $"{blocker?.Name.AddIfNotNull(null, "'s ")}{shield.Illustration.IllustrationAsIconString}{shield.Name} takes {unblockedDamage.WithTag("b")} damage.",
                "Shield damage",
                $$"""
                  {b}{{beforeHP}}{/b} Hit points {i}({{shield.Name}}){/i}
                  {b}-{{unblockedDamage}}{/b} Unblocked damage
                  {b}= {{Math.Max(0, (int)beforeHP - unblockedDamage)}} Remaining hit points{/b}

                  {i}(Shield item damage can be disabled in {b}Settings / Mod settings{/b}.){/i}
                  """,
                new Traits([ModData.ModTrait]));
        }
    }

    /// <summary>
    /// Creates a combat log entry for damage applied to a shield.
    /// </summary>
    /// <param name="battle">The battle to log to.</param>
    /// <param name="blocker">The shield's owner, if any.</param>
    /// <param name="shield">The shield taking damage.</param>
    /// <param name="finalDamage">The final amount of damage taken.</param>
    /// <param name="appendLines">The damage lines to add that describe this damage.</param>
    /// <param name="shieldProps">The properties found during this function's execution, if any.</param>
    public static void LogShieldDamage(TBattle battle, Creature? blocker, Item shield, int finalDamage, string appendLines, out ShieldProperties? shieldProps)
    {
        shieldProps = shield.GetShieldProperties();
        // Log the shield's taken damage
        int? beforeHP = shieldProps?.HP;
        if (beforeHP is not null)
        {
            battle.Log(
                $"{blocker?.Name.AddIfNotNull(null, "'s ")}{shield.Illustration.IllustrationAsIconString}{shield.Name} takes {finalDamage.WithTag("b")} damage.",
                "Shield damage",
                $$"""
                  {b}{{beforeHP}}{/b} Hit points {i}({{shield.Name}}){/i}
                  {{appendLines}}
                  {b}= {{Math.Max(0, (int)beforeHP - finalDamage)}} Remaining hit points{/b}

                  {i}(Shield item damage can be disabled in {b}Settings / Mod settings{/b}.){/i}
                  """,
                new Traits([ModData.ModTrait]));
        }
    }

    /// <summary>
    /// Creates a combat log entry for healing applied to a shield.
    /// </summary>
    /// <param name="battle">The battle to log to.</param>
    /// <param name="blocker">The shield's owner, if any.</param>
    /// <param name="shield">The shield taking healing.</param>
    /// <param name="healAmount">The final amount of healing applied.</param>
    /// <param name="source">The source of the healing.</param>
    /// <param name="shieldProps">The properties found during this function's execution, if any.</param>
    public static void LogShieldHealing(TBattle battle, Creature? blocker, Item shield, int healAmount, string source, out ShieldProperties? shieldProps)
    {
        shieldProps = shield.GetShieldProperties();
        // Log the shield's taken healing
        int? beforeHP = shieldProps?.HP;
        if (beforeHP is not null && healAmount > 0 && beforeHP < shieldProps?.MaxHP)
        {
            battle.Log(
                $"{blocker?.Name.AddIfNotNull(null, "'s ")}{shield.Illustration.IllustrationAsIconString}{shield.Name} regains {healAmount.WithTag("b")} Hit Points.",
                "Shield healing",
                $$"""
                  {b}{{beforeHP}}{/b} Hit points {i}({{shield.Name}}){/i}
                  {b}+{{healAmount}}{/b} {{source}}
                  {b}= {{Math.Min(shieldProps.MaxHP, (int)beforeHP + healAmount)}} {{((int)beforeHP + healAmount >= shieldProps.MaxHP ? "To full HP" : "Remaining hit points")}}{/b}

                  {i}(Shield item damage can be disabled in {b}Settings / Mod settings{/b}.){/i}
                  """,
                new Traits([ModData.ModTrait]));
        }
    }

    /// <summary>
    /// Creates a combat log entry for a shield becoming broken.
    /// </summary>
    /// <param name="battle">The battle to log to.</param>
    /// <param name="blocker">The shield's owner, if any.</param>
    /// <param name="shield">The shield becoming broken.</param>
    public static void LogBrokenShield(TBattle battle, Creature? blocker, Item shield)
    {
        string shieldDesc = $"{shield.Illustration.IllustrationAsIconString}{shield.Name}";
        if (blocker is null)
            battle.Log($"{shieldDesc} breaks.");
        else
            blocker.Overhead(
                "*broken shield*",
                Color.Red,
                $"{blocker.Name}'s {shieldDesc} breaks.");
        
        // Do not apply effect as that's handled by the item itself
        // immediately after this in a StateCheck.
    }

    #endregion

    /// <summary>
    /// A broken shield cannot be raised nor used for Shield Block.
    /// </summary>
    /// <remarks>
    /// This is an Ephemeral effect. Add this as part of a <see cref="QEffect.StateCheck"/>.
    /// </remarks>
    /// <param name="shield">The shield that's broken.</param>
    public static QEffect BrokenShield(Item shield)
    {
        return new QEffect(
            "Broken shield",
            $"Your {shield.Illustration.IllustrationAsIconString}{shield.Name} is broken. You cannot Strike with it, raise it, nor Shield Block {{icon:Reaction}} with it.",
            ExpirationCondition.Ephemeral,
            null,
            IllustrationName.Broken)
        {
            Id = ModData.QEffectIds.BrokenShield,
            Tag = shield,
            PreventTakingAction = action =>
            {
                switch (action.ActionId)
                {
                    // Don't prevent all the basic Interact actions.
                    case ActionId.DrawItem or ActionId.DropItem
                        or ActionId.HandOverItem or ActionId.PickUpItem
                        or ActionId.ReplaceItemInHand or ActionId.StowItem
                        or ActionId.OpenADoor:
                    // Special rules compatibility
                    case ActionId.RaiseShield
                        when action.Owner.HasEffect(ModData.QEffectIds.CanRaiseBrokenShields):
                        return null;
                    default:
                        return action.Item == shield
                            ? "Broken shield"
                            : null;
                }
            },
            StateCheckLayer = 1,
            StateCheck = qfThis =>
            {
                qfThis.Owner.RemoveAllQEffects(qf =>
                    qf.Id is QEffectId.RaisingAShield
                    && qf.Tag == shield);
            }
        };
    }
    
    #endregion

    #region Shield Abilities

    /// <summary>
    /// Does the Reflexive Shield feat apply to this action.
    /// </summary>
    /// <param name="power">The CombatAction being checked against, usually an action that imposes a saving throw.</param>
    public static bool DoesReflexiveShieldApply(CombatAction? power)
    {
        return power?.SavingThrow?.Defense is Defense.Reflex
               || power?.ActiveRollSpecification?.TaggedDetermineDC.InvolvedDefense is Defense.Reflex;
    }
    
    /// <summary>
    /// Functions as <see cref="Magus.DoesSparklingTargeShieldBlockApply"/> but with a different overload.
    /// </summary>
    public static bool DoesSparklingTargeShieldBlockApply(CombatAction? power, Creature magus)
    {
        return magus.HasEffect(QEffectId.SparklingTarge)
               && magus.HasEffect(QEffectId.ArcaneCascade)
               && power is { CountsAsMagical: true };
    }

    #endregion

    // These functions relate to raising a shield.
    #region Raising a Shield

    /// <summary>Gets your current possibilities and looks for any action with <see cref="ActionId.RaiseShield"/> and offers it as an option (if multiple are present).</summary>
    /// <param name="self">The Creature raising the shield.</param>
    /// <param name="onlyWhat">Additional filters on allowed actions, such as shields that wouldn't be able to cross a threshold with Reactive Shield.</param>
    /// <returns>(bool) Whether the creature has a <see cref="QEffectId.RaisingAShield"/> effect.</returns>
    public static async Task<bool> OfferToRaiseAShield(Creature self, Func<CombatAction, bool>? onlyWhat = null)
    {
        Possibilities raiseShields = self.Possibilities.Filter(ap =>
        {
            if (ap.CombatAction.ActionId != ActionId.RaiseShield)
                return false;
            if (onlyWhat?.Invoke(ap.CombatAction) == false)
                return false;
            ap.CombatAction.ActionCost = 0;
            ap.RecalculateUsability();
            return true;
        });
        
        var active = self.Battle.ActiveCreature;
        self.Battle.ActiveCreature = self;
        self.Possibilities = raiseShields;
        
        List<Option> actions = await self.Battle.GameLoop.CreateActions(
            self,
            raiseShields,
            null);
        self.Battle.GameLoopCallback.AfterActiveCreaturePossibilitiesRegenerated();
        await self.Battle.GameLoop.OfferOptions(self, actions, true);
        
        self.Battle.ActiveCreature = active;
        
        return self.HasEffect(QEffectId.RaisingAShield);
    }

    #endregion

    // These functions relate to using Shield Block.
    #region Shield Block

    /// <summary>
    /// Creates a Shield Block combat action used for display purposes only. The optional parameters let you specify the effects of a specific event.
    /// </summary>
    public static CombatAction ShieldBlockAction(DamageEvent dEvent, Creature target, Creature blocker, Item? shield,  int? hardness, int preventHowMuch)
    {
        CombatAction shieldBlock = new CombatAction(
                blocker,
                ModData.Illustrations.ShieldBlock,
                "Shield Block" + (shield is not null ? " ("  + shield.ShortName + ")" : ""),
                [ModData.ModTrait, Trait.General, Trait.ShieldBlock],
                $$"""
                  {i}You snap your shield in place to ward off a blow.{/i}

                  {b}Trigger{/b} While you have your shield raised, you would take damage from a physical attack.

                  Your {{(shield is not null ? shield.Illustration.IllustrationAsIconString + shield.Name.WithColor("Blue") : "shield")}} prevents you from taking up to {{hardness?.WithColor("Blue") ?? "the shield's hardness in"}} damage. You and the shield take any remaining damage, possibly breaking the shield.
                  """,
                Target.Self())
            .WithActionCost(-2)
            // Adds an impact sound
            .WithSoundEffect(ModData.SfxNames.ShieldBlockWoodenImpact)
            // Track the triggering damage event
            .WithTag(dEvent)
            .WithItem(shield!)
            .WithEffectOnSelf(async (action, self) =>
            {
                foreach (QEffect qf in blocker.QEffects.ToList())
                    await qf.WhenYouUseShieldBlock.InvokeIfNotNull(qf, dEvent.Source, target,
                        preventHowMuch);

                // Touched up overhead:
                // - add reaction symbol to overhead
                // - add CombatAction-like description
                /*blockingCreature.Overhead(
                    "Shield Block {icon:Reaction}", // Don't include the item name
                    Color.White,
                    $"{blockingCreature} uses {{b}}Shield Block{{/b}} {{icon:Reaction}} to mitigate {{b}}{preventHowMuch}{{/b}} damage.",
                    action.Name + " {icon:Reaction}",
                    action.Description,
                    action.Traits);*/

                // Reduce damage taken
                dEvent.ReduceBy(preventHowMuch, "Shield block");
                
                // Shield damage
                if (shield is not null
                    && !PlayerProfile.Instance.IsBooleanOptionEnabled(
                        ModData.BooleanOptions.ShieldsDontTakeDamage))
                {
                    // Log the shield's taken damage
                    CommonShieldRules.LogShieldDamage(blocker.Battle, blocker, shield, dEvent.TotalResolvedDamage, out ShieldProperties? shieldProps);
                    
                    // Apply item damage
                    shieldProps?.HP -= dEvent.TotalResolvedDamage;
                    
                    // Announce broken shield event.
                    // Do not apply effect as that's handled by the item itself
                    // immediately after this in a StateCheck.
                    if (shieldProps?.HP is 0
                        && !blocker.HasEffect(ModData.QEffectIds.BrokenShield))
                    {
                        CommonShieldRules.LogBrokenShield(blocker.Battle, blocker, shield);
                    }
                }
            });
        if (shield is not null)
            shieldBlock.WithItem(shield);
        return shieldBlock;
    }

    #endregion
}