using System;
using UnityEngine;
using Sirenix.OdinInspector;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CCGKit;
using DG.Tweening;
using Sparkfire.Utility;
using SVESimulator.UI;
using TMPro;
using UnityEngine.UI;
using MultipleChoiceEntryData = SVESimulator.UI.MultipleChoiceWindow.MultipleChoiceEntryData;

namespace SVESimulator
{
    // Internal zone for selecting effect targets from a zone other than the field or EX area
    public partial class CardSelectionArea : CardPositionedZone
    {
        #region Variables

        [TitleGroup("Runtime Data"), SerializeField, ReadOnly]
        private SelectionMode currentMode;
        [TitleGroup("Runtime Data"), SerializeField, ReadOnly]
        private List<CardObject> currentSelectedCards = new();
        [TitleGroup("Runtime Data")]
        public bool alwaysAllowDeselect = false;
        [TitleGroup("Runtime Data"), SerializeField]
        private int minSlotCount;
        [TitleGroup("Runtime Data"), SerializeField]
        private int maxSlotCount;
        [TitleGroup("Runtime Data"), SerializeField]
        private int minSelectCount;
        [TitleGroup("Runtime Data"), SerializeField]
        private int maxSelectCount;
        [TitleGroup("Runtime Data"), SerializeField]
        private bool showTopBottomDeckText;
        [TitleGroup("Runtime Data"), ShowInInspector, HideInEditorMode]
        private bool isHidden;
#if UNITY_EDITOR
        [TitleGroup("Runtime Data"), ShowInInspector, HideInEditorMode, ReadOnly, LabelText("Current Filters")]
        private SerializedDictionary<SVEFormulaParser.CardFilterSetting, string> debug_SerializedFilter = new();
#endif

        [BoxGroup("Settings/Slot Spacing"), SerializeField]
        private float slotScale = 1f;
        [BoxGroup("Settings/Slot Spacing"), SerializeField]
        private Vector2 slotSpacing = new Vector2(7f, 14f);
        [BoxGroup("Settings/Slot Spacing"), SerializeField]
        private int maxRowLength = 10;
        [BoxGroup("Settings/Slot Spacing"), SerializeField]
        private float startHeight = 10f;
        [BoxGroup("Settings/Scrolling"), SerializeField]
        private float scrollAreaHeightPerRow = 15f;
        [BoxGroup("Settings/Scrolling"), SerializeField]
        private float scrollAreaMargin = 5f;
        [TitleGroup("Settings"), SerializeField]
        private float repositionTime = 0.5f;
        [field: TitleGroup("Settings"), SerializeField]
        public float AddRemoveCardDelay { get; private set; } = 0.02f;
        [TitleGroup("Settings"), SerializeField]
        private float slotTextHeightOffset = 1f; // used for Top/Bottom Deck text

        [TitleGroup("Object References"), SerializeField, AssetsOnly]
        private TargetableSlot slotPrefab;
        [SerializeField]
        private PlayerCardZoneController zoneController;
        [SerializeField]
        private GameObject targetSlot;
        [SerializeField]
        private PlayerInputSettings inputSettings;
        [SerializeField]
        private Transform slotContainer;
        [SerializeField]
        private Transform cardContainer;
        [BoxGroup("Scroll View"), SerializeField]
        private ScrollRect scrollRect;
        [BoxGroup("Scroll View"), SerializeField]
        private RectTransform scrollContent;
        [BoxGroup("Scroll View"), SerializeField]
        private CanvasGroup scrollViewTint;
        [BoxGroup("Scroll View"), SerializeField]
        private GameObject scrollViewRaycastBlocker;
        [BoxGroup("Scroll View"), SerializeField]
        private TextMeshProUGUI topDeckText;
        [BoxGroup("Scroll View"), SerializeField]
        private TextMeshProUGUI bottomDeckText;

        private Camera cam;
        private Dictionary<SVEFormulaParser.CardFilterSetting, string> currentFilter;
        private Vector3 contentPositionDiff;
        private Vector3 raycastHitPos;
        private int actionButtonCount;

        public bool IsActive => gameObject.activeInHierarchy;
        public List<CardObject> CurrentSelectedCards => currentSelectedCards;
        public int ValidTargetsCount => AllCards.Count(x => currentFilter.MatchesCard(x));
        public SelectionMode CurrentMode => currentMode;
        public float SlotScale => slotScale;

        public event Action OnUpdateSelection;
        public Action<CardSelectionArea> UpdateActionButtonOverride;

        #endregion

        // ------------------------------

        #region Enable/Disable

