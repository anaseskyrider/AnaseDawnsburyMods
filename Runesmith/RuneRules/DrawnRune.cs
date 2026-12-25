using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Dawnsbury.Auxiliary;
using Dawnsbury.Core;
using Dawnsbury.Core.CharacterBuilder.Spellcasting;
using Dawnsbury.Core.CombatActions;
using Dawnsbury.Core.Creatures;
using Dawnsbury.Core.Mechanics;
using Dawnsbury.Core.Mechanics.Enumerations;
using Dawnsbury.Core.Mechanics.Treasure;
using Dawnsbury.Display.Illustrations;
using Dawnsbury.Modding;

namespace Dawnsbury.Mods.RunesmithClass.RuneRules;

/// <summary>
/// DrawnRunes are <see cref="QEffect"/>s which represent the application of a runesmith's runes.
/// </summary>
/// <remarks>
/// A DrawnRune corresponds to a single application of a rune on the battlefield, like in the tabletop, similar to how <see cref="CombatAction"/>s translate a <see cref="Spell"/> to its use in combat. When creating DrawnRunes, keep the following principles in mind:
/// <list type="bullet">
/// <item><see cref="QEffect.Source"/> and <see cref="QEffect.SourceAction"/> are the runesmith and the action they used to draw the rune, respectively.</item>
/// <item><see cref="QEffect.Owner"/> is the RUNE-BEARER.</item>
/// <item><see cref="DrawnOn"/> is the <see cref="Item"/> or <see cref="DrawnRune"/> true target of the rune.</item>
/// <item><see cref="DrawnRune.Rune"/> is the <see cref="RuneRules.Rune"/> that this is a drawn instance of. This houses lots of data for look-up, such as its <see cref="Rune.DrawProperties"/> and <see cref="Rune.InvocationProperties"/>.</item>
/// <item><see cref="QEffect.Traits"/> always possesses the [Rune, Runesmith, Magical] traits, as well as a trait identifying the way it was applied (Traced, Etched, Tattooed), and sometimes also a specific tradition trait. Use <see cref="Traditions"/> to get what traditions the application qualifies as, and <see cref="DrawTrait"/> to get this duration trait.</item>
/// <item>There should only be one DrawnRune for each drawing of a rune. As much as possible, it should have all the necessary properties, and apply other effects in an Ephemeral way. This allows that instance to be targeted, such as by Invoke Rune, and updated, moved around, or removed.</item>
/// <item>As much as possible, references should be passed as data to the DrawnRune and then referenced again later, rather than captured. This allows for effects to update the properties and fields of a DrawnRune instance.</item>
/// </list>
/// </remarks>
public class DrawnRune : QEffect
{
    #region Static Data

    public static readonly List<Trait> DrawTraits =
    [
        ModData.Traits.Tattooed,
        ModData.Traits.Orbiting,
        Trait.Etched,
        Trait.Traced,
    ];

    #endregion

    #region Fields (variables)
    
    /// <summary>
    /// The <see cref="Rune"/> represented by this QEffect.
    /// </summary>
    public Rune Rune { get; }

    private object? _drawnOn;
    private DrawnRune? _attachedDiacritic;

    /// <summary>
    /// Gets or sets the object which abstractly represents the "true" target of the QEffect, what it's "actually" drawn on.
    /// </summary>
    /// <remarks>
    /// <para>The types are generally of: <see cref="Creature"/>, <see cref="DrawnRune"/> (used for diacritics), <see cref="Dawnsbury.Core.Mechanics.Treasure.Item"/> (used for weapons, unarmed strikes).</para>
    /// <para>Used by other parts of the mod to assist with behavior such as disabling a QEffect (without automated C# garbage collection causing problems) when no creature is holding the item that the rune is drawn onto.</para>
    /// <para>This setter also sets <see cref="AttachedDiacritic"/>.</para>
    /// </remarks>
    public object? DrawnOn
    {
        get => _drawnOn;
        set
        {
            // Tell my old base rune that I am no longer
            // attached to it.
            if (this._drawnOn is DrawnRune cached)
            {
                _drawnOn = value;
                cached._attachedDiacritic = null;
                cached.UpdateDescription();
            }
            else
                _drawnOn = value;
            // Tell my new base rune that I am attached
            // to it.
            if (value is DrawnRune baseRune)
            {
                baseRune._attachedDiacritic = this;
                baseRune.UpdateDescription();
            }
            this.UpdateDescription();
        }
    }

