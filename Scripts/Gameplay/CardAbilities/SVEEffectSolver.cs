using System;
using System.Collections.Generic;
using System.Linq;
using CCGKit;
using Mirror;
using UnityEngine;

namespace SVESimulator
{
    public class SVEEffectSolver : EffectSolver
    {
        /// <summary>
        /// Whether or not this effect solver is the local player's effect solver (NOT the server's effect solver)
        /// </summary>
        public bool isPlayerEffectSolver;

        public SVEEffectSolver(GameState gameState, int rngSeed) : base(gameState, rngSeed) { }

        // ------------------------------

        private PlayerInfo GetPlayerInfo(NetworkIdentity playerNetId)
            => gameState.players.Find(x => x.netId == playerNetId);

        // ------------------------------

        #region Overrides

        public override void SetDestroyConditions(RuntimeCard card)
        {
            // Do not use, base function is both not needed and also implies specific zone names we don't have
        }

        #endregion

        // ------------------------------

        #region Game Flow

        public void SetGamePhase(SVEProperties.GamePhase newPhase)
        {
            gameState.currentPhase = newPhase;
        }

        public void SetMaxPlayPoints(NetworkIdentity playerNetId, int value, bool updateCurrentPoints = true)
        {
            PlayerInfo player = GetPlayerInfo(playerNetId);
            if(player == null)
                return;

            player.namedStats[SVEProperties.PlayerStats.MaxPlayPoints].baseValue = Mathf.Clamp(value, 0, SVEProperties.MaxPlayPointsAmount);
            if(updateCurrentPoints)
                player.namedStats[SVEProperties.PlayerStats.PlayPoints].baseValue = player.namedStats[SVEProperties.PlayerStats.MaxPlayPoints].baseValue;
        }

        public void SetCurrentPlayPoints(NetworkIdentity playerNetId, int value)
        {
            PlayerInfo player = GetPlayerInfo(playerNetId);
            if(player == null)
                return;

            player.namedStats[SVEProperties.PlayerStats.PlayPoints].baseValue = Mathf.Clamp(value, 0, player.namedStats[SVEProperties.PlayerStats.MaxPlayPoints].baseValue);
        }

        public void AdvanceRNG(int amount)
        {
            for(int i = 0; i < amount; i++)
                rng.Next();
        }

        #endregion

        // ------------------------------

        #region Zone Controls

        public void ShuffleDeck(NetworkIdentity playerNetId, out int rngAdvances)
        {
            PlayerInfo player = GetPlayerInfo(playerNetId);

            // Reference: CCG Kit ListShuffle.cs
            rngAdvances = 0;
            int n = player.namedZones[SVEProperties.Zones.Deck].cards.Count;
            while(n > 1)
            {
                int k = GetRandomNumber(0, n) % n;
                n--;
                (player.namedZones[SVEProperties.Zones.Deck].cards[k], player.namedZones[SVEProperties.Zones.Deck].cards[n])
                    = (player.namedZones[SVEProperties.Zones.Deck].cards[n], player.namedZones[SVEProperties.Zones.Deck].cards[k]);
                rngAdvances++;
            }
        }

        public void DiscardRandomCards(NetworkIdentity playerNetId, int amount, Dictionary<string, string> metadata = null) => DiscardRandomCards(playerNetId, amount, out _, metadata);
        public void DiscardRandomCards(NetworkIdentity playerNetId, int amount, out List<RuntimeCard> discardedCards, Dictionary<string, string> metadata = null)
        {
            PlayerInfo player = GetPlayerInfo(playerNetId);
            discardedCards = new();
            for(int i = 0; i < amount; i++)
            {
                int n = player.namedZones[SVEProperties.Zones.Hand].cards.Count;
                if(n == 0)
                    return;
                // Sorting prevents desyncs if card order is off between players
                RuntimeCard[] sortedCardList = player.namedZones[SVEProperties.Zones.Hand].cards.OrderBy(x => x.instanceId).ToArray();
                RuntimeCard card = sortedCardList[rng.Next(0, n)];
                SendToCemetery(playerNetId, card, SVEProperties.Zones.Hand, metadata: metadata);
                discardedCards.Add(card);
            }
        }

        public void FlipEvolveDeckCards(NetworkIdentity playerNetId, List<RuntimeCard> cards, bool toFaceDown)
        {
            PlayerInfo player = GetPlayerInfo(playerNetId);
            foreach(RuntimeCard card in cards)
                card.namedStats[SVEProperties.CardStats.FaceUp].baseValue = toFaceDown ? 0 : 1;
            player.namedZones[SVEProperties.Zones.EvolveDeck].onZoneChanged?.Invoke(player.namedZones[SVEProperties.Zones.EvolveDeck].numCards);
        }

        #endregion

        // ------------------------------

        #region Card Movement

        public void DrawCard(NetworkIdentity playerNetId, RuntimeCard card, bool isStandardDraw = false)
        {
            PlayerInfo player = GetPlayerInfo(playerNetId);
            //Debug.Log($"Effect solver - drawing for player {playerNetId.netId}");
            if(player != null)
            {
                RuntimeZone deck = player.namedZones[SVEProperties.Zones.Deck];
                RuntimeZone hand = player.namedZones[SVEProperties.Zones.Hand];
                if(deck.cards.Count > 0)
                {
                    deck.RemoveCard(card);
                    hand.AddCard(card);
                }
            }

            if(isPlayerEffectSolver && playerNetId.isLocalPlayer && isStandardDraw)
            {
                SVEEffectPool.Instance.TriggerPendingEffects<SveOnDrawTrigger>(gameState, card, player, _ => true, false);
                if(gameState.currentPhase != SVEProperties.GamePhase.Start)
                    SVEEffectPool.Instance.TriggerPendingEffects<SveOnDrawOutsideStartPhaseTrigger>(gameState, card, player, _ => true, false);
            }
        }

        public void SendCardHandToBottomDeck(NetworkIdentity playerNetId, RuntimeCard card)
        {
            PlayerInfo player = GetPlayerInfo(playerNetId);
            if(player != null)
            {
                RuntimeZone deck = player.namedZones[SVEProperties.Zones.Deck];
                RuntimeZone hand = player.namedZones[SVEProperties.Zones.Hand];
                if(hand.cards.Count > 0)
                {
                    hand.RemoveCard(card);
                    deck.AddCard(card);
                }
            }
        }

