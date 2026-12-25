using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Sparkfire.Utility;
using UnityEngine;
using CCGKit;
using SVESimulator.UI;

namespace SVESimulator
{
    public partial class ComplexEffect : SveEffect
    {
        #region Perform Effect

        private IEnumerator PerformEffect(bool ignoreCosts = false)
        {
            string effectName = function.NextWord(pointerL, out pointerR);
            ComplexLog(LogMode.Perform, $"Effect Name = {effectName}");

            string arguments = function[pointerR..].TextInsideBraces(out _, out int pointerEffectR);
            pointerR += pointerEffectR;
            ComplexLog(LogMode.Perform, $"Args: {arguments}");
            pointerL = pointerR;

            yield return PerformWithArgs(effectName, arguments, ignoreCosts);
            yield return new WaitForEndOfFrame();
        }

        private IEnumerator PerformIfElse(bool ignoreCosts = false)
        {
            pointerR = function.IndexOf("\n", pointerL, StringComparison.Ordinal);
            if(pointerR == -1)
                pointerR = function.Length;
            string line = function[pointerL..pointerR];
            string[] splitA = line.Split(" then ");
            if(splitA.Length <= 1)
                yield break;
            string[] splitB = splitA[1].Split(" else ");

            string variable = ReplaceWithVariableValues(splitA[0]).Trim();
            string ifTrue = splitB[0].Trim();
            string ifFalse = splitB.Length > 1 ? splitB[1].Trim() : null;
            bool isTrue = SVEFormulaParser.ParseValueAsCondition(variable, player, null as RuntimeCard);
            ComplexLog(LogMode.Perform, $"Condition = {splitA[0]} => {variable} => {isTrue}\nTrue = {ifTrue} // False = {ifFalse}");

            string toPerform = isTrue ? ifTrue : ifFalse;
            if(toPerform.IsNullOrWhiteSpace())
                yield break;
            string arguments = toPerform.TextInsideBraces(out int openIndex, out _);
            string effectName = openIndex > 0 ? toPerform![..openIndex].Trim() : toPerform!.Trim();
            yield return PerformWithArgs(effectName, arguments, ignoreCosts);
            yield return new WaitForEndOfFrame();
        }

        private IEnumerator PerformWithArgs(string effectName, string args, bool ignoreCosts = false)
        {
            string overrideAmount = null;
            int? overrideTriggerInstanceId = null;
            string overrideTriggerZone = null;
            string additionalFilter = null;
            string[] argsSplit = args?.Split(",") ?? new string[0];
            foreach(string arg in argsSplit)
            {
                if(!arg.IsNullOrWhiteSpace())
                {
                    string token = arg.NextWord(0, out int argPointer);
                    ComplexLog(LogMode.Perform, $"Token: {token}");
                    switch(token)
                    {
                        case "amount":
                            arg.NextWord(argPointer, out argPointer); // move past '='
                            overrideAmount = ReplaceWithVariableValues(arg[argPointer..].Trim());
                            ComplexLog(LogMode.Perform, $"Override Amount: {arg[argPointer..].Trim()} => {overrideAmount}");
                            break;
                        case "trigger":
                            arg.NextWord(argPointer, out argPointer); // move past '='
                            RuntimeCard overrideTriggerCard = (variables.GetValueOrDefault(arg[argPointer..].Trim(), null) as CE_Card)?.card;
                            if(overrideTriggerCard != null)
                            {
                                overrideTriggerInstanceId = overrideTriggerCard.instanceId;
                                // assuming if the card doesn't exist anywhere on the board, it is currently in the deck
                                CardObject cardObject = CardManager.Instance.GetCardByInstanceId(overrideTriggerCard.instanceId);
                                overrideTriggerZone = cardObject && cardObject.CurrentZone ? cardObject.CurrentZone.Runtime.name : SVEProperties.Zones.Deck;
                            }
                            ComplexLog(LogMode.Perform, $"Override Trigger: {arg[argPointer..].Trim()} => " +
                                $"Instance ID {overrideTriggerInstanceId} in zone {overrideTriggerZone}");
                            break;
                        case "addFilter":
                            arg.NextWord(argPointer, out argPointer); // move past '='
                            additionalFilter = ReplaceWithVariableValues(arg[argPointer..].Trim());
                            ComplexLog(LogMode.Perform, $"Additional Filter: {arg[argPointer..].Trim()} => {additionalFilter}");
                            break;
                        default:
                            break;
                    }
                }
            }

            yield return EffectSequence.ResolveEffectsAsSequence(new List<string>() { effectName }, player,
                overrideTriggerInstanceId ?? triggerInstanceId, overrideTriggerZone ?? triggerZone,
                sourceInstanceId, sourceZone,
                onComplete: null, additionalFilters: additionalFilter, overrideAmount: overrideAmount, ignoreCosts: ignoreCosts);
        }