    /// <summary>
    /// Gets or sets the diacritic rune attached to this DrawnRune, if any.
    /// </summary>
    /// <remarks>
    /// This setter also sets <see cref="DrawnOn"/>.
    /// </remarks>
    public DrawnRune? AttachedDiacritic
    {
        get => _attachedDiacritic;
        set
        {
            // Tell my diacritic that it is no longer
            // attached to me.
            if (this._attachedDiacritic is { } cached)
            {
                _attachedDiacritic = value;
                cached._drawnOn = null;
                cached.UpdateDescription();
            }
            else
                _attachedDiacritic = value;
            // Tell my diacritic that it is attached
            // to me.
            if (value is not null)
            {
                value._drawnOn = this;
                value.UpdateDescription();
            }
            this.UpdateDescription();
        }
    }

    /// <summary>
    /// See <see cref="Disabled"/> for functionality.
    /// </summary>
    private bool DisablePassive { get; set; }
    
    /// <summary>
    /// Get or set the function which generates a new description from itself.
    /// </summary>
    /// <list type="bullet">
    /// <item><see cref="DrawnRune"/>: This DrawnRune.</item>
    /// </list>
    /// <returns>(string) The new description of the rune effect.</returns>
    public Func<DrawnRune,string>? DescriptionGenerator { get; set; }
    
    /// <summary>
    /// Get or set the function which generates a new description from the Item it's attached to.
    /// </summary>
    /// <list type="bullet">
    /// <item><see cref="DrawnRune"/>: This DrawnRune.</item>
    /// <item><see cref="Item"/>: The Item that this rune is drawn onto.</item>
    /// </list>
    /// <returns>(string) The new description of the rune effect.</returns>
    public Func<DrawnRune,Item,string>? ItemDescriptionGenerator { get; set; }
    
    /// <summary>
    /// Get or set the function which generates a new description from the DrawnRune it's attached to.
    /// </summary>
    /// <list type="bullet">
    /// <item><see cref="DrawnRune"/>: This diacritic DrawnRune.</item>
    /// <item><see cref="DrawnRune"/>: The DrawnRune that this diacritic rune is drawn onto.</item>
    /// </list>
    /// <returns>(string) The new description of the rune effect.</returns>
    public Func<DrawnRune,DrawnRune,string>? DiacriticDescriptionGenerator { get; set; }

    #endregion
    
    #region Initializers

    /// <summary>
    /// Create a temporary drawn instance of a <see cref="Rune"/> in combat.
    /// </summary>
    /// <remarks>
    /// The default duration is <see cref="ExpirationCondition.Ephemeral"/> and must be set later. The default illustration is from <see cref="Rune.Illustration"/>.
    /// </remarks>
    /// <param name="drawAction">The action which drew the rune.</param>
    /// <param name="rune">The base that this rune is a drawn instance of.</param>
    /// <param name="description">The description of this effect for display on a creature token.</param>
    /// <seealso cref="QEffect(string, string, ExpirationCondition, Creature?, Illustration?)"/>
    public DrawnRune(
        CombatAction drawAction,
        Rune rune,
        string description)
        : base(
            rune.FullName,
            description,
            ExpirationCondition.Ephemeral,
            drawAction.Owner,
            rune.Illustration)
    {
        // If this was created with a different generator, then it
        // passes in "". So don't set this in that case.
        if (!string.IsNullOrEmpty(description))
            this.DescriptionGenerator = drThis => description;
        
        this.SourceAction = drawAction;
        this.Rune = rune;
        this.Traits = new List<Trait>(rune.Traits);
        
        // If this rune doesn't already have a specific tradition...
        if (!this.Traits.Any(trait => trait.IsTraditionTrait()))
        {
            // Add the traditions of whatever skills you're trained in.
            if (this.Source!.Skills.IsTrained(Skill.Arcana))
                this.Traits.Add(Trait.Arcane);
            if (this.Source!.Skills.IsTrained(Skill.Religion))
                this.Traits.Add(Trait.Divine);
            if (this.Source!.Skills.IsTrained(Skill.Nature))
                this.Traits.Add(Trait.Primal);
            if (this.Source!.Skills.IsTrained(Skill.Occultism))
                this.Traits.Add(Trait.Occult);
        }
        
        // Determine the way the rune is being applied.
        this.WithDrawDuration(DrawnRune.GetDrawTraitFromList(drawAction.Traits) ?? Trait.Traced);

        this.UpdateDescription();
        
        this.WhenExpires += qfThis =>
        {
            DrawnRune drThis = (qfThis as DrawnRune)!;
            if (drThis.DrawnOn is DrawnRune drOnto)
            {
                if (drThis.DamageDealtByRunesGainTrait is {} bonusTrait
                    // Don't remove from the drawn instance if the trait
                    // was normal for its stat block
                    && !drOnto.Rune.HasTrait(bonusTrait))
                    drOnto.Traits.Remove(bonusTrait);
            }
            drThis.DrawnOn = null;
            drThis.AttachedDiacritic = null;
        };
    }

