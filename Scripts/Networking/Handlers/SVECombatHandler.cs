using CCGKit;
using Mirror;
using UnityEngine;

namespace SVESimulator
{
    public class SVECombatHandler : SVEServerHandlerBase
    {
        #region Initialization

        public SVECombatHandler(Server server) : base(server) { }

        public override void RegisterNetworkHandlers()
        {
            // Attack handling
            NetworkServer.RegisterHandler<LocalDeclareAttackMessage>(OnDeclareAttack);
            NetworkServer.RegisterHandler<LocalAttackFollowerMessage>(OnAttackFollower);
            NetworkServer.RegisterHandler<LocalAttackLeaderMessage>(OnAttackLeader);

            // Stat handling
            NetworkServer.RegisterHandler<LocalReserveCardMessage>(OnReserveCard);
            NetworkServer.RegisterHandler<LocalEngageCardMessage>(OnEngageCard);
            NetworkServer.RegisterHandler<LocalSetCardStatMessage>(OnSetCardStat);
            NetworkServer.RegisterHandler<LocalCardStatModifierMessage>(OnApplyCardStatModifier);

            // Keyword handling
            NetworkServer.RegisterHandler<LocalApplyKeywordMessage>(OnApplyKeyword);

            // Player stats
            NetworkServer.RegisterHandler<LocalAddLeaderDefenseMessage>(OnAddLeaderDefense);
            NetworkServer.RegisterHandler<LocalMinusNextLeaderDamageMessage>(OnMinusNextLeaderDamage);
            NetworkServer.RegisterHandler<LocalAddEvolvePointsMessage>(OnAddEvolvePoints);
        }

        public override void UnregisterNetworkHandlers()
        {
            // Attack handling
            NetworkServer.UnregisterHandler<LocalDeclareAttackMessage>();
            NetworkServer.UnregisterHandler<LocalAttackFollowerMessage>();
            NetworkServer.UnregisterHandler<LocalAttackLeaderMessage>();

            // Stat handling
            NetworkServer.UnregisterHandler<LocalReserveCardMessage>();
            NetworkServer.UnregisterHandler<LocalEngageCardMessage>();
            NetworkServer.UnregisterHandler<LocalSetCardStatMessage>();
            NetworkServer.UnregisterHandler<LocalCardStatModifierMessage>();

            // Keyword handling
            NetworkServer.UnregisterHandler<LocalApplyKeywordMessage>();

            // Player stats
            NetworkServer.UnregisterHandler<LocalAddLeaderDefenseMessage>();
            NetworkServer.UnregisterHandler<LocalMinusNextLeaderDamageMessage>();
            NetworkServer.UnregisterHandler<LocalAddEvolvePointsMessage>();
        }

        #endregion

        // ------------------------------

        #region Attack Handling

        private void OnDeclareAttack(NetworkConnection conn, LocalDeclareAttackMessage msg)
        {
            PlayerInfo attackingPlayer = server.gameState.players.Find(x => x.netId == msg.playerNetId);
            PlayerInfo defendingPlayer = server.gameState.players.Find(x => x.netId != msg.playerNetId);
            RuntimeCard attacker = attackingPlayer.namedZones[SVEProperties.Zones.Field].cards.Find(x => x.instanceId == msg.attackerInstanceId);
            RuntimeCard defender = msg.defenderInstanceId > -1
                ? defendingPlayer.namedZones[SVEProperties.Zones.Field].cards.Find(x => x.instanceId == msg.defenderInstanceId)
                : null;
            Debug.Assert(attacker != null);

            OpponentDeclareAttackMessage oppAtkMsg = new()
            {
                playerNetId = msg.playerNetId,
                attackerInstanceId = msg.attackerInstanceId,
                defenderInstanceId = msg.defenderInstanceId
            };
            server.SafeSendToClient(server.gameState.currentOpponent, oppAtkMsg);
            (server.effectSolver as SVEEffectSolver).DeclareAttack(attackingPlayer.netId, attacker, defender, msg.isAttackingLeader);
        }

