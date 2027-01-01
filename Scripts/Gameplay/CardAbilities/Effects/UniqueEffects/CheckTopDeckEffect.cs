using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CCGKit;
using Sparkfire.Utility;

namespace SVESimulator
{
    public class CheckTopDeckEffect : SveEffect
    {
        #region Enums/Structs

        public enum CheckCardAction
        {
            None,

            // Send to zone
            Hand,
            Cemetery,
            Field,
            TopDeck,
            BottomDeck,
            TopOrBottomDeck,
            ExArea,
            HandOrExArea,

            // Send to zone and target
            FieldAndTarget,
            ExAreaAndTarget,

            // Send to zone w/ multi filter
            HandMultiFilter,
            FieldMultiFilter,
            ExAreaMultiFilter,

            // Rearrange and send
            TopDeckAnyOrder,
            TopDeckSameOrder,
            BottomDeckAnyOrder,
            BottomDeckShuffled,

            // Other
            FilterTargets,
        }

        private struct CheckActionParameters
        {
            public CheckCardAction action;
            public string filter;
            public string amount;
            public string parameters;

            public CheckActionParameters(CheckCardAction action, string filter, string amount, string parameters)
            {
                this.action = action;
                this.filter = filter;
                this.amount = amount;
                this.parameters = parameters;
            }
        }

        #endregion

        // -----

        #region Variables

        [StringField("Check Amt", width = 100), Order(1)]
        public string amount;

        [EnumField("Action 1", width = 200), Order(11)]
        public CheckCardAction checkAction1;
        [StringField("A1 Filter", width = 100), Order(12)]
        public string checkFilter1;
        [StringField("A1 Amount", width = 100), Order(12)]
        public string checkAmount1;
        [StringField("A1 Params", width = 100), Order(13)]
        public string checkParams1;

        [EnumField("Action 2", width = 200), Order(21)]
        public CheckCardAction checkAction2;
        [StringField("A2 Filter", width = 100), Order(22)]
        public string checkFilter2;
        [StringField("A2 Amount", width = 100), Order(22)]
        public string checkAmount2;
        [StringField("A2 Params", width = 100), Order(23)]
        public string checkParams2;

        [EnumField("Action 3", width = 200), Order(31)]
        public CheckCardAction checkAction3;
        [StringField("A3 Filter", width = 100), Order(32)]
        public string checkFilter3;
        [StringField("A3 Amount", width = 100), Order(32)]
        public string checkAmount3;
        [StringField("A3 Params", width = 100), Order(33)]
        public string checkParams3;

        [EnumField("Action 4", width = 200), Order(41)]
        public CheckCardAction checkAction4;
        [StringField("A4 Filter", width = 100), Order(42)]
        public string checkFilter4;
        [StringField("A4 Amount", width = 100), Order(42)]
        public string checkAmount4;
        [StringField("A4 Params", width = 100), Order(43)]
        public string checkParams4;

        private CheckActionParameters action1 => new CheckActionParameters(checkAction1, checkFilter1, checkAmount1, checkParams1);
        private CheckActionParameters action2 => new CheckActionParameters(checkAction2, checkFilter2, checkAmount2, checkParams2);
        private CheckActionParameters action3 => new CheckActionParameters(checkAction3, checkFilter3, checkAmount3, checkParams3);
        private CheckActionParameters action4 => new CheckActionParameters(checkAction4, checkFilter4, checkAmount4, checkParams4);
        private List<CheckActionParameters> allActions => new() { action1, action2, action3, action4 };

        protected virtual bool ShowTargetingToOpponent => true;

        [NonSerialized]
        private int triggerInstanceId, sourceInstanceId;
        [NonSerialized]
        private string triggerZone, sourceZone;

        #endregion

        // ------------------------------

        #region Resolve

