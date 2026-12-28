using System;
using System.Collections.Generic;
using UnityEngine;
using CCGKit;

namespace SVESimulator
{
    public class CemeteryToFieldEffect : ChooseFromCemeteryEffect
    {
        [EnumField("Target", width = 100), Order(3)]
        public SVEProperties.SVEEffectTarget target;

        protected virtual string debugName => "CemeteryToField";

        // ------------------------------

        public override void Resolve(PlayerController player, int triggeringCardInstanceId, string triggeringCardZone, int sourceCardInstanceId, string sourceCardZone, Action onComplete = null)
        {
            // Unique logic for target mode TriggerCard
            if(target == SVEProperties.SVEEffectTarget.TriggerCard)
            {
                CardObject targetCard = CardManager.Instance.GetCardByInstanceId(triggeringCardInstanceId);
                if(targetCard.IsEvolvedType())
                {
                    if(targetCard.GetAttachedCards().Count == 0)
                        Debug.LogError($"Attempted to resolve {debugName} on evolved card with instance ID {triggeringCardInstanceId}, but no attached card was found.");
                    else
                        targetCard = targetCard.GetAttachedCards()[0];
                }
                if(!targetCard.CurrentZone.Runtime.name.Equals(SVEProperties.Zones.Cemetery))
                {
                    Debug.LogError($"Attempted to resolve {debugName} effect with mode TriggerCard on card with instance ID {triggeringCardInstanceId}, " +
                        $"but target card is not in the cemetery" +
                        $"\nTrigger card zone: {targetCard.CurrentZone.Runtime.name}" +
                        $"\nEffect source: instance ID {sourceCardInstanceId} in zone {sourceCardZone}");
                    onComplete?.Invoke();
                    return;
                }
                ConfirmationAction(player, new List<CardObject>() { targetCard }, onComplete);
                return;
            }

            // Unique logic for target mode Self
            if(target == SVEProperties.SVEEffectTarget.Self)
            {
                CardObject targetCard = CardManager.Instance.GetCardByInstanceId(sourceCardInstanceId);
                if(targetCard.IsEvolvedType())
                {
                    if(targetCard.GetAttachedCards().Count == 0)
                        Debug.LogError($"Attempted to resolve {debugName} on evolved card with instance ID {sourceCardInstanceId}, but no attached card was found.");
                    else
                        targetCard = targetCard.GetAttachedCards()[0];
                }
                if(!targetCard.CurrentZone.Runtime.name.Equals(SVEProperties.Zones.Cemetery))
                {
                    Debug.LogError($"Attempted to resolve {debugName} effect with mode Self on card with instance ID {sourceCardInstanceId}, " +
                        $"but target card is not in the cemetery" +
                        $"\nEffect source: instance ID {sourceCardInstanceId} in zone {sourceCardZone}");
                    onComplete?.Invoke();
                    return;
                }
                ConfirmationAction(player, new List<CardObject>() { targetCard }, onComplete);
                return;
            }

            // Standard logic for non TriggerCard mode
            base.Resolve(player, triggeringCardInstanceId, triggeringCardZone, sourceCardInstanceId, sourceCardZone, onComplete);
        }

        protected override void ConfirmationAction(PlayerController player, List<CardObject> selectedCards, Action onComplete)
        {
            foreach(CardObject card in selectedCards)
            {
                if(!player.LocalEvents.PlayCardToField(card, SVEProperties.Zones.Cemetery, payCost: false))
                {
                    Debug.LogError($"{debugName} Effect - Failed to play target card with instance ID {card.RuntimeCard.instanceId}");
                    continue;
                }
                card.Interactable = player.isActivePlayer;
            }
            onComplete?.Invoke();
        }

        protected override void GetMinMax(PlayerController player, out int min, out int max)
        {
            base.GetMinMax(player, out min, out max);
            max = Mathf.Min(max, player.ZoneController.fieldZone.OpenSlotCount());
            min = Mathf.Min(min, max);
        }
    }
}
