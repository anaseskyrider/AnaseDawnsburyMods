using Dawnsbury.Audio;
using Dawnsbury.Auxiliary;
using Dawnsbury.Core;
using Dawnsbury.Core.CharacterBuilder.Feats;
using Dawnsbury.Core.CombatActions;
using Dawnsbury.Core.Creatures;
using Dawnsbury.Core.Creatures.Parts;
using Dawnsbury.Core.Mechanics;
using Dawnsbury.Core.Mechanics.Core;
using Dawnsbury.Core.Mechanics.Enumerations;
using Dawnsbury.Core.Mechanics.Targeting;
using Dawnsbury.Core.Mechanics.Treasure;
using Dawnsbury.Core.Possibilities;
using Dawnsbury.Display;
using Dawnsbury.Display.Text;
using Dawnsbury.IO;
using Dawnsbury.Modding;
using Microsoft.Xna.Framework;

namespace Dawnsbury.Mods.MoreBasicActions;

// TODO: Stacking DC penalties for repeat Aid.

/// <summary>
/// Contains all the logic for the Aid basic action. Any modder looking to make a feature that's compatible with Aiding should look for the <see cref="ModData.ActionIds.PrepareToAid"/> and <see cref="ModData.ActionIds.AidReaction"/> action IDs. By using <see cref="ModManager.TryParse(string technicalName, out T enumValue)"/>, it will be compatible regardless of load order. See <see cref="ModLoader.LoadMod()"/> for usable code.
/// </summary>
public static class Aid
{
    public static (string FlavorText, string RulesText) BasicPrepareToAidDescription = (
            "{i}You prepare to help your ally with a task outside your turn.{/i}",
            "Choose an ally or enemy and a skill or attack rolls. When that ally makes the chosen check while within your reach, or that enemy is targeted by the chosen check while within your reach, you can use the aid {icon:Reaction} reaction for that check as the trigger.");
    
    public static string BasicAidReactionDescription =>
        $$"""
          {b}Trigger{/b} An ally is about to attempt a check, and you prepared to aid that ally's check.
          {b}Effect{/b} Attempt the check that you prepared to aid with against DC {{AidDC()}}.{{S.FourDegreesOfSuccess(
              "You grant your ally a +2 circumstance bonus to the triggering check. The bonus increases to +3 if you're a master with the check, or +4 if you're legendary.",
              "You grant your ally a +1 circumstance bonus to the triggering check.",
              "No effect.",
              "Your ally takes a -1 circumstance penalty to the triggering check.")}}
          
          Each time you Aid a check made against an enemy, future attempts to Aid actions against them takes an increasing penalty for each attempt you make: -2, -5, -10.
          """;

    public enum AidKind
    {
        Skill,
        Attack
    }

    public static void LoadAid()
    {
        // Add Prepare to Aid to every creature.
        ModManager.RegisterActionOnEachCreature(cr =>
        {
            if (cr.HasTrait(Trait.Mindless) || cr.HasTrait(Trait.Object))
                return;
            
            QEffect aidLoader = new QEffect()
            {
                Name = "AidLoader",
                ProvideActionIntoPossibilitySection = (qfThis, section) =>
                {
                    PossibilitySectionId sectionId =
                        PlayerProfile.Instance.IsBooleanOptionEnabled(ModData.BooleanOptions.AidAndReadyInSubmenus)
                            ? PossibilitySectionId.OtherManeuvers
                            : PossibilitySectionId.SkillActions;
                    if (section.PossibilitySectionId != sectionId)
                        return null;
                    
                    SubmenuPossibility aidMenu = new SubmenuPossibility(
                        ModData.Illustrations.Aid,
                        "Prepare to Aid")
                    {
                        SubmenuId = ModData.SubmenuIds.PrepareToAid,
                        Subsections =
                        {
                            new PossibilitySection("Attack rolls")
                            {
                                PossibilitySectionId = ModData.PossibilitySectionIds.AidAttacks,
                                Possibilities = CreatePrepareToAidAttacks(cr),
                            },
                            new PossibilitySection("Skill checks")
                            {
                                PossibilitySectionId = ModData.PossibilitySectionIds.AidSkills,
                                Possibilities = CreatePrepareToAidSkills(cr),
                            },
                        },
                        SpellIfAny = new CombatAction(
                            cr,
                            ModData.Illustrations.Aid,
                            "Prepare to Aid",
                            [ModData.ModTrait],
                            $"""
                             {BasicPrepareToAidDescription}

                             {BasicAidReactionDescription}
                             """,
                            Target.AdjacentCreature()),
                    };

                    return aidMenu;
                },
            };
            
            cr.AddQEffect(aidLoader);
        });
        
        TrueFeat cooperativeNature = new TrueFeat(
                ModData.FeatNames.CooperativeNature, 1,
                "The short human life span lends perspective and has taught you from a young age to set aside differences and work with others to achieve greatness.",
                "You gain a +4 circumstance bonus on checks to Aid {icon:Reaction}.",
                [Trait.Human])
            .WithPermanentQEffect(
                "You have a permanent +4 circumstance bonus on checks to Aid {icon:Reaction}.",
                qfFeat =>
                {
                    qfFeat.BonusToAttackRolls = (qfThis, action, defender) =>
                    {
                        if (action.Name.Contains("Aid Strike") || action.ActionId == ModData.ActionIds.AidReaction)
                            return new Bonus(4, BonusType.Circumstance, "Cooperative Nature");

                        return null;
                    };
                });
        ModManager.AddFeat(cooperativeNature);
    }