        private void OnAttackFollower(NetworkConnection conn, LocalAttackFollowerMessage msg)
        {
            if(conn.identity.netId != server.gameState.currentPlayer.connectionId)
            {
                return;
            }

            PlayerInfo attackingPlayer = server.gameState.players.Find(x => x.netId == msg.attackingPlayerNetId);
            PlayerInfo defendingPlayer = server.gameState.players.Find(x => x.netId != msg.attackingPlayerNetId);
            RuntimeCard attackingCard = attackingPlayer.namedZones[SVEProperties.Zones.Field].cards.Find(x => x.instanceId == msg.attackerInstanceId);
            RuntimeCard defendingCard = defendingPlayer.namedZones[SVEProperties.Zones.Field].cards.Find(x => x.instanceId == msg.defenderInstanceId);

            Debug.Assert(attackingCard != null);
            Debug.Assert(defendingCard != null);
            OpponentAttackFollowerMessage oppAtkMsg = new()
            {
                attackingPlayerNetId = msg.attackingPlayerNetId,
                attackingCard = NetworkingUtils.GetNetCard(attackingCard),
                defendingCard = NetworkingUtils.GetNetCard(defendingCard)
            };
            server.SafeSendToClient(server.gameState.currentOpponent, oppAtkMsg);
            (server.effectSolver as SVEEffectSolver).FightFollower(msg.attackingPlayerNetId, attackingCard, defendingCard);
        }

        private void OnAttackLeader(NetworkConnection conn, LocalAttackLeaderMessage msg)
        {
            if(conn.identity.netId != server.gameState.currentPlayer.connectionId)
            {
                return;
            }

            PlayerInfo attackingPlayer = server.gameState.players.Find(x => x.netId == msg.playerNetId);
            PlayerInfo defendingPlayer = server.gameState.players.Find(x => x.netId != msg.playerNetId);
            RuntimeCard attackingCard = attackingPlayer.namedZones[SVEProperties.Zones.Field].cards.Find(x => x.instanceId == msg.attackerInstanceId);

            Debug.Assert(attackingCard != null);
            OpponentAttackLeaderMessage oppAtkMsg = new()
            {
                playerNetId = msg.playerNetId,
                attackingCard = NetworkingUtils.GetNetCard(attackingCard)
            };
            server.SafeSendToClient(server.gameState.currentOpponent, oppAtkMsg);
            (server.effectSolver as SVEEffectSolver).FightLeader(attackingPlayer.netId, attackingCard, defendingPlayer);
        }

        #endregion

        // ------------------------------

        #region Stat Handling

        private void OnReserveCard(NetworkConnection conn, LocalReserveCardMessage msg)
        {
            PlayerInfo player = GetPlayerInfo(msg.playerNetId, msg.isOpponentCard);
            RuntimeCard card = player.namedZones[SVEProperties.Zones.Field].cards.Find(x => x.instanceId == msg.cardInstanceId);
            Debug.Assert(card != null);

            OpponentReserveCardMessage oppMsg = new()
            {
                playerNetId = msg.playerNetId,
                isOpponentCard = msg.isOpponentCard,
                card = NetworkingUtils.GetNetCard(card)
            };
            server.SafeSendToClient(server.gameState.currentOpponent, oppMsg);
            (server.effectSolver as SVEEffectSolver).ReserveCard(card);
        }

        private void OnEngageCard(NetworkConnection conn, LocalEngageCardMessage msg)
        {
            PlayerInfo player = GetPlayerInfo(msg.playerNetId, msg.isOpponentCard);
            RuntimeCard card = player.namedZones[SVEProperties.Zones.Field].cards.Find(x => x.instanceId == msg.cardInstanceId);
            Debug.Assert(card != null);

            OpponentEngageCardMessage oppMsg = new()
            {
                playerNetId = msg.playerNetId,
                isOpponentCard = msg.isOpponentCard,
                card = NetworkingUtils.GetNetCard(card)
            };
            server.SafeSendToClient(server.gameState.currentOpponent, oppMsg);
            (server.effectSolver as SVEEffectSolver).EngageCard(card);
        }

        private void OnSetCardStat(NetworkConnection conn, LocalSetCardStatMessage msg)
        {
            PlayerInfo player = GetPlayerInfo(msg.playerNetId, msg.isOpponentCard);
            RuntimeCard card = player.GetCardOnFieldOrEXArea(msg.cardInstanceId);
            Debug.Assert(card != null);

            OpponentSetCardStatMessage oppMsg = new()
            {
                playerNetId = msg.playerNetId,
                isOpponentCard = msg.isOpponentCard,
                cardInstanceId = msg.cardInstanceId,
                statId = msg.statId,
                value = msg.value
            };
            server.SafeSendToClient(server.gameState.currentOpponent, oppMsg);
            (server.effectSolver as SVEEffectSolver).SetCardStat(card, msg.statId, msg.value);
        }