        #endregion

        // ------------------------------

        #region Effect Cost

        private async Task<CE_Object> PayEffectCost(string effectName, bool exitOnDecline)
        {
            // Init
            CardObject card = CardManager.Instance.GetCardByInstanceId(sourceInstanceId);
            if(!card)
                return null;
            Ability ability = card.LibraryCard.abilities.FirstOrDefault(x => x.name.Equals(effectName));
            SveTrigger trigger = (ability as TriggeredAbility)?.trigger as SveTrigger;
            List<Cost> costs = trigger?.Costs;
            PaidCostData? costData = null;

            // Select pay or decline
            bool waiting = false;
            bool declined = false;
            if(costs != null && !costs.Any(x => x is IgnorePromptAsCost))
            {
                waiting = true;
                bool canPayCost = player.LocalEvents.CanPayCosts(card.RuntimeCard, costs, effectName);
                List<MultipleChoiceWindow.MultipleChoiceEntryData> costOptions = new()
                {
                    new MultipleChoiceWindow.MultipleChoiceEntryData
                    {
                        text = canPayCost ? "Pay Cost" : "Cannot Pay Cost",
                        onSelect = canPayCost ? () => waiting = false : null
                    },
                    new MultipleChoiceWindow.MultipleChoiceEntryData
                    {
                        text = "Decline",
                        onSelect = () =>
                        {
                            forceExit = exitOnDecline;
                            declined = true;
                            waiting = false;
                        }
                    },
                };
                GameUIManager.MultipleChoice.Open(player, card.LibraryCard.name, costOptions, LibraryCardCache.GetEffectText(card.RuntimeCard.cardId, effectName));
                GameUIManager.MultipleChoice.SetButtonActive(0, canPayCost);
                while(waiting && !BreakCondition)
                    await Task.Yield();
            }
            if(declined || forceExit)
                return null;

            // Pay cost
            waiting = true;
            player.LocalEvents.PayAbilityCosts(card, costs, effectName, data =>
            {
                costData = data;
                waiting = false;
            });

            // Wait
            while(waiting && !BreakCondition)
                await Task.Yield();
            await Task.Delay(200);
            ComplexLog(LogMode.Value, $"[Pay Effect Cost] Instance ID {(card != null ? card.RuntimeCard.instanceId : "null")} / Effect {effectName}");
            return new CE_EffectCost(costData ?? default);
        }

        #endregion

        // ------------------------------

        #region Other

        private async Task<CE_Object> GetTargetCard(string filter, SVEProperties.SVEEffectTarget target)
        {
            bool waiting = true;
            TargetCardForCostEffect getTargetsEffect = new()
            {
                text = text,
                target = target,
                filter = filter
            };

            CE_Card card = null;
            getTargetsEffect.GetTargets(player, sourceInstanceId, SVEProperties.Zones.Field, targets =>
            {
                card = new CE_Card(targets.FirstOrDefault()?.RuntimeCard);
                waiting = false;
            });
            while(waiting && !BreakCondition)
                await Task.Yield();
            ComplexLog(LogMode.Value, $"[Target Card] Instance ID {(card != null ? card.card.instanceId : "null")} " +
                $"with filter {filter}");
            await Task.Delay(200);
            return card;
        }

        private async Task<CE_Object> GetTargetCards(string filter, SVEProperties.SVEEffectTarget target)
        {
            bool waiting = true;
            TargetCardForCostEffect getTargetsEffect = new()
            {
                text = text,
                target = target,
                filter = filter
            };

            CE_CardList cardList = null;
            getTargetsEffect.GetTargets(player, sourceInstanceId, SVEProperties.Zones.Field, targets =>
            {
                cardList = new CE_CardList(targets.Select(x => x.RuntimeCard).ToList());
                waiting = false;
            });
            while(waiting && !BreakCondition)
                await Task.Yield();
            ComplexLog(LogMode.Value, $"[Target Cards] Instance IDs ({(cardList != null ? string.Join(", ", cardList.cardList.Select(x => x.instanceId)) : "null")}) " +
                $"with filter {filter}");
            await Task.Delay(200);
            return cardList;
        }

