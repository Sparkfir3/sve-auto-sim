using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CCGKit;

namespace SVESimulator
{
    public class DiscardCardCost : SveCost
    {
        [StringField("Amount", width = 100), Order(1)]
        public string amount;

        [StringField("Target Filter", width = 100), Order(2)]
        public string filter;

        protected virtual string ActionText => "Discard";

        // ------------------------------

        public override string GetReadableString(GameConfiguration config)
        {
            return $"Discard {amount} {filter}";
        }

        public override bool CanPayCost(PlayerController player, RuntimeCard card, string abilityName)
        {
            var filters = SVEFormulaParser.ParseCardFilterFormula(filter);
            int value = SVEFormulaParser.ParseValue(amount, player);
            return player.GetPlayerInfo().namedZones[SVEProperties.Zones.Hand].cards.Count(x => filters.MatchesCard(x)) >= value;
        }

        public override IEnumerator PayCost(PlayerController player, CardObject card, string abilityName, PaidCostData_Raw costDataRaw)
        {
            bool waiting = true;
            SVEFormulaParser.ParseValueAsMinMax(amount, player, card.RuntimeCard, out int min, out int max);
            TargetCardForCostEffect getTargetsEffect = CostTargetingEffect(min, max, LibraryCardCache.GetEffectTextCost(card.LibraryCard.id, abilityName));
            List<CardObject> targetCards = null;

            getTargetsEffect.GetTargets(player, card.RuntimeCard.instanceId, card.CurrentZone.Runtime.name, targets =>
            {
                targetCards = targets;
                waiting = false;
            });

            yield return new WaitUntil(() => !waiting);
            MoveCards(player, targetCards, costDataRaw);
            yield return OnCompleteInternal(player, targetCards);
        }

        protected virtual TargetCardForCostEffect CostTargetingEffect(int minAmount, int maxAmount, string text = null)
        {
            return new TargetCardForCostEffect()
            {
                text = text ?? "",
                target = SVEProperties.SVEEffectTarget.TargetPlayerCardHand,
                filter = $"{filter}m({minAmount},{maxAmount})"
            };
        }

        protected virtual void MoveCards(PlayerController player, List<CardObject> cards, PaidCostData_Raw costDataRaw)
        {
            foreach(CardObject card in cards)
            {
                player.LocalEvents.SendToCemetery(card, originZone: SVEProperties.Zones.Hand, onlyMoveObject: true);
                costDataRaw.CardsToMove.Add(new MoveCardToZoneData(card.RuntimeCard.instanceId, SVEProperties.Zones.Hand, SVEProperties.Zones.Cemetery));
            }
        }

        protected virtual IEnumerator OnCompleteInternal(PlayerController player, List<CardObject> targetCards)
        {
            yield return null;
        }
    }
}
