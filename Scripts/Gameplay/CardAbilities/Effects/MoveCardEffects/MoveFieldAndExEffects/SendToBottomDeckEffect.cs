using System;
using UnityEngine;
using CCGKit;

namespace SVESimulator
{
    public class SendToBottomDeckEffect : SveEffect
    {
        [EnumField("Target", width = 200), Order(1)]
        public SVEProperties.SVEEffectTarget target = SVEProperties.SVEEffectTarget.Self;

        [StringField("Target Filter", width = 100), Order(2)]
        public string filter;

        [StringField("Amount", width = 100), Order(3)]
        public string amount;

        // ------------------------------

        public override void Resolve(PlayerController player, int triggeringCardInstanceId, string triggeringCardZone, int sourceCardInstanceId, string sourceCardZone, Action onComplete = null)
        {
            ResolveOnTarget(player, triggeringCardInstanceId, triggeringCardZone, sourceCardInstanceId, sourceCardZone, target, filter, onTargetFound: targets =>
            {
                if(!int.TryParse(amount, out int deckIndex))
                    deckIndex = 0;
                foreach(CardObject card in targets)
                {
                    player.LocalEvents.SendToBottomDeck(card, index: deckIndex);
                }
                onComplete?.Invoke();
            });
        }
    }
}