        private async Task<CE_Object> RevealTopDeck()
        {
            bool waiting = true;
            RuntimeCard card = null;
            player.LocalEvents.FlipTopDeckToFaceUp(onComplete: async revealedCard =>
            {
                await Task.Delay(400);
                player.LocalEvents.FlipTopDeckToFaceDown(revealedCard);
                card = revealedCard.RuntimeCard;
                waiting = false;
            });

            // Wait
            while(waiting && !BreakCondition)
                await Task.Yield();
            await Task.Delay(200);
            ComplexLog(LogMode.Value, $"[Reveal Top Deck] Instance ID {(card != null ? card.instanceId : "null")}");
            return card != null ? new CE_Card(card) : null;
        }

        private async Task<CE_CardList> RevealTopDeckCount(string rawCount)
        {
            int targetCount = SVEFormulaParser.ParseValue(ReplaceWithVariableValues(rawCount), player, sourceInstanceId, sourceZone);
            int revealCount = Mathf.Min(targetCount, player.ZoneController.deckZone.Runtime.cards.Count);

            // Reveal
            List<CardObject> cardList = new();
            player.ZoneController.selectionArea.Enable(CardSelectionArea.SelectionMode.SelectCardsFromDeck, revealCount, targetCount);
            for(int i = 0; i < revealCount; i++)
            {
                player.ZoneController.selectionArea.AddCardFromTopDeck(out CardObject newCard);
                cardList.Add(newCard);
                await Task.Delay((int)(player.ZoneController.selectionArea.AddRemoveCardDelay * 1000));
                if(BreakCondition)
                    break;
            }
            CardObject sourceCardObject = CardManager.Instance.GetCardByInstanceId(sourceInstanceId);
            GameUIManager.MultipleChoice.Open(player, LibraryCardCache.GetName(sourceCardObject.LibraryCard.id),
                new List<MultipleChoiceWindow.MultipleChoiceEntryData>(), text,
                showBackgroundTint: false, showTargetingToOpponent: false);
            player.LocalEvents.RevealTopDeckToOpponent(sourceCardObject, name, cardList);

            // Wait
            await Task.Delay(2000 + (50 * cardList.Count));
            if(BreakCondition)
                return null;
            player.ZoneController.selectionArea.Disable();
            GameUIManager.MultipleChoice.Close();
            player.LocalEvents.CloseRevealTopDeckToOpponent();
            await Task.Delay(200);

            // Return
            ComplexLog(LogMode.Value, $"[Reveal Top Deck Count] Revealed {revealCount} of {targetCount} cards: {string.Join(", ", cardList.Select(x => x.RuntimeCard.instanceId))}");
            return new CE_CardList(cardList.Select(x => x.RuntimeCard).ToList());
        }

        private async Task<CE_Object> RevealTopDeckUntilValue(string valueFormula)
        {
            RuntimeCard card = null;
            valueFormula = ReplaceWithVariableValues(valueFormula).Trim();
            for(int i = 0; i < player.ZoneController.deckZone.Runtime.cards.Count; i++)
            {
                bool waiting = true;
                card = player.ZoneController.deckZone.Runtime.cards[i];
                CardObject cardObject = player.ZoneController.CreateNewCardObjectTopDeck(card);
                player.LocalEvents.FlipTopDeckToFaceUp(cardObject, onComplete: async _ =>
                {
                    await Task.Delay(300);
                    player.LocalEvents.FlipTopDeckToFaceDown(cardObject, onComplete: () => waiting = false);
                });
                while(waiting && !BreakCondition)
                    await Task.Yield();
                ComplexLog(LogMode.Value, $"{valueFormula} => {SVEFormulaParser.ParseValueAsCondition(valueFormula, player, card)}");
                if(BreakCondition || SVEFormulaParser.ParseValueAsCondition(valueFormula, player, card))
                    break;
            }

            // Wait
            await Task.Delay(200);
            ComplexLog(LogMode.Value, $"[Reveal Top Deck Until Value] Instance ID {(card != null ? card.instanceId : "null")}" +
                $"\n with value {valueFormula}");
            return card != null ? new CE_Card(card) : null;
        }

        private async Task<CE_Object> MillDeck(string millCountRaw)
        {
            bool waiting = true;
            List<RuntimeCard> cardList = null;
            int millCount;
            try
            {
                millCount = int.Parse(millCountRaw);
            }
            catch
            {
                millCount = 0;
            }

            player.LocalEvents.MillDeck(true, millCount, async milledCards =>
            {
                await Task.Delay(400);
                cardList = milledCards;
                waiting = false;
            });

            // Wait
            while(waiting && !BreakCondition)
                await Task.Yield();
            await Task.Delay(200);
            ComplexLog(LogMode.Value, $"[Mill Deck] Milled {cardList.Count} cards, Instance IDs {string.Join(",", cardList.Select(x => x.instanceId))}");
            return cardList != null ? new CE_CardList(cardList) : null;
        }

        #endregion
    }
}
