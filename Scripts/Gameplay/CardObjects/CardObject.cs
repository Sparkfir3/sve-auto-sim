using System;
using System.Collections.Generic;
using CCGKit;
using UnityEngine;
using Sirenix.OdinInspector;
using Sparkfire.Utility;

namespace SVESimulator
{
    public class CardObject : MonoBehaviour
    {
        #region Variables

        private static readonly int MainTex = Shader.PropertyToID("_MainTex");
        private static readonly Color InvalidTargetColor = new(0.2f, 0.2f, 0.2f);
        public enum HighlightMode { None, Hover, ValidTarget, Selected, InvalidTarget }

        // ---

        [field: TitleGroup("Runtime Data"), SerializeField, ReadOnly]
        public CardZone CurrentZone { get; set; }
        [field: SerializeField, ReadOnly]
        public List<CardZone> PreviousZones { get; set; } = new();
        [field: SerializeField, ReadOnly]
        public bool IsVisible { get; set; }
        [field: HorizontalGroup("Attack"), SerializeField, ReadOnly, LabelWidth(180)]
        public bool CanAttack { get; set; }
        [field: HorizontalGroup("Attack"), SerializeField, ReadOnly, LabelWidth(180)]
        public bool CanAttackLeader { get; set; }
        [field: SerializeField, ReadOnly]
        public bool IsValidDefender { get; set; }
        [field: SerializeField, ReadOnly]
        public bool IsOnFieldByAbility { get; set; }
        [SerializeField, ReadOnly]
        private HighlightMode currentHighlightMode = HighlightMode.None;
        [field: ShowInInspector, ReadOnly]
        public string CurrentTextureCardID { get; set; }

        [SerializeField, HorizontalGroup("Interactable"), LabelWidth(180)]
        private bool _interactable = true;
        [SerializeField, HorizontalGroup("Interactable"), LabelWidth(180)]
        private bool _isAnimating = true;

        [SerializeField, HorizontalGroup("Engaged"), LabelWidth(180), ReadOnly]
        private bool canTrackEngageStatus;
        [SerializeField, HorizontalGroup("Engaged"), LabelWidth(180), ReadOnly]
        private bool isTrackingEngagedStatus;

        [field: SerializeField, ReadOnly]
        public int NumberOfTurnsOnBoard { get; set; }

        // ---

        [TitleGroup("Runtime Data"), ShowInInspector]
        private bool hasRuntimeCard => _runtimeCard != null;
        [FoldoutGroup("Runtime Card Info", true), LabelText("Card ID"), ShowIf("@hasRuntimeCard"), ShowInInspector]
        private int runtimeCardId => hasRuntimeCard ? _runtimeCard.cardId : -1;
        [FoldoutGroup("Runtime Card Info", true), LabelText("Card Instance ID"), ShowIf("@hasRuntimeCard"), ShowInInspector]
        private int runtimeInstanceId => hasRuntimeCard ? _runtimeCard.instanceId : -1;

        [BoxGroup("Attachment"), SerializeField]
        private CardObject parentCard;
        [BoxGroup("Attachment"), SerializeField]
        private CardObject attachedCard;

        // ---

        [TitleGroup("Object References"), SerializeField]
        private MeshRenderer cardFront;
        [SerializeField]
        private MeshRenderer cardBack;
        [SerializeField]
        private CardObjectStatsDisplay statsDisplay;
        [SerializeField]
        private SerializedDictionary<HighlightMode, GameObject> highlights = new();

        // ---

        public bool Interactable
        {
            get => _interactable && !_isAnimating && CurrentZone.Interactable;
            set => _interactable = value;
        }
        public bool IsAnimating
        {
            get => _isAnimating;
            set
            {
                if(_isAnimating == value)
                    return;
                _isAnimating = value;
                if(!_isAnimating)
                {
                    OnAnimatingEnd?.Invoke();
                    OnAnimatingEnd = null;
                }
            }
        }
        public bool Engaged => RuntimeCard != null &&
            RuntimeCard.namedStats.TryGetValue(SVEProperties.CardStats.Engaged, out Stat engagedStat) && engagedStat.baseValue > 0;

        private RuntimeCard _runtimeCard;
        public RuntimeCard RuntimeCard
        {
            get => _runtimeCard;
            set
            {
                if(value == null)
                    ResetRuntimeCard(_runtimeCard);
                else
                    InitRuntimeCard(value);
                _runtimeCard = value;
            }
        }
        public Card LibraryCard { get; protected set; }

        public event Action OnAnimatingEnd;

        #endregion

        // ------------------------------

        #region Event Functions

