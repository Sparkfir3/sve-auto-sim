using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CCGKit;
using Sparkfire.Utility;

namespace SVESimulator
{
    public abstract class ChooseFromHandEffect : SveEffect
    {
        [StringField("Amount", width = 100), Order(1)]
        public string amount;

        [StringField("Target Filter", width = 100), Order(2)]
        public string filter;

        protected abstract string ActionText { get; }

        // ------------------------------

        public override void Resolve(PlayerController player, int triggeringCardInstanceId, string triggeringCardZone, int sourceCardInstanceId, string sourceCardZone, Action onComplete = null)
        {
            if(player.ZoneController.handZone.Runtime.cards.Count == 0)
            {
                onComplete?.Invoke();
                return;
            }

            int minTargets, maxTargets;
            if(amount.IsNullOrWhiteSpace())
                minTargets = maxTargets = 1;
            else
                GetMinMax(player, out minTargets, out maxTargets);
            string handledFilter = filter;
            if(minTargets != 1 || maxTargets != 1)
            {
                handledFilter = $"{filter}m({minTargets},{maxTargets})";
            }
            ResolveOnTarget(player, triggeringCardInstanceId, triggeringCardZone, sourceCardInstanceId, sourceCardZone, SVEProperties.SVEEffectTarget.TargetPlayerCardHand, handledFilter, onTargetFound: targets =>
            {
                ConfirmationAction(player, targets, sourceCardInstanceId, sourceCardZone, onComplete);
            });
        }

        protected virtual void GetMinMax(PlayerController player, out int min, out int max)
        {
            SVEFormulaParser.ParseValueAsMinMax(amount, player, out min, out max);
        }

        protected abstract void ConfirmationAction(PlayerController player, List<CardObject> selectedCards, int sourceCardInstanceId, string sourceCardZone, Action onComplete);
    }
}