        public void PlayCard(NetworkIdentity playerNetId, RuntimeCard card, string originZone, int playPoints, bool isFromAbility,
            bool executeConfirmationTiming = true, bool triggerFanfare = true)
        {
            PlayerInfo player = GetPlayerInfo(playerNetId);
            if(player == null)
                return;

            RuntimeZone oldZone = player.namedZones[originZone];
            RuntimeZone field = player.namedZones[SVEProperties.Zones.Field];

            oldZone.RemoveCard(card);
            field.AddCard(card);

            // TODO - support for more than one attached card
            if(card.namedStats.TryGetValue(SVEProperties.CardStats.AttachedCardInstanceIDs, out Stat attachedCardInfo))
                attachedCardInfo.baseValue = -1;
            if(card.HasKeyword(SVEProperties.PassiveAbilities.PutOnFieldEngaged))
                EngageCard(card);

            if(playPoints > 0)
                player.namedStats[SVEProperties.PlayerStats.PlayPoints].baseValue -= playPoints;

            if(isPlayerEffectSolver)
            {
                if(playerNetId.isLocalPlayer)
                {
                    SVEEffectPool.Instance.ApplyAllActivePassivesToCard(card);
                    SVEEffectPool.Instance.RegisterPassiveAbilities(gameState, card);

                    // On play
                    if(originZone.Equals(SVEProperties.Zones.Hand) || originZone.Equals(SVEProperties.Zones.ExArea))
                    {
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnPlayCardTrigger>(gameState, card, originZone, field, player,
                            x => x.MatchesFilter(card), false);
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnPlayCardOrFuseTrigger>(gameState, card, originZone, field, player,
                            x => x.MatchesFilter(card), false);
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnPlayCardOrFuseFromExTrigger>(gameState, card, originZone, player.namedZones[SVEProperties.Zones.ExArea], player,
                            x => x.MatchesFilter(card), false);

                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveFromCemeteryOnPlayCardTrigger>(gameState, card, originZone, player.namedZones[SVEProperties.Zones.Cemetery], player,
                            x => x.MatchesFilter(card), false);
                    }

                    // Fanfare/other fanfare
                    SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOtherCardEnterFieldTrigger>(gameState, card, originZone, field, player,
                        x => x.MatchesFilter(card), false);
                    SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveFromExAreaOnOtherCardEnterFieldTrigger>(gameState, card, originZone, player.namedZones[SVEProperties.Zones.ExArea],
                        player, x => x.MatchesFilter(card), false);
                    if(originZone.Equals(SVEProperties.Zones.Cemetery))
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOtherCardCemeteryToField>(gameState, card, originZone, field, player,
                            x => x.MatchesFilter(card), false);
                    if(triggerFanfare)
                    {
                        SVEEffectPool.Instance.TriggerPendingEffects<SveOnCardEnterFieldTrigger>(gameState, card, player, _ => true, false);

                        // Fanfare from zone
                        if(originZone.Equals(SVEProperties.Zones.Hand))
                            SVEEffectPool.Instance.TriggerPendingEffects<SveOnCardEnterFieldFromHandTrigger>(gameState, card, player, _ => true, false);
                        else
                            SVEEffectPool.Instance.TriggerPendingEffects<SveOnCardEnterFieldFromNotHandTrigger>(gameState, card, player, _ => true, false);

                        if(originZone.Equals(SVEProperties.Zones.ExArea))
                            SVEEffectPool.Instance.TriggerPendingEffects<SveOnCardEnterFieldFromExAreaTrigger>(gameState, card, player, _ => true, false);
                        else
                            SVEEffectPool.Instance.TriggerPendingEffects<SveOnCardEnterFieldFromNotExAreaTrigger>(gameState, card, player, _ => true, false);

                        if(originZone.Equals(SVEProperties.Zones.Cemetery))
                            SVEEffectPool.Instance.TriggerPendingEffects<SveOnCardEnterFieldFromCemeteryTrigger>(gameState, card, player, _ => true, false);

                        // By Ability
                        if(isFromAbility)
                        {
                            SVEEffectPool.Instance.TriggerPendingEffects<SveOnCardEnterFieldByAbilityTrigger>(gameState, card, player, _ => true, false);
                        }
                        else
                        {
                            SVEEffectPool.Instance.TriggerPendingEffects<SveOnCardEnterFieldNotByAbilityTrigger>(gameState, card, player, _ => true, false);
                        }
                    }
                }
                else
                {
                    PlayerInfo localPlayer = gameState.players.Find(x => x.netId.isLocalPlayer);
                    SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOpponentCardEnterFieldTrigger>(gameState, card, localPlayer.namedZones[SVEProperties.Zones.Field], localPlayer,
                        x => x.MatchesFilter(card), false);
                }

                if(executeConfirmationTiming)
                    SVEEffectPool.Instance.CmdExecuteConfirmationTiming();
            }
        }

        public void EvolveCard(NetworkIdentity playerNetId, RuntimeCard baseCard, RuntimeCard evolvedCard, bool useEvolvePoint, bool useEvolveCost = true, bool isSuperEvolve = false)
        {
            PlayerInfo player = GetPlayerInfo(playerNetId);
            if(player == null)
                return;

            RuntimeZone evolve = player.namedZones[SVEProperties.Zones.EvolveDeck];
            RuntimeZone field = player.namedZones[SVEProperties.Zones.Field];
            evolve.RemoveCard(evolvedCard);
            field.AddCard(evolvedCard);

            // TODO - support for more than one attached card
            if(evolvedCard.namedStats.TryGetValue(SVEProperties.CardStats.AttachedCardInstanceIDs, out Stat attachedCardInfo))
                attachedCardInfo.baseValue = baseCard.instanceId;
            else
                Debug.LogError($"Failed to get attached card instance ID value for card (instance id {evolvedCard.instanceId}");

            // Pay cost
            if(useEvolveCost)
            {
                if(!baseCard.namedStats.TryGetValue(SVEProperties.CardStats.EvolveCost, out Stat evolveCostStat))
                    Debug.LogError($"Failed to get evolve cost for card (instance id {baseCard.instanceId}");
                int playPointCost = Mathf.Max((evolveCostStat?.effectiveValue ?? 0) - (useEvolvePoint ? 1 : 0), 0);

                player.namedStats[SVEProperties.PlayerStats.PlayPoints].baseValue -= playPointCost;
                player.namedStats[SVEProperties.PlayerStats.EvolutionPoints].baseValue -= useEvolvePoint ? 1 : 0;
                if(isSuperEvolve)
                    player.namedStats[SVEProperties.PlayerStats.SuperEvolutionPoints].baseValue = 0;
            }

            // Handle engage status, transfer damage taken info, set face up
            if(baseCard.namedStats.TryGetValue(SVEProperties.CardStats.Engaged, out Stat engagedStat) && engagedStat.effectiveValue > 0)
                EngageCard(evolvedCard);
            if(baseCard.namedStats.TryGetValue(SVEProperties.CardStats.DamageTakenThisTurn, out Stat damageTakenStat) && damageTakenStat.effectiveValue > 0)
                evolvedCard.namedStats[SVEProperties.CardStats.DamageTakenThisTurn].AddModifier(new Modifier(damageTakenStat.effectiveValue, duration: 1));
            evolvedCard.namedStats[SVEProperties.CardStats.FaceUp].baseValue = 1;

            // Transfer keywords (transfer stats handled in PlayerEventControllerLocal)
            if(baseCard.GetModifiedKeywords(out List<RuntimeKeyword> newKeywords, out List<RuntimeKeyword> removedKeywords))
            {
                if(newKeywords is { Count: > 0 })
                    foreach(RuntimeKeyword keyword in newKeywords)
                        ApplyKeywordToCard(evolvedCard, keyword.keywordId, keyword.valueId, adding: true);
                if(removedKeywords is { Count: > 0 })
                    foreach(RuntimeKeyword keyword in removedKeywords)
                        ApplyKeywordToCard(evolvedCard, keyword.keywordId, keyword.valueId, adding: false);
            }

            // Passive handling & effect triggers
            if(isPlayerEffectSolver && playerNetId.isLocalPlayer)
            {
                SVEEffectPool.Instance.UnregisterPassiveAbilities(baseCard);
                SVEEffectPool.Instance.ApplyAllActivePassivesToCard(evolvedCard);
                SVEEffectPool.Instance.RegisterPassiveAbilities(gameState, evolvedCard);

                SVEEffectPool.Instance.TriggerPendingEffects<SveOnEvolveTrigger>(gameState, evolvedCard, player, _ => true, false);
                SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOtherEvolveTrigger>(gameState, evolvedCard, SVEProperties.Zones.Field, field, player,
                    x => x.MatchesFilter(evolvedCard), true);

                if(isSuperEvolve)
                {
                    SVEEffectPool.Instance.TriggerPendingEffects<SveOnSuperEvolveTrigger>(gameState, evolvedCard, player, _ => true, false);
                    SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOtherSuperEvolveTrigger>(gameState, evolvedCard, SVEProperties.Zones.Field, field, player,
                        x => x.MatchesFilter(evolvedCard), true);
                }
            }
        }

