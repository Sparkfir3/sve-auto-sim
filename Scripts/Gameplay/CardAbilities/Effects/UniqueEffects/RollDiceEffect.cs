using System;
using UnityEngine;
using CCGKit;

namespace SVESimulator
{
    public class RollDiceEffect : SveEffect
    {
        [StringField("Amount", width = 100), Order(1)]
        public string amount = "1";

        // ------------------------------

        public override void Resolve(PlayerController player, int triggeringCardInstanceId, string triggeringCardZone, int sourceCardInstanceId, string sourceCardZone, Action onComplete = null)
        {
            int rollAmount = SVEFormulaParser.ParseValue(amount, player);
            player.LocalEvents.RollDice(rollAmount, out _);
            onComplete?.Invoke();
        }
    }
}
