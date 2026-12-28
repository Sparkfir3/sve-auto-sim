using System.Collections.Generic;
using CCGKit;
using Sparkfire.Utility;

namespace SVESimulator
{
    public class SveTrigger : Trigger
    {
        [StringField("Condition", width = 100), Order(10)]
        public string condition;
        [StringField("Cost", width = 300), Order(11)]
        public string cost;

        protected List<Cost> _costList = null;
        public List<Cost> Costs
        {
            get
            {
                if(_costList != null || (cost.IsNullOrWhiteSpace() && condition.IsNullOrWhiteSpace()))
                    return _costList;
                _costList = cost.ToCostList() ?? new List<Cost>();
                if(!condition.IsNullOrWhiteSpace())
                    _costList.Add(new ConditionAsCost(condition));
                return _costList;
            }
        }
    }

    public class SveTriggerWithFilter : SveTrigger
    {
        [StringField("Filter", width = 100)]
        public string filter;

        public bool MatchesFilter(RuntimeCard card)
        {
            return filter.IsNullOrWhiteSpace() || SVEFormulaParser.ParseCardFilterFormula(filter, card.instanceId).MatchesCard(card);
        }
    }

    // ------------------------------

    #region Card Movement - From Field (Self)

    // Fanfare
    public class SveOnCardEnterFieldTrigger : SveTrigger { }
    public class SveOnCardEnterFieldFromHandTrigger : SveTrigger { }
    public class SveOnCardEnterFieldFromExAreaTrigger : SveTrigger { }
    public class SveOnCardEnterFieldFromCemeteryTrigger : SveTrigger { }
    public class SveOnCardEnterFieldFromNotHandTrigger : SveTrigger { }
    public class SveOnCardEnterFieldFromNotExAreaTrigger : SveTrigger { }
    public class SveOnCardEnterFieldNotByAbilityTrigger : SveTrigger { }
    public class SveOnCardEnterFieldByAbilityTrigger : SveTrigger { }

    // Other
    public class SveLastWordsTrigger : SveTriggerWithFilter { }
    public class SveOnCardReturnToHandFromField : SveTrigger { }
    public class SveOnCardLeaveFieldTrigger : SveTrigger { }

    #endregion

    // -----

    #region Card Movement - From Field (Other Card)

    // Player cards
    public class SveOnOtherCardEnterFieldTrigger : SveTriggerWithFilter { }
    public class SveOnOtherCardLeaveFieldTrigger : SveTriggerWithFilter { }
    public class SveOnOtherCardFieldToCemetery : SveTriggerWithFilter { }
    public class SveOnOtherCardReturnToHandFromField : SveTriggerWithFilter { }
    public class SveOnOtherCardCemeteryToField : SveTriggerWithFilter { }

    public class SveFromExAreaOnOtherCardEnterFieldTrigger : SveTriggerWithFilter { }

    // Opponent cards
    public class SveOnOpponentCardEnterFieldTrigger : SveTriggerWithFilter { }
    public class SveOnOpponentCardLeaveFieldTrigger : SveTriggerWithFilter { }
    public class SveOnOpponentCardDestroyedTrigger : SveTriggerWithFilter { }
    public class SveOnOpponentCardFieldToCemeteryTrigger : SveTriggerWithFilter { }

    #endregion

    // -----

    #region Card Movement - Other

    public class SveOnDiscardedTrigger : SveTrigger { }
    public class SveOnDiscardedByAbilityTrigger : SveTriggerWithFilter { }
    public class SveOnDrawTrigger : SveTriggerWithFilter { }
    public class SveOnDrawOutsideStartPhaseTrigger : SveTriggerWithFilter { }

    public class SveOnOtherEnterBanishedTrigger : SveTriggerWithFilter { }
    public class SveOnOtherEnterExAreaTrigger : SveTriggerWithFilter { }

    #endregion

    // -----

    #region Card Movement - Other (Opponent)

    public class SveOnOpponentDiscardTrigger : SveTriggerWithFilter { }
    public class SveOnOpponentMillTrigger : SveTriggerWithFilter { }

    #endregion

    // ------------------------------

