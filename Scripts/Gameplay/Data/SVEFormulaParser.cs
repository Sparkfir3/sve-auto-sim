using System;
using System.Collections.Generic;
using System.Linq;
using CCGKit;
using Sparkfire.Utility;
using UnityEngine;

namespace SVESimulator
{
    public static class SVEFormulaParser
    {
        #region Enums

        public enum CardFilterSetting
        {
            // Card Type
            Follower,
            Evolved,
            Token,
            Spell,
            Amulet,
            AdvancedCard,
            Crest,

            // Card Properties
            Trait,
            Keyword,
            Counter,
            Name,
            NameContains,
            NameXor,
            Class,
            ClassXor,

            // Card Stats
            Attack,
            Defense,
            EvolveCost,
            PlayPointCost,
            PlayPointCostXor,
            PlayPointCostSum,
            PlayPointCostSumCurrent, // internal data
            Reserved,
            Engaged,
            Racing,

            // Other
            Advanced,
            InstanceID,
            ExcludeSelf,
            FilterOr,
            MinMaxCount,
        }

        private enum FormulaType
        {
            None,

            // Player Info
            Combo,
            Spellchain,
            Overflow,
            Necrocharge,
            Sanguine,
            IsTurnPlayer,

            // Card Properties
            Trait,
            Keyword,
            Counter,
            Name,
            Class,
            CardFilter,

            // Card Stats
            Attack,
            Defense,
            PlayPointCost,
            EvolveCost,

            // Arithmetic
            Addition,
            Subtraction,
            Multiplication,
            Division,
            Modulus,
            Equals,
            GreaterThan,
            LessThan,
            BooleanOr,
            BooleanAnd,
            Conditional,

            // Other
            InstanceID,
            MinMaxCount,
        }

        #endregion

        // ------------------------------

        #region Parse Value