        public void SendToCemetery(NetworkIdentity playerNetId, RuntimeCard card, string cardZone, bool isDestroy = false, Dictionary<string, string> metadata = null)
        {
            PlayerInfo player = GetPlayerInfo(playerNetId);

            if(isPlayerEffectSolver)
            {
                PlayerInfo localPlayer = gameState.players.Find(x => x.netId.isLocalPlayer);
                switch(cardZone)
                {
                    // Player field
                    case SVEProperties.Zones.Field when player.netId.isLocalPlayer:
                        SVEEffectPool.Instance.UnregisterPassiveAbilities(card);
                        SVEEffectPool.Instance.TriggerPendingEffects<SveLastWordsTrigger>(gameState, card, card.ownerPlayer, x => x.MatchesFilter(card), false);
                        SVEEffectPool.Instance.TriggerPendingEffects<SveOnCardLeaveFieldTrigger>(gameState, card, card.ownerPlayer, _ => true, false);
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOtherCardLeaveFieldTrigger>(gameState, card, player.namedZones[SVEProperties.Zones.Field], player,
                            x => x.MatchesFilter(card), false);
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOtherCardFieldToCemetery>(gameState, card, player.namedZones[SVEProperties.Zones.Field], player,
                            x => x.MatchesFilter(card), false);
                        break;
                    // Opponent field
                    case SVEProperties.Zones.Field:
                    {
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOpponentCardLeaveFieldTrigger>(gameState, card, localPlayer.namedZones[SVEProperties.Zones.Field], localPlayer,
                            x => x.MatchesFilter(card), false);
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOpponentCardFieldToCemeteryTrigger>(gameState, card, localPlayer.namedZones[SVEProperties.Zones.Field], localPlayer,
                            x => x.MatchesFilter(card), false);
                        if(isDestroy)
                            SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOpponentCardDestroyedTrigger>(gameState, card, localPlayer.namedZones[SVEProperties.Zones.Field],
                                localPlayer, x => x.MatchesFilter(card), false);
                        break;
                    }
                    // Hand
                    case SVEProperties.Zones.Hand when player.netId.isLocalPlayer:
                        SVEEffectPool.Instance.TriggerPendingEffects<SveOnDiscardedTrigger>(gameState, card, card.ownerPlayer, _ => true, false);
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnPlayerDiscardTrigger>(gameState, card, SVEProperties.Zones.Hand, player.namedZones[SVEProperties.Zones.Field], player,
                            x => x.MatchesFilter(card), false);
                        if(metadata?.TryGetValue(SVEProperties.MetadataKeys.SourceCardInstanceId, out string sourceCardInstanceId) ?? false)
                        {
                            try
                            {
                                RuntimeCard sourceCard = CardManager.Instance.GetRuntimeCardByInstanceId(int.Parse(sourceCardInstanceId));
                                SVEEffectPool.Instance.TriggerPendingEffects<SveOnDiscardedByAbilityTrigger>(gameState, card, card.ownerPlayer, x => x.MatchesFilter(sourceCard), false);
                            }
                            catch(Exception e)
                            {
                                Debug.LogException(e);
                            }
                        }
                        break;
                    // Opponent Hand
                    case SVEProperties.Zones.Hand when !player.netId.isLocalPlayer:
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOpponentDiscardTrigger>(gameState, card, SVEProperties.Zones.Hand, localPlayer.namedZones[SVEProperties.Zones.Field],
                            localPlayer, x => x.MatchesFilter(card), false);
                        break;
                    // Opponent Deck
                    case SVEProperties.Zones.Deck when !player.netId.isLocalPlayer:
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOpponentMillTrigger>(gameState, card, SVEProperties.Zones.Hand, localPlayer.namedZones[SVEProperties.Zones.Field],
                            localPlayer, x => x.MatchesFilter(card), false);
                        break;
                }
            }

            // Move cards after triggering effects so that LastWords can use properly use its filter
            StandardSendRuntimeCardToZone(player, card, cardZone, SVEProperties.Zones.Cemetery);
            card.RemoveAllModifiersWithoutNotify();
        }

        public void BanishCard(NetworkIdentity playerNetId, RuntimeCard card, string cardZone)
        {
            PlayerInfo player = GetPlayerInfo(playerNetId);
            StandardSendRuntimeCardToZone(player, card, cardZone, SVEProperties.Zones.Banished);
            card.RemoveAllModifiersWithoutNotify();

            if(isPlayerEffectSolver && player.netId.isLocalPlayer)
            {
                SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOtherEnterBanishedTrigger>(gameState, card, SVEProperties.Zones.Banished, player.namedZones[SVEProperties.Zones.Field], player,
                    x => x.MatchesFilter(card), false);

                if(cardZone.Equals(SVEProperties.Zones.Field))
                {
                    SVEEffectPool.Instance.UnregisterPassiveAbilities(card);
                    SVEEffectPool.Instance.TriggerPendingEffects<SveOnCardLeaveFieldTrigger>(gameState, card, card.ownerPlayer, _ => true, false);
                    SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOtherCardLeaveFieldTrigger>(gameState, card, player.namedZones[SVEProperties.Zones.Field], player,
                        x => x.MatchesFilter(card), false);
                }
            }
        }

        public void ReturnCardToHand(PlayerInfo player, RuntimeCard card, string cardZone)
        {
            ReserveCard(card);
            StandardSendRuntimeCardToZone(player, card, cardZone, SVEProperties.Zones.Hand);
            card.RemoveAllModifiersWithoutNotify();

            if(cardZone.Equals(SVEProperties.Zones.Field) && isPlayerEffectSolver && player.netId.isLocalPlayer)
            {
                SVEEffectPool.Instance.UnregisterPassiveAbilities(card);
                SVEEffectPool.Instance.TriggerPendingEffects<SveOnCardReturnToHandFromField>(gameState, card, player, _ => true, false);
                if(cardZone.Equals(SVEProperties.Zones.Field))
                    SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOtherCardReturnToHandFromField>(gameState, card, player.namedZones[SVEProperties.Zones.Field], player,
                        x => x.MatchesFilter(card), false);

                SVEEffectPool.Instance.TriggerPendingEffects<SveOnCardLeaveFieldTrigger>(gameState, card, card.ownerPlayer, _ => true, false);
                SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOtherCardLeaveFieldTrigger>(gameState, card, player.namedZones[SVEProperties.Zones.Field], player,
                    x => x.MatchesFilter(card), false);
            }
        }

