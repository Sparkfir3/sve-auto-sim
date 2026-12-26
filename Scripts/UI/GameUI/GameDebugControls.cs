using UnityEngine;
using Sirenix.OdinInspector;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CCGKit;
using UnityEngine.UI;

namespace SVESimulator
{
    public class GameDebugControls : MonoBehaviour
    {
        [SerializeField]
        private PlayerController _player;
        [SerializeField]
        private List<GameObject> buttons;
        [SerializeField]
        private List<GameObject> editorOnlyButtons;
        [SerializeField]
        private Button toggleButton;
        [SerializeField]
        private RectTransform toggleGraphic;
        [SerializeField]
        private bool isExpanded = true;

        private PlayerController Player
        {
            get
            {
                if(!_player)
                    _player = FindObjectsByType<PlayerController>(FindObjectsSortMode.None).First(x => x.isLocalPlayer);
                return _player;
            }
        }

        // ------------------------------

        public void Toggle()
        {
            isExpanded = !isExpanded;
            foreach(GameObject button in buttons)
                button.SetActive(isExpanded);
            foreach(GameObject button in editorOnlyButtons)
                button.SetActive(Application.isEditor && isExpanded);

            Vector3 graphicRotation = toggleGraphic.localEulerAngles;
            graphicRotation.z = isExpanded ? -90f : 90f;
            toggleGraphic.localEulerAngles = graphicRotation;
        }

        // ------------------------------

        [TitleGroup("Buttons"), Button]
        public void DrawCard()
        {
            Player.LocalEvents.DrawCard(isStandardDraw: true);
        }

        [Button]
        public void Mulligan()
        {
            Player.LocalEvents.Mulligan(true, endTurn: false);
        }

        [Button]
        public void Search()
        {
            SearchDeckEffect searchEffect = new()
            {
                amount = "m(0,10)",
                filter = null,
                searchDeckAction = SearchDeckEffect.SearchDeckAction.Hand,
                text = "[Debug Mode] Search for a card"
            };
            SVEEffectPool.Instance.ResolveEffectImmediate(searchEffect, Player.ZoneController.deckZone.Runtime.cards[0], // dummy card to perform the effect
                onComplete: () => SVEEffectPool.Instance.CmdExecuteConfirmationTiming());
        }

        [Button("Search to EX Area")]
        public void SearchToExArea()
        {
            SearchDeckEffect searchEffect = new()
            {
                amount = "m(0,5)",
                filter = null,
                searchDeckAction = SearchDeckEffect.SearchDeckAction.ExArea,
                text = "[Debug Mode] Search for a card"
            };
            SVEEffectPool.Instance.ResolveEffectImmediate(searchEffect, Player.ZoneController.deckZone.Runtime.cards[0], // dummy card to perform the effect
                onComplete: () => SVEEffectPool.Instance.CmdExecuteConfirmationTiming());
        }

        [Button]
        public void Salvage()
        {
            if(Player.ZoneController.cemeteryZone.Runtime.cards.Count == 0)
                return;
            SalvageCardEffect salvageEffect = new()
            {
                amount = "m(0,10)",
                filter = null,
                text = "[Debug Mode] Salvage"
            };
            SVEEffectPool.Instance.ResolveEffectImmediate(salvageEffect, Player.ZoneController.cemeteryZone.Runtime.cards[0], // dummy card to perform the effect
                onComplete: () => SVEEffectPool.Instance.CmdExecuteConfirmationTiming());
        }

        [Button]
        public void IncrementPlayPoints()
        {
            Player.LocalEvents.IncrementMaxPlayPoints(updateCurrentPoints: true);
        }

        [Button]
        public void Mill()
        {
            Player.LocalEvents.MillDeck(true, 1);
        }

        [Button]
        public void Destroy()
        {
            DestroyCardEffect destroyEffect = new()
            {
                target = SVEProperties.SVEEffectTarget.TargetCard,
                filter = "m(0,10)",
                text = "[Debug Mode] Destroy"
            };
            SVEEffectPool.Instance.ResolveEffectImmediate(destroyEffect, Player.ZoneController.deckZone.Runtime.cards[0], // dummy card to perform the effect
                onComplete: () => SVEEffectPool.Instance.CmdExecuteConfirmationTiming());
        }

        [Button]
        public void Banish()
        {
            BanishCardEffect banishEffect = new()
            {
                target = SVEProperties.SVEEffectTarget.TargetCard,
                filter = "m(0,10)",
                text = "[Debug Mode] Banish"
            };
            SVEEffectPool.Instance.ResolveEffectImmediate(banishEffect, Player.ZoneController.deckZone.Runtime.cards[0], // dummy card to perform the effect
                onComplete: () => SVEEffectPool.Instance.CmdExecuteConfirmationTiming());
        }