    /// <summary>
    /// Creates a temporary drawn instance of a <see cref="Rune"/> in combat. This overload draws onto an item.
    /// </summary>
    /// <param name="drawAction">The action which drew the rune.</param>
    /// <param name="rune">The base that this rune is a drawn instance of.</param>
    /// <param name="itemDescriptionGenerator">The function that generates this description when the item changes. See: <see cref="ItemDescriptionGenerator"/></param>
    /// <param name="drawnOn">The item this was drawn on.</param>
    /// <seealso cref="QEffect(string, string, ExpirationCondition, Creature?, Illustration?)"/>
    public DrawnRune(
        CombatAction drawAction,
        Rune rune,
        Func<DrawnRune,Item,string> itemDescriptionGenerator,
        Item drawnOn)
        : this(
            drawAction,
            rune,
            "")
    {
        this.WithDrawnOnItem(drawnOn, itemDescriptionGenerator);
    }

    /// <summary>
    /// Creates a temporary drawn instance of a <see cref="Rune"/> in combat. This overload draws onto a rune.
    /// </summary>
    /// <param name="drawAction">The action which drew the rune.</param>
    /// <param name="rune">The base that this rune is a drawn instance of.</param>
    /// <param name="diacriticDescriptionGenerator">The function that generates this description when the rune it's drawn onto changes. See: <see cref="DiacriticDescriptionGenerator"/></param>
    /// <param name="drawnOn">The DrawnRune this was drawn on.</param>
    /// <seealso cref="QEffect(string, string, ExpirationCondition, Creature?, Illustration?)"/>
    public DrawnRune(
        CombatAction drawAction,
        Rune rune,
        Func<DrawnRune,DrawnRune,string> diacriticDescriptionGenerator,
        DrawnRune drawnOn)
        : this(
            drawAction,
            rune,
            "")
    {
        this.WithDrawnOnRune(drawnOn, diacriticDescriptionGenerator);
    }
    
    #endregion

    #region Callbacks
    
    // I have no idea what I want these to do just yet.
    
    // public Func<DrawnRune,CombatAction,DrawnRune,Task>? BeforeApplyingRune { get; set; }
    
    // public Func<DrawnRune,CombatAction,DrawnRune,Task>? AfterApplyingRune { get; set; }

    /// <summary>
    /// Happens before you are invoked or the rune you're attached to is invoked.
    /// </summary>
    /// <list type="bullet">
    /// <item><see cref="DrawnRune"/>: The drawn rune this lambda is being called on.</item>
    /// <item><see cref="CombatAction"/>: The action invoking the rune.</item>
    /// <item><see cref="DrawnRune"/>: The drawn rune that is about to be invoked.</item>
    /// </list>
    public Func<DrawnRune, CombatAction, DrawnRune, Task>? BeforeInvokingRune { get; set; }
    
    /// <summary>
    /// Happens after you are invoked or the rune you're attached to is invoked, before any runes are removed.
    /// </summary>
    /// <list type="bullet">
    /// <item><see cref="DrawnRune"/>: The drawn rune this lambda is being called on.</item>
    /// <item><see cref="CombatAction"/>: The action that invoked the rune.</item>
    /// <item><see cref="DrawnRune"/>: The drawn rune that was just invoked.</item>
    /// </list>
    public Func<DrawnRune, CombatAction, DrawnRune, Task>? AfterInvokingRune { get; set; }

    public Trait? DamageDealtByRunesGainTrait { get; set; } = null;
    
    #endregion
    
    #region Properties (set get accessors)
    