        public static int ParseValue(in string formula, in PlayerController player, in CardObject card) => ParseValue(formula, player, card.RuntimeCard);
        public static int ParseValue(in string formula, in PlayerController player, int cardInstanceId, string cardZone)
            => ParseValue(formula, player, player ? player.GetPlayerInfo().namedZones[cardZone].cards.FirstOrDefault(x => x.instanceId == cardInstanceId) : null);
        public static int ParseValue(in string formula, in PlayerController player = null, in RuntimeCard card = null)
        {
            if(formula.IsNullOrWhiteSpace())
                return 0;

            // Parse left hand side
            int leftHandValue, nextIndex;
            if(formula[0] == '[')
            {
                leftHandValue = ParseValue(formula.TextInsideBrackets(out _, out nextIndex), player, card);
                nextIndex++;
            }
            else
            {
                leftHandValue = ParseFormulaInt(formula, 0, out nextIndex, player, card);
            }
            if(nextIndex >= formula.Length)
                return leftHandValue;

            // Get Operator
            while(formula[nextIndex] == ' ')
                nextIndex++;
            FormulaType formulaType = formula[nextIndex++] switch
            {
                // Player Info
                'c' => FormulaType.Combo,
                's' => FormulaType.Spellchain,
                'o' => FormulaType.Overflow,
                'n' => FormulaType.Necrocharge,
                'g' => FormulaType.Sanguine,
                't' => FormulaType.IsTurnPlayer,

                // Card Info
                '~' => FormulaType.CardFilter,

                // Arithmetic
                '+' => FormulaType.Addition,
                '-' => FormulaType.Subtraction,
                '*' => FormulaType.Multiplication,
                '/' => FormulaType.Division,
                '%' => FormulaType.Modulus,
                '=' => FormulaType.Equals,
                '>' => FormulaType.GreaterThan,
                '<' => FormulaType.LessThan,
                '|' => FormulaType.BooleanOr,
                '&' => FormulaType.BooleanAnd,
                '?' => FormulaType.Conditional,
                _ => FormulaType.None
            };

            // Check non-arithmetic operator
            switch(formulaType)
            {
                case FormulaType.None:
                    return leftHandValue;

                // Player Info
                case FormulaType.Combo:
                case FormulaType.Spellchain:
                case FormulaType.Necrocharge:
                    nextIndex++; // Move past open parentheses
                    int neededValue = ParseFormulaInt(formula, nextIndex, out nextIndex);
                    int comparedValue = player
                        ? formulaType switch
                        {
                            FormulaType.Combo => player.Combo,
                            FormulaType.Spellchain => player.Spellchain,
                            FormulaType.Necrocharge => player.Necrocharge,
                            _ => 0
                        }
                        : 0;
                    if(comparedValue < neededValue)
                        return leftHandValue;
                    nextIndex++; // Move past close parentheses
                    break;
                case FormulaType.Overflow:
                    if(!player || !player.Overflow)
                        return leftHandValue;
                    break;
                case FormulaType.Sanguine:
                    if(!player || !player.Sanguine)
                        return leftHandValue;
                    break;
                case FormulaType.IsTurnPlayer:
                    if(!player || !player.isActivePlayer)
                        return leftHandValue;
                    break;

                // Card Info
                case FormulaType.CardFilter:
                    var filter = ParseCardFilterFormula(formula[nextIndex..].TextInsideParentheses(out _, out int filterCloseIndex));
                    if(card == null || !filter.MatchesCard(card))
                        return leftHandValue;
                    nextIndex += filterCloseIndex + 1; // Move past parentheses content + close parentheses
                    break;

                // Other
                case FormulaType.Conditional:
                    int conditionalCheck = ParseValue(formula[nextIndex..].TextInsideParentheses(out _, out int conditionalCloseIndex), player, card);
                    if(conditionalCheck <= 0)
                        return leftHandValue;
                    nextIndex += conditionalCloseIndex + 1; // Move past parentheses content + close parentheses
                    break;
            }
            while(nextIndex < formula.Length && formula[nextIndex] == ' ')
                nextIndex++;

            // Parse right hand side
            int rightHandValue = nextIndex < formula.Length && formula[nextIndex] == '['
                ? ParseValue(formula.TextInsideBrackets(out _, out int lastIndex), player, card)
                : ParseFormulaInt(formula, nextIndex, out lastIndex, player, card);
            if(nextIndex == lastIndex && rightHandValue == 0)
                rightHandValue = 1; // default to 1 if right hand side is blank
            return formulaType switch
            {
                FormulaType.Addition =>         leftHandValue + rightHandValue,
                FormulaType.Subtraction =>      leftHandValue - rightHandValue,
                FormulaType.Multiplication =>   leftHandValue * rightHandValue,
                FormulaType.Division =>         leftHandValue / rightHandValue,
                FormulaType.Modulus =>          leftHandValue % rightHandValue,
                FormulaType.Equals =>           leftHandValue == rightHandValue ? 1 : 0,
                FormulaType.GreaterThan =>      leftHandValue > rightHandValue ? 1 : 0,
                FormulaType.LessThan =>         leftHandValue < rightHandValue ? 1 : 0,
                FormulaType.BooleanOr =>        leftHandValue > 0 || rightHandValue > 0 ? 1 : 0,
                FormulaType.BooleanAnd =>       leftHandValue > 0 && rightHandValue > 0 ? 1 : 0,
                _ =>                            rightHandValue
            };
        }

        public static bool ParseValueAsCondition(in string formula, PlayerController player = null, CardObject card = null) => ParseValueAsCondition(formula, player, card ? card.RuntimeCard : null);
        public static bool ParseValueAsCondition(in string formula, PlayerController player = null, RuntimeCard card = null)
        {
            if(formula.IsNullOrWhiteSpace())
                return true;
            return ParseValue(formula, player, card) > 0;
        }

        public static void ParseValueAsMinMax(in string formula, PlayerController player, out int min, out int max) => ParseValueAsMinMax(formula, player, null, out min, out max);
        public static void ParseValueAsMinMax(in string formula, PlayerController player, RuntimeCard card, out int min, out int max)
        {
            if(formula.IsNullOrWhiteSpace())
            {
                min = max = 0;
            }
            else if(formula.Trim().StartsWith("m("))
            {
                var minMaxFormula = ParseCardFilterFormula(formula);
                ParseMinMaxCount(minMaxFormula[CardFilterSetting.MinMaxCount], player, card, out min, out max);
            }
            else
            {
                min = max = ParseValue(formula, player, card);
            }
        }