    #region Card/Player Actions

    public class SveOnEvolveTrigger : SveTrigger { }
    public class SveOnOtherEvolveTrigger : SveTriggerWithFilter { }

    public class SveOnSuperEvolveTrigger : SveTrigger { }
    public class SveOnOtherSuperEvolveTrigger : SveTriggerWithFilter { }

    public class SveOnRaceTrigger : SveTrigger { }
    public class SveOnOtherRaceTrigger : SveTriggerWithFilter { }

    public class SveOnPlayCardTrigger : SveTriggerWithFilter { }
    public class SveOnPlaySpellTrigger : SveTriggerWithFilter { }
    public class SveOnPlayerDiscardTrigger : SveTriggerWithFilter { }

    public class SveOnPlayCardOrFuseTrigger : SveTriggerWithFilter { }
    public class SveOnPlayCardOrFuseFromExTrigger : SveTriggerWithFilter { }
    public class SveOnThisFusedTrigger : SveTriggerWithFilter { }

    public class SveFromCemeteryOnPlayCardTrigger : SveTriggerWithFilter { }

    #endregion

    // ------------------------------

    #region Combat

    public class SveOnAttackTrigger : SveTriggerWithFilter { }
    public class SveOnAttackFollowerTrigger : SveTriggerWithFilter { }
    public class SveOnAttackLeaderTrigger : SveTrigger { }

    public class SveOnOtherCardAttackTrigger : SveTriggerWithFilter { }

    public class SveOnDealCombatDamageTrigger : SveTrigger { }
    public class SveOnDealDamageToLeaderTrigger : SveTrigger { }

    public class SveOnTakeDamageTrigger : SveTrigger { }
    public class SveOnTakeCombatDamageTrigger : SveTrigger { }
    public class SveOnTakeAbilityDamageTrigger : SveTrigger { }

    #endregion

    // ------------------------------

    #region Card Info

    public class SveOnGainAttackTrigger : SveTrigger { }
    public class SveOnLoseAttackTrigger : SveTrigger { }
    public class SveOnGainDefenseTrigger : SveTrigger { }
    public class SveOnLoseDefenseTrigger : SveTrigger { }

    #endregion

    // ------------------------------

    #region Game Phases

    public class SveStartMainPhaseTrigger : SveTrigger { }
    public class SveStartMainPhaseFromExAreaTrigger : SveTrigger { }

    public class SveStartOpponentMainPhaseTrigger : SveTrigger { }

    public class SveStartEndPhaseTrigger : SveTrigger { }
    public class SveStartEndPhaseFromExAreaTrigger : SveTrigger { }

    #endregion

    // ------------------------------

    #region Other

    public class SveOnLeaderGainDefenseTrigger : SveTrigger { }
    public class SveOnLeaderLoseDefenseTrigger : SveTrigger { }
    public class SveOnLeaderTakeDamageTrigger : SveTrigger { }
    public class SveOnLeaderTakeCombatDamageTrigger : SveTrigger { }
    public class SveOnLeaderTakeAbilityDamageTrigger : SveTrigger { }

    public class SveOnSelectedForAbilityTrigger : SveTrigger { }

    public class SveOnRollDieTrigger : SveTrigger {}
    public class SveOnRollDie1Trigger : SveTrigger {}
    public class SveOnRollDie2Trigger : SveTrigger {}
    public class SveOnRollDie3Trigger : SveTrigger {}
    public class SveOnRollDie4Trigger : SveTrigger {}
    public class SveOnRollDie5Trigger : SveTrigger {}
    public class SveOnRollDie6Trigger : SveTrigger {}
    public class SveOnRollDieNot6Trigger : SveTrigger {}

    public class SpellAbility : SveTrigger { }

    public class PassiveAbilityOnField : SveTrigger
    {
        [EnumField("Target", width = 200), Order(1)]
        public SVEProperties.SVEEffectTarget target = SVEProperties.SVEEffectTarget.Self;

        [StringField("Target Filter", width = 200), Order(2)]
        public string filter;
    }

    public class ModifiedCostTrigger : SveTrigger { }

    #endregion
}