    /// <summary>
    /// If true, the drawn rune doesn't execute its passive behavior, such as Atryl lowering fire resistance.
    /// </summary>
    /// <remarks>
    /// To set true/false, use <see cref="EnableRune"/> and <see cref="DisableRune"/>
    /// </remarks>
    public bool Disabled => this.Hidden || this.DisablePassive;

    /// <summary>
    /// Gets this DrawnRune's <see cref="DrawTraits"/> trait.
    /// </summary>
    /// <exception cref="DrawTrait">Must be a trait contained in <see cref="DrawTraits"/>.</exception>
    public Trait DrawTrait =>
        this.Traits.First(trait =>
            DrawTraits.Contains(trait));

    /// <summary>
    /// Gets this drawn rune's traditions.
    /// </summary>
    public List<Trait> Traditions =>
        this.Traits.Where(trait => trait.IsTraditionTrait()).ToList();

    public bool IsArcane => this.Traditions.Contains(Trait.Arcane);
    
    public bool IsDivine => this.Traditions.Contains(Trait.Divine);
    
    public bool IsPrimal => this.Traditions.Contains(Trait.Primal);
    
    public bool IsOccult => this.Traditions.Contains(Trait.Occult);

    public override string ToString()
    {
        return this.Rune.ToString();
    }

    public string ToWordString(bool coloredItalic = false)
    {
        return this.Rune.ToWordString(coloredItalic);
    }

    #endregion

    #region Methods

    public static bool ShouldNotPerformPassiveEffect(QEffect qf)
    {
        if (qf is not DrawnRune dr)
            return false;
        return ShouldNotPerformPassiveEffect(dr);
    }

    public static bool ShouldNotPerformPassiveEffect(DrawnRune dr)
    {
        return dr.Disabled || !dr.IsFirstInstanceOf();
    }

    private static bool IsADrawnRune(Creature? runesmith, QEffect qf, bool includeDisabled = false)
    {
        return qf is DrawnRune dr
               && (runesmith == null || dr.Source == runesmith)
               && dr.Traits.Contains(Trait.Rune)
               && !dr.Traits.Contains(Trait.Invocation)
               && (!dr.Disabled || includeDisabled);
    }

    public static bool IsARuneBearer(Creature? runesmith, Creature runeBearer, bool includeDisabled = false)
    {
        return runeBearer.QEffects.Any(qf => IsADrawnRune(runesmith, qf, includeDisabled));
    }

    /// <summary>
    /// Creates a list of DrawnRunes on the rune-bearing Creature.
    /// </summary>
    /// <param name="runesmith">(nullable) The creature who drew the runes. If null, provides all DrawnRunes.</param>
    /// <param name="runeBearer">The creature with runes drawn on them.</param>
    /// <param name="includeDisabled">If true, include disabled runes (such as for the Runic Reprisal feat).</param>
    public static List<DrawnRune> GetDrawnRunes(Creature? runesmith, Creature runeBearer, bool includeDisabled = false)
    {
        List<DrawnRune> drawnRunes = runeBearer.QEffects
            .Where(qf => IsADrawnRune(runesmith, qf, includeDisabled))
            .Cast<DrawnRune>()
            .ToList();
        return drawnRunes;
    }

    /// <summary>
    /// Creates a list of DrawnRunes on all rune-bearing Creatures.
    /// </summary>
    /// <param name="runesmith">The creature who drew the runes.</param>
    /// <param name="includeDisabled">If true, include disabled runes (such as for the Runic Reprisal feat).</param>
    public static List<DrawnRune> GetAllDrawnRunes(Creature runesmith, bool includeDisabled = false)
    {
        return runesmith.Battle.AllCreatures
            .SelectMany(cr =>
                DrawnRune.GetDrawnRunes(runesmith, cr, includeDisabled))
            .Distinct()
            .ToList();
    }