        [Button]
        public void Discard()
        {
            DiscardEffect discardEffect = new()
            {
                amount = "m(0,H)",
                filter = "",
                text = "[Debug Mode] Discard"
            };
            SVEEffectPool.Instance.ResolveEffectImmediate(discardEffect, Player.ZoneController.leaderZone.Runtime.cards[0], // dummy card to perform the effect
                onComplete: () => SVEEffectPool.Instance.CmdExecuteConfirmationTiming());
        }

        [Button]
        public void CemeteryToField()
        {
            CemeteryToFieldEffect cemeteryToFieldEffect = new()
            {
                amount = "m(0,1)",
                filter = "",
                text = "[Debug Mode] Cemetery to Field"
            };
            SVEEffectPool.Instance.ResolveEffectImmediate(cemeteryToFieldEffect, Player.ZoneController.leaderZone.Runtime.cards[0], // dummy card to perform the effect
                onComplete: () => SVEEffectPool.Instance.CmdExecuteConfirmationTiming());
        }

        [Button]
        public void CemeteryToExArea()
        {
            CemeteryToExAreaEffect cemeteryToExAreaEffect = new()
            {
                amount = "m(0,1)",
                filter = "",
                text = "[Debug Mode] Cemetery to Field"
            };
            SVEEffectPool.Instance.ResolveEffectImmediate(cemeteryToExAreaEffect, Player.ZoneController.leaderZone.Runtime.cards[0], // dummy card to perform the effect
                onComplete: () => SVEEffectPool.Instance.CmdExecuteConfirmationTiming());
        }

        [Button]
        public void CreateToken(string tokenName, SVEProperties.TokenCreationOption mode = SVEProperties.TokenCreationOption.Field)
        {
            SummonTokenEffect summonEffect = new()
            {
                tokenName = tokenName,
                createTokenOption = mode,
                amount = "1",
                text = "[Debug Mode] Summon Token"
            };
            SVEEffectPool.Instance.ResolveEffectImmediate(summonEffect, Player.ZoneController.deckZone.Runtime.cards[0], // dummy card to perform the effect
                onComplete: () => SVEEffectPool.Instance.CmdExecuteConfirmationTiming());
        }

        [Button]
        public void GiveCounter(SVEProperties.Counters counter = SVEProperties.Counters.Stack, int amount = 1)
        {
            GiveCounterEffect giveCounterEffect = new()
            {
                target = SVEProperties.SVEEffectTarget.TargetPlayerCardFieldOrEx,
                keywordType = (int)counter,
                amount = amount.ToString(),
                text = $"[Debug Mode] Give {amount} {counter} Counter(s)"
            };
            SVEEffectPool.Instance.ResolveEffectImmediate(giveCounterEffect, Player.ZoneController.deckZone.Runtime.cards[0], // dummy card to perform the effect
                onComplete: () => SVEEffectPool.Instance.CmdExecuteConfirmationTiming());
        }

        [Button]
        public void TokenToExArea()
        {
            StartCoroutine(Coroutine());
            IEnumerator Coroutine()
            {
                List<Card> tokens = LibraryCardCache.GetAllTokens();
                Player.ZoneController.selectionArea.Enable(CardSelectionArea.SelectionMode.SelectToken, tokens.Count, tokens.Count, false);
                Player.ZoneController.selectionArea.SetScrollViewTintActive(true);
                Player.ZoneController.selectionArea.SetConfirmAction(null, "Select Token", "Select Token", 0, 1, selectedCards =>
                {
                    if(selectedCards.Count > 0)
                        CreateToken(selectedCards[0].LibraryCard.name, SVEProperties.TokenCreationOption.ExArea);
                    Player.ZoneController.selectionArea.Disable();
                }, showTargetingToOpponent: false);

                yield return null;
                for(int i = 0; i < tokens.Count; i++)
                {
                    CardObject cardObject = CardManager.Instance.RequestCard(tokens[i]);
                    Player.ZoneController.AddAndPlaceToken(cardObject, Player.ZoneController.selectionArea, i);
                    cardObject.transform.localScale = Vector3.one * Player.ZoneController.selectionArea.SlotScale;
                    Player.ZoneController.MoveCardToSelectionArea(cardObject, i, rearrangeHand: false);
                    yield return null;
                }
            }
        }

        [Button]
        public void RearrangeDeck()
        {
            CheckTopDeckEffect summonEffect = new()
            {
                amount = "16", // cap at 16 because any more than that enables scrolling which doesn't work with rearrange modes
                checkAction1 = CheckTopDeckEffect.CheckCardAction.TopDeckAnyOrder,
                checkAction2 = CheckTopDeckEffect.CheckCardAction.None,
                checkAction3 = CheckTopDeckEffect.CheckCardAction.None,
                text = $"[Debug Mode] Rearrange Deck"
            };
            SVEEffectPool.Instance.ResolveEffectImmediate(summonEffect, Player.ZoneController.deckZone.Runtime.cards[0], // dummy card to perform the effect
                onComplete: () => SVEEffectPool.Instance.CmdExecuteConfirmationTiming());
        }
    }
}