        public void SendCardToBottomDeck(PlayerInfo player, RuntimeCard card, string cardZone, int index = 0)
        {
            ReserveCard(card);
            StandardSendRuntimeCardToZone(player, card, cardZone, SVEProperties.Zones.Deck, index: index);
            card.RemoveAllModifiersWithoutNotify();

            if(cardZone.Equals(SVEProperties.Zones.Field) && isPlayerEffectSolver && player.netId.isLocalPlayer)
            {
                SVEEffectPool.Instance.UnregisterPassiveAbilities(card);
                SVEEffectPool.Instance.TriggerPendingEffects<SveOnCardLeaveFieldTrigger>(gameState, card, card.ownerPlayer, _ => true, false);
                SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOtherCardLeaveFieldTrigger>(gameState, card, player.namedZones[SVEProperties.Zones.Field], player,
                    x => x.MatchesFilter(card), false);
            }
        }

        public void SendCardToTopDeck(PlayerInfo player, RuntimeCard card, string cardZone, int index = 0)
        {
            ReserveCard(card);
            StandardSendRuntimeCardToZone(player, card, cardZone, SVEProperties.Zones.Deck, addToTop: true, index: index);
            card.RemoveAllModifiersWithoutNotify();

            if(cardZone.Equals(SVEProperties.Zones.Field) && isPlayerEffectSolver && player.netId.isLocalPlayer)
            {
                SVEEffectPool.Instance.UnregisterPassiveAbilities(card);
                SVEEffectPool.Instance.TriggerPendingEffects<SveOnCardLeaveFieldTrigger>(gameState, card, card.ownerPlayer, _ => true, false);
                SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOtherCardLeaveFieldTrigger>(gameState, card, player.namedZones[SVEProperties.Zones.Field], player,
                    x => x.MatchesFilter(card), false);
            }
        }

        public void SendCardToExArea(PlayerInfo player, RuntimeCard card, string cardZone)
        {
            ReserveCard(card);
            StandardSendRuntimeCardToZone(player, card, cardZone, SVEProperties.Zones.ExArea);

            if(isPlayerEffectSolver && player.netId.isLocalPlayer)
            {
                SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOtherEnterExAreaTrigger>(gameState, card, SVEProperties.Zones.ExArea, player.namedZones[SVEProperties.Zones.Field], player,
                    x => x.MatchesFilter(card), false);

                if(cardZone.Equals(SVEProperties.Zones.Field))
                {
                    SVEEffectPool.Instance.UnregisterPassiveAbilities(card);
                    SVEEffectPool.Instance.TriggerPendingEffects<SveOnCardLeaveFieldTrigger>(gameState, card, card.ownerPlayer, _ => true, false);
                    SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOtherCardLeaveFieldTrigger>(gameState, card, player.namedZones[SVEProperties.Zones.Field], player,
                        x => x.MatchesFilter(card), false);
                }
            }
        }

        // ---

        /// <summary>
        /// Sends given card to desired zone, with evolved cards and tokens having additional logic compared to regular cards
        /// Does not include Playing cards to the field or Playing spells (to resolution)
        /// </summary>
        private void StandardSendRuntimeCardToZone(PlayerInfo player, RuntimeCard card, string startZoneName, string endZoneName, bool addToTop = false, int index = 0)
        {
            RuntimeZone startZone = player.namedZones[startZoneName];
            RuntimeZone endZone = player.namedZones[endZoneName];
            List<RuntimeCard> cardsToMove = new() { card };
            cardsToMove.AddRange(card.GetAllAttachedCards(startZone, true));

            foreach(RuntimeCard cardToMove in cardsToMove)
            {
                startZone.RemoveCard(cardToMove);
                if(cardToMove.IsToken() && !endZoneName.Equals(SVEProperties.Zones.ExArea))
                {
                    // Do nothing - destroy card
                    continue;
                }
                if(cardToMove.IsEvolvedType())
                {
                    player.namedZones[SVEProperties.Zones.EvolveDeck].AddCard(cardToMove);
                }
                else
                {
                    if(addToTop)
                        endZone.AddCardToTop(cardToMove, index);
                    else
                        endZone.AddCard(cardToMove, index);
                }

                if(startZoneName.Equals(SVEProperties.Zones.Field) || (startZoneName.Equals(SVEProperties.Zones.ExArea) && endZoneName.Equals(SVEProperties.Zones.Field)))
                    cardToMove.ResetCardMainStatsAndKeywords();
            }
        }

        #endregion

        // ------------------------------

        #region Tokens

        public RuntimeCard CreateAndAddToken(NetworkIdentity playerNetId, int libraryCardId, int runtimeCardInstanceId, RuntimeZone targetZone)
        {
            PlayerInfo player = GetPlayerInfo(playerNetId);
            Card libraryCard = LibraryCardCache.GetCard(libraryCardId, GameManager.Instance.config);
            RuntimeCard card = new();
            card.InitializeFromLibraryCard(libraryCard, runtimeCardInstanceId, player);

            targetZone.AddCard(card);
            if(isPlayerEffectSolver && playerNetId.isLocalPlayer)
            {
                if(targetZone == player.namedZones[SVEProperties.Zones.Field])
                {
                    SVEEffectPool.Instance.ApplyAllActivePassivesToCard(card);
                    SVEEffectPool.Instance.RegisterPassiveAbilities(gameState, card);

                    SVEEffectPool.Instance.TriggerPendingEffects<SveOnCardEnterFieldTrigger>(gameState, card, player, _ => true, false);
                    SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOtherCardEnterFieldTrigger>(gameState, card, SVEProperties.Zones.Field, targetZone,
                        player, x => x.MatchesFilter(card), false);
                    SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveFromExAreaOnOtherCardEnterFieldTrigger>(gameState, card, SVEProperties.Zones.Field, player.namedZones[SVEProperties.Zones.ExArea],
                        player, x => x.MatchesFilter(card), false);
                }
                else if(targetZone == player.namedZones[SVEProperties.Zones.ExArea])
                {
                    SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOtherEnterExAreaTrigger>(gameState, card, SVEProperties.Zones.ExArea, player.namedZones[SVEProperties.Zones.Field],
                        player, x => x.MatchesFilter(card), false);
                }
                SVEEffectPool.Instance.CmdExecuteConfirmationTiming();
            }
            return card;
        }

        #endregion

        // ------------------------------

        #region Spells

        public void PlaySpell(NetworkIdentity playerNetId, RuntimeCard card, string originZone, int playPoints, Action onComplete = null)
        {
            PlayerInfo player = GetPlayerInfo(playerNetId);
            RuntimeZone startZone = player.namedZones[originZone];
            RuntimeZone resolution = player.namedZones[SVEProperties.Zones.Resolution];
            startZone.RemoveCard(card);
            resolution.AddCard(card);

            if(playPoints > 0)
                player.namedStats[SVEProperties.PlayerStats.PlayPoints].baseValue -= playPoints;

            if(isPlayerEffectSolver && playerNetId.isLocalPlayer)
            {
                SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnPlayCardTrigger>(gameState, card, player.namedZones[SVEProperties.Zones.Field], player,
                    x => x.MatchesFilter(card), false);
                SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnPlayCardOrFuseTrigger>(gameState, card, player.namedZones[SVEProperties.Zones.Field], player,
                    x => x.MatchesFilter(card), false);
                SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnPlayCardOrFuseFromExTrigger>(gameState, card, player.namedZones[SVEProperties.Zones.ExArea], player,
                    x => x.MatchesFilter(card), false);
                SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnPlaySpellTrigger>(gameState, card, player.namedZones[SVEProperties.Zones.Field], player,
                    x => x.MatchesFilter(card), false);

                SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveFromCemeteryOnPlayCardTrigger>(gameState, card, player.namedZones[SVEProperties.Zones.Cemetery], player,
                    x => x.MatchesFilter(card), false);

                SVEEffectPool.Instance.TriggerSpellImmediate(gameState, card, player, onComplete);
            }
        }