    public static List<Possibility> CreatePrepareToAidSkills(Creature owner)
    {
        List<Possibility> possibilities = [];
        
        foreach (Skill skill in Skills.AllSkills)
        {
            if (!PlayerProfile.Instance.IsBooleanOptionEnabled(ModData.BooleanOptions.UntrainedAid)
                && owner.Proficiencies.Get(Skills.SkillToTrait(skill)) == Proficiency.Untrained)
                continue;
            ActionPossibility skillAid = new ActionPossibility(CreatePrepareToAidSkill(owner, skill))
            {
                Caption = skill.ToStringOrTechnical(),
                Illustration = IllustrationName.Action, //Illustration = ModData.Illustrations.Aid,
            };
            possibilities.Add(skillAid);
        }
        return possibilities;
    }
    
    public static List<Possibility> CreatePrepareToAidAttacks(Creature owner)
    {
        List<Possibility> possibilities = [];
        
        CombatAction prepare = CreatePrepareToAidAttack(owner);
        
        ActionPossibility attackAid = new ActionPossibility(prepare)
        {
            Caption = "Attack roll",
            Illustration = IllustrationName.Action, //Illustration = ModData.Illustrations.Aid,
        };
        possibilities.Add(attackAid);
        
        return possibilities;
    }

    public static CombatAction CreatePrepareToAidSkill(Creature owner, Skill skill)
    {
        Proficiency rank = owner.Proficiencies.Get(Skills.SkillToTrait(skill));
        
        CombatAction prepare = CreatePrepareToAid(
                owner,
                [],
                skill switch
                {
                    Skill.Athletics or Skill.Acrobatics or Skill.Medicine or Skill.Thievery =>
                        (self, aidableAction) => self.Space.NaturalReach,
                    Skill.Crafting => (self, aidableAction) =>
                        aidableAction is null || aidableAction.Name.Contains("Recall Weakness")
                            ? 6 : self.Space.NaturalReach,
                    _ => (_, _) => 6
                },
                AidKind.Skill, skill,
                (aider, ca) => ca.ActiveRollSpecification?.TaggedDetermineBonus.InvolvedSkill == skill, new ActiveRollSpecification(
                    TaggedChecks.SkillCheck(skill),
                    Checks.FlatDC(AidDC())),
                rank);

        return prepare;
    }

