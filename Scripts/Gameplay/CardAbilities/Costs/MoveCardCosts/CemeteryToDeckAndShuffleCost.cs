using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CCGKit;
using UnityEngine;

namespace SVESimulator
{
    public class CemeteryToDeckAndShuffleCost : SveCost
    {
        [StringField("Amount", width = 100), Order(1)]
        public string amount;

        [StringField("Target Filter", width = 100), Order(2)]
        public string filter;

        // ------------------------------

        public override string GetReadableString(GameConfiguration config)
        {
            return $"Shuffle Back {amount} {filter} from Cemetery";
        }

        public override bool CanPayCost(PlayerController player, RuntimeCard card, string abilityName)
        {
            var filters = SVEFormulaParser.ParseCardFilterFormula(filter);
            int value = SVEFormulaParser.ParseValue(amount, player);
            return player.GetPlayerInfo().namedZones[SVEProperties.Zones.Cemetery].cards.Count(x => filters.MatchesCard(x)) >= value;
        }

        public override IEnumerator PayCost(PlayerController player, CardObject card, string abilityName, PaidCostData_Raw costDataRaw)
        {
            bool waiting = true;
            int selectAmount = SVEFormulaParser.ParseValue(amount);
            int cemeteryCount = player.ZoneController.cemeteryZone.AllCards.Count;
            CardSelectionArea selectionArea = player.ZoneController.selectionArea;

            selectionArea.Enable(CardSelectionArea.SelectionMode.SelectCardsFromCemetery, cemeteryCount, cemeteryCount, slotBackgroundsActive: false);
            selectionArea.SetFilter(filter);
            selectionArea.AddCemetery();
            selectionArea.SetConfirmAction(LibraryCardCache.GetCard(card.RuntimeCard.cardId).name,
                "Shuffle Back",
                LibraryCardCache.GetEffectTextCost(card.LibraryCard.id, abilityName),
                selectAmount, selectAmount,
                cards =>
                {
                    foreach(CardObject shuffleBackCard in cards)
                    {
                        player.LocalEvents.SendToBottomDeck(shuffleBackCard, originZone: SVEProperties.Zones.Cemetery, onlyMoveObject: true);
                        costDataRaw.CardsToMove.Add(new MoveCardToZoneData(shuffleBackCard.RuntimeCard.instanceId, SVEProperties.Zones.Cemetery, SVEProperties.Zones.Deck));
                    }
                    costDataRaw.ShuffleDeck = true;
                    waiting = false;
                });

            yield return new WaitUntil(() => !waiting);
            selectionArea.Disable();
            yield return null;
        }
    }
}