        public void FinishSpell(NetworkIdentity playerNetId, RuntimeCard card)
        {
            PlayerInfo player = GetPlayerInfo(playerNetId);
            RuntimeZone resolution = player.namedZones[SVEProperties.Zones.Resolution];
            resolution.RemoveCard(card);
            if(card.IsToken())
            {
                // Do nothing - destroy card
            }
            else
            {
                RuntimeZone cemetery = player.namedZones[SVEProperties.Zones.Cemetery];
                cemetery.AddCard(card);
            }
        }

        #endregion

        // ------------------------------

        #region Combat

        public void DeclareAttack(NetworkIdentity playerNetId, RuntimeCard attackingCard, RuntimeCard defendingCard, bool isAttackingLeader)
        {
            PlayerInfo player = GetPlayerInfo(playerNetId);
            EngageCard(attackingCard);
            if(isPlayerEffectSolver && playerNetId.isLocalPlayer)
            {
                // Strike triggers
                SVEEffectPool.Instance.TriggerPendingEffects<SveOnAttackTrigger>(gameState, attackingCard, player,
                    x => x.MatchesFilter(defendingCard), executeConfirmationTiming: false,
                    triggeringCard: defendingCard, triggeringCardZone: defendingCard != null ? SVEProperties.Zones.Field : null);
                if(isAttackingLeader)
                {
                    SVEEffectPool.Instance.TriggerPendingEffects<SveOnAttackLeaderTrigger>(gameState, attackingCard, player, _ => true, executeConfirmationTiming: false);
                }
                else
                {
                    SVEEffectPool.Instance.TriggerPendingEffects<SveOnAttackFollowerTrigger>(gameState, attackingCard, player,
                        x => x.MatchesFilter(defendingCard), executeConfirmationTiming: false,
                        triggeringCard: defendingCard, triggeringCardZone: SVEProperties.Zones.Field);
                }

                // On other attack trigger
                SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOtherCardAttackTrigger>(gameState, attackingCard, player.namedZones[SVEProperties.Zones.Field], player,
                    x => x.MatchesFilter(attackingCard), executeConfirmationTiming: true);
            }
        }

        public void FightFollower(NetworkIdentity playerNetId, RuntimeCard attackingCard, RuntimeCard defendingCard)
            => FightFollower(playerNetId, attackingCard, defendingCard, out _, out _);
        public void FightFollower(NetworkIdentity playerNetId, RuntimeCard attackingCard, RuntimeCard defendingCard, out bool attackerDestroyed, out bool defenderDestroyed)
        {
            attackerDestroyed = false;
            defenderDestroyed = false;
            int attackerDamage = GetCardDamageOutput(attackingCard, defendingCard);
            int defenderDamage = GetCardDamageOutput(defendingCard, attackingCard);

            // Do not check for 0 defense here - instead check below during Bane handling
            ApplyCardStatModifier(attackingCard, attackingCard.namedStats[SVEProperties.CardStats.Defense].statId, -defenderDamage, true, 0,
                SVEProperties.StatModifierType.CombatDamage, checkDefense: false, isCombatDamage: true);
            ApplyCardStatModifier(defendingCard, attackingCard.namedStats[SVEProperties.CardStats.Defense].statId, -attackerDamage, true, 0,
                SVEProperties.StatModifierType.CombatDamage, checkDefense: false, isCombatDamage: true);

            // Attacker Drain
            if(attackingCard.HasKeyword(SVEProperties.Keywords.Drain))
                AddLeaderDefense(attackingCard.ownerPlayer, attackerDamage, SVEProperties.StatModifierType.StatChange);

            // Check attacker destruction
            if(defendingCard.HasKeyword(SVEProperties.Keywords.Bane))
            {
                SendToCemetery(attackingCard.ownerPlayer.netId, attackingCard, SVEProperties.Zones.Field, isDestroy: true);
                attackerDestroyed = true;
            }
            else
                attackerDestroyed = DestroyZeroDefenseFollower(attackingCard.ownerPlayer.netId, attackingCard);

            // Check defender destruction
            if(attackingCard.HasKeyword(SVEProperties.Keywords.Bane))
            {
                SendToCemetery(defendingCard.ownerPlayer.netId, defendingCard, SVEProperties.Zones.Field, isDestroy: true);
                defenderDestroyed = true;
            }
            else
                defenderDestroyed = DestroyZeroDefenseFollower(defendingCard.ownerPlayer.netId, defendingCard);

            // Confirmation timing
            if(isPlayerEffectSolver && playerNetId.isLocalPlayer)
            {
                if(attackingCard.ownerPlayer.netId == playerNetId && attackerDamage > 0)
                    SVEEffectPool.Instance.TriggerPendingEffects<SveOnDealCombatDamageTrigger>(gameState, attackingCard, attackingCard.ownerPlayer, _ => true, executeConfirmationTiming: false);
                else if(defendingCard.ownerPlayer.netId == playerNetId && defenderDamage > 0)
                    SVEEffectPool.Instance.TriggerPendingEffects<SveOnDealCombatDamageTrigger>(gameState, defendingCard, defendingCard.ownerPlayer, _ => true, executeConfirmationTiming: false);
                SVEEffectPool.Instance.CmdExecuteConfirmationTiming();
            }
        }

        public void FightLeader(NetworkIdentity playerNetId, RuntimeCard attackingCard, PlayerInfo defendingPlayer)
        {
            int damage = GetCardDamageOutput(attackingCard);
            AddLeaderDefense(defendingPlayer, -damage, SVEProperties.StatModifierType.CombatDamage);

            // Attacker Drain
            if(attackingCard.HasKeyword(SVEProperties.Keywords.Drain))
                AddLeaderDefense(attackingCard.ownerPlayer, damage, SVEProperties.StatModifierType.StatChange);

            // Confirmation timing
            if(isPlayerEffectSolver && playerNetId.isLocalPlayer)
            {
                if(attackingCard.ownerPlayer.netId == playerNetId && damage > 0)
                    SVEEffectPool.Instance.TriggerPendingEffects<SveOnDealDamageToLeaderTrigger>(gameState, attackingCard, attackingCard.ownerPlayer, _ => true, executeConfirmationTiming: false);
                SVEEffectPool.Instance.CmdExecuteConfirmationTiming();
            }
        }

        private int GetCardDamageOutput(RuntimeCard attacker, RuntimeCard defender = null)
        {
            bool isFollowerCombat = defender != null;
            if(attacker.HasKeyword(SVEProperties.PassiveAbilities.CannotDealDamage)
               || (isFollowerCombat && (defender.HasKeyword(SVEProperties.PassiveAbilities.DoesNotTakeDamage) || defender.HasKeyword(SVEProperties.PassiveAbilities.DoesNotTakeCombatDamage))))
                return 0;

            int damage = attacker.HasKeyword(SVEProperties.PassiveAbilities.UseDefAsAtk)
                ? attacker.namedStats[SVEProperties.CardStats.Defense].effectiveValue
                : attacker.namedStats[SVEProperties.CardStats.Attack].effectiveValue;
            damage += attacker.GetDamageModifierAmount(SVEProperties.DamageModifier.PlusDamage);

            if(isFollowerCombat)
                damage = Mathf.Max(damage - defender.GetDamageModifierAmount(SVEProperties.DamageModifier.DamageReduction), 0);

            if((isFollowerCombat && attacker.HasKeyword(SVEProperties.PassiveAbilities.DoubleCombatDamage))
               || (!isFollowerCombat && attacker.HasKeyword(SVEProperties.PassiveAbilities.DoubleLeaderDamage)))
                damage *= 2;

            return damage;
        }