        public override void Resolve(PlayerController player, int triggeringCardInstanceId, string triggeringCardZone, int sourceCardInstanceId, string sourceCardZone, Action onComplete = null)
        {
            triggerInstanceId = triggeringCardInstanceId;
            triggerZone = triggeringCardZone;
            sourceInstanceId = sourceCardInstanceId;
            sourceZone = sourceCardZone;
            player.StartCoroutine(ResolveOverTime(player, sourceCardInstanceId, sourceCardZone, onComplete));
        }

        protected IEnumerator ResolveOverTime(PlayerController player, int sourceCardInstanceId, string sourceCardZone, Action onComplete = null)
        {
            // Init
            SVEFormulaParser.ParseValueAsMinMax(amount, player, out int minCheck, out int maxCheck);
            minCheck = Mathf.Min(minCheck, player.ZoneController.deckZone.Runtime.cards.Count);
            maxCheck = Mathf.Min(maxCheck, player.ZoneController.deckZone.Runtime.cards.Count);
            CardSelectionArea selectionArea = player.ZoneController.selectionArea;
            string cardName = LibraryCardCache.GetCardFromInstanceId(sourceCardInstanceId, GameManager.Instance.config)?.name ?? "";
            player.InputController.allowedInputs = PlayerInputController.InputTypes.None;

            // Reveal initial
            selectionArea.Enable(CardSelectionArea.SelectionMode.SelectCardsFromDeck, minCheck, maxCheck);
            yield return player.StartCoroutine(AddCardsFromDeck(player, selectionArea, sourceCardInstanceId, minCheck, maxCheck));

            // Perform actions
            bool isFirstAction = true;
            foreach(CheckActionParameters action in allActions)
            {
                if(action.action == CheckCardAction.None)
                    continue;

                // Get actions
                bool waiting = true;
                GetSelectionMinMax(action, player, out int minSelect, out int maxSelect);
                if(!GetActionInfo(action, player, ref minSelect, ref maxSelect, out string actionText, out Action<List<CardObject>> confirmAction, () => waiting = false, out float waitTime))
                    continue;
                bool hasSecondaryActions = GetSecondaryActionsInfo(action, player, out List<string> secondaryActionTexts, out List<Action<List<CardObject>>> secondaryConfirmActions);

                // Auto-complete if applicable
                if(ActionCanAutoComplete(action.action) && !hasSecondaryActions && action.filter == null && action.amount == null)
                {
                    yield return new WaitForEndOfFrame();
                    confirmAction?.Invoke(new List<CardObject>(selectionArea.AllCards));
                    break;
                }

                // Clean up selection area
                if(!isFirstAction)
                    selectionArea.DisableEmptySlots();
                selectionArea.alwaysAllowDeselect = action.action.IsMultiFilter();

                // Select targets and perform effect
                Action cleanupSelectionFilter = null;
                if(action.action.IsMultiFilter())
                    cleanupSelectionFilter = ConfigureMultiFilterSelection(selectionArea, action);
                else
                    selectionArea.SetFilter(action.filter);
                selectionArea.SetConfirmAction(cardName, actionText, text, minSelect, maxSelect, selectedCards =>
                {
                    cleanupSelectionFilter?.Invoke();
                    cleanupSelectionFilter = null;
                    confirmAction?.Invoke(selectedCards);
                }, cancelAction: _ =>
                {
                    cleanupSelectionFilter?.Invoke();
                    cleanupSelectionFilter = null;
                    waiting = false;
                }, showTargetingToOpponent: ShowTargetingToOpponent );
                if(hasSecondaryActions)
                {
                    for(int i = 0; i < secondaryActionTexts.Count && i < secondaryConfirmActions.Count; i++)
                    {
                        int index = i;
                        selectionArea.AddAdditionalConfirmAction(secondaryActionTexts[i], selectedCards =>
                        {
                            secondaryConfirmActions[index]?.Invoke(selectedCards);
                            waiting = false;
                        });
                    }
                }

                yield return new WaitUntil(() => !waiting);
                yield return new WaitForSeconds(waitTime);
                cleanupSelectionFilter?.Invoke();
                isFirstAction = false;
            }

            selectionArea.Disable();
            yield return new WaitForSeconds(0.5f);
            player.InputController.allowedInputs = player.isActivePlayer ? PlayerInputController.InputTypes.All : PlayerInputController.InputTypes.None;
            player.ZoneController.handZone.SetAllCardsInteractable(player.isActivePlayer);
            OnCompleteInternal(player);
            onComplete?.Invoke();
        }