    public static CombatAction CreatePrepareToAidAttack(Creature owner)
    {
        (Item? Weapon, Proficiency Rank) mostProficient = owner.Weapons
            // Must have weapon properties,
            // must be wielded in two hands (which only two-hand capable items can be)
            // or isn't a two-handed item.
            .Where(item =>
                item.WeaponProperties is not null
                && (item.WieldedInTwoHands || !item.HasTrait(Trait.TwoHanded)))
            // Return the item itself and its rank
            .Select(wep => (
                Weapon: (Item?)wep,
                Rank: (Proficiency)Math.Max(
                    (int)owner.Proficiencies.Get(wep.Traits),
                    (int)Proficiency.Untrained)))
            // If empty, get the default output
            .DefaultIfEmpty((Weapon: null, Rank: Proficiency.Untrained))
            // Sort by highest proficiency
            .OrderByDescending(tup => tup.Rank)
            // Then by highest range
            .ThenByDescending(tup => ((List<int>)
            [
                tup.Weapon?.WeaponProperties!.MaximumRange ?? 0,
                tup.Weapon?.WeaponProperties!.RangeIncrement ?? 0,
                tup.Weapon?.DetermineReach(owner) ?? owner.Space.NaturalReach
            ]).Max())
            // And get the best one
            .First();

        List<Trait> bonusTraits = [];
        if (mostProficient.Weapon is not null)
        {
            bonusTraits.AddRange(
                ((List<Trait>)[Trait.Melee, Trait.Ranged, Trait.Finesse, Trait.DoNotAddStrengthToAttack, Trait.Brutal])
                .Where(trait => mostProficient.Weapon.HasTrait(trait)));
        }
            
        CombatAction prepare = CreatePrepareToAid(
                owner,
                bonusTraits,
                (self, aidableAction) => mostProficient.Weapon?.DetermineReach(self) ?? self.Space.NaturalReach,
                AidKind.Attack, null,
                (aider, ca) => // Must be an attack roll without an involved skill
                    ca.HasTrait(Trait.Attack)
                    && ca.ActiveRollSpecification?.TaggedDetermineBonus.InvolvedSkill is null,
                new ActiveRollSpecification(
                    Checks.Attack(mostProficient.Weapon ?? new Item(IllustrationName.None, "Unarmed", Trait.Unarmed), 0),
                    Checks.FlatDC(AidDC())),
                mostProficient.Rank)
            .WithExtraTrait(Trait.ReactiveAttack);
        
        return prepare;
    }

    /// <summary>
    /// Creates an action to Prepare to Aid.
    /// </summary>
    /// <param name="aider">The creature Preparing to Aid.</param>
    /// <param name="bonusReactionTraits">Any bonus traits to the Aid reaction's CombatAction.</param>
    /// <param name="getAidRange">Determine the range of your ability to Aid. Gettable at the moment of the reaction's trigger.</param>
    /// <param name="aidWhatKind">Whether you are Aiding a skill or an attack roll.</param>
    /// <param name="aidWhatSpecificSkill">If you are aiding a skill, this is that skill. If you are aiding any skill, this should be null. This is used for text presentation. IsAidableAction must still determine if the action involves a legal skill.</param>
    /// <param name="isAidableAction">Determine whether the triggering action can be Aided. Gettable at the moment of the reaction's trigger. Parameters are: aiding creature (you), the action that could be aided.</param>
    /// <param name="aidingHow">How you are Aiding, which could be with a skill check or attack roll.</param>
    /// <param name="rank">The rank of the aid's check, which determines the effects of your check result.</param>
    public static CombatAction CreatePrepareToAid(Creature aider, List<Trait> bonusReactionTraits, Func<Creature, CombatAction?, int> getAidRange, AidKind aidWhatKind, Skill? aidWhatSpecificSkill, Func<Creature,CombatAction,bool> isAidableAction, ActiveRollSpecification aidingHow, Proficiency rank)
    {
        string aidingWhat = aidWhatKind is AidKind.Skill
            ? $"{aidWhatSpecificSkill?.ToStringOrTechnical() ?? "skill"} check"
            : "attack roll";
        
        return new CombatAction(
            aider,
            ModData.Illustrations.Aid, //IllustrationName.Action,
            "Prepare to Aid".AppendSubtitle(aidingWhat.Capitalize()),
            [ModData.ModTrait, ModData.Traits.AidReaction, Trait.DoNotShowOverheadOfActionName],
            CreatePrepareToAidDescription(aider, rank, aidWhatKind, aidWhatSpecificSkill, getAidRange, aidingHow),
            Target.RangedCreature(99)
                .WithAdditionalConditionOnTargetCreature((a,d) =>
                    a == d ? Usability.NotUsableOnThisCreature("self") : Usability.Usable))
        .WithActionCost(1)
        .WithActionId(ModData.ActionIds.PrepareToAid)
        .WithSoundEffect(SfxName.OpenPage)
        .WithTargetingTooltip((action, target, _) =>
        {
            CombatAction aidReaction = CreateAidReaction(action.Owner, bonusReactionTraits, aidingHow, rank, CombatAction.CreateSimple(action.Owner, ""));
            CheckBreakdown breakdown = CombatActionExecution.BreakdownAttackForTooltip(aidReaction, target);
            return breakdown.TooltipDescription;
        })
        .WithEffectOnEachTarget(async (action, aider_2, aidee, _) =>
        {
            bool isEnemy = aider_2.EnemyOf(aidee);
            
            QEffect canBeAided = ReceivingAidEffect(
                aider_2,
                aidingWhat.Capitalize(),
                isEnemy
                    ? $"{aidingWhat.WithColor("Blue")}s against you"
                    : $"your {aidingWhat.WithColor("Blue")}s",
                aidingHow, rank, bonusReactionTraits, getAidRange, isAidableAction, isEnemy);
            canBeAided.SourceAction = action;
                
            aidee.AddQEffect(canBeAided);

            // Detailed log of the action taken
            string aidingWhatLower = aidingWhat.ToLower();
            aider_2.Battle.Log(
                $"{aider_2} can Aid {{icon:Reaction}} {(isEnemy ? $"{AorAn(aidingWhatLower)} {aidingWhatLower} against {aidee.Name}" : $"{aidee.Name}'s {aidingWhatLower}")}.",
                action.Name,
                action.Description,
                action.Traits);
        });
    }

    /// <summary>
    /// Create the preparation effect that triggers Aid reactions.
    /// </summary>
    /// <param name="aider">The Creature who Prepared to Aid.</param>
    /// <param name="subtitle">The subtitle describing what kind of checks are being aided, such as "Crafting check" or "Skill check" or "Attack roll".</param>
    /// <param name="aidWhatDescription">The description of what is being aided in the tooltip description, which clarifies whether it's checks you make or checks against you.</param>
    /// <param name="aidingHow">How the aider is Aiding.</param>
    /// <param name="rank">The proficiency rank of the Aid being given.</param>
    /// <param name="bonusReactionTraits">Any bonus traits to the Aid reaction itself.</param>
    /// <param name="getAidRange">Determine the range of your ability to Aid. Gettable at the moment of the reaction's trigger.</param>
    /// <param name="isAidableAction">Determine whether the triggering action can be Aided. Gettable at the moment of the reaction's trigger. Parameters are: aiding creature (you), the action that could be aided.</param>
    /// <param name="aidActionsAgainstMe"></param>
    public static QEffect ReceivingAidEffect(
        Creature aider,
        string subtitle,
        string aidWhatDescription,
        ActiveRollSpecification aidingHow,
        Proficiency rank,
        List<Trait> bonusReactionTraits,
        Func<Creature, CombatAction?, int> getAidRange,
        Func<Creature, CombatAction,bool> isAidableAction,
        bool aidActionsAgainstMe)
    {
        string aiderString = $"{aider.Illustration.IllustrationAsIconString}{aider.ToColoredName()}";
        QEffect aidEffect = new QEffect(
            "Receiving Aid".AppendSubtitle(subtitle),
            $"While you are within {((getAidRange(aider, null) * 5) + " feet").WithColor("Blue")} of {aiderString}, they can Aid {{icon:Reaction}} {aidWhatDescription}.\n",
            ExpirationCondition.ExpiresAtStartOfSourcesTurn,
            aider,
            ModData.Illustrations.Aid)
        {
            Id = ModData.QEffectIds.PreparedToAid,
            Tag = aidingHow,
            StateCheck = qfThis =>
            {
                qfThis.Description = $"While you are within {((getAidRange(aider, null) * 5) + " feet").WithColor("Blue")} of {aiderString}, they can Aid {{icon:Reaction}} {aidWhatDescription}.\n";
            },
        };

        if (aidActionsAgainstMe)
            aidEffect.YouAreTargeted = async (qfThis, action) =>
            {
                if (action.ActionId == ModData.ActionIds.PrepareToAid // Can't be Prepare to Aid
                    || action.ActionId == ModData.ActionIds.AidReaction // Can't be Aid
                    || !action.Owner.FriendOfAndNotSelf(qfThis.Source!) // Must be from someone else
                    || qfThis.Owner.DistanceToWith10FeetException(qfThis.Source!) >
                    getAidRange(qfThis.Source!, action) // Must be in range
                    || action.ActiveRollSpecification is null // Must have an active roll spec
                    || !isAidableAction(qfThis.Source!, action))
                    return;

                string checkName = action.ActiveRollSpecification?.TaggedDetermineBonus.InvolvedSkill is { } skill
                    ? skill.ToStringOrTechnical() + " check"
                    : "Attack roll";

                if (await qfThis.Owner.Battle.AskToUseReaction(
                        qfThis.Source!,
                        $$"""
                          {b}Aid {icon:Reaction}{/b}
                          {{action.Owner.Illustration.IllustrationAsIconString}}{{action.Owner.ToColoredName()}} is about to make {{AorAn(checkName)}} {{checkName.WithColor("Blue")}} with {{action.Name.WithColor("Blue")}} against {{qfThis.Owner.Illustration.IllustrationAsIconString}}{{qfThis.Owner.ToColoredName()}}.
                          """,
                        ModData.Illustrations.Aid,
                        ["Aid {icon:Reaction}"]) == 0)
                {
                    if (await DoAidReaction(
                            qfThis.Source!,
                            (ActiveRollSpecification)qfThis.Tag!,
                            rank,
                            bonusReactionTraits,
                            action)
                        is not null)
                        qfThis.ExpiresAt = ExpirationCondition.Immediately;
                }
            };
        else
            aidEffect.BeforeYourActiveRoll = async (qfThis, action, defender) =>
            {
                if (action.ActionId == ModData.ActionIds.PrepareToAid // Can't be Prepare to Aid
                    || action.ActionId == ModData.ActionIds.AidReaction // Can't be Aid
                    || !action.Owner.FriendOfAndNotSelf(qfThis.Source!) // Must be from someone else
                    || qfThis.Owner.DistanceToWith10FeetException(qfThis.Source!) > getAidRange(qfThis.Source!, action) // Must be in range
                    || !isAidableAction(qfThis.Source!, action))
                    return;

                string checkName = action.ActiveRollSpecification?.TaggedDetermineBonus.InvolvedSkill is { } skill
                    ? skill.ToStringOrTechnical() + " check"
                    : "Attack roll";

                if (await qfThis.Owner.Battle.AskToUseReaction(
                        qfThis.Source!,
                        $$"""
                          {b}Aid {icon:Reaction}{/b}
                          {{qfThis.Owner.Illustration.IllustrationAsIconString}}{{qfThis.Owner.ToColoredName()}} is about to make {{AorAn(checkName)}} {{checkName.WithColor("Blue")}} with {{action.Name.WithColor("Blue")}} against {{defender.Illustration.IllustrationAsIconString}}{{defender.ToColoredName()}}.
                          """,
                        ModData.Illustrations.Aid,
                        [ModData.Traits.AidReaction],
                        ["Aid {icon:Reaction}"]) == 0)
                {
                    if (await DoAidReaction(
                            qfThis.Source!,
                            (ActiveRollSpecification)qfThis.Tag!,
                            rank,
                            bonusReactionTraits,
                            action)
                        is not null)
                    {
                        qfThis.ExpiresAt = ExpirationCondition.Immediately;
                    }
                }
            };
        
        return aidEffect;
    }

    public static QEffect ApplyAidPenalty(Creature aider, Creature affectedEnemy)
    {
        QEffect? aidPenalty = affectedEnemy.QEffects.FirstOrDefault(qf =>
            qf.Id == ModData.QEffectIds.AidPenalty
            && qf.Source == aider);

        if (aidPenalty is null)
        {
            aidPenalty = AidPenalty(aider);
            affectedEnemy.AddQEffect(aidPenalty);
        }
        else
        {
            // Penalty is 2, 5, 10.
            aidPenalty.Value = aidPenalty.Value < 2 ? 2
                : aidPenalty.Value < 5 ? 5
                : aidPenalty.Value < 10 ? 10
                : aidPenalty.Value;
        }

        return aidPenalty;
    }

    public static QEffect AidPenalty(Creature aider)
    {
        return new QEffect()
        {
            Id = ModData.QEffectIds.AidPenalty,
            Key = $"AidPenalty:{aider.Name}",
            Source = aider,
            Value = 2,
        }
        .AddGrantingOfTechnical(
            // qfThis.Owner is the enemy who is harder to Aid against.
            // This should only apply to the one making Aid checks.
            (qfThis, cr) => cr == qfThis.Source,
            // qfTech.Owner is the owner's enemies (typically the PCs), who have a harder time aiding actions made against them.
            (qfThis, qfTech) => qfTech.BonusToAttackRolls = (qfTech2, action, target) =>
                action.ActionId == ModData.ActionIds.AidReaction
                && (target == qfThis.Owner || (action.Tag as CombatAction)?.ChosenTargets.ChosenCreature == qfThis.Owner)
                    ? new Bonus(-qfThis.Value, BonusType.Untyped, "Multiple Aid Penalty", false)
                    : null);
    }

    public static async Task<CheckResult?> DoAidReaction(Creature aider, ActiveRollSpecification aidingHow, Proficiency rank, List<Trait> bonusReactionTraits, CombatAction aidableAction)
    {
        CombatAction aidReaction = CreateAidReaction(aider, bonusReactionTraits, aidingHow, rank, aidableAction);
        if (!await aider.Battle.GameLoop.FullCast(
                aidReaction,
                ChosenTargets.CreateSingleTarget(aidableAction.Owner)))
            return null;
        return aidReaction.CheckResult;
    }

    public static CombatAction CreateAidReactionForTooltips(Creature aider, ActiveRollSpecification aidingHow, Proficiency rank, List<Trait> bonusTraits)
    {
        CombatAction aidReaction = new CombatAction(
                aider,
                ModData.Illustrations.Aid,
                "Aid (" + (aidingHow.TaggedDetermineBonus.InvolvedSkill?.ToStringOrTechnical() ?? "Attack") + ")",
                [Trait.DoNotShowInCombatLog, Trait.DoNotShowOverheadOfActionName, ModData.ModTrait, ModData.Traits.AidReaction, ..bonusTraits],
                CreateAidReactionDescription(rank, aidingHow),
                Target.RangedCreature(99))
            .WithActionCost(-2)
            .WithActionId(ModData.ActionIds.AidReaction)
            .WithActiveRollSpecification(aidingHow)
            .WithSoundEffect(SfxName.Grapple);
        
        return aidReaction;
    }

    public static CombatAction CreateAidReaction(Creature aider, List<Trait> bonusTraits, ActiveRollSpecification aidingHow, Proficiency rank, CombatAction aidableAction)
    {
        CombatAction aidReaction = CreateAidReactionForTooltips(aider, aidingHow, rank, bonusTraits)
            .WithTag(aidableAction)
            // Post action log before roll, just like a normal usage of an action.
            .WithPrologueEffectOnChosenTargetsBeforeRolls(async (action, aider2, targs) =>
            {
                aider2.Overhead(
                    "Aid {icon:Reaction}",
                    Color.Black,
                    $"{aider2.Name.WithColor("Blue")} {ProficiencyAdjective(rank)} {{b}}Aids{{/b}} {{icon:Reaction}} {targs.ChosenCreature!.Name.WithColor("Blue")}'s {(aidableAction.ActiveRollSpecification?.TaggedDetermineBonus.InvolvedSkill is { } skill ? skill.ToStringOrTechnical() + " check" : "attack roll")}.",
                    "Aid {icon:Reaction}",
                    action.Description,
                    new Traits([ModData.ModTrait]));
            })
            .WithEffectOnEachTarget(async (action, aider2, aidee, result) =>
            {
                if (action.Tag is not CombatAction aidableAction2)
                    return;

                // Enemies grow wise to your attempts to Aid.
                if (aidableAction2.ChosenTargets.ChosenCreature is { } affectedEnemy
                    && affectedEnemy.EnemyOf(aider2))
                {
                    ApplyAidPenalty(aider2, affectedEnemy);
                }
                
                int bonus;
                switch (result)
                {
                    case CheckResult.CriticalSuccess:
                        bonus = CriticalBonusFromProficiency(rank);
                        break;
                    case CheckResult.Success:
                        bonus = 1;
                        break;
                    case CheckResult.CriticalFailure:
                        bonus = -1;
                        break;
                    case CheckResult.Failure:
                    default: // Failure or other
                        return;
                }
        
                aidee.AddQEffect(new QEffect(ExpirationCondition.ExpiresAtEndOfYourTurn)
                {
                    BonusToAttackRolls = (_, aidedAction, _) =>
                        aidedAction == aidableAction2
                            ? new Bonus(bonus, BonusType.Circumstance, $"Aid {result.HumanizeLowerCase2()}")
                            : null,
                    AfterYouTakeAction = async (qfThis, aidedAction) =>
                    {
                        if (aidedAction == aidableAction2)
                            qfThis.ExpiresAt = ExpirationCondition.Immediately;
                    }
                });
            });
        
        return aidReaction;
    }

    /// <summary>
    /// Generates the full rules string for the Prepare to Aid action card.
    /// </summary>
    /// <param name="aider">The creature Preparing to Aid.</param>
    /// <param name="rank">The proficiency rank of the skill or attack being used when aiding.</param>
    /// <param name="aidWhatKind">The kind of check being aided.</param>
    /// <param name="aidWhatSkillSpecifically">The specific skill being aided, if any.</param>
    /// <param name="getAidRange">Determine the range of your ability to Aid. Gettable at the moment of the reaction's trigger.</param>
    /// <param name="aidingHow">The manner in which you are aiding the check.</param>
    public static string CreatePrepareToAidDescription(Creature aider, Proficiency rank, AidKind aidWhatKind, Skill? aidWhatSkillSpecifically, Func<Creature, CombatAction?, int> getAidRange, ActiveRollSpecification aidingHow)
    {
        bool isAttack = aidWhatKind is AidKind.Attack;
        string rollOrCheck = isAttack ? "roll" : "check";
        
        string aidWhatSpecifically = isAttack
            ? "Attack"
            : aidWhatSkillSpecifically?.ToStringOrTechnical() ?? "Skill";
        
        string aidWhat = $"{AorAn(aidWhatSpecifically)} {$"{aidWhatSpecifically} {rollOrCheck}".WithTag("Blue")}";

        string range = $"{getAidRange(aider, null) * 5} feet".WithTag("Blue");
        
        return $$"""
                 {{BasicPrepareToAidDescription.FlavorText}}

                 Choose an ally or enemy. When that ally makes {{aidWhat}} while within {{range}} of you, or that enemy is targeted by {{aidWhat}} while within {{range}} of you, you can use the Aid {icon:Reaction} reaction for that {{rollOrCheck}} as the trigger.

                 {b}Aid {icon:Reaction}{/b}
                 {{CreateAidReactionDescription(rank, aidingHow)}}
                 """;
    }

    /// <summary>
    /// Generates the full rules string for the Aid reaction card.
    /// </summary>
    /// <param name="rank">The proficiency rank of the skill or attack being used when aiding.</param>
    /// <param name="aidingHow">The manner in which you are aiding the check.</param>
    public static string CreateAidReactionDescription(Proficiency rank, ActiveRollSpecification aidingHow)
    {
        string aidHowSpecifically = aidingHow.TaggedDetermineBonus.InvolvedSkill is null
            ? "Attack"
            : aidingHow.TaggedDetermineBonus.InvolvedSkill?.ToStringOrTechnical() ?? "Skill";
        string rollOrCheck = aidingHow.TaggedDetermineBonus.InvolvedSkill is null ? "roll" : "check";
        return BasicAidReactionDescription
            .Replace(
                "the check that you prepared to aid with",
                $"{AorAn(aidHowSpecifically)} {$"{aidHowSpecifically} {rollOrCheck}".WithColor("Blue")}")
            .Replace(
                "You grant your ally a +2 circumstance bonus to the triggering check. The bonus increases to +3 if you're a master with the check, or +4 if you're legendary.",
                $"{{Blue}}({rank.ToString()}){{/Blue}} You grant your ally a +{CriticalBonusFromProficiency(rank)} circumstance bonus to the triggering check.");
    }
    
    public static int CriticalBonusFromProficiency(Proficiency proficiency)
    {
        switch (proficiency)
        {
            case Proficiency.Legendary:
                return 4;
            case Proficiency.Master:
                return 3;
            default:
                return proficiency.ToStringOrTechnical() == "Mythic" ? 5 : 2;
        }
    }

    public static string AorAn(string check)
    {
        //check.WithIndefiniteArticle();
        switch (check.ToUpper()[0])
        {
            case 'A':
            case 'I':
            case 'O':
                return "an";
            default:
                return "a";
        }
    }

    public static string ProficiencyAdjective(Proficiency rank)
    {
        switch (rank)
        {
            case Proficiency.Legendary: return "legendarily";
            case Proficiency.Master: return "masterfully";
            case Proficiency.Expert: return "expertly";
            case Proficiency.Trained: return "professionally";
            case Proficiency.UntrainedWithLevel: return "competently";
            case Proficiency.Untrained: return "clumsily";
        }

        if (rank.ToStringOrTechnical() == "Mythic")
            return "mythically";
        
        throw new ArgumentException("Invalid proficiency to MoreBasicActions.Aid.ProficiencyAdjective(Proficiency)");
    }

    public static int AidDC()
    {
        return PlayerProfile.Instance.IsBooleanOptionEnabled(ModData.BooleanOptions.AidDCIs15) ? 15 : 20;
    }
}