        #endregion

        // ------------------------------

        #region Card Stats

        public void ReserveCard(RuntimeCard card)
        {
            if(card.namedStats.TryGetValue(SVEProperties.CardStats.Engaged, out Stat engagedStat))
                engagedStat.baseValue = 0;
        }

        public void EngageCard(RuntimeCard card)
        {
            if(card.namedStats.TryGetValue(SVEProperties.CardStats.Engaged, out Stat engagedStat))
                engagedStat.baseValue = 1;
        }

        public void SetCardStat(RuntimeCard card, int statId, int value) => SetCardStat(card, statId, value, out _);
        public void SetCardStat(RuntimeCard card, int statId, int value, out bool isDestroyed)
        {
            int diff = value - card.stats[statId].effectiveValue;
            ApplyCardStatModifier(card, statId, diff, true, 0, SVEProperties.StatModifierType.StatChange, out isDestroyed);
        }

        public void ApplyCardStatModifier(RuntimeCard card, int statId, int value, bool addingNewModifier, int duration, SVEProperties.StatModifierType modifierType, bool checkDefense = true, bool isCombatDamage = false)
            => ApplyCardStatModifier(card, statId, value, addingNewModifier, duration, modifierType, out _, checkDefense);
        public void ApplyCardStatModifier(RuntimeCard card, int statId, int value, bool addingNewModifier, int duration, SVEProperties.StatModifierType modifierType,
            out bool isDestroyed, bool checkDefense = true)
        {
            isDestroyed = false;
            int modAmount = value;
            if(statId == 1 && addingNewModifier && modifierType.HasFlag(SVEProperties.StatModifierType.Damage)) // Damage
            {
                // note to self - damage is adding a negative value to the stat, so math needs to be inverted
                if(modifierType == SVEProperties.StatModifierType.AbilityDamage) // CombatDamage reduction is checked in GetCardDamageOutput(), not here
                {
                    modAmount += card.GetDamageModifierAmount(SVEProperties.DamageModifier.DamageReduction);
                    modAmount += card.GetDamageModifierAmount(SVEProperties.DamageModifier.DamageReductionAbilities);
                }
                modAmount += card.GetDamageModifierAmount(SVEProperties.DamageModifier.TakeReducedDamage);
                modAmount -= card.GetDamageModifierAmount(SVEProperties.DamageModifier.TakeIncreasedDamage);
                modAmount = Mathf.Min(modAmount, 0);

                int damageCap = card.GetDamageModifierAmount(SVEProperties.DamageModifier.DamageCap, defaultValue: -1);
                if(damageCap >= 0)
                    modAmount = Mathf.Max(modAmount, -damageCap);
            }

            if(modAmount == 0)
                return;

            Modifier modifier = new(modAmount, duration);
            if(addingNewModifier)
                card.stats[statId].AddModifier(modifier);
            else
                card.stats[statId].RemoveModifier(modifier);
            if(modifierType.HasFlag(SVEProperties.StatModifierType.Damage) && card.namedStats.TryGetValue(SVEProperties.CardStats.DamageTakenThisTurn, out Stat damageTakenStat))
                damageTakenStat.AddModifier(new Modifier(Mathf.Abs(modAmount), duration: 1));
            if(checkDefense)
                isDestroyed = DestroyZeroDefenseFollower(card.ownerPlayer.netId, card);

            if(isPlayerEffectSolver && card.ownerPlayer.netId.isLocalPlayer && addingNewModifier && !modifierType.HasFlag(SVEProperties.StatModifierType.OnEvolveCarryOver))
            {
                if(modifierType.HasFlag(SVEProperties.StatModifierType.Damage))
                {
                    SVEEffectPool.Instance.TriggerPendingEffects<SveOnTakeDamageTrigger>(gameState, card, card.ownerPlayer, _ => true, executeConfirmationTiming: false);
                    if(modifierType.HasFlag(SVEProperties.StatModifierType.CombatDamage))
                        SVEEffectPool.Instance.TriggerPendingEffects<SveOnTakeCombatDamageTrigger>(gameState, card, card.ownerPlayer, _ => true, executeConfirmationTiming: false);
                    else if(modifierType.HasFlag(SVEProperties.StatModifierType.AbilityDamage))
                        SVEEffectPool.Instance.TriggerPendingEffects<SveOnTakeAbilityDamageTrigger>(gameState, card, card.ownerPlayer, _ => true, executeConfirmationTiming: false);
                }

                // Attack
                if(statId == 0)
                {
                    if(modAmount > 0)
                        SVEEffectPool.Instance.TriggerPendingEffects<SveOnGainAttackTrigger>(gameState, card, card.ownerPlayer, _ => true, executeConfirmationTiming: false);
                    else
                        SVEEffectPool.Instance.TriggerPendingEffects<SveOnLoseAttackTrigger>(gameState, card, card.ownerPlayer, _ => true, executeConfirmationTiming: false);
                }
                // Defense
                else if(statId == 1)
                {
                    if(modAmount > 0)
                        SVEEffectPool.Instance.TriggerPendingEffects<SveOnGainDefenseTrigger>(gameState, card, card.ownerPlayer, _ => true, executeConfirmationTiming: false);
                    else
                        SVEEffectPool.Instance.TriggerPendingEffects<SveOnLoseDefenseTrigger>(gameState, card, card.ownerPlayer, _ => true, executeConfirmationTiming: false);
                }
            }
        }

        private bool DestroyZeroDefenseFollower(NetworkIdentity playerNetId, RuntimeCard card)
        {
            PlayerInfo player = GetPlayerInfo(playerNetId);
            if(!card.IsFollowerOrEvolvedFollower() || !player.namedZones[SVEProperties.Zones.Field].cards.Contains(card) || card.namedStats[SVEProperties.CardStats.Defense].effectiveValue > 0)
                return false;

            SendToCemetery(playerNetId, card, SVEProperties.Zones.Field, isDestroy: true);
            return true;
        }

        #endregion

        // ------------------------------

        #region Keywords (& Counters)

        public void ApplyKeywordToCard(RuntimeCard card, int type, int value, bool adding)
        {
            if(adding)
            {
                // Handle giving "Lose All Abilities"
                if(GameManager.Instance.config.keywords?[type]?.values?[value]?.value?.Equals(SVEProperties.PassiveAbilities.LostAllAbilities) ?? false)
                {
                    foreach(RuntimeKeyword keyword in card.keywords)
                        card.RemoveKeyword(keyword.keywordId, keyword.valueId);
                    if(isPlayerEffectSolver)
                    {
                        SVEEffectPool.Instance.UnregisterPassiveAbilities(card);
                        SVEEffectPool.Instance.RemovePassivesFromCard(card);
                    }
                }

                card.AddKeyword(type, value);
            }
            else
            {
                card.RemoveKeyword(type, value);
            }
        }

        #endregion

        // ------------------------------

        #region Serve & Race