        public static void ParseMinMaxCount(in string formula, out int min, out int max) => ParseMinMaxCount(formula, null, null, out min, out max);
        public static void ParseMinMaxCount(in string formula, PlayerController player, RuntimeCard card, out int min, out int max)
        {
            string[] substrings = formula.Split(',');
            Debug.Assert(substrings.Length == 2, $"Tried to parse invalid min max formula: {formula}");
            min = ParseValue(substrings[0].Trim(), player, card);
            max = ParseValue(substrings[1].Trim(), player, card);
        }

        #endregion

        // -----

        #region Get Value (Private Functions)

        private static int ParseFormulaInt(in string formula, int startIndex, out int endIndex, in PlayerController player = null, in RuntimeCard card = null)
        {
            // Int value
            int value = 0;
            bool negative = false;
            endIndex = startIndex;
            int i;
            for(i = startIndex; i < formula.Length; i++)
            {
                endIndex = i;
                if(i == startIndex && formula[i] == '-')
                    negative = true;
                else if(CharIsInt(formula[i]))
                    value = value * 10 + CharToInt(formula[i]);
                else
                    break;
            }
            if(i == formula.Length)
                endIndex = i;
            if(endIndex > startIndex + (negative ? 1 : 0) || endIndex >= formula.Length)
                return value * (negative ? -1 : 1);

            // Dynamic game value
            bool usedPlayerReference = true;
            int indexDelta = 0;
            switch(formula[endIndex++])
            {
                // Player stats/info
                case 'C': // Combo
                    value = player ? player.Combo : 0;
                    break;
                case 'H': // Cards in hand
                    if(endIndex < formula.Length && formula[endIndex] == '(') // filter
                    {
                        Dictionary<CardFilterSetting, string> filterH = ParseCardFilterFormula(formula[endIndex..].TextInsideParentheses(out _, out indexDelta), card);
                        endIndex += indexDelta + 1; // Move past close parentheses
                        value = player ? player.ZoneController.handZone.Runtime.cards.Count(x => filterH.MatchesCard(x)) : 0;
                    }
                    else if(endIndex < formula.Length && formula[endIndex] == '^') // opponent
                    {
                        value = player ? player.OppZoneController.handZone.Runtime.numCards : 0;
                    }
                    else // player (no filter)
                    {
                        value = player ? player.ZoneController.handZone.Runtime.numCards : 0;
                    }
                    break;
                case 'L': // Leader defense
                    if(endIndex < formula.Length && formula[endIndex] == '^') // opponent
                    {
                        value = player ? player.GetOpponentInfo().namedStats[SVEProperties.PlayerStats.Defense].effectiveValue : 0;
                        endIndex++;
                    }
                    else // player
                    {
                        value = player ? player.GetPlayerInfo().namedStats[SVEProperties.PlayerStats.Defense].effectiveValue : 0;
                    }
                    break;

                // Card stats
                case 'A': // Attack
                    value = card != null ? card.namedStats[SVEProperties.CardStats.Attack].effectiveValue : 0;
                    Debug.Assert(card != null, $"Attempted to parse card's Attack for value formula {formula}, but no card was provided");
                    usedPlayerReference = false;
                    break;
                case 'D': // Defense
                    value = card != null ? card.namedStats[SVEProperties.CardStats.Defense].effectiveValue : 0;
                    Debug.Assert(card != null, $"Attempted to parse card's Defense for value formula {formula}, but no card was provided");
                    usedPlayerReference = false;
                    break;
                case 'P': // Play Point Cost
                    value = card != null && card.namedStats.TryGetValue(SVEProperties.CardStats.Cost, out Stat costStat) ? costStat.effectiveValue : 0;
                    Debug.Assert(card != null, $"Attempted to parse card's Play Point Cost for value formula {formula}, but no card was provided");
                    usedPlayerReference = false;
                    break;
                case 'r': // Counters
                    string counterName = formula[endIndex..].TextInsideParentheses(out _, out indexDelta);
                    endIndex += indexDelta + 1; // Move past close parentheses
                    SVEProperties.Counters counterType = (SVEProperties.Counters)Enum.Parse(typeof(SVEProperties.Counters), counterName);
                    value = card != null ? card.CountOfCounter(counterType) : 0;
                    Debug.Assert(card != null, $"Attempted to parse card's counters of type {counterName} for value formula {formula}, but no card was provided");
                    usedPlayerReference = false;
                    break;

                // Player zone counts
                case 'f': // Count on field matching filter
                    Dictionary<CardFilterSetting, string> filterF = ParseCardFilterFormula(formula[endIndex..].TextInsideParentheses(out _, out indexDelta), card);
                    endIndex += indexDelta + 1; // Move past close parentheses
                    value = player ? player.ZoneController.fieldZone.GetAllPrimaryCards().CountMatchingFilter(filterF) : 0;
                    break;
                case 'x': // Count in EX area matching filter
                    Dictionary<CardFilterSetting, string> filterEX = ParseCardFilterFormula(formula[endIndex..].TextInsideParentheses(out _, out indexDelta), card);
                    endIndex += indexDelta + 1; // Move past close parentheses
                    value = player ? player.ZoneController.exAreaZone.GetAllPrimaryCards().CountMatchingFilter(filterEX) : 0;
                    break;
                case 'y': // Count in cemetery matching filter
                    Dictionary<CardFilterSetting, string> filterCemetery = ParseCardFilterFormula(formula[endIndex..].TextInsideParentheses(out _, out indexDelta), card);
                    endIndex += indexDelta + 1; // Move past close parentheses
                    value = player ? player.ZoneController.cemeteryZone.AllCards.CountMatchingFilter(filterCemetery) : 0;
                    break;
                case 'b': // Count in banished matching filter
                    Dictionary<CardFilterSetting, string> filterBanished = ParseCardFilterFormula(formula[endIndex..].TextInsideParentheses(out _, out indexDelta), card);
                    endIndex += indexDelta + 1; // Move past close parentheses
                    value = player ? player.ZoneController.banishedZone.AllCards.CountMatchingFilter(filterBanished) : 0;
                    break;

                // Opponent zone counts
                case 'p': // Count on opponent's field matching filter
                    Dictionary<CardFilterSetting, string> filterP = ParseCardFilterFormula(formula[endIndex..].TextInsideParentheses(out _, out indexDelta), card);
                    endIndex += indexDelta + 1; // Move past close parentheses
                    value = player ? player.OppZoneController.fieldZone.GetAllPrimaryCards().CountMatchingFilter(filterP) : 0;
                    break;
                case 'z': // Count in opponent's cemetery matching filter
                    Dictionary<CardFilterSetting, string> filterZ = ParseCardFilterFormula(formula[endIndex..].TextInsideParentheses(out _, out indexDelta), card);
                    endIndex += indexDelta + 1; // Move past close parentheses
                    value = player ? player.OppZoneController.cemeteryZone.AllCards.CountMatchingFilter(filterZ) : 0;
                    break;

                // Other
                case '#': // Advanced stats
                    value = GetAdvancedValue(formula[endIndex..].TextInsideParentheses(out _, out indexDelta), player, card, ref usedPlayerReference);
                    endIndex += indexDelta + 1; // Move past close parentheses
                    break;
                default:
                    usedPlayerReference = false;
                    endIndex--; // offset the ++ we did at start of switch
                    break;
            }
            Debug.Assert(!usedPlayerReference || player, $"Attempted to parse formula {formula}, but no player reference was provided");

            return value * (negative ? -1 : 1);
        }

