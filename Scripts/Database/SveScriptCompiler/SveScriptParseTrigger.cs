using System.Collections.Generic;

namespace SVESimulator.SveScript
{
    internal static partial class SveScriptAbilityCompiler
    {
        private enum TriggerParameterType { CanTargetSelf, Filter }

        private struct EffectTriggerInfo
        {
            public string ccgType;
            public TriggerParameterType[] parameters;

            public EffectTriggerInfo(string ccgType, params TriggerParameterType[] parameters)
            {
                this.ccgType = ccgType;
                this.parameters = parameters;
            }
        }

        private static Dictionary<string, EffectTriggerInfo> EffectTriggerDictionary = new()
        {
            // Card Movement - From Field (Self)
            { "Fanfare", new EffectTriggerInfo("SVESimulator.SveOnCardEnterFieldTrigger") },
            { "FanfareHand", new EffectTriggerInfo("SVESimulator.SveOnCardEnterFieldFromHandTrigger") },
            { "FanfareExArea", new EffectTriggerInfo("SVESimulator.SveOnCardEnterFieldFromExAreaTrigger") },
            { "FanfareCemetery", new EffectTriggerInfo("SVESimulator.SveOnCardEnterFieldFromCemeteryTrigger") },
            { "FanfareNotHand", new EffectTriggerInfo("SVESimulator.SveOnCardEnterFieldFromNotHandTrigger") },
            { "FanfareNotExArea", new EffectTriggerInfo("SVESimulator.SveOnCardEnterFieldFromNotExAreaTrigger") },
            { "FanfareByAbility", new EffectTriggerInfo("SVESimulator.SveOnCardEnterFieldByAbilityTrigger") },
            { "FanfareNotByAbility", new EffectTriggerInfo("SVESimulator.SveOnCardEnterFieldNotByAbilityTrigger") },

            { "LastWords", new EffectTriggerInfo("SVESimulator.SveLastWordsTrigger", TriggerParameterType.Filter) },
            { "OnLeaveField", new EffectTriggerInfo("SVESimulator.SveOnCardLeaveFieldTrigger") },
            { "OnReturnToHandFromField", new EffectTriggerInfo("SVESimulator.SveOnCardReturnToHandFromField") },

            // Card Movement - From Field (Other, Player Cards)
            { "OnOtherEnterField", new EffectTriggerInfo("SVESimulator.SveOnOtherCardEnterFieldTrigger", TriggerParameterType.Filter) },
            { "OnOtherLeaveField", new EffectTriggerInfo("SVESimulator.SveOnOtherCardLeaveFieldTrigger", TriggerParameterType.Filter) },
            { "OnOtherFieldToCemetery", new EffectTriggerInfo("SVESimulator.SveOnOtherCardFieldToCemetery", TriggerParameterType.Filter) },
            { "OnOtherCemeteryToField", new EffectTriggerInfo("SVESimulator.SveOnOtherCardCemeteryToField", TriggerParameterType.Filter) },
            { "OnOtherReturnToHandFromField", new EffectTriggerInfo("SVESimulator.SveOnOtherCardReturnToHandFromField", TriggerParameterType.Filter) },

            { "FromExAreaOnOtherCardEnterField", new EffectTriggerInfo("SVESimulator.SveFromExAreaOnOtherCardEnterFieldTrigger", TriggerParameterType.Filter) },

            // Card Movement - From Field (Other, Opponent Cards)
            { "OnOpponentCardEnterField", new EffectTriggerInfo("SVESimulator.SveOnOpponentCardEnterFieldTrigger", TriggerParameterType.Filter) },
            { "OnOpponentCardLeaveField", new EffectTriggerInfo("SVESimulator.SveOnOpponentCardLeaveFieldTrigger", TriggerParameterType.Filter) },
            { "OnOpponentCardDestroyed", new EffectTriggerInfo("SVESimulator.SveOnOpponentCardDestroyedTrigger", TriggerParameterType.Filter) },
            { "OnOpponentCardFieldToCemetery", new EffectTriggerInfo("SVESimulator.SveOnOpponentCardFieldToCemeteryTrigger", TriggerParameterType.Filter) },

            // Card Movement - Other
            { "OnDiscarded", new EffectTriggerInfo("SVESimulator.SveOnDiscardedTrigger") },
            { "OnDiscardedByAbility", new EffectTriggerInfo("SVESimulator.SveOnDiscardedByAbilityTrigger", TriggerParameterType.Filter) },
            { "OnDraw", new EffectTriggerInfo("SVESimulator.SveOnDrawTrigger") },
            { "OnDrawOutsideStartPhase", new EffectTriggerInfo("SVESimulator.SveOnDrawOutsideStartPhaseTrigger") },
            { "OnOtherEnterExArea", new EffectTriggerInfo("SVESimulator.SveOnOtherEnterExAreaTrigger", TriggerParameterType.Filter) },
            { "OnOtherEnterBanished", new EffectTriggerInfo("SVESimulator.SveOnOtherEnterBanishedTrigger", TriggerParameterType.Filter) },

            // Card Movement - Other (Opponent)
            { "OnOpponentDiscard", new EffectTriggerInfo("SVESimulator.SveOnOpponentDiscardTrigger") },
            { "OnOpponentMill", new EffectTriggerInfo("SVESimulator.SveOnOpponentMillTrigger") },

            // Card/Player Actions
            { "OnEvolve", new EffectTriggerInfo("SVESimulator.SveOnEvolveTrigger") },
            { "OnSuperEvolve", new EffectTriggerInfo("SVESimulator.SveOnSuperEvolveTrigger") },
            { "OnRace", new EffectTriggerInfo("SVESimulator.SveOnRaceTrigger") },

            { "OnOtherEvolve", new EffectTriggerInfo("SVESimulator.SveOnOtherEvolveTrigger", TriggerParameterType.Filter) },
            { "OnOtherSuperEvolve", new EffectTriggerInfo("SVESimulator.SveOnOtherSuperEvolveTrigger", TriggerParameterType.Filter) },
            { "OnOtherRace", new EffectTriggerInfo("SVESimulator.SveOnOtherRaceTrigger", TriggerParameterType.Filter) },
            { "OnPlayCard", new EffectTriggerInfo("SVESimulator.SveOnPlayCardTrigger", TriggerParameterType.Filter) },
            { "OnPlaySpell", new EffectTriggerInfo("SVESimulator.SveOnPlaySpellTrigger", TriggerParameterType.Filter) },
            { "OnPlayerDiscard", new EffectTriggerInfo("SVESimulator.SveOnPlayerDiscardTrigger", TriggerParameterType.Filter) },
            { "OnPlayOrFuse", new EffectTriggerInfo("SVESimulator.SveOnPlayCardOrFuseTrigger", TriggerParameterType.Filter) },
            { "OnPlayOrFuseFromEx", new EffectTriggerInfo("SVESimulator.SveOnPlayCardOrFuseFromExTrigger", TriggerParameterType.Filter) },
            { "OnThisFused", new EffectTriggerInfo("SVESimulator.SveOnThisFusedTrigger", TriggerParameterType.Filter) },

            { "FromCemeteryOnPlayCard", new EffectTriggerInfo("SVESimulator.SveFromCemeteryOnPlayCardTrigger", TriggerParameterType.Filter) },

            // Card Combat
            { "Strike", new EffectTriggerInfo("SVESimulator.SveOnAttackTrigger", TriggerParameterType.Filter) },
            { "FollowerStrike", new EffectTriggerInfo("SVESimulator.SveOnAttackFollowerTrigger", TriggerParameterType.Filter) },
            { "LeaderStrike", new EffectTriggerInfo("SVESimulator.SveOnAttackLeaderTrigger") },
            { "OnDealCombatDamage", new EffectTriggerInfo("SVESimulator.SveOnDealCombatDamageTrigger") },
            { "OnDealDamageToLeader", new EffectTriggerInfo("SVESimulator.SveOnDealDamageToLeaderTrigger") },
            { "OnTakeDamage", new EffectTriggerInfo("SVESimulator.SveOnTakeDamageTrigger") },
            { "OnTakeCombatDamage", new EffectTriggerInfo("SVESimulator.SveOnTakeCombatDamageTrigger") },
            { "OnTakeAbilityDamage", new EffectTriggerInfo("SVESimulator.SveOnTakeAbilityDamageTrigger") },
            { "OnOtherAttack", new EffectTriggerInfo("SVESimulator.SveOnOtherCardAttackTrigger", TriggerParameterType.Filter) },

            // Card Info
            { "OnGainAttack", new EffectTriggerInfo("SVESimulator.SveOnGainAttackTrigger") },
            { "OnLoseAttack", new EffectTriggerInfo("SVESimulator.SveOnLoseAttackTrigger") },
            { "OnGainDefense", new EffectTriggerInfo("SVESimulator.SveOnGainDefenseTrigger") },
            { "OnLoseDefense", new EffectTriggerInfo("SVESimulator.SveOnLoseDefenseTrigger") },

            // Game Phases
            { "StartMainPhase", new EffectTriggerInfo("SVESimulator.SveStartMainPhaseTrigger") },
            { "StartMainPhaseFromExArea", new EffectTriggerInfo("SVESimulator.SveStartMainPhaseFromExAreaTrigger") },
            { "StartOpponentMainPhase", new EffectTriggerInfo("SVESimulator.SveStartOpponentMainPhaseTrigger") },
            { "StartEndPhase", new EffectTriggerInfo("SVESimulator.SveStartEndPhaseTrigger") },
            { "StartEndPhaseFromExArea", new EffectTriggerInfo("SVESimulator.SveStartEndPhaseFromExAreaTrigger") },

            // Other
            { "OnLeaderGainDefense", new EffectTriggerInfo("SVESimulator.SveOnLeaderGainDefenseTrigger") },
            { "OnLeaderLoseDefense", new EffectTriggerInfo("SVESimulator.SveOnLeaderLoseDefenseTrigger") },
            { "OnLeaderTakeDamage", new EffectTriggerInfo("SVESimulator.SveOnLeaderTakeDamageTrigger") },
            { "OnLeaderTakeCombatDamage", new EffectTriggerInfo("SVESimulator.SveOnLeaderTakeCombatDamageTrigger") },
            { "OnLeaderTakeAbilityDamage", new EffectTriggerInfo("SVESimulator.SveOnLeaderTakeAbilityDamageTrigger") },

            { "OnSelectedForAbility", new EffectTriggerInfo("SVESimulator.SveOnSelectedForAbilityTrigger") },

            { "OnRollDie", new EffectTriggerInfo("SVESimulator.SveOnRollDieTrigger") },
            { "OnRollDie1", new EffectTriggerInfo("SVESimulator.SveOnRollDie1Trigger") },
            { "OnRollDie2", new EffectTriggerInfo("SVESimulator.SveOnRollDie2Trigger") },
            { "OnRollDie3", new EffectTriggerInfo("SVESimulator.SveOnRollDie3Trigger") },
            { "OnRollDie4", new EffectTriggerInfo("SVESimulator.SveOnRollDie4Trigger") },
            { "OnRollDie5", new EffectTriggerInfo("SVESimulator.SveOnRollDie5Trigger") },
            { "OnRollDie6", new EffectTriggerInfo("SVESimulator.SveOnRollDie6Trigger") },
            { "OnRollDieNot6", new EffectTriggerInfo("SVESimulator.SveOnRollDieNot6Trigger") },

            // Non-Standard Triggers
            { "ModifiedCost", new EffectTriggerInfo("SVESimulator.ModifiedCostTrigger") },
            { "Spell", new EffectTriggerInfo("SVESimulator.SpellAbility") },
            { "Passive", new EffectTriggerInfo("SVESimulator.PassiveAbilityOnField", TriggerParameterType.CanTargetSelf, TriggerParameterType.Filter) },
        };
    }
}