        public void ServeCard(NetworkIdentity playerNetId, RuntimeCard card, RuntimeCard[] carrots, bool useEvolvePoint, int serveCount = 1)
        {
            PlayerInfo player = GetPlayerInfo(playerNetId);
            if(player == null)
                return;

            // Move cards
            RuntimeZone evolve = player.namedZones[SVEProperties.Zones.EvolveDeck];
            RuntimeZone field = player.namedZones[SVEProperties.Zones.Field];
            foreach(RuntimeCard carrot in carrots)
            {
                evolve.RemoveCard(carrot);
                field.AddCard(carrot);
            }
            // TODO - support for more than one attached card
            if(card.namedStats.TryGetValue(SVEProperties.CardStats.AttachedCardInstanceIDs, out Stat attachedCardInfo))
                attachedCardInfo.baseValue = carrots[0].instanceId;
            else
                Debug.LogError($"Failed to get attached card instance ID value for card (instance id {card.instanceId})");

            // Pay cost
            int playPointCost = Mathf.Max(serveCount - (useEvolvePoint ? 1 : 0), 0);
            player.namedStats[SVEProperties.PlayerStats.PlayPoints].baseValue -= playPointCost;
            player.namedStats[SVEProperties.PlayerStats.EvolutionPoints].baseValue -= useEvolvePoint ? 1 : 0;

            // Update card info
            foreach(RuntimeCard carrot in carrots)
            {
                carrot.namedStats[SVEProperties.CardStats.FaceUp].baseValue = 1;
            }
        }

        public void RaceCard(NetworkIdentity playerNetId, RuntimeCard card, int count = 1)
        {
            PlayerInfo player = GetPlayerInfo(playerNetId);
            if(player == null)
                return;

            // Update card info
            ApplyKeywordToCard(card, KeywordUtilities.Rush.Id, KeywordUtilities.Rush.Value, true);
            ApplyKeywordToCard(card, KeywordUtilities.IsRacing.Id, KeywordUtilities.IsRacing.Value, true);

            // Effect triggers
            if(isPlayerEffectSolver && playerNetId.isLocalPlayer)
            {
                for(int i = 0; i < count; i++)
                {
                    SVEEffectPool.Instance.TriggerPendingEffects<SveOnRaceTrigger>(gameState, card, player, _ => true, false);
                    SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnOtherRaceTrigger>(gameState, card, SVEProperties.Zones.Field, player.namedZones[SVEProperties.Zones.Field], player,
                        x => x.MatchesFilter(card), false);
                }
                SVEEffectPool.Instance.CmdExecuteConfirmationTiming();
            }
        }

        #endregion

        // ------------------------------

        #region Player Stats

        public void AddLeaderDefense(PlayerInfo player, int amount, SVEProperties.StatModifierType modifierType)
        {
            if(amount < 0 && modifierType.HasFlag(SVEProperties.StatModifierType.Damage))
            {
                // note to self - damage is adding a negative value to the stat, so math needs to be inverted
                RuntimeCard leaderCard = player.namedZones[SVEProperties.Zones.Leader].cards[0];
                amount += leaderCard.GetDamageModifierAmount(SVEProperties.DamageModifier.DamageReduction);
                if(modifierType == SVEProperties.StatModifierType.AbilityDamage)
                    amount += leaderCard.GetDamageModifierAmount(SVEProperties.DamageModifier.DamageReductionAbilities);
                amount += leaderCard.GetDamageModifierAmount(SVEProperties.DamageModifier.TakeReducedDamage);
                amount -= leaderCard.GetDamageModifierAmount(SVEProperties.DamageModifier.TakeIncreasedDamage);
                amount = Mathf.Min(amount, 0);

                int damageCap = leaderCard.GetDamageModifierAmount(SVEProperties.DamageModifier.DamageCap, defaultValue: -1);
                if(damageCap >= 0)
                    amount = Mathf.Max(amount, -damageCap);

                Stat stat = player.namedStats[SVEProperties.PlayerStats.MinusNextLeaderDamage];
                while(stat.baseValue > 0)
                {
                    int reduction = stat.baseValue % 100;
                    stat.baseValue /= 100;
                    int reducedAmount = Mathf.Clamp(amount + reduction, amount, 0);
                    if(isPlayerEffectSolver)
                        Debug.Log($"Reduced leader damage by {reduction}, from {-amount} to {reducedAmount}");
                    amount = reducedAmount;
                }
            }

            player.namedStats[SVEProperties.PlayerStats.Defense].baseValue += amount;
            if(isPlayerEffectSolver && player.netId.isLocalPlayer)
            {
                if(amount > 0)
                    SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnLeaderGainDefenseTrigger>(gameState, player.namedZones[SVEProperties.Zones.Leader].cards[0],
                        SVEProperties.Zones.Leader, player.namedZones[SVEProperties.Zones.Field], player, _ => true, false);
                else if(amount < 0)
                {
                    SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnLeaderLoseDefenseTrigger>(gameState, player.namedZones[SVEProperties.Zones.Leader].cards[0],
                        SVEProperties.Zones.Leader, player.namedZones[SVEProperties.Zones.Field], player, _ => true, false);
                    // damage types
                    if(modifierType.HasFlag(SVEProperties.StatModifierType.Damage))
                    {
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnLeaderTakeDamageTrigger>(gameState, player.namedZones[SVEProperties.Zones.Leader].cards[0],
                            SVEProperties.Zones.Leader, player.namedZones[SVEProperties.Zones.Field], player, _ => true, false);
                        if(modifierType.HasFlag(SVEProperties.StatModifierType.CombatDamage))
                            SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnLeaderTakeCombatDamageTrigger>(gameState, player.namedZones[SVEProperties.Zones.Leader].cards[0],
                                SVEProperties.Zones.Leader, player.namedZones[SVEProperties.Zones.Field], player, _ => true, false);
                        else if(modifierType.HasFlag(SVEProperties.StatModifierType.AbilityDamage))
                            SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnLeaderTakeAbilityDamageTrigger>(gameState, player.namedZones[SVEProperties.Zones.Leader].cards[0],
                                SVEProperties.Zones.Leader, player.namedZones[SVEProperties.Zones.Field], player, _ => true, false);
                    }
                }
            }
        }

        public void MinusNextLeaderDamage(PlayerInfo player, int amount)
        {
            Stat stat = player.namedStats[SVEProperties.PlayerStats.MinusNextLeaderDamage];
            stat.baseValue = (stat.baseValue * 100) + Mathf.Clamp(amount, 0, 99);
        }

        public void AddEvolvePoints(PlayerInfo player, int amount)
        {
            player.namedStats[SVEProperties.PlayerStats.EvolutionPoints].baseValue += amount;
        }

        #endregion

        // ------------------------------

        #region Effect Costs

