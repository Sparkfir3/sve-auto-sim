using System;
using System.Collections.Generic;
using UnityEngine;
using CCGKit;

namespace SVESimulator
{
    public class DiscardToBottomDeckEffect : ChooseFromHandEffect
    {
        protected override string ActionText => "Send to Bottom Deck";

        protected override void ConfirmationAction(PlayerController player, List<CardObject> selectedCards, int sourceCardInstanceId, string sourceCardZone, Action onComplete)
        {
            foreach(CardObject target in selectedCards)
            {
                player.LocalEvents.SendToBottomDeck(target, SVEProperties.Zones.Hand);
            }
            onComplete?.Invoke();
        }
    }
}
