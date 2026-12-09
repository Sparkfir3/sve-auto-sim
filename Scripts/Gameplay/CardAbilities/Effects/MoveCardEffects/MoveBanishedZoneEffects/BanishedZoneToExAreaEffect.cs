using System;
using System.Collections.Generic;
using UnityEngine;
using CCGKit;

namespace SVESimulator
{
    public class BanishedZoneToExAreaEffect : ChooseFromBanishedZoneEffect
    {
        [EnumField("Target", width = 100), Order(3)]
        public SVEProperties.SVEEffectTarget target;

        protected virtual string debugName => nameof(BanishedZoneToExAreaEffect);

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
                if(!targetCard.CurrentZone.Runtime.name.Equals(SVEProperties.Zones.Banished))
                {
                    Debug.LogError($"Attempted to resolve {debugName} effect with mode TriggerCard on card with instance ID {triggeringCardInstanceId}, " +
                        $"but target card is not in the banished zone" +
                        $"\nTrigger card zone: {targetCard.CurrentZone.Runtime.name}" +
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
                if(!player.ZoneController.exAreaZone.HasOpenSlot())
                    break;
                player.LocalEvents.SendToExArea(card, SVEProperties.Zones.Banished);
                card.Interactable = player.isActivePlayer;
            }
            onComplete?.Invoke();
        }

        protected override void GetMinMax(PlayerController player, out int min, out int max)
        {
            base.GetMinMax(player, out min, out max);
            max = Mathf.Min(max, player.ZoneController.exAreaZone.OpenSlotCount());
            min = Mathf.Min(min, max);
        }
    }
}