        public void PayAbilityCosts(PlayerInfo player, RuntimeCard card, List<Cost> costs, PaidCostData costData, List<RuntimeCard> additionalRuntimeCardData = null)
        {
            foreach(Cost cost in costs)
            {
                switch(cost)
                {
                    case EvolvePointCost epCost:
                        player.namedStats[SVEProperties.PlayerStats.EvolutionPoints].baseValue -= SVEFormulaParser.ParseValue(epCost.amount);
                        break;
                    case EngageSelfCost:
                        EngageCard(card);
                        break;
                    case LeaderDefenseCost leaderDefCost:
                        AddLeaderDefense(player, -SVEFormulaParser.ParseValue(leaderDefCost.amount), SVEProperties.StatModifierType.StatChange);
                        break;
                }
            }
            player.namedStats[SVEProperties.PlayerStats.PlayPoints].baseValue -= costData.PlayPoints;

            // Counters
            RemoveCounterData[] countersToRemove = costData.CountersToRemove;
            for(int i = 0; i < countersToRemove.Length; i++)
            {
                RuntimeCard targetCard = player.namedZones[countersToRemove[i].cardZone].cards.FirstOrDefault(x => x.instanceId == countersToRemove[i].cardInstanceId);
                int targetAmount = countersToRemove[i].keywordValue - countersToRemove[i].amount;
                targetCard.SetCounterAmount((SVEProperties.Counters)countersToRemove[i].keywordType, targetAmount);
            }

            // Engage
            int[] cardInstanceIdsToEngage = costData.EngagedCardsInstanceIds;
            for(int i = 0; i < cardInstanceIdsToEngage.Length; i++)
            {
                RuntimeCard targetCard = player.namedZones[SVEProperties.Zones.Field].cards.FirstOrDefault(x => x.instanceId == cardInstanceIdsToEngage[i]);
                EngageCard(targetCard);
            }

            // Move cards (move data + fuse)
            MoveCardToZoneData[] cardsToMove = costData.CardsToMove.Concat(costData.FusedCards).ToArray();
            for(int i = 0; i < cardsToMove.Length; i++)
            {
                RuntimeCard cardToMove = player.namedZones[cardsToMove[i].startZone].cards.FirstOrDefault(x => x.instanceId == cardsToMove[i].cardInstanceId);
                cardToMove ??= additionalRuntimeCardData?.FirstOrDefault(x => x.instanceId == cardsToMove[i].cardInstanceId);
                switch(cardsToMove[i].endZone)
                {
                    case SVEProperties.Zones.ExArea:
                        SendCardToExArea(player, cardToMove, cardsToMove[i].startZone);
                        break;
                    case SVEProperties.Zones.Cemetery:
                        SendToCemetery(player.netId, cardToMove, cardsToMove[i].startZone);
                        break;
                    case SVEProperties.Zones.Banished:
                        BanishCard(player.netId, cardToMove, cardsToMove[i].startZone);
                        break;
                    case SVEProperties.Zones.Hand:
                        ReturnCardToHand(player, cardToMove, cardsToMove[i].startZone);
                        break;
                    case SVEProperties.Zones.Deck:
                        SendCardToBottomDeck(player, cardToMove, cardsToMove[i].startZone);
                        break;
                }
            }

            // Shuffle
            if(costData.ShuffleDeck)
                ShuffleDeck(player.netId, out _);

            // Effect triggers
            if(isPlayerEffectSolver && player.netId.isLocalPlayer)
            {
                // Fuse triggers
                List<RuntimeCard> fusedRuntimeCards = costData.FusedCards.Select(x => CardManager.Instance.GetRuntimeCardByInstanceId(x.cardInstanceId)).ToList();

                SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnPlayCardOrFuseTrigger>(gameState, card, SVEProperties.Zones.Field,
                    player.namedZones[SVEProperties.Zones.Field], player, x => fusedRuntimeCards.Any(x.MatchesFilter), false);
                SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnPlayCardOrFuseFromExTrigger>(gameState, card, SVEProperties.Zones.Field,
                    player.namedZones[SVEProperties.Zones.ExArea], player, x => fusedRuntimeCards.Any(x.MatchesFilter), false);
                foreach(RuntimeCard fusedCard in fusedRuntimeCards)
                    SVEEffectPool.Instance.TriggerPendingEffects<SveOnThisFusedTrigger>(gameState, fusedCard, fusedCard.ownerPlayer, x => x.MatchesFilter(card), false);

                // Move card triggers
                foreach(MoveCardToZoneData moveData in cardsToMove)
                {
                    RuntimeCard movedCard = CardManager.Instance.GetRuntimeCardByInstanceId(moveData.cardInstanceId);
                    SVEEffectPool.Instance.TriggerPendingEffects<SveOnDiscardedByAbilityTrigger>(gameState, movedCard, card.ownerPlayer, x => x.MatchesFilter(card), false);
                }
            }
        }

        #endregion

        // ------------------------------

        #region Other

        public void OnCardsSelectedForAbility(PlayerInfo player, List<RuntimeCard> cards, bool executeConfirmationTiming = false)
        {
            if(isPlayerEffectSolver && player.netId.isLocalPlayer)
            {
                foreach(RuntimeCard card in cards)
                    SVEEffectPool.Instance.TriggerPendingEffects<SveOnSelectedForAbilityTrigger>(gameState, card, player, _ => true, executeConfirmationTiming: executeConfirmationTiming);
            }
        }

        public new int GetRandomNumber(int min, int max) => rng.Next(min, max);

        public void TriggerDiceRollEffectTriggers(PlayerInfo player, in int[] diceRollResults)
        {
            if(!isPlayerEffectSolver || !player.netId.isLocalPlayer)
                return;
            RuntimeCard sourceCardForTrigger = player.namedZones[SVEProperties.Zones.Leader].cards[0];
            RuntimeZone field = player.namedZones[SVEProperties.Zones.Field];
            for(int i = 0; i < diceRollResults.Length; i++)
            {
                SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnRollDieTrigger>(gameState, sourceCardForTrigger,
                    SVEProperties.Zones.Leader, field, player, _ => true, false);
                switch(diceRollResults[i])
                {
                    case 1:
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnRollDie1Trigger>(gameState, sourceCardForTrigger,
                            SVEProperties.Zones.Leader, field, player, _ => true, false);
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnRollDieNot6Trigger>(gameState, sourceCardForTrigger,
                            SVEProperties.Zones.Leader, field, player, _ => true, false);
                        break;
                    case 2:
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnRollDie2Trigger>(gameState, sourceCardForTrigger,
                            SVEProperties.Zones.Leader, field, player, _ => true, false);
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnRollDieNot6Trigger>(gameState, sourceCardForTrigger,
                            SVEProperties.Zones.Leader, field, player, _ => true, false);
                        break;
                    case 3:
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnRollDie3Trigger>(gameState, sourceCardForTrigger,
                            SVEProperties.Zones.Leader, field, player, _ => true, false);
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnRollDieNot6Trigger>(gameState, sourceCardForTrigger,
                            SVEProperties.Zones.Leader, field, player, _ => true, false);
                        break;
                    case 4:
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnRollDie4Trigger>(gameState, sourceCardForTrigger,
                            SVEProperties.Zones.Leader, field, player, _ => true, false);
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnRollDieNot6Trigger>(gameState, sourceCardForTrigger,
                            SVEProperties.Zones.Leader, field, player, _ => true, false);
                        break;
                    case 5:
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnRollDie5Trigger>(gameState, sourceCardForTrigger,
                            SVEProperties.Zones.Leader, field, player, _ => true, false);
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnRollDieNot6Trigger>(gameState, sourceCardForTrigger,
                            SVEProperties.Zones.Leader, field, player, _ => true, false);
                        break;
                    case 6:
                        SVEEffectPool.Instance.TriggerPendingEffectsForOtherCardsInZone<SveOnRollDie6Trigger>(gameState, sourceCardForTrigger,
                            SVEProperties.Zones.Leader, field, player, _ => true, false);
                        break;
                }
            }
        }

        #endregion
    }
}
