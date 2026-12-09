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
            CardSelectionArea selectionArea = player.ZoneController.selectionArea;
            selectionArea.Enable(CardSelectionArea.SelectionMode.MoveSelectionArea, targetCards.Count, targetCards.Count);
            selectionArea.AddCardsFromHand(targetCards, setInteractable: false);
            selectionArea.SetFilter(null);
            GameUIManager.MultipleChoice.Close();
            player.InputController.allowedInputs = PlayerInputController.InputTypes.None;
            player.LocalEvents.RevealHandToOpponent(targetCards);

            yield return new WaitForSeconds(2f);
            foreach(CardObject card in targetCards)
            {
                player.ZoneController.AddCardToHand(card);
                yield return new WaitForSeconds(selectionArea.AddRemoveCardDelay);
            }
            selectionArea.Disable();
            player.LocalEvents.CloseRevealHandToOpponent();

            yield return base.OnCompleteInternal(player, targetCards);
            yield return new WaitForSeconds(0.5f);
        }
    }
}