        protected virtual IEnumerator AddCardsFromDeck(PlayerController player, CardSelectionArea selectionArea, int sourceCardInstanceId, int minCheck, int maxCheck)
        {
            for(int i = 0; i < minCheck; i++)
            {
                selectionArea.AddCardFromTopDeck();
                yield return new WaitForSeconds(selectionArea.AddRemoveCardDelay);
            }
        }

        protected virtual void OnCompleteInternal(PlayerController player) { }

        #endregion

        // ------------------------------

        #region Get Info

        private bool ActionCanAutoComplete(CheckCardAction action) => action is CheckCardAction.Hand or CheckCardAction.Cemetery;

        private void GetSelectionMinMax(CheckActionParameters action, PlayerController player, out int minSelect, out int maxSelect)
        {
            if(action.action.IsMultiFilter())
            {
                minSelect = 0;
                maxSelect = new[] { action.filter, action.amount, action.parameters }.Count(x => !x.IsNullOrWhiteSpace());
                if(action.action == CheckCardAction.FieldMultiFilter)
                    maxSelect = Mathf.Min(maxSelect, player.ZoneController.fieldZone.OpenSlotCount());
                else if(action.action == CheckCardAction.ExAreaMultiFilter)
                    maxSelect = Mathf.Min(maxSelect, player.ZoneController.exAreaZone.OpenSlotCount());
                return;
            }

            SVEFormulaParser.ParseValueAsMinMax(action.amount, player, out minSelect, out maxSelect);
        }