    /// <summary>
    /// Is this QEffect an invokeable rune.
    /// </summary>
    /// <param name="runesmith">(nullable) The creature who drew the runes. If null, a source is not required.</param>
    /// <param name="qf">The QEffect which must be a DrawnRune.</param>
    /// <param name="includeDisabled">If true, include disabled runes (such as for the Runic Reprisal feat).</param>
    public static bool IsInvokableRune(Creature? runesmith, QEffect qf, bool includeDisabled = false)
    {
        return qf is DrawnRune dr
               && (runesmith is null || dr.Source == runesmith)
               && dr.Traits.Contains(Trait.Rune) // with the rune trait,
               && !dr.Traits.Contains(Trait.Invocation) // but not the invocation trait,
               && !dr.Traits.Contains(Trait.Diacritic) // nor is a diacritic rune.
               && (!dr.Disabled || includeDisabled)
               && (dr.Rune.InvocationProperties.TargetingRequirements.Count == 0
                   || runesmith is null
                   /*|| runesmith.Battle.AllCreatures.Any(cr =>
                       dr.Rune.InvocationProperties.IsLegalTarget(runesmith, cr)
                       )*/
                   || dr.Rune.InvocationProperties.IsLegalTarget(runesmith, dr.Owner)
                   );
        /*if (qf is not DrawnRune dr)
            return false;
        if (runesmith is not null && dr.Source != runesmith)
            return false;
        if (!dr.Traits.Contains(Trait.Rune))
            return false;
        if (dr.Traits.Contains(Trait.Invocation))
            return false;
        if (dr.Traits.Contains(Trait.Diacritic))
            return false;
        if (dr.Disabled && !includeDisabled)
            return false;
        if (dr.Rune.InvocationProperties.TargetingRequirements.Count == 0)
            return true;
        if (runesmith is null)
            return true;
        if (runesmith.Battle.AllCreatures.Any(cr =>
                dr.Rune.InvocationProperties.IsLegalTarget(runesmith, cr)))*/
    }
    
    /// <summary>
    /// Creates the formatted description of this trait for tooltips.
    /// </summary>
    [return: NotNullIfNotNull("trait")]
    public static string? TraitToDescription(Trait? trait)
    {
        return trait?.ToStringOrTechnical().WithTag("i").WithColor("Firebrick");
    }

    /// <summary>
    /// Gets the draw duration trait from the list, if any.
    /// </summary>
    /// <seealso cref="DrawTraits"/>
    public static Trait? GetDrawTraitFromList(IEnumerable<Trait> traits)
    {
        Trait? drawTrait = traits.FirstOrDefault(trait =>
            trait == ModData.Traits.Tattooed
            || trait == Trait.Etched
            || trait == Trait.Traced);

        return drawTrait;
    }

    /// <summary>
    /// Creates the formatted description of this rune's traditions for tooltips.
    /// </summary>
    public string? TraditionsToDescription()
    {
        if (this.Traditions.Count == 0)
            return null;
        return string.Join(", ", this.Traditions.Select(trait =>
                trait.ToStringOrTechnical()))
            .WithTag("i")
            .WithColor("Firebrick");
    }

    /// <summary>
    /// Gets the fully formatted description of this rune for tooltips.
    /// </summary>
    /// <param name="headersOnly">If true, exclude the body of the description and only include the headers.</param>
    public string GetDescription(bool headersOnly = false)
    {
        List<string> lines = [];
        
        // Draw trait
        Trait drawTrait = this.DrawTrait;
        lines.Add(DrawnRune.TraitToDescription(drawTrait));
        
        // Traditions and bonus traits
        string? traditions = this.TraditionsToDescription();
        string? bonusTrait = DrawnRune.TraitToDescription(this.AttachedDiacritic?.DamageDealtByRunesGainTrait);
        if (!string.IsNullOrEmpty(traditions))
        {
            if (bonusTrait is not null)
                lines.Add(traditions + $"; {bonusTrait}");
            else
                lines.Add(traditions);
        }
        else if (bonusTrait is not null)
            lines.Add(bonusTrait);
        
        if (!headersOnly)
        {
            // Generate the description
            string description =
                (this.DrawnOn is Item itemTarget
                    ? this.ItemDescriptionGenerator?.Invoke(this, itemTarget)
                    : null)
                ?? (this.DrawnOn is DrawnRune runeTarget
                    ? this.DiacriticDescriptionGenerator?.Invoke(this, runeTarget)
                    : null)
                ?? this.DescriptionGenerator?.Invoke(this)
                ?? "[NO DESCRIPTION SET]";
            if (!headersOnly)
                lines.Add(description);

            // Runic Tattoo addition
            if (drawTrait == ModData.Traits.Tattooed)
                lines.Add(
                    "\n{i}{Blue}If invoked, this rune won't be available until your next daily preparations.{/Blue}{/i}");
        }

        return string.Join("\n", lines);
    }

    /// <summary>
    /// Update this rune's description, generating from scratch.
    /// </summary>
    public void UpdateDescription()
    {
        this.Description = this.GetDescription();
    }

