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
            player.LocalEvents.RevealHandToOpponent(cards);
        }

        protected override IEnumerator OnCompleteInternal(PlayerController player, CardSelectionArea selectionArea)
        {
            player.InputController.allowedInputs = PlayerInputController.InputTypes.None;
            GameUIManager.MultipleChoice.Close();
            yield return new WaitForSeconds(2f);
            player.LocalEvents.CloseRevealHandToOpponent();
            yield return base.OnCompleteInternal(player, selectionArea);
            yield return new WaitForSeconds(1f);
        }
    }
}
