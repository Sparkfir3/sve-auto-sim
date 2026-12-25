using System;
using System.Collections.Generic;
using UnityEngine;
using CCGKit;

namespace SVESimulator
{
    public class HandToFieldEffect : ChooseFromHandEffect
    {
        protected override string ActionText => "Put onto Field";
        protected virtual string DebugName => nameof(HandToFieldEffect);
        protected virtual bool TriggerFanfare => true;

        protected override void GetMinMax(PlayerController player, out int min, out int max)
        {
            base.GetMinMax(player, out min, out max);
            max = Mathf.Min(max, player.ZoneController.fieldZone.OpenSlotCount());
            min = Mathf.Min(min, max);
        }

        protected override void ConfirmationAction(PlayerController player, List<CardObject> selectedCards, int sourceCardInstanceId, string sourceCardZone, Action onComplete)
        {
            foreach(CardObject target in selectedCards)
            {
                if(!player.LocalEvents.PlayCardToField(target, SVEProperties.Zones.Hand, payCost: false, triggerFanfare: TriggerFanfare))
                {
                    Debug.LogError($"{DebugName} Effect - Failed to play target card with instance ID {target.RuntimeCard.instanceId}");
                    continue;
                }
                target.Interactable = player.isActivePlayer;
            }
            onComplete?.Invoke();
        }
    }
}