        private static int GetAdvancedValue(in string formula, in PlayerController player, in RuntimeCard card, ref bool usedPlayerReference)
        {
            if(formula.IsNullOrWhiteSpace())
                return 0;
            string[] args = formula.Split(',');
            if(args.Length == 0)
                return 0;

            args[0] = args[0].Trim().Replace("PP", "PlayPoints");
            Dictionary<CardFilterSetting, string> filter = args.Length >= 2 ? ParseCardFilterFormula(args[1]) : null;
            usedPlayerReference = true;
            switch(args[0])
            {
                // Player Info - Cards Moved/Abilities
                case "attacked":
                    return player ? GetMiscPlayerStatFromCardList(player.AdditionalStats.CardsAttackedThisTurn, filter) : 0;
                case "destroyed":
                    return player ? GetMiscPlayerStatFromCardList(player.AdditionalStats.CardsDestroyedThisTurn, filter) : 0;
                case "discard":
                case "discarded":
                    return player ? GetMiscPlayerStatFromCardList(player.AdditionalStats.CardsDiscardedThisTurn, filter) : 0;
                case "evolved":
                    return player ? GetMiscPlayerStatFromCardList(player.AdditionalStats.CardsEvolvedThisTurn, filter) : 0;
                case "leftField":
                    return player ? GetMiscPlayerStatFromCardList(player.AdditionalStats.CardsLeftFieldThisTurn, filter) : 0;
                case "returnedToHandFromField":
                    return player ? GetMiscPlayerStatFromCardList(player.AdditionalStats.CardsReturnedToHandFromField, filter) : 0;
                case "cardsPlayed":
                    return player ? GetMiscPlayerStatFromCardList(player.AdditionalStats.CardsPlayedThisTurn, filter) : 0;
                case "spellsPlayed":
                    return player ? GetMiscPlayerStatFromCardList(player.AdditionalStats.SpellsPlayedThisTurn, filter) : 0;
                case "dieRolled":
                case "diceRolled":
                    if(!player)
                        return 0;
                    int resultTarget = args.Length >= 2 && int.TryParse(args[1].Trim(), out int parsedResult) ? parsedResult : -1;
                    return resultTarget < 0 ? player.AdditionalStats.DiceRollResultsThisTurn.Count : player.AdditionalStats.DiceRollResultsThisTurn.Count(x => x == resultTarget);

                // Player Info - Stats
                case "maxPlayPoints":
                    return player ? player.GetPlayerInfo().namedStats[SVEProperties.PlayerStats.MaxPlayPoints].effectiveValue : 0;
                case "playPoints":
                case "currentPlayPoints":
                    return player ? player.GetPlayerInfo().namedStats[SVEProperties.PlayerStats.PlayPoints].effectiveValue : 0;
                case "evolvePoints":
                    return player ? player.GetPlayerInfo().namedStats[SVEProperties.PlayerStats.EvolutionPoints].effectiveValue : 0;
                case "superEvolvePoints":
                    return player ? player.GetPlayerInfo().namedStats[SVEProperties.PlayerStats.SuperEvolutionPoints].effectiveValue : 0;
                case "timesLeaderLostDefenseThisTurn":
                    return player ? player.AdditionalStats.TimesLostDefenseThisTurn : 0;
                case "timesLeaderGainedDefenseThisTurn":
                    return player ? player.AdditionalStats.TimesGainedDefenseThisTurn : 0;
                case "stacksRemovedByEarthRiteThisTurn":
                    return player ? player.AdditionalStats.StacksRemovedByEarthRiteThisTurn : 0;
                case "turnNumber":
                    return player ? player.CurrentTurnNumber : 0;

                // Opponent Player Info - Stats
                case "oppMaxPlayPoints":
                    return player ? player.GetOpponentInfo().namedStats[SVEProperties.PlayerStats.MaxPlayPoints].effectiveValue : 0;
                case "oppPlayPoints":
                case "oppCurrentPlayPoints":
                    return player ? player.GetOpponentInfo().namedStats[SVEProperties.PlayerStats.PlayPoints].effectiveValue : 0;


                // Player Zone
                case "evolveDeckFaceUp":
                    return player ? player.ZoneController.evolveDeckZone.Runtime.cards.Count(x => x.namedStats.TryGetValue(SVEProperties.CardStats.FaceUp, out Stat faceUpStat)
                        && faceUpStat.effectiveValue == 1 && (filter == null || filter.MatchesCard(x))) : 0;
                case "evolveDeckFaceDown":
                    return player ? player.ZoneController.evolveDeckZone.Runtime.cards.Count(x => x.namedStats.TryGetValue(SVEProperties.CardStats.FaceUp, out Stat faceUpStat)
                        && faceUpStat.effectiveValue == 0 && (filter == null || filter.MatchesCard(x))) : 0;

                // Card Info
                case "damageTakenThisTurn":
                    usedPlayerReference = false;
                    return (card?.namedStats?.TryGetValue(SVEProperties.CardStats.DamageTakenThisTurn, out Stat damageTakenStat) ?? false) ? damageTakenStat.effectiveValue : 0;
                case "turnsOnField":
                    usedPlayerReference = false;
                    if(card == null)
                        return 0;
                    CardObject cardObject = CardManager.Instance.GetCardByInstanceId(card.instanceId);
                    return cardObject ? cardObject.NumberOfTurnsOnBoard : -1;
                case "isOnFieldFromAbility":
                    if(card == null)
                        return 0;
                    cardObject = CardManager.Instance.GetCardByInstanceId(card.instanceId);
                    if(!cardObject || !cardObject.IsOnFieldByAbility || cardObject.CurrentZone != player.ZoneController.fieldZone)
                        return 0;
                    return 1;
                case "isOnFieldFromCemetery":
                    if(card == null)
                        return 0;
                    cardObject = CardManager.Instance.GetCardByInstanceId(card.instanceId);
                    if(!cardObject || cardObject.CurrentZone != player.ZoneController.fieldZone || cardObject.GetMostRecentZone() != player.ZoneController.cemeteryZone)
                        return 0;
                    return 1;

                // Default
                default:
                    usedPlayerReference = false;
                    return 0;
            }
        }