        private bool GetActionInfo(CheckActionParameters action, PlayerController player, ref int minSelect, ref int maxSelect, out string actionText, out Action<List<CardObject>> confirmAction,
            Action onComplete, out float waitTime)
        {
            CardSelectionArea selectionArea = player.ZoneController.selectionArea;
            minSelect = 0;
            waitTime = 0f;
            switch(action.action)
            {
                // Send to zone
                case CheckCardAction.Hand:
                case CheckCardAction.HandOrExArea:
                case CheckCardAction.HandMultiFilter:
                    actionText = "Add to Hand";
                    confirmAction = selectedCards =>
                    {
                        foreach(CardObject card in selectedCards)
                        {
                            card.Interactable = player.isActivePlayer; // TODO - this might cause problems later
                            player.LocalEvents.DrawCard(card, reveal: !action.filter.IsNullOrWhiteSpace());
                        }
                        onComplete?.Invoke();
                    };
                    return true;
                case CheckCardAction.Cemetery:
                    actionText = "Send to Cemetery";
                    confirmAction = selectedCards =>
                    {
                        foreach(CardObject card in selectedCards)
                            player.LocalEvents.SendToCemetery(card, SVEProperties.Zones.Deck);
                        onComplete?.Invoke();
                    };
                    return true;
                case CheckCardAction.Field:
                case CheckCardAction.FieldMultiFilter:
                    actionText = "Place on Field";
                    confirmAction = selectedCards =>
                    {
                        foreach(CardObject card in selectedCards)
                        {
                            card.Interactable = player.isActivePlayer;
                            player.LocalEvents.PlayCardToField(card, SVEProperties.Zones.Deck, payCost: false);
                        }
                        onComplete?.Invoke();
                    };
                    maxSelect = Mathf.Min(maxSelect, player.ZoneController.fieldZone.OpenSlotCount());
                    return true;
                case CheckCardAction.BottomDeck:
                    actionText = "Send to Bottom Deck";
                    confirmAction = selectedCards =>
                    {
                        foreach(CardObject card in selectedCards)
                            player.LocalEvents.SendToBottomDeck(card, SVEProperties.Zones.Deck);
                        onComplete?.Invoke();
                    };
                    return true;
                case CheckCardAction.TopDeck:
                case CheckCardAction.TopOrBottomDeck:
                    actionText = "Send to Top Deck";
                    confirmAction = selectedCards =>
                    {
                        foreach(CardObject card in selectedCards)
                            player.LocalEvents.SendToTopDeck(card, SVEProperties.Zones.Deck);
                        onComplete?.Invoke();
                    };
                    return true;
                case CheckCardAction.ExArea:
                case CheckCardAction.ExAreaMultiFilter:
                    actionText = "Send to EX Area";
                    confirmAction = selectedCards =>
                    {
                        foreach(CardObject card in selectedCards)
                            player.LocalEvents.SendToExArea(card, SVEProperties.Zones.Deck);
                        onComplete?.Invoke();
                    };
                    return true;

                // ------------------------------

                // Send to zone and target
                case CheckCardAction.FieldAndTarget:
                    actionText = "Place on Field";
                    confirmAction = selectedCards =>
                    {
                        foreach(CardObject card in selectedCards)
                        {
                            card.Interactable = player.isActivePlayer;
                            player.LocalEvents.PlayCardToField(card, SVEProperties.Zones.Deck, payCost: false);
                        }
                        if(action.parameters.IsNullOrWhiteSpace())
                            onComplete?.Invoke();
                        else
                            SVEEffectPool.Instance.StartCoroutine(EffectSequence.ResolveEffectsAsSequence(new List<string>() { action.parameters },
                                player, triggerInstanceId, triggerZone, sourceInstanceId, sourceZone, onComplete,
                                additionalFilters: $"i({string.Join(",", selectedCards.Select(x => x.RuntimeCard.instanceId))})"));
                    };
                    maxSelect = Mathf.Min(maxSelect, player.ZoneController.fieldZone.OpenSlotCount());
                    return true;

                case CheckCardAction.ExAreaAndTarget:
                    actionText = "Send to EX Area";
                    confirmAction = selectedCards =>
                    {
                        foreach(CardObject card in selectedCards)
                        {
                            card.Interactable = player.isActivePlayer;
                            player.LocalEvents.SendToExArea(card, SVEProperties.Zones.Deck);
                        }
                        if(action.parameters.IsNullOrWhiteSpace())
                            onComplete?.Invoke();
                        else
                            SVEEffectPool.Instance.StartCoroutine(EffectSequence.ResolveEffectsAsSequence(new List<string>() { action.parameters },
                                player, triggerInstanceId, triggerZone, sourceInstanceId, sourceZone, onComplete,
                                additionalFilters: $"i({string.Join(",", selectedCards.Select(x => x.RuntimeCard.instanceId))})"));
                    };
                    maxSelect = Mathf.Min(maxSelect, player.ZoneController.exAreaZone.OpenSlotCount());
                    return true;

                // ------------------------------

                // Rearrange
                case CheckCardAction.TopDeckAnyOrder:
                    actionText = "Confirm Top Deck Order";
                    if(minSelect == 0 && maxSelect == 0)
                    {
                        minSelect = 1; // don't allow selecting cards, only allow moving cards
                        maxSelect = 0;
                        selectionArea.SwitchMode(CardSelectionArea.SelectionMode.MoveSelectionArea);
                        confirmAction = selectedCards =>
                        {
                            List<CardObject> cardsToMove = new(selectionArea.GetAllPrimaryCards());
                            cardsToMove.Reverse();
                            foreach(CardObject card in cardsToMove)
                                player.LocalEvents.SendToTopDeck(card, SVEProperties.Zones.Deck);
                            onComplete?.Invoke();
                        };
                    }
                    else
                    {
                        selectionArea.SwitchMode(CardSelectionArea.SelectionMode.SelectCardsFromDeckAndMove);
                        confirmAction = selectedCards =>
                        {
                            List<CardObject> cardsToMove = selectionArea.GetAllPrimaryCards().Where(selectedCards.Contains).Reverse().ToList();
                            foreach(CardObject card in cardsToMove)
                                player.LocalEvents.SendToTopDeck(card, SVEProperties.Zones.Deck);
                            onComplete?.Invoke();
                        };
                    }
                    selectionArea.SetTopBottomDeckTextActive(true);
                    return true;
                case CheckCardAction.BottomDeckAnyOrder:
                    actionText = "Confirm Bottom Deck Order";
                    confirmAction = _ =>
                    {
                        List<CardObject> cardsToMove = new(selectionArea.GetAllPrimaryCards());
                        foreach(CardObject card in cardsToMove)
                            player.LocalEvents.SendToBottomDeck(card, SVEProperties.Zones.Deck);
                        onComplete?.Invoke();
                    };
                    minSelect = 1; // don't allow selecting cards, only allow moving cards
                    maxSelect = 0;
                    selectionArea.SwitchMode(CardSelectionArea.SelectionMode.MoveSelectionArea);
                    selectionArea.SetTopBottomDeckTextActive(true);
                    return true;
                case CheckCardAction.BottomDeckShuffled:
                    actionText = "Shuffle and Send to Bottom Deck";
                    confirmAction = _ =>
                    {
                        List<CardObject> cardsToMove = new(selectionArea.GetAllPrimaryCards());
                        player.LocalEvents.ShuffleCardList(ref cardsToMove);
                        foreach(CardObject card in cardsToMove)
                            player.LocalEvents.SendToBottomDeck(card, SVEProperties.Zones.Deck);
                        onComplete?.Invoke();
                    };
                    minSelect = 1; // don't allow selecting cards, only viewing
                    maxSelect = 0;
                    selectionArea.SetTopBottomDeckTextActive(true);
                    return true;

                // ------------------------------

                // Other
                case CheckCardAction.FilterTargets:
                    actionText = "Confirm Targets";
                    confirmAction = selectedCards =>
                    {
                        List<CardObject> cardsToMove = selectionArea.GetAllPrimaryCards().Where(x => !selectedCards.Contains(x)).ToList();
                        selectionArea.RemoveCards(cardsToMove);
                        onComplete?.Invoke();
                    };
                    waitTime = selectionArea.AddRemoveCardDelay * selectionArea.AllCards.Count;
                    return true;
                default:
                    actionText = null;
                    confirmAction = _ => onComplete?.Invoke();
                    return false;
            }
        }