        public override void Initialize(RuntimeZone zone, PlayerCardZoneController controller)
        {
            base.Initialize(zone, controller);
            SetTopBottomDeckTextActive(false);
            contentPositionDiff = scrollContent.transform.position - slotContainer.transform.position;
        }

        public void Enable(SelectionMode mode, int minSlotCount = 1, int maxSlotCount = 5, bool slotBackgroundsActive = true)
        {
            SwitchMode(mode);
            this.minSlotCount = minSlotCount;
            this.maxSlotCount = maxSlotCount;
            gameObject.SetActive(true);
            zoneController.fieldZone.RemoveAllCardHighlights();
            zoneController.handZone.RemoveAllCardHighlights();
            slotContainer.localPosition = Vector3.zero;
            cardContainer.localPosition = Vector3.zero;
            scrollContent.anchoredPosition = Vector2.zero;
            scrollRect.onValueChanged.AddListener(ScrollSelectionArea);
            raycastHitPos = Vector3.zero;
            SetScrollViewTintActive(false);
            GameUIManager.SelectionAreaTips.SetActive(true);

            int i;
            for(i = 0; i < minSlotCount; i++)
            {
                if(i < cardSlots.Count)
                    cardSlots[i].target.gameObject.SetActive(true);
                else
                    CreateNewSlot();
            }
            for(; i < cardSlots.Count; i++)
            {
                cardSlots[i].target.gameObject.SetActive(false);
            }
            RepositionSlots(true);
            SetSlotBackgroundsActive(slotBackgroundsActive);
        }

        [Button]
        public void Disable()
        {
            RemoveCards(GetAllPrimaryCards());
            zoneController.handZone.SetTargetSlotActive(false);

            DeselectAllCards();
            SetFilter("");
            alwaysAllowDeselect = false;
            scrollRect.onValueChanged.RemoveListener(ScrollSelectionArea);
            OnDisableZone();
            OnUpdateSelection = null;
            UpdateActionButtonOverride = null;
            actionButtonCount = 0;
            SetTopBottomDeckTextActive(false);
            gameObject.SetActive(false);
            SetHidden(false);
        }

        protected virtual void OnDisableZone()
        {
            GameUIManager.SelectionAreaTips.SetActive(false);
            Player.InputController.allowedInputs = Player.isActivePlayer ? PlayerInputController.InputTypes.All : PlayerInputController.InputTypes.None;
            zoneController.handZone.SetAllCardsInteractable(Player.isActivePlayer);
            zoneController.exAreaZone.SetAllCardsInteractable(Player.isActivePlayer);
            zoneController.fieldZone.HighlightCardsCanAttack();
            GameUIManager.NetworkedCalls.CmdCloseOpponentTargeting(zoneController.Player.GetOpponentInfo().netId);
        }

        #endregion

        // ------------------------------

        #region Mode/Action Controls

        public void SwitchMode(SelectionMode newMode)
        {
            if(currentMode == SelectionMode.PlaceCardsFromHand)
                zoneController.handZone.SetTargetSlotActive(true);
            zoneController.handZone.SetAllCardsInteractable(false);
            zoneController.exAreaZone.SetAllCardsInteractable(false);

            currentMode = newMode;
            switch(currentMode)
            {
                case SelectionMode.PlaceCardsFromHand:
                    zoneController.handZone.SetTargetSlotActive(true);
                    zoneController.handZone.SetAllCardsInteractable(true);
                    goto case SelectionMode.MoveSelectionArea;
                case SelectionMode.MoveSelectionArea:
                case SelectionMode.SelectCardsFromDeckAndMove:
                    Interactable = true;
                    InteractionType = ZoneInteractionType.MoveCard;
                    endInteractionType = TargetableSlot.InteractionType.MoveCard;
                    Player.InputController.allowedInputs = PlayerInputController.InputTypes.MoveCards;
                    targetSlot.SetActive(true);
                    SetCardsInteractable(true);
                    break;
                case SelectionMode.SelectCardsFromDeck:
                case SelectionMode.SelectCardsFromCemetery:
                case SelectionMode.SelectCardsFromOppHand:
                case SelectionMode.SelectCardsFromBanishedZone:
                case SelectionMode.ViewCardsOppHand:
                case SelectionMode.SelectCardsFromEvolveDeck:
                case SelectionMode.ViewCardsOppDeck:
                case SelectionMode.ViewCardsCemetery:
                case SelectionMode.ViewCardsOppCemetery:
                case SelectionMode.ViewCardsEvolveDeck:
                case SelectionMode.ViewCardsOppEvolveDeck:
                case SelectionMode.ViewCardsBanished:
                case SelectionMode.ViewCardsOppBanished:
                case SelectionMode.SelectToken:
                    Interactable = false;
                    InteractionType = ZoneInteractionType.None;
                    endInteractionType = TargetableSlot.InteractionType.None;
                    Player.InputController.allowedInputs = PlayerInputController.InputTypes.None;
                    targetSlot.SetActive(false);
                    SetCardsInteractable(false);
                    break;
            }
            foreach(CardSlot slot in cardSlots.Values)
                slot.target.CurrentInteractionType = endInteractionType;

            void SetCardsInteractable(bool interactable)
            {
                foreach(CardObject card in GetAllPrimaryCards())
                {
                    card.Interactable = interactable;
                    card.SetHighlightMode(CardObject.HighlightMode.None);
                }
            }
        }

