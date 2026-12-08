using System;
using System.Collections.Generic;
using UnityEngine;
using CCGKit;

namespace SVESimulator
{
    public class DiscardEffect : ChooseFromHandEffect
    {
        protected override string ActionText => "Discard";

        protected override void ConfirmationAction(PlayerController player, List<CardObject> selectedCards, int sourceCardInstanceId, string sourceCardZone, Action onComplete)
        {
            Dictionary<string, string> metadata = new()
            {
                { SVEProperties.MetadataKeys.SourceCardInstanceId, sourceCardInstanceId.ToString() },
                { SVEProperties.MetadataKeys.SourceCardZone, sourceCardZone }
            };
            foreach(CardObject target in selectedCards)
            {
                player.LocalEvents.SendToCemetery(target, SVEProperties.Zones.Hand, metadata: metadata);
            }
            onComplete?.Invoke();
        }
    }
}