        private void OnApplyCardStatModifier(NetworkConnection conn, LocalCardStatModifierMessage msg)
        {
            PlayerInfo player = GetPlayerInfo(msg.playerNetId, msg.isOpponentCard);
            RuntimeCard card = player.GetCardOnFieldOrEXArea(msg.cardInstanceId);
            Debug.Assert(card != null, $"ApplyCardStatModifier: Failed to find {(msg.isOpponentCard ? "opponent" : "player")}'s card with ID {msg.cardInstanceId}.");

            OpponentCardStatModifierMessage oppMsg = new()
            {
                playerNetId = msg.playerNetId,
                isOpponentCard = msg.isOpponentCard,
                cardInstanceId = msg.cardInstanceId,
                statId = msg.statId,
                value = msg.value,
                addingNewModifier = msg.addingNewModifier,
                duration = msg.duration,
                modifierType = msg.modifierType
            };
            server.SafeSendToClient(server.gameState.currentOpponent, oppMsg);
            (server.effectSolver as SVEEffectSolver).ApplyCardStatModifier(card, msg.statId, msg.value, msg.addingNewModifier, msg.duration, msg.modifierType);
        }

        #endregion

        // ------------------------------

        #region Keyword Handling

        private void OnApplyKeyword(NetworkConnection conn, LocalApplyKeywordMessage msg)
        {
            PlayerInfo player = GetPlayerInfo(msg.playerNetId, msg.isOpponentCard);
            RuntimeCard card = player.namedZones[SVEProperties.Zones.Field].cards.Find(x => x.instanceId == msg.cardInstanceId);
            card ??= player.namedZones[SVEProperties.Zones.ExArea].cards.Find(x => x.instanceId == msg.cardInstanceId);
            card ??= player.namedZones[SVEProperties.Zones.Leader].cards.Find(x => x.instanceId == msg.cardInstanceId);
            if(card == null && !msg.adding) // catch for if trying to remove a keyword from a card that has already left the field
                return;
            Debug.Assert(card != null);

            OpponentApplyKeywordMessage oppMsg = new()
            {
                playerNetId = msg.playerNetId,
                isOpponentCard = msg.isOpponentCard,
                cardInstanceId = msg.cardInstanceId,
                keywordType = msg.keywordType,
                keywordValue = msg.keywordValue,
                adding = msg.adding,
            };
            server.SafeSendToClient(server.gameState.currentOpponent, oppMsg);
            (server.effectSolver as SVEEffectSolver).ApplyKeywordToCard(card, msg.keywordType, msg.keywordValue, msg.adding);
        }

        #endregion

        // ------------------------------

        #region Player Stats

        private void OnAddLeaderDefense(NetworkConnection conn, LocalAddLeaderDefenseMessage msg)
        {
            PlayerInfo targetPlayer = server.gameState.players.Find(x => x.netId == msg.targetPlayer);

            OpponentAddLeaderDefenseMessage addDefMsg = new()
            {
                playerNetId = msg.playerNetId,
                targetPlayer = msg.targetPlayer,
                amount = msg.amount,
                modifierType = msg.modifierType
            };
            server.SafeSendToClient(server.gameState.currentOpponent, addDefMsg);
            (server.effectSolver as SVEEffectSolver).AddLeaderDefense(targetPlayer, msg.amount, msg.modifierType);
        }

        private void OnMinusNextLeaderDamage(NetworkConnection conn, LocalMinusNextLeaderDamageMessage msg)
        {
            PlayerInfo targetPlayer = server.gameState.players.Find(x => x.netId == msg.targetPlayer);

            OpponentMinusNextLeaderDamageMessage minusDamageMsg = new()
            {
                playerNetId = msg.playerNetId,
                targetPlayer = msg.targetPlayer,
                amount = msg.amount
            };
            server.SafeSendToClient(server.gameState.currentOpponent, minusDamageMsg);
            (server.effectSolver as SVEEffectSolver).MinusNextLeaderDamage(targetPlayer, msg.amount);
        }

        private void OnAddEvolvePoints(NetworkConnection conn, LocalAddEvolvePointsMessage msg)
        {
            PlayerInfo player = GetPlayerInfo(msg.playerNetId);

            OpponentAddEvolvePointsMessage addEvolvePointsMsg = new()
            {
                playerNetId = msg.playerNetId,
                targetPlayer = msg.targetPlayer,
                amount = msg.amount
            };
            server.SafeSendToClient(server.gameState.currentOpponent, addEvolvePointsMsg);
            (server.effectSolver as SVEEffectSolver).AddEvolvePoints(player, msg.amount);
        }

        #endregion
    }
}