        private static int GetMiscPlayerStatFromCardList(in IEnumerable<PlayedCardData> cardList, Dictionary<CardFilterSetting, string> filter)
        {
            return filter == null || filter.Count == 0
                ? cardList.Count()
                : cardList.Count(x =>
                {
                    RuntimeCard card = CardManager.Instance.GetRuntimeCardByInstanceId(x.instanceId);
                    return filter.MatchesCard(card);
                });
        }

        #endregion

        // ------------------------------

        #region Parse Filter

        public static Dictionary<CardFilterSetting, string> ParseCardFilterFormula(string formula)
        {
            int nextIndex = 0;
            Dictionary<CardFilterSetting, string> filters = new();
            if(formula.IsNullOrWhiteSpace())
                return filters;

            // Shortcut handling
            formula = formula
                .Replace("#F", "F!k(Aura)")
                .Replace("#a", "!k(Aura)")
                .Replace("#e", "k(Evolve)");

            while(nextIndex < formula.Length)
            {
                string currentFilterData = null;
                if(formula[nextIndex] == '!') // Inverse
                {
                    currentFilterData = "!";
                    nextIndex++;
                }

                // ---

                // Card Type Check
                CardFilterSetting? filterSetting = formula[nextIndex] switch
                {
                    'F' => CardFilterSetting.Follower,
                    'S' => CardFilterSetting.Spell,
                    'A' => CardFilterSetting.Amulet,
                    'E' => CardFilterSetting.Evolved,
                    'V' => CardFilterSetting.AdvancedCard,
                    'T' => CardFilterSetting.Crest,
                    'K' => CardFilterSetting.Token,
                    'X' => CardFilterSetting.ExcludeSelf,
                    'R' => CardFilterSetting.Reserved,
                    'N' => CardFilterSetting.Engaged,
                    'C' => CardFilterSetting.Racing,
                    _ => null
                };
                if(filterSetting.HasValue)
                {
                    if(formula[nextIndex] == 'K') // Token
                        currentFilterData = $"{currentFilterData}{SVEProperties.CardTypes.Token}";

                    bool addSuccess = filters.TryAdd(filterSetting.Value, currentFilterData);
                    Debug.Assert(addSuccess, $"Tried to add duplicate filter setting {filterSetting.Value} with data \"{currentFilterData}\" to filter formula {formula}");
                    nextIndex++;
                    continue;
                }

                // ---

                // Card Property/Stat Check/Filter with Parameters
                filterSetting = formula[nextIndex++] switch
                {
                    'n' => CardFilterSetting.Name,
                    't' => CardFilterSetting.Trait,
                    'k' => CardFilterSetting.Keyword,
                    'r' => CardFilterSetting.Counter,
                    'c' => CardFilterSetting.Class,
                    'a' => CardFilterSetting.Attack,
                    'd' => CardFilterSetting.Defense,
                    'e' => CardFilterSetting.EvolveCost,
                    'p' => CardFilterSetting.PlayPointCost,
                    '#' => CardFilterSetting.Advanced,
                    '|' => CardFilterSetting.FilterOr,
                    'm' => CardFilterSetting.MinMaxCount,
                    'i' => CardFilterSetting.InstanceID,
                    _ => null
                };

                if(!filterSetting.HasValue)
                    continue;

                // Name Filters
                if(filterSetting == CardFilterSetting.Name)
                {
                    if(nextIndex >= formula.Length)
                        continue;

                    switch(formula[nextIndex++])
                    {
                        case 'E': // Contains
                            filterSetting = CardFilterSetting.NameContains;
                            nextIndex++; // move past open parentheses
                            goto case '(';
                        case '^': // XOR
                            filterSetting = CardFilterSetting.NameXor;
                            break;
                        case '(': // Regular Name Filter
                            string name = ParseFilterFormulaSubstring(formula, nextIndex, out nextIndex).Trim();
                            if(name.StartsWith('\"') && name.EndsWith('\"'))
                                name = name[1..^1].Trim();
                            currentFilterData = $"{currentFilterData}{name}";
                            nextIndex++; // move past close parentheses
                            break;
                        default: // Invalid
                            nextIndex--;
                            continue;
                    }
                    filters.Add(filterSetting.Value, currentFilterData);
                    continue;
                }

                // Cost Filters
                if(filterSetting == CardFilterSetting.PlayPointCost)
                {
                    if(nextIndex >= formula.Length)
                        continue;

                    switch(formula[nextIndex++])
                    {
                        case '^': // XOR
                            filterSetting = CardFilterSetting.PlayPointCostXor;
                            break;
                        case 'E': // Sum total
                            filterSetting = CardFilterSetting.PlayPointCostSum;
                            filters.Add(CardFilterSetting.PlayPointCostSumCurrent, ""); // internal data
                            nextIndex++; // move past open parentheses
                            goto case '(';
                        case '(': // Regular Cost Filter
                            currentFilterData = $"{currentFilterData}{ParseFilterFormulaSubstring(formula, nextIndex, out nextIndex)}";
                            nextIndex++; // move past close parentheses
                            break;
                        default: // Invalid
                            nextIndex--;
                            continue;
                    }
                    filters.Add(filterSetting.Value, currentFilterData);
                    continue;
                }

                // Class Filters
                if(filterSetting == CardFilterSetting.Class)
                {
                    if(nextIndex >= formula.Length)
                        continue;

                    switch(formula[nextIndex++])
                    {
                        case '^': // XOR
                            filterSetting = CardFilterSetting.ClassXor;
                            break;
                        case '(': // Regular Class Filter
                            currentFilterData = $"{currentFilterData}{ParseFilterFormulaSubstring(formula, nextIndex, out nextIndex)}";
                            nextIndex++; // move past close parentheses
                            break;
                        default: // Invalid
                            nextIndex--;
                            continue;
                    }
                    filters.Add(filterSetting.Value, currentFilterData);
                    continue;
                }

                // Regular Filters
                nextIndex++; // move past open parentheses TODO - actually check for a parentheses
                bool success = filters.TryAdd(filterSetting.Value, $"{currentFilterData}{ParseFilterFormulaSubstring(formula, nextIndex, out nextIndex)}");
                Debug.Assert(success, $"Tried to add duplicate filter setting {filterSetting.Value} with data \"{currentFilterData}\" to filter formula {formula}");
                nextIndex++; // move past close parentheses
            }
            return filters;
        }

