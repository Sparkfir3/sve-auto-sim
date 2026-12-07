using System.Collections;
using System.Collections.Generic;
using CCGKit;
using SVESimulator.UI;
using UnityEngine;

namespace SVESimulator
{
    public class RevealFromHandCost : DiscardCardCost
    {
        protected override string ActionText => "Reveal";

        // ------------------------------

        protected override void MoveCards(PlayerController player, List<CardObject> cards, PaidCostData_Raw costDataRaw)
        {
            // do nothing
        }

        protected override IEnumerator OnCompleteInternal(PlayerController player, List<CardObject> targetCards)
        {
            player.LocalEvents.RevealHandToOpponent(targetCards);
            // TODO - add cards to selection area to view, wait, then close selection area
            player.InputController.allowedInputs = PlayerInputController.InputTypes.None;
            GameUIManager.MultipleChoice.Close();
            yield return new WaitForSeconds(2f);
            player.LocalEvents.CloseRevealHandToOpponent();
            yield return base.OnCompleteInternal(player, targetCards);
            yield return new WaitForSeconds(1f);
        }
    }
}
