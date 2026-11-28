using System.Collections.Generic;
using System.Linq;
using CCGKit;
using UnityEngine;
using Sirenix.OdinInspector;

namespace SVESimulator
{
    public class PlayerHandZone : CardZone
    {
        #region Variables

        [TitleGroup("Runtime Data"), SerializeField, ReadOnly]
        private List<CardObject> cardsWithActFromHand = new();

        [TitleGroup("Settings"), SerializeField]
        private float spacing;
        [TitleGroup("Settings"), SerializeField]
        private float horizontalPositionRange = 30f;
        [TitleGroup("Settings"), SerializeField]
        private float verticalPositionRange = 0.8f;
        [TitleGroup("Settings"), SerializeField]
        private AnimationCurve verticalPositionCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
        [TitleGroup("Settings"), SerializeField]
        private float heightOffset = 0.1f;
        [TitleGroup("Settings"), SerializeField]
        private float maxRotation = 15f;
        [TitleGroup("Settings"), SerializeField]
        private AnimationCurve rotationCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

        [TitleGroup("Object References"), SerializeField]
        private GameObject targetingSlot;
        [TitleGroup("Object References"), SerializeField]
        private Transform centerPosition;

        #endregion

        // ------------------------------

        #region Init & Add/Remove Cards

        public override void Initialize(RuntimeZone zone, PlayerCardZoneController controller)
        {
            base.Initialize(zone, controller);
            SetTargetSlotActive(false);
        }

        public override void AddCard(CardObject card)
        {
            if(card.LibraryCard.abilities.Any(x => x is ActivatedAbility ability && ability.zoneId == SVEProperties.ZoneIds.Hand && x.effect is SveEffect))
                cardsWithActFromHand.Add(card);
            base.AddCard(card);
        }

        public override void RemoveCard(CardObject card)
        {
            if(cardsWithActFromHand.Contains(card))
                cardsWithActFromHand.Remove(card);
            base.RemoveCard(card);
        }

        #endregion

        // ------------------------------

        public void GetCardTransform(CardObject card, out Vector3 position, out Quaternion rotation, int cardCountOffset = 0)
        {
            if(!cards.Contains(card))
            {
                position = transform.position;
                rotation = visible ? SVEProperties.CardFaceUpRotation : SVEProperties.CardFaceDownRotation;
                return;
            }
            GetCardTransform(cards.IndexOf(card), out position, out rotation, cardCountOffset);
        }

        public void GetCardTransform(int index, out Vector3 position, out Quaternion rotation, int cardCountOffset = 0)
        {
            int cardCount = cards.Count + cardCountOffset;
            int offsetFromCenter = index - (cardCount / 2);
            bool even = cardCount % 2 == 0;
            if(even && offsetFromCenter >= 0)
                offsetFromCenter++;

            float horizontalPos = (offsetFromCenter + (even ? 0.5f * -Mathf.Sign(offsetFromCenter) : 0f)) * spacing;
            float normalizedHorizontalOffset = Mathf.Clamp01(Mathf.InverseLerp(0f, horizontalPositionRange, Mathf.Abs(horizontalPos))) * Mathf.Sign(offsetFromCenter);
            position = centerPosition.position + (centerPosition.right * horizontalPos) +
                (-centerPosition.forward * (verticalPositionCurve.Evaluate(Mathf.Abs(normalizedHorizontalOffset)) * verticalPositionRange)) +
                (Vector3.up * (heightOffset * normalizedHorizontalOffset));
            rotation = Quaternion.Euler(0f, rotationCurve.Evaluate(Mathf.Abs(normalizedHorizontalOffset)) * Mathf.Sign(normalizedHorizontalOffset) * maxRotation, 0f);
            rotation *= visible ? SVEProperties.CardFaceUpRotation : SVEProperties.CardFaceDownRotation;

            if(IsLocalPlayerZone)
                Debug.Log($"[HAND] {index} of {cardCount} => offset {offsetFromCenter}, pos {horizontalPos} => {position}");
        }

        public void GetLastCardTransform(out Vector3 position, out Quaternion rotation, int cardCountOffset = 0)
        {
            GetCardTransform(cards.Count - 1 + cardCountOffset, out position, out rotation, cardCountOffset);
        }

        public bool HasActFromHand()
        {
            return cardsWithActFromHand.Count > 0;
        }

        public bool TryGetActFromHandAbilityData(out Dictionary<CardObject, List<ActivatedAbility>> abilityList)
        {
            abilityList = new();
            foreach(CardObject card in cardsWithActFromHand)
            {
                List<ActivatedAbility> abilities = card.LibraryCard.abilities.Where(x => x is ActivatedAbility ability && ability.zoneId == SVEProperties.ZoneIds.Hand && x.effect is SveEffect)
                    .Select(x => x as ActivatedAbility).ToList();
                if(abilities is not { Count: > 0 })
                {
                    Debug.LogError($"Card with instance ID {card.RuntimeCard.instanceId} in player's hand was marked as having ActFromHand, but a corresponding ability could not be found.");
                    continue;
                }
                abilityList.Add(card, abilities);
            }
            return abilityList.Count > 0;
        }

        // ------------------------------

        public void SetValidQuicksInteractable()
        {
            foreach(CardObject card in cards)
                card.Interactable = card.HasQuickKeyword() && Player.LocalEvents.CanPayPlayPointsCost(card.RuntimeCard.PlayPointCost(Player));
        }

        public void HighlightValidQuicks()
        {
            foreach(CardObject card in cards)
                card.SetHighlightMode(card.HasQuickKeyword() && Player.LocalEvents.CanPayPlayPointsCost(card.RuntimeCard.PlayPointCost(Player))
                    ? CardObject.HighlightMode.None : CardObject.HighlightMode.InvalidTarget);
        }

        public void SetTargetSlotActive(bool active)
        {
            if(targetingSlot)
                targetingSlot.SetActive(active);
        }
    }
}