        private bool GetSecondaryActionsInfo(CheckActionParameters action, PlayerController player, out List<string> actionTexts, out List<Action<List<CardObject>>> confirmActions)
        {
            CardSelectionArea selectionArea = player.ZoneController.selectionArea;
            switch(action.action)
            {
                // Send to zone
                case CheckCardAction.TopOrBottomDeck:
                    actionTexts = new List<string> { "Send to Bottom Deck" };
                    confirmActions = new List<Action<List<CardObject>>>
                    {
                        selectedCards =>
                        {
                            foreach(CardObject card in selectedCards)
                                player.LocalEvents.SendToBottomDeck(card, SVEProperties.Zones.Deck);
                        }
                    };
                    return true;
                case CheckCardAction.HandOrExArea:
                    actionTexts = new List<string> { "Send to EX Area" };
                    confirmActions = new List<Action<List<CardObject>>>
                    {
                        selectedCards =>
                        {
                            foreach(CardObject card in selectedCards)
                                player.LocalEvents.SendToExArea(card, SVEProperties.Zones.Deck);
                        }
                    };
                    return true;

                // Other
                default:
                    actionTexts = null;
                    confirmActions = null;
                    return false;
            }
        }

        #endregion

        // ------------------------------

        #region Multi Select

        private Action ConfigureMultiFilterSelection(CardSelectionArea selectionArea, CheckActionParameters action)
        {
            string[] filterTexts = { action.filter, action.amount, action.parameters };
            int maxSelectCount = filterTexts.Count(x => !x.IsNullOrWhiteSpace());
            Dictionary<SVEFormulaParser.CardFilterSetting, string>[] filterDicts = filterTexts
                .Select(x => !x.IsNullOrWhiteSpace() ? SVEFormulaParser.ParseCardFilterFormula(x) : null)
                .ToArray();

            Action updateFilters = () =>
            {
                List<CardObject> selectedCards = selectionArea.CurrentSelectedCards;
                if(selectedCards.Count >= maxSelectCount)
                    return;
                List<int> filterSlots = new();
                AddFilterSlots(0, filterDicts[0]);
                AddFilterSlots(1, filterDicts[1]);
                AddFilterSlots(2, filterDicts[2]);

                int[] assignedCardIndices = Enumerable.Repeat(-1, filterSlots.Count).ToArray();
                for(int cardIndex = 0; cardIndex < selectedCards.Count; cardIndex++)
                    TryAssignCard(cardIndex, new bool[filterSlots.Count]);

                int matchingFilter1 = 0;
                int matchingFilter2 = 0;
                int matchingFilter3 = 0;
                for(int slotIndex = 0; slotIndex < assignedCardIndices.Length; slotIndex++)
                {
                    if(assignedCardIndices[slotIndex] < 0)
                        continue;

                    switch(filterSlots[slotIndex])
                    {
                        case 0:
                            matchingFilter1++;
                            break;
                        case 1:
                            matchingFilter2++;
                            break;
                        case 2:
                            matchingFilter3++;
                            break;
                    }
                }

                bool filter1Open = matchingFilter1 < 1;
                bool filter2Open = matchingFilter2 < 1;
                bool filter3Open = matchingFilter3 < 1;

                string assignedFilter = filter1Open ? filterTexts[0] : null;
                if(filter2Open && filterDicts[1] != null)
                    assignedFilter = assignedFilter == null ? filterTexts[1] : $"{assignedFilter}|({filterTexts[1]})";
                if(filter3Open && filterDicts[2] != null)
                    assignedFilter = assignedFilter == null ? filterTexts[2] : $"{assignedFilter}|({filterTexts[2]})";
                selectionArea.SetFilter(assignedFilter);

                void AddFilterSlots(int filterIndex, Dictionary<SVEFormulaParser.CardFilterSetting, string> filterDict)
                {
                    if(filterDict == null)
                        return;

                    for(int i = 0; i < Mathf.Min(1, selectedCards.Count); i++)
                        filterSlots.Add(filterIndex);
                }

                bool TryAssignCard(int cardIndex, bool[] visitedFilters)
                {
                    for(int slotIndex = 0; slotIndex < filterSlots.Count; slotIndex++)
                    {
                        if(visitedFilters[slotIndex] || !MatchesFilter(selectedCards[cardIndex], filterSlots[slotIndex]))
                            continue;

                        visitedFilters[slotIndex] = true;
                        if(assignedCardIndices[slotIndex] < 0 || TryAssignCard(assignedCardIndices[slotIndex], visitedFilters))
                        {
                            assignedCardIndices[slotIndex] = cardIndex;
                            return true;
                        }
                    }

                    return false;
                }

                bool MatchesFilter(CardObject card, int filterIndex)
                {
                    return filterDicts[filterIndex].MatchesCard(card);
                }
            };

            selectionArea.OnUpdateSelection += updateFilters;
            updateFilters();
            return () => selectionArea.OnUpdateSelection -= updateFilters;
        }

        #endregion
    }
}