        public void SetFilter(string filter)
        {
            currentFilter = SVEFormulaParser.ParseCardFilterFormula(filter);
            if(currentMode == SelectionMode.PlaceCardsFromHand)
            {
                Player.ZoneController.handZone.SetAllCardsInteractable(filter);
                foreach(CardObject card in Player.ZoneController.handZone.AllCards)
                {
                    card.SetHighlightMode(currentFilter.MatchesCard(card, Player) ? CardObject.HighlightMode.None : CardObject.HighlightMode.InvalidTarget);
                }
            }
            OnUpdateFilter();
        }

        public void SetConfirmAction(string cardName, string actionText, string effectText, int minSelectionCount, int maxSelectionCount, Action<List<CardObject>> action,
            Action<List<CardObject>> cancelAction = null, bool showTargetingToOpponent = true, ButtonDisplayPosition displayPosition = ButtonDisplayPosition.Top)
        {
            GameUIManager.MultipleChoice.Close();
            minSelectCount = minSelectionCount;
            maxSelectCount = maxSelectionCount;

            MultipleChoiceEntryData entryData = new()
            {
                text = actionText,
                onSelect = () =>
                {
                    action?.Invoke(minSelectionCount == 0 && maxSelectionCount == 0
                        ? new List<CardObject>(GetAllPrimaryCards())
                        : new List<CardObject>(currentSelectedCards));
                    DeselectAllCards();
                    GameUIManager.MultipleChoice.Close();
                }
            };
            List<MultipleChoiceEntryData> entries = new() { entryData };
            if(minSelectCount == 0)
            {
                entries.Add(new MultipleChoiceEntryData()
                {
                    text = "Skip",
                    onSelect = () =>
                    {
                        if(cancelAction == null)
                            action?.Invoke(new List<CardObject>());
                        else
                            cancelAction.Invoke(null);
                        GameUIManager.MultipleChoice.Close();
                    }
                });
            }

            GameUIManager.MultipleChoice.Open(zoneController.Player, cardName, entries, effectText,
                showBackgroundTint: false, showTargetingToOpponent: showTargetingToOpponent, disablePlayerInputs: false,
                position: displayPosition);
            actionButtonCount = 1;
            UpdateActionButton();
        }

        public void AddAdditionalConfirmAction(string actionText, Action<List<CardObject>> action)
        {
            GameUIManager.MultipleChoice.AddSingleEntry(actionText, () =>
            {
                action?.Invoke(new List<CardObject>(currentSelectedCards));
                DeselectAllCards();
                GameUIManager.MultipleChoice.Close();
            });
            if(minSelectCount == 0) // move "Skip" button to end if it exists
                GameUIManager.MultipleChoice.MoveButtonToEnd(GameUIManager.MultipleChoice.ActiveButtonCount - 2);
            actionButtonCount++;
            UpdateActionButton();
        }

        public void DisableEmptySlots()
        {
            int disableCount = 0;
            for(int i = 0; i < cardSlots.Count; i++)
            {
                if(cardSlots[i].target.gameObject.activeInHierarchy && !cardSlots[i].card)
                {
                    cardSlots[i].target.gameObject.SetActive(false);
                    disableCount++;
                }
            }
            if(disableCount == 0)
                return;
            RepositionSlots(false);
        }

        public void SetTopBottomDeckTextActive(bool active)
        {
            if(!topDeckText || !bottomDeckText)
                return;
            showTopBottomDeckText = active;
            topDeckText.gameObject.SetActive(active);
            bottomDeckText.gameObject.SetActive(active);
            if(active)
                RepositionTopBottomDeckText();
        }

        #endregion

        // ------------------------------

        #region Add Cards

        public void AddCardsFromHand(List<CardObject> cardsToAdd, bool setInteractable)
        {
            List<CardObject> cardsToMove = new(cardsToAdd);
            MoveCardsToSelectionArea(cardsToMove);
            SetAllCardsInteractable(setInteractable);
        }