    public DrawnRune WithDescriptionGenerator(Func<DrawnRune,string>? newDescriptionGenerator)
    {
        this.DescriptionGenerator = newDescriptionGenerator;
        this.UpdateDescription();
        return this;
    }
    
    /// <summary>
    /// Sets the rune as disabled and optionally retains the icon on the creature portrait.
    /// </summary>
    /// <param name="showRuneOnCreature"></param>
    /// <seealso cref="Disabled"/>
    public void DisableRune(bool showRuneOnCreature = false)
    {
        this.DisablePassive = true;
        if (!showRuneOnCreature)
            this.HideFromPortrait = true;
    }

    /// <summary>
    /// Sets the rune as enabled and optionally keeps the icon hidden on the creature portrait.
    /// </summary>
    /// <param name="showRuneOnCreature"></param>
    /// <seealso cref="Disabled"/>
    public void EnableRune(bool showRuneOnCreature = true)
    {
        this.DisablePassive = false;
        if (showRuneOnCreature)
            this.HideFromPortrait = false;
    }

    /// <summary>
    /// Gets whether this instance is the first instance among multiple drawn runes of this kind.
    /// </summary>
    /// <remarks>
    /// Used to determine whether an effect should apply more than once by only applying for the first instance.
    /// </remarks>
    public bool IsFirstInstanceOf()
    {
        return this.Owner.QEffects.FirstOrDefault(qf =>
            qf is DrawnRune dr
            && dr.Rune.Id == this.Rune.Id) == this;
    }

    public new DrawnRune WithTrait(Trait trait)
    {
        return ((this as QEffect).WithTrait(trait) as DrawnRune)!;
    }
    
    /// <summary>
    /// Applies the supplied Etched or Traced trait, and modifies the duration of the QEffect according to Etched and Traced behavior.
    /// </summary>
    /// <param name="newTrait">The <see cref="ModData.Traits.Etched"/> or <see cref="ModData.Traits.Traced"/> trait.</param>
    /// <returns></returns>
    public DrawnRune WithDrawDuration(Trait? newTrait)
    {
        if (!newTrait.HasValue)
            return this;
        
        foreach (Trait drawTrait in DrawTraits)
            this.Traits.Remove(drawTrait);
        
        this.Traits.Add(newTrait.Value);

        if (newTrait.Value == ModData.Traits.Tattooed
            || newTrait.Value == ModData.Traits.Orbiting
            || newTrait.Value == Trait.Etched)
            this.ExpiresAt = ExpirationCondition.Never;
        else if (newTrait.Value == Trait.Traced)
            this.WithExpirationAtEndOfSourcesNextTurn(this.Source!, true);

        UpdateDescription();

        return this;
    }

    /// <summary>
    /// Regulates an item to behave as if it's attached to an Item instead of a Creature.
    /// </summary>
    /// <remarks>
    /// This uses a StateCheck, so it's ideal to not overwrite the state and instead add onto it.
    /// </remarks>
    /// <param name="drawTarget">The item being drawn onto.</param>
    /// <param name="newDescriptionGenerator">If this function is called for any reason without using the DrawnRune constructor that requires a <see cref="ItemDescriptionGenerator"/>, this is that new generator.</param>
    private DrawnRune WithDrawnOnItem(Item drawTarget, Func<DrawnRune,Item,string>? newDescriptionGenerator)
    {
        if (newDescriptionGenerator is not null)
            this.ItemDescriptionGenerator = newDescriptionGenerator;
        this.DrawnOn = drawTarget;
        this.StateCheck += qfThis =>
        {
            DrawnRune drThis = (qfThis as DrawnRune)!;
            // Regenerate the description in case the rune's been moved to a new item.
            drThis.UpdateDescription();
            
            // Find who is "holding" this item or unarmed attack
            Creature? holder = null;
            if (drThis.DrawnOn is Item drawnOn)
            {
                // Find the first creature who possesses this item.
                holder = drThis.Owner.Battle.AllCreatures
                    // Always put the owner of the effect first to avoid identical unarmeds moving around.
                    // This works because `true` evaluates as higher than `false` and doesn't alter the rest.
                    .OrderByDescending(cr => cr == drThis.Owner)
                    .FirstOrDefault(cr =>
                        cr.AllItems
                            .Union(cr.Weapons)
                            .Union([cr.BaseArmor])
                            .WhereNotNull()
                            .Any(item =>
                                ItemIsSameAsSource(item, drawnOn)));
                
                // If the item moved to a new handler, move the DrawnRune to that creature.
                if (holder is not null
                    && holder != drThis.Owner)
                {
                    CommonRuneRules.MoveRuneToTarget(drThis, holder, drawnOn);
                }
            }
            
            // Disable the rune if it's not in play
            // Don't enable it if it's a Runic Reprisal rune.
            if (holder is not null
                && !drThis.Traits.Contains(ModData.Traits.Reprised))
                this.EnableRune(true);
            else
                this.DisableRune(drThis.Traits.Contains(ModData.Traits.Reprised));
        };
        
        return this;

        bool ItemIsSameAsSource(Item potentialItem, Item drawnOn)
        {
            if (drawnOn.HasTrait(Trait.Unarmed))
            {
                if (potentialItem == drawnOn
                    || (drawnOn.ItemName is not ItemName.None
                        && potentialItem.ItemName == drawnOn.ItemName)
                    || potentialItem.Name == drawnOn.Name
                    || potentialItem.BaseHumanName == drawnOn.BaseHumanName
                    || potentialItem.ProsaicName == drawnOn.ProsaicName)
                    return true;
            }
            else if (potentialItem == drawnOn)
                return true;

            return false;
        }
    }
    