        public static Dictionary<CardFilterSetting, string> ParseCardFilterFormula(in string formula, in int sourceCardInstanceId)
        {
            Dictionary<CardFilterSetting, string> filter = ParseCardFilterFormula(formula);
            if(filter.ContainsKey(CardFilterSetting.ExcludeSelf))
                filter[CardFilterSetting.ExcludeSelf] = sourceCardInstanceId.ToString();
            return filter;
        }

        public static Dictionary<CardFilterSetting, string> ParseCardFilterFormula(in string formula, RuntimeCard card)
        {
            return card != null ? ParseCardFilterFormula(formula, card.instanceId) : ParseCardFilterFormula(formula);
        }

        // -----

        private static string ParseFilterFormulaSubstring(in string formula, int startIndex, out int endIndex)
        {
            endIndex = startIndex;
            int parenthesesCount = 0;
            for(int i = startIndex; i < formula.Length; i++)
            {
                endIndex = i;
                if(formula[i] == '(')
                    parenthesesCount++;
                else if(formula[i] == ')' && --parenthesesCount < 0)
                    break;
            }
            return formula.Substring(startIndex, endIndex - startIndex);
        }

        #endregion

        // ------------------------------

        #region Parsing Utils

        private static bool CharIsInt(char ch) => ch >= 48 && ch <= 57;
        private static int CharToInt(char ch) => ch - 48;

        #endregion
    }
}