        public void Initialize(RuntimeCard runtimeCard)
        {
            RuntimeCard = runtimeCard;
            SetStatOverlayActive(false);
            SetCostOverlayActive(false);
            SetHighlightMode(HighlightMode.None);

            _interactable = true;
            _isAnimating = false;
            canTrackEngageStatus = RuntimeCard.namedStats.ContainsKey(SVEProperties.CardStats.Engaged);
            parentCard = null;
            NumberOfTurnsOnBoard = 0;
            CanAttack = false;
            CanAttackLeader = false;
            IsValidDefender = false;
            attachedCard = null;
            PreviousZones.Clear();
            IsOnFieldByAbility = false;

            gameObject.name = $"Card {runtimeCard.instanceId}";
        }

        public void OnStartTurn()
        {
            NumberOfTurnsOnBoard++;
        }

        public void OnMoveZone()
        {
            NumberOfTurnsOnBoard = 0;
            CanAttack = false;
            CanAttackLeader = false;
            IsValidDefender = false;
            if(parentCard)
            {
                if(parentCard.RuntimeCard.namedStats.TryGetValue(SVEProperties.CardStats.Engaged, out Stat engagedStat))
                {
                    engagedStat.onValueChanged -= UpdateEngagedStatus;
                }
                parentCard = null;
            }
        }

        #endregion

        // ------------------------------

        #region Get Info

        public bool HasEvolveCost()
        {
            if(!RuntimeCard.namedStats.TryGetValue(SVEProperties.CardStats.EvolveCost, out Stat stat) || stat.baseValue < 0)
                return false;
            return RuntimeCard.IsCardType(SVEProperties.CardTypes.Follower);
        }

        public int GetEvolveCost()
        {
            return RuntimeCard.EvolveCost();
        }

        public List<CardObject> GetParentCards()
        {
            List<CardObject> cardList = new();
            if(parentCard)
            {
                cardList.Add(parentCard);
                cardList.AddRange(parentCard.GetParentCards());
            }
            return cardList;
        }

        public List<CardObject> GetAttachedCards()
        {
            List<CardObject> cardList = new();
            if(attachedCard)
            {
                cardList.Add(attachedCard);
                cardList.AddRange(attachedCard.GetAttachedCards());
            }
            return cardList;
        }

        public bool CanServe()
        {
            return !RuntimeCard.HasKeyword(SVEProperties.PassiveAbilities.IsRacing) &&
                (RuntimeCard.HasKeyword(SVEProperties.PassiveAbilities.Serve1) || RuntimeCard.HasKeyword(SVEProperties.PassiveAbilities.Serve2)
                    || RuntimeCard.HasKeyword(SVEProperties.PassiveAbilities.Serve3));
        }

        public CardZone GetMostRecentZone()
        {
            for(int i = PreviousZones.Count - 1; i >= 0; i--)
            {
                if(PreviousZones[i] == CurrentZone || PreviousZones[i] == PreviousZones[i].ZoneController.resolutionZone)
                    continue;
                return PreviousZones[i];
            }
            return null;
        }

        #endregion

        // ------------------------------

        #region Reserved/Engaged Controls

        public void StartTrackingEngagedStatus()
        {
            if(!canTrackEngageStatus)
                return;
            Debug.Assert(RuntimeCard != null);
            isTrackingEngagedStatus = true;
            RuntimeCard.namedStats[SVEProperties.CardStats.Engaged].onValueChanged += UpdateEngagedStatus;
        }

        public void StopTrackingEngagedStatus()
        {
            Debug.Assert(RuntimeCard != null);
            isTrackingEngagedStatus = false;
            if(RuntimeCard.namedStats.TryGetValue(SVEProperties.CardStats.Engaged, out Stat engagedStat))
                engagedStat.onValueChanged -= UpdateEngagedStatus;
        }

        public void SetReserved() // untapped
        {
            Quaternion targetRot = Quaternion.identity;
            if(!CurrentZone.IsLocalPlayerZone)
                targetRot *= SVEProperties.OpponentCardRotation;
            CardManager.Animator.RotateCard(this, targetRot);
        }

        public void SetEngaged() // tapped
        {
            Quaternion targetRot = SVEProperties.CardEngagedRotation;
            if(!CurrentZone.IsLocalPlayerZone)
                targetRot *= SVEProperties.OpponentCardRotation;
            CardManager.Animator.RotateCard(this, targetRot);

            CanAttack = false;
            CanAttackLeader = false;
            SetHighlightMode(HighlightMode.None);
        }