    public DrawnRune WithDrawnOnRune(DrawnRune rune, Func<DrawnRune,DrawnRune,string>? newDescriptionGenerator)
    {
        if (newDescriptionGenerator is not null)
            this.DiacriticDescriptionGenerator = newDescriptionGenerator;
        this.DrawnOn = rune;
        this.StateCheck += qfThis =>
        {
            DrawnRune drThis = (qfThis as DrawnRune)!;
            
            // Find who is "bearing" this rune
            Creature? bearer = null;
            if (drThis.DrawnOn is DrawnRune drawnOn)
            {
                // Regenerate the description in case the diacritic's been moved to a new rune.
                // (This shouldn't be null, but it's a solid fallback in case it is)
                drThis.Description = this.DiacriticDescriptionGenerator?.Invoke(drThis, drawnOn) ?? "[NO DESCRIPTION]";
                drThis.UpdateDescription();

                // Find the first creature who possesses this item.
                bearer = drThis.Owner.Battle.AllCreatures
                    // Always put the owner of the effect first to avoid identical unarmeds moving around.
                    // This works because `true` evaluates as higher than `false` and doesn't alter the rest.
                    .OrderByDescending(cr => cr == drThis.Owner)
                    .FirstOrDefault(cr => cr.QEffects.Contains(drawnOn));
                
                // If the rune moved to a new handler, move the diacritic DrawnRune to that creature.
                if (bearer is not null
                    && bearer != drThis.Owner)
                {
                    CommonRuneRules.MoveRuneToTarget(drThis, bearer, drawnOn);
                }
            }
            // Unlike other regulators, if this is null, it needs to be deleted immediately.
            else
            {
                drThis.ExpiresAt = ExpirationCondition.Immediately;
                return;
            }
            
            // Disable the rune if it's not in play
            // Don't enable it if it's a Runic Reprisal rune.
            if (bearer is not null
                && !drThis.Traits.Contains(ModData.Traits.Reprised))
                this.EnableRune(true);
            else
                this.DisableRune(false);
        };
        
        return this;
    }

    /// <summary>
    /// Creates a template QEffect to be used any time a persistent effect from a rune's invocation would be left behind.
    /// </summary>
    /// <param name="description">The QEffect's description.</param>
    /// <param name="expiresAt">When the QEffect expires.</param>
    /// <param name="adjustQf">Adjustments to make to the effect.</param>
    public QEffect NewInvocationEffect(
        string description,
        ExpirationCondition expiresAt,
        Action<QEffect>? adjustQf)
    {
        QEffect invokedEffect = new QEffect()
        {
            Name = $"Invoked {this.Rune.FullName}",
            Description = description,
            Illustration = new SuperimposedIllustration(
                this.Illustration ?? IllustrationName.None,
                ModData.Illustrations.CheckSymbol),
            Traits = [Trait.Invocation],
            Source = this.Source,
            ExpiresAt = expiresAt,
        };
        adjustQf?.Invoke(invokedEffect);
        return invokedEffect;
    }

    #endregion
}