        public void AddAllCardsInHand(bool setInteractable)
        {
            List<CardObject> cardsToMove = new(zoneController.handZone.AllCards);
            MoveCardsToSelectionArea(cardsToMove);
            SetAllCardsInteractable(setInteractable);
        }

        public void AddCardFromTopDeck() => AddCardFromTopDeck(out _);
        public void AddCardFromTopDeck(out CardObject card)
        {
            int currentCount = FilledSlotCount();
            if(currentCount >= maxSlotCount)
            {
                card = null;
                return;
            }
            if(currentCount >= minSlotCount)
            {
                if(currentCount < cardSlots.Count)
                    cardSlots[currentCount].target.gameObject.SetActive(true);
                else
                    CreateNewSlot();
                RepositionSlots(false);
            }

            RuntimeCard runtimeCard = zoneController.deckZone.Runtime.cards[FilledSlotCount()];
            card = zoneController.CreateNewCardObjectTopDeck(runtimeCard);
            MoveCardToSelectionArea(card);
        }

        public void AddAllCardsInDeck()
        {
            Debug.Assert(minSlotCount >= zoneController.deckZone.Runtime.cards.Count);
            List<RuntimeCard> cardsInZone = new(zoneController.deckZone.Runtime.cards);
            MoveCardsToSelectionAreaWithInstantiate(cardsInZone, runtimeCard => zoneController.CreateNewCardObjectTopDeck(runtimeCard));
            SetScrollViewTintActive(true);
        }

        public void AddCemetery()
        {
            List<CardObject> cardsToMove = new(zoneController.cemeteryZone.AllCards);
            cardsToMove.Reverse();
            MoveCardsToSelectionArea(cardsToMove);
            SetScrollViewTintActive(true);
        }

        public void AddEvolveDeck(bool faceDown = true, bool faceUp = true)
        {
            Debug.Assert(faceDown || faceUp);

            List<RuntimeCard> cardsInZone = (faceDown && faceUp
                ? zoneController.evolveDeckZone.Runtime.cards
                : zoneController.evolveDeckZone.Runtime.cards.Where(x =>
                    x.namedStats.TryGetValue(SVEProperties.CardStats.FaceUp, out Stat faceUpStat) && faceUpStat.effectiveValue == (faceUp ? 1 : 0)))
                .OrderByDescending(x => x.namedStats[SVEProperties.CardStats.FaceUp].effectiveValue).ThenBy(x => x.cardId).ToList();
            Debug.Assert(minSlotCount >= cardsInZone.Count);

            MoveCardsToSelectionAreaWithInstantiate(cardsInZone, runtimeCard =>
            {
                CardObject cardObject = CardManager.Instance.RequestCard(runtimeCard);
                cardObject.transform.SetPositionAndRotation(zoneController.evolveDeckZone.GetTopStackPosition(), SVEProperties.CardFaceDownRotation);
                cardObject.CurrentZone = zoneController.evolveDeckZone;
                zoneController.evolveDeckZone.DecrementStackHeight();
                return cardObject;
            });
            SetScrollViewTintActive(true);
        }

        public void AddBanished()
        {
            List<CardObject> cardsToMove = new(zoneController.banishedZone.AllCards);
            cardsToMove.Reverse();
            MoveCardsToSelectionArea(cardsToMove);
            SetScrollViewTintActive(true);
        }

        #endregion

        #region Add Cards (Opponent)

        public void AddAllCardsInOpponentsHand()
        {
            List<CardObject> cardsToMove = new(Player.OppZoneController.handZone.AllCards);
            MoveCardsToSelectionArea(cardsToMove);
        }

        public void AddCardsFromOpponentHand(List<RuntimeCard> cardsToMove)
        {
            for(int i = 0; i < cardsToMove.Count; i++)
            {
                RuntimeCard runtimeCard = cardsToMove[i];
                CardObject cardObject = CardManager.Instance.GetCardByInstanceId(runtimeCard.instanceId);
                if(!cardObject)
                {
                    cardObject = CardManager.Instance.RequestCard(runtimeCard);
                    Player.OppZoneController.handZone.AddCard(cardObject);
                }
                MoveCardToSelectionArea(cardObject, i * AddRemoveCardDelay);
            }
            SetScrollViewTintActive(true);
        }

        public void AddFromOpponentDeck(List<RuntimeCard> cardsToMove)
        {
            MoveCardsToSelectionAreaWithInstantiate(cardsToMove, runtimeCard => Player.OppZoneController.CreateNewCardObjectTopDeck(runtimeCard));
            SetScrollViewTintActive(true);
        }

        public void AddOpponentCemetery()
        {
            List<CardObject> cardsToMove = new(Player.OppZoneController.cemeteryZone.AllCards);
            cardsToMove.Reverse();
            MoveCardsToSelectionArea(cardsToMove);
            SetScrollViewTintActive(true);
        }

        public void AddOpponentEvolveDeck()
        {
            List<CardObject> cardsToMove = new(Player.OppZoneController.evolveDeckZone.AllCards);
            cardsToMove.Reverse();
            MoveCardsToSelectionArea(cardsToMove);
            SetScrollViewTintActive(true);
        }

        public void AddOpponentBanished()
        {
            List<CardObject> cardsToMove = new(Player.OppZoneController.banishedZone.AllCards);
            cardsToMove.Reverse();
            MoveCardsToSelectionArea(cardsToMove);
            SetScrollViewTintActive(true);
        }

        #endregion

        // ------------------------------

        #region Remove Cards

        public void RemoveCards(List<CardObject> cardsToMove)
        {
            foreach(CardObject card in cardsToMove)
                card.SetHighlightMode(CardObject.HighlightMode.None);
            switch(currentMode)
            {
                // Local player zones modes
                case SelectionMode.PlaceCardsFromHand:
                    for(int i = 0; i < cardsToMove.Count; i++)
                        zoneController.AddCardToHand(cardsToMove[i], delay: i * AddRemoveCardDelay);
                    break;
                case SelectionMode.SelectCardsFromDeck:
                case SelectionMode.SelectCardsFromDeckAndMove:
                    for(int i = cardsToMove.Count - 1; i >= 0; i--)
                        zoneController.SendCardToTopDeck(cardsToMove[i], delay: (cardsToMove.Count - i) * AddRemoveCardDelay);
                    break;
                case SelectionMode.SelectCardsFromCemetery:
                case SelectionMode.ViewCardsCemetery:
                    for(int i = cardsToMove.Count - 1; i >= 0; i--)
                        zoneController.SendCardToCemetery(cardsToMove[i], delay: (cardsToMove.Count - i) * AddRemoveCardDelay);
                    break;
                case SelectionMode.SelectCardsFromEvolveDeck:
                case SelectionMode.ViewCardsEvolveDeck:
                    for(int i = cardsToMove.Count - 1; i >= 0; i--)
                        zoneController.SendCardToEvolveDeck(cardsToMove[i], delay: (cardsToMove.Count - i) * AddRemoveCardDelay);
                    break;
                case SelectionMode.SelectCardsFromBanishedZone:
                case SelectionMode.ViewCardsBanished:
                    for(int i = cardsToMove.Count - 1; i >= 0; i--)
                        zoneController.SendCardToBanishedZone(cardsToMove[i], delay: (cardsToMove.Count - i) * AddRemoveCardDelay);
                    break;

                // Opponent zone modes
                case SelectionMode.ViewCardsOppDeck:
                    for(int i = cardsToMove.Count - 1; i >= 0; i--)
                        Player.OppZoneController.SendCardToTopDeck(cardsToMove[i], delay: (cardsToMove.Count - i) * AddRemoveCardDelay);
                    break;
                case SelectionMode.SelectCardsFromOppHand:
                    for(int i = 0; i < cardsToMove.Count; i++)
                        Player.OppZoneController.AddCardToHand(cardsToMove[i], delay: i * AddRemoveCardDelay);
                    break;
                case SelectionMode.ViewCardsOppHand:
                    for(int i = 0; i < cardsToMove.Count; i++)
                        Player.OppZoneController.AddCardToHand(cardsToMove[i], delay: i * AddRemoveCardDelay);
                    break;
                case SelectionMode.ViewCardsOppCemetery:
                    for(int i = cardsToMove.Count - 1; i >= 0; i--)
                        Player.OppZoneController.SendCardToCemetery(cardsToMove[i], delay: (cardsToMove.Count - i) * AddRemoveCardDelay);
                    break;
                case SelectionMode.ViewCardsOppEvolveDeck:
                    for(int i = cardsToMove.Count - 1; i >= 0; i--)
                        Player.OppZoneController.SendCardToEvolveDeck(cardsToMove[i], delay: (cardsToMove.Count - i) * AddRemoveCardDelay);
                    break;
                case SelectionMode.ViewCardsOppBanished:
                    for(int i = cardsToMove.Count - 1; i >= 0; i--)
                        Player.OppZoneController.SendCardToBanishedZone(cardsToMove[i], delay: (cardsToMove.Count - i) * AddRemoveCardDelay);
                    break;

                // Other
                case SelectionMode.SelectToken:
                    for(int i = 0; i < cardsToMove.Count; i++)
                        CardManager.Instance.ReleaseCard(cardsToMove[i]);
                    break;
            }
        }

        #endregion

        // ------------------------------

        #region Unity Functions

        private void Awake()
        {
            cam = Camera.main;
        }

        private void Update()
        {
            if(Input.GetKeyDown(KeyCode.Space))
                SetHidden(true);
            else if(Input.GetKeyUp(KeyCode.Space))
                SetHidden(false);

            if(!IsModeSelectCards(currentMode))
                return;

            if(Input.GetKeyDown(KeyCode.Mouse0))
            {
                raycastHitPos = Physics.Raycast(cam.ScreenToWorldPoint(Input.mousePosition), Vector3.down, out RaycastHit hit,
                    inputSettings.RaycastDistance, inputSettings.CardRaycastLayers | inputSettings.UIRaycastLayer)
                    ? hit.point
                    : Vector3.zero;
            }
            else if(Input.GetKeyUp(KeyCode.Mouse0) && Physics.Raycast(cam.ScreenToWorldPoint(Input.mousePosition), Vector3.down, out RaycastHit hit,
                    inputSettings.RaycastDistance, inputSettings.CardRaycastLayers | inputSettings.UIRaycastLayer) && Vector3.Distance(raycastHitPos, hit.point) < 5f)
            {
                if(hit.transform.TryGetComponent(out CardObject card) && cards.Contains(card) && IsValidTarget(card))
                    ToggleCardSelection(card);
            }
        }

        #endregion

        // ------------------------------

        #region Zone Overrides

        public override void AddCard(CardObject card)
        {
            base.AddCard(card);
            card.transform.parent = cardContainer;
            if(currentMode == SelectionMode.PlaceCardsFromHand)
            {
                currentSelectedCards.Add(card);
                UpdateActionButton();
            }
        }

        public override void RemoveCard(CardObject card)
        {
            base.RemoveCard(card);
            if(currentMode == SelectionMode.PlaceCardsFromHand)
            {
                currentSelectedCards.Remove(card);
                UpdateActionButton();
            }
        }

        public override void MoveCardToSlot(CardObject card, int slot, TargetableSlot.InteractionType newInteractionType)
        {
            CardObject oldCard = cardSlots[slot].card;
            if(oldCard)
            {
                currentSelectedCards.Remove(oldCard);
                switch(currentMode)
                {
                    case SelectionMode.PlaceCardsFromHand:
                        Player.ZoneController.AddCardToHand(oldCard, onComplete: () =>
                        {
                            // i hate this but it works and we need the one frame delay so whatever i'm done
                            StartCoroutine(TryReEnableCard());
                            IEnumerator TryReEnableCard()
                            {
                                yield return null;
                                if(gameObject.activeInHierarchy && currentFilter.MatchesCard(oldCard)) // if selection area is still open
                                    oldCard.Interactable = true;
                            }
                        });
                        break;
                    case SelectionMode.SelectCardsFromDeck:
                        Player.ZoneController.SendCardToTopDeck(oldCard);
                        break;
                }
            }
            base.MoveCardToSlot(card, slot, newInteractionType);
        }

        #endregion

        // ------------------------------

        #region Internal Controls - Move Cards

        protected void MoveCardsToSelectionArea(List<CardObject> cardsToMove, bool inverseDelay = false)
        {
            for(int i = 0; i < cardsToMove.Count; i++)
                MoveCardToSelectionArea(cardsToMove[i], (inverseDelay ? cardsToMove.Count - 1 - i : i) * AddRemoveCardDelay);
        }

        protected void MoveCardsToSelectionAreaWithInstantiate(List<RuntimeCard> cardsToMove, Func<RuntimeCard, CardObject> instantiateAction, bool inverseDelay = false)
        {
            for(int i = 0; i < cardsToMove.Count; i++)
            {
                CardObject cardObject = CardManager.Instance.GetCardByInstanceId(cardsToMove[i].instanceId);
                if(!cardObject)
                {
                    cardObject = instantiateAction(cardsToMove[i]);
                    if(!cardObject)
                        continue;
                }
                MoveCardToSelectionArea(cardObject, (inverseDelay ? cardsToMove.Count - 1 - i : i) * AddRemoveCardDelay);
            }
        }

        protected virtual void MoveCardToSelectionArea(CardObject card, float delay = 0f)
        {
            zoneController.MoveCardToSelectionArea(card, delay: delay, rearrangeHand: false);
            UpdateCardHighlights(card);
        }

        #endregion

        // ------------------------------

        #region Internal Controls - Game Object Controls

        public void SetScrollViewTintActive(bool active)
        {
            scrollViewTint.alpha = active ? 1f : 0f;
            if(scrollViewRaycastBlocker)
                scrollViewRaycastBlocker.SetActive(active);
        }

        private void CreateNewSlot()
        {
            TargetableSlot target = Instantiate(slotPrefab, slotContainer);
            target.transform.localScale = Vector3.one * slotScale;
            CardSlot newSlot = new()
            {
                transform = target.transform,
                target = target
            };
            int index = cardSlots.Keys.Max() + 1;
            cardSlots.Add(index, newSlot);
        }

        private void RepositionSlots(bool instant)
        {
            List<CardSlot> activeSlots = cardSlots.Where(x => x.Value.target.isActiveAndEnabled).Select(x => x.Value).ToList();
            int slotCount = activeSlots.Count;
            int rowSize = Mathf.Min(slotCount, maxRowLength);
            float leftPosition = rowSize % 2 == 1
                ? -slotSpacing.x * Math.Min(rowSize / 2, maxRowLength / 2)
                : -slotSpacing.x * (Math.Min(rowSize / 2, maxRowLength / 2) - 0.5f);
            if(topDeckText)
                topDeckText.gameObject.SetActive(false);
            if(bottomDeckText)
                bottomDeckText.gameObject.SetActive(false);

            for(int i = 0; i < slotCount; i++)
            {
                TargetableSlot slot = activeSlots[i].target;
                CardObject card = activeSlots[i].card;
                bool isLastSlot = i == slotCount - 1;
                Vector3 targetPosition = new Vector3(leftPosition + (slotSpacing.x * (i % maxRowLength)), 0f, startHeight + (-slotSpacing.y * (int)(i / maxRowLength)));
                if(instant)
                {
                    if(card)
                    {
                        Vector3 positionDiff = targetPosition - slot.transform.localPosition;
                        card.transform.localPosition += positionDiff;
                    }
                    slot.transform.localPosition = targetPosition;
                    if(showTopBottomDeckText)
                        RepositionTopBottomDeckText();
                }
                else
                {
                    Transform cardParent = card ? card.transform.parent : null;
                    if(card)
                        card.transform.parent = slot.transform;
                    slot.transform.DOLocalMove(targetPosition, repositionTime).onComplete = () =>
                    {
                        if(card && cardParent && card.transform.parent == slot.transform)
                            card.transform.parent = cardParent;
                        if(isLastSlot && showTopBottomDeckText)
                            RepositionTopBottomDeckText();
                    };
                }
            }

            scrollContent.sizeDelta = new Vector2(scrollContent.sizeDelta.x,
                (scrollAreaHeightPerRow * Mathf.Ceil((float)slotCount / maxRowLength)) + (scrollAreaMargin * 2f));
        }

        private void SetSlotBackgroundsActive(bool active)
        {
            foreach(CardSlot slot in cardSlots.Values)
            {
                if(slot.target.isActiveAndEnabled)
                    slot.target.SetBackgroundActive(active);
            }
        }

        private void ScrollSelectionArea(Vector2 value)
        {
            slotContainer.position = scrollContent.position - contentPositionDiff;
            cardContainer.position = scrollContent.position - contentPositionDiff;
        }

        private void UpdateAllCardHighlights()
        {
            foreach(CardObject card in cards)
                UpdateCardHighlights(card);
        }

        private void UpdateCardHighlights(CardObject card)
        {
            if(!currentSelectedCards.Contains(card))
                card.SetHighlightMode(IsValidTarget(card) ? CardObject.HighlightMode.None : CardObject.HighlightMode.InvalidTarget);
        }

        #endregion

        // ------------------------------

        #region Internal Controls - Card Selection & UI Controls

        private void ToggleCardSelection(CardObject card)
        {
            if(!currentSelectedCards.Contains(card))
            {
                if(currentSelectedCards.Count < maxSelectCount)
                {
                    currentSelectedCards.Add(card);
                    card.SetHighlightMode(CardObject.HighlightMode.Selected);
                    OnUpdateSelectedCards();
                }
            }
            else
            {
                currentSelectedCards.Remove(card);
                card.SetHighlightMode(CardObject.HighlightMode.None);
                OnUpdateSelectedCards();
            }
            UpdateActionButton();
        }

        private void UpdateActionButton()
        {
            if(UpdateActionButtonOverride != null)
            {
                UpdateActionButtonOverride.Invoke(this);
                return;
            }

            // If minSelectCount is 0, the "Close" button is an option, so the action button should be disabled if none are selected
            bool active = currentSelectedCards.Count >= Mathf.Max(minSelectCount, 1) || maxSelectCount == 0;
            for(int i = 0; i < actionButtonCount; i++)
                GameUIManager.MultipleChoice.SetButtonActive(i, active);
        }

        private void DeselectAllCards()
        {
            foreach(CardObject card in currentSelectedCards)
                card.SetHighlightMode(CardObject.HighlightMode.None);
            currentSelectedCards.Clear();
            OnUpdateSelectedCards();
        }

        private void OnUpdateSelectedCards()
        {
            bool filterUpdated = false;
            if(currentFilter?.HasNameExclusiveOr() ?? false)
            {
                currentFilter[SVEFormulaParser.CardFilterSetting.NameXor] = string.Join("\n",
                    currentSelectedCards.Select(x => LibraryCardCache.GetName(x.RuntimeCard.cardId)).Distinct());
                filterUpdated = true;
            }
            if(currentFilter?.HasCostExclusiveOr() ?? false)
            {
                currentFilter[SVEFormulaParser.CardFilterSetting.PlayPointCostXor] = string.Join("\n",
                    currentSelectedCards.Select(x => x.RuntimeCard.namedStats.TryGetValue(SVEProperties.CardStats.Cost, out Stat stat) ? stat.effectiveValue : -1).Distinct());
                filterUpdated = true;
            }
            if(currentFilter?.HasCostSumTotal() ?? false)
            {
                currentFilter[SVEFormulaParser.CardFilterSetting.PlayPointCostSumCurrent] = currentSelectedCards.Sum(x
                    => x.RuntimeCard.namedStats.TryGetValue(SVEProperties.CardStats.Cost, out Stat stat) ? stat.effectiveValue : 0).ToString();
                filterUpdated = true;
            }
            if(currentFilter?.HasClassExclusiveOr() ?? false)
            {
                currentFilter[SVEFormulaParser.CardFilterSetting.ClassXor] = string.Join("\n",
                    currentSelectedCards.Select(x => x.LibraryCard.TryGetStringProperty(SVEProperties.CardStats.Class)).Distinct());
                filterUpdated = true;
            }
            if(filterUpdated)
                OnUpdateFilter();
            OnUpdateSelection?.Invoke();
        }

        private void RepositionTopBottomDeckText()
        {
            List<CardSlot> activeSlots = cardSlots.Where(x => x.Value.target.isActiveAndEnabled).Select(x => x.Value).ToList();
            if(activeSlots.Count == 0)
                return;
            Transform firstSlot = activeSlots[0].transform;
            Transform lastSlot = activeSlots[^1].transform;

            topDeckText.gameObject.SetActive(true);
            Vector3 topDeckPosition = topDeckText.rectTransform.parent.InverseTransformPoint(firstSlot.position);
            topDeckText.transform.localPosition = topDeckPosition;
            topDeckText.rectTransform.anchoredPosition = new Vector2(topDeckText.rectTransform.anchoredPosition.x, topDeckText.rectTransform.anchoredPosition.y + slotTextHeightOffset);

            bottomDeckText.gameObject.SetActive(true);
            Vector3 bottomDeckPosition = bottomDeckText.rectTransform.parent.InverseTransformPoint(lastSlot.position);
            bottomDeckText.transform.localPosition = bottomDeckPosition;
            bottomDeckText.rectTransform.anchoredPosition = new Vector2(bottomDeckText.rectTransform.anchoredPosition.x, bottomDeckText.rectTransform.anchoredPosition.y - slotTextHeightOffset);
        }

        private void SetHidden(bool hidden)
        {
            if(isHidden == hidden)
                return;
            isHidden = hidden;
            transform.position += Vector3.up * (isHidden ? -10f : 10f);
        }

        #endregion

        // ------------------------------

        #region Other/Get Info

        private bool IsValidTarget(CardObject card)
        {
            // XOR filter - bypass filter (it fails normal filter match because it checks against itself inside the filter)
            if((alwaysAllowDeselect || (currentFilter?.HasDynamicFilter() ?? false)) && currentSelectedCards.Contains(card))
                return true;
            // regular
            return currentFilter.MatchesCard(card);
        }

        private void OnUpdateFilter()
        {
            UpdateAllCardHighlights();
#if UNITY_EDITOR
            debug_SerializedFilter.Clear();
            foreach(var kvPair in currentFilter)
                debug_SerializedFilter.Add(kvPair.Key, kvPair.Value?.Replace("\n", " / "));
#endif
        }

        #endregion
    }
}