        private void UpdateEngagedStatus(int prev, int engaged)
        {
            if(prev == engaged)
                return;
            if(engaged == 0)
                SetReserved();
            else
                SetEngaged();
        }

        #endregion

        // ------------------------------

        #region Set Graphics

        public void SetCardFront(Texture texture)
        {
            cardFront.material.SetTexture(MainTex, texture);
        }

        public void SetCardBack(Texture texture)
        {
            cardBack.material.SetTexture(MainTex, texture);
        }

        public void SetStatOverlayActive(bool active)
        {
            statsDisplay.MainStatContainer.SetActive(active);
        }

        public void SetCostOverlayActive(bool active)
        {
            statsDisplay.CostStatContainer.SetActive(active);
        }

        [TitleGroup("Buttons"), Button]
        public void SetHighlightMode(HighlightMode mode)
        {
            if(mode == currentHighlightMode)
                return;

            if(currentHighlightMode == HighlightMode.InvalidTarget)
                cardFront.material.color = Color.white;
            else if(mode == HighlightMode.InvalidTarget)
                cardFront.material.color = InvalidTargetColor;
            foreach(KeyValuePair<HighlightMode, GameObject> kvPair in highlights)
            {
                (HighlightMode m, GameObject highlight) = (kvPair.Key, kvPair.Value);
                if(!highlight) continue;
                highlight.SetActive(mode != HighlightMode.None && mode == m);
            }
            currentHighlightMode = mode;
        }

        #endregion

        // ------------------------------

        #region Set Stats & State

        public void AttachToCard(CardObject newParent)
        {
            if(!newParent)
                return;
            if(newParent.attachedCard)
            {
                AttachToCard(newParent.attachedCard);
                return;
            }

            if(parentCard)
                parentCard.attachedCard = null;
            parentCard = newParent;
            newParent.attachedCard = this;

            _interactable = false;
            SetStatOverlayActive(false);
            SetCostOverlayActive(false);
            if(parentCard.RuntimeCard.namedStats.TryGetValue(SVEProperties.CardStats.Engaged, out Stat engagedStat))
            {
                engagedStat.onValueChanged += UpdateEngagedStatus;
            }
        }

        public void CalculateCanAttackStatus(bool updateHighlightMode = true)
        {
            if(!CurrentZone.IsLocalPlayerZone || !this.IsFollowerOrEvolvedFollower() || Engaged
               || RuntimeCard.HasKeyword(SVEProperties.PassiveAbilities.CannotAttack))
            {
                CanAttack = false;
                CanAttackLeader = false;
                SetHighlightMode(HighlightMode.None);
                return;
            }

            CanAttack = RuntimeCard.IsCardType(SVEProperties.CardTypes.EvolvedFollower) || NumberOfTurnsOnBoard > 0 ||
                RuntimeCard.HasKeyword(SVEProperties.Keywords.Rush) || RuntimeCard.HasKeyword(SVEProperties.Keywords.Storm);
            CanAttackLeader = !RuntimeCard.HasKeyword(SVEProperties.PassiveAbilities.CannotAttackLeaders) &&
                (NumberOfTurnsOnBoard > 0 || RuntimeCard.HasKeyword(SVEProperties.Keywords.Storm));
            if(updateHighlightMode)
                SetHighlightMode(CanAttack ? HighlightMode.ValidTarget : HighlightMode.None);
        }

        #endregion

        // ------------------------------

        #region Hover Enter/Exit

        public virtual void OnHoverEnter()
        {

        }

        public virtual void OnHoverExit()
        {

        }

        #endregion

        // ------------------------------

        #region Runtime Card Controls

        private void InitRuntimeCard(RuntimeCard card)
        {
            LibraryCard = GameManager.Instance.config.GetCard(card.cardId);
            LibraryCardCache.CacheCard(LibraryCard);
            statsDisplay.SetCard(card);

            foreach(Ability ability in LibraryCard.abilities)
            {
                if(ability.effect is SveEffect sveEffect)
                {
                    sveEffect.name ??= ability.name;
                    sveEffect.text ??= LibraryCardCache.GetEffectText(LibraryCard.id, ability.name);
                }
            }
        }

        private void ResetRuntimeCard(RuntimeCard card)
        {
            if(card == null)
                return;
            if(isTrackingEngagedStatus)
                StopTrackingEngagedStatus();
            statsDisplay.Reset();
            PreviousZones.Clear();
            IsOnFieldByAbility = false;
            SetHighlightMode(HighlightMode.None);
        }

        public void OverrideLibraryCard(Card card)
        {
            LibraryCard = card;
            LibraryCardCache.CacheCard(LibraryCard);
        }

        #endregion
    }
}
