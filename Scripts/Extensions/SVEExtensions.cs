using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CCGKit;
using Newtonsoft.Json.Linq;
using Sparkfire.Utility;
using UnityEngine;
using CardFilterSetting = SVESimulator.SVEFormulaParser.CardFilterSetting;

namespace SVESimulator
{
    public static class SVEExtensions
    {
		#region Card Filters

        public static bool MatchesCard(this Dictionary<CardFilterSetting, string> filters, in CardObject card, PlayerController player = null)
            => filters.MatchesCard(card ? card.RuntimeCard : null, player);
        public static bool MatchesCard(this Dictionary<CardFilterSetting, string> filters, in RuntimeCard card, PlayerController player = null)
        {
            if(filters == null || filters.Count == 0)
                return true;
            if(card == null)
                return false;

            if(filters.TryGetValue(CardFilterSetting.FilterOr, out string otherFilterRaw) && !otherFilterRaw.IsNullOrWhiteSpace())
            {
                var otherFilter = SVEFormulaParser.ParseCardFilterFormula(otherFilterRaw);
                if(otherFilter.ContainsKey(CardFilterSetting.ExcludeSelf) && filters.TryGetValue(CardFilterSetting.ExcludeSelf, out string selfInstanceId))
                    otherFilter[CardFilterSetting.ExcludeSelf] = selfInstanceId;
                if(otherFilter.MatchesCard(card))
                    return true;
            }

            Card libraryCard = null;
            foreach(KeyValuePair<CardFilterSetting, string> filter in filters)
            {
                (CardFilterSetting setting, string value) = (filter.Key, filter.Value);
                bool inverse = false;
                if(!value.IsNullOrWhiteSpace() && value[0] == '!')
                {
                    inverse = true;
                    value = value[1..];
                }

                switch(setting)
                {
                    // Card Type (except Token)
                    case CardFilterSetting.Follower:
                        if(!card.IsFollowerOrEvolvedFollower() ^ inverse)
                            return false;
                        break;
                    case CardFilterSetting.Spell:
                        if(!card.IsSpell() ^ inverse)
                            return false;
                        break;
                    case CardFilterSetting.Amulet:
                        if(!card.IsAmulet() ^ inverse)
                            return false;
                        break;
                    case CardFilterSetting.Evolved:
                        if(!card.IsEvolvedType() ^ inverse)
                            return false;
                        break;
                    case CardFilterSetting.AdvancedCard:
                        if(!card.IsAdvancedType() ^ inverse)
                            return false;
                        break;
                    case CardFilterSetting.Crest:
                        if(!card.IsCrest() ^ inverse)
                            return false;
                        break;

                    // Card Properties (+ Token)
                    case CardFilterSetting.Token:
                    case CardFilterSetting.Trait:
                        libraryCard ??= LibraryCardCache.GetCard(card.cardId);
                        if(libraryCard == null)
                            throw new Exception($"Card not found in cache: {card.cardId}");
                        string[][] traitGroupsToMatch = value.Split(',')
                            .Select(group => group.Split('/').Select(trait => trait.Trim()).ToArray())
                            .ToArray();
                        List<string> cardTraitList = libraryCard.TryGetStringProperty(SVEProperties.CardStats.Trait, "").Split('/').ToList();
                        if(SVEEffectPool.Instance.TryGetAdditionalCardTraits(card, out List<string> additionalTraits))
                            cardTraitList.AddRange(additionalTraits);
                        bool hasMatchingTraitGroup = traitGroupsToMatch.Any(group =>
                            group.All(requiredTrait => cardTraitList.Any(cardTrait => requiredTrait.Equals(cardTrait.Trim()))));
                        if(!hasMatchingTraitGroup ^ inverse)
                            return false;
                        break;
                    case CardFilterSetting.Keyword:
                        if(!card.HasKeyword(value) ^ inverse)
                            return false;
                        break;
                    case CardFilterSetting.Counter:
                        try
                        {
                            string[] counterParams = value.Split(',');
                            string counterName = counterParams.Length > 0 ? counterParams[0].Replace("Counter", "").Trim() : null;
                            SVEProperties.Counters counterType = (SVEProperties.Counters)Enum.Parse(typeof(SVEProperties.Counters), counterName);
                            int minCounters = SVEFormulaParser.ParseValue(counterParams.Length > 1 ? string.Join("", counterParams[1..]) : "1", player, card);
                            int currentCounterCount = card.CountOfCounter(counterType);
                            if(currentCounterCount < minCounters ^ inverse)
                                return false;
                        }
                        catch(System.ArgumentException e)
                        {
                            Debug.LogError($"Attempted to parse invalid counter name from {value}\n{e.ToString()}");
                        }
                        break;
                    case CardFilterSetting.Class:
                        libraryCard ??= LibraryCardCache.GetCard(card.cardId);
                        if(libraryCard == null)
                            throw new Exception($"Card not found in cache: {card.cardId}");
                        if(!libraryCard.GetStringProperty(SVEProperties.CardStats.Class).ToLower().Contains(value.ToLower()) ^ inverse)
                            return false;
                        break;
                    case CardFilterSetting.ClassXor:
                        libraryCard ??= LibraryCardCache.GetCard(card.cardId);
                        if(libraryCard == null)
                            throw new Exception($"Card not found in cache: {card.cardId}");
                        Debug.Assert(!inverse, "Filter type \"Class - Exclusive OR\" does not support using inverse");

                        string cardClass = libraryCard.TryGetStringProperty(SVEProperties.CardStats.Class);
                        string[] currentClasses = value?.Split('\n');
                        if(currentClasses != null && currentClasses.Any(x => x.Equals(cardClass)))
                            return false;
                        break;
                    case CardFilterSetting.Name:
                        libraryCard ??= LibraryCardCache.GetCard(card.cardId);
                        if(libraryCard == null)
                            throw new Exception($"Card not found in cache: {card.cardId}");
                        List<string> cardNames = new() { libraryCard.name.Replace("(Evolved)", "") };
                        if(SVEEffectPool.Instance.TryGetAdditionalCardNames(card, out List<string> additionalNames))
                            cardNames.AddRange(additionalNames);
                        string[] namesToMatch = value.Split('|').Select(name => name.Trim()).ToArray();
                        if(!cardNames.Any(cardName => namesToMatch.Any(name => cardName.Trim().Equals(name))) ^ inverse)
                            return false;
                        break;
                    case CardFilterSetting.NameContains:
                        libraryCard ??= LibraryCardCache.GetCard(card.cardId);
                        if(libraryCard == null)
                            throw new Exception($"Card not found in cache: {card.cardId}");
                        cardNames = new List<string> { libraryCard.name };
                        if(SVEEffectPool.Instance.TryGetAdditionalCardNames(card, out additionalNames))
                            cardNames.AddRange(additionalNames);
                        string[] namePartsToMatch = value.Split('|').Select(name => name.Trim()).ToArray();
                        if(!cardNames.Any(cardName => namePartsToMatch.Any(cardName.Contains)) ^ inverse)
                            return false;
                        break;
                    case CardFilterSetting.NameXor:
                        libraryCard ??= LibraryCardCache.GetCard(card.cardId);
                        if(libraryCard == null)
                            throw new Exception($"Card not found in cache: {card.cardId}");
                        Debug.Assert(!inverse, "Filter type \"Name - Exclusive OR\" does not support using inverse");

                        string cardName = libraryCard.name.Replace("(Evolved)", "").Trim();
                        string[] currentNames = value?.Split('\n');
                        if(currentNames != null && currentNames.Any(x => x.Equals(cardName)))
                            return false;
                        break;

                    // Card Stats
                    case CardFilterSetting.Reserved:
                    case CardFilterSetting.Engaged:
                        if((card.namedStats.TryGetValue(SVEProperties.CardStats.Engaged, out Stat engagedStat) && engagedStat.effectiveValue != (setting == CardFilterSetting.Reserved ? 0 : 1)) ^ inverse)
                            return false;
                        break;
                    case CardFilterSetting.Attack:
                    case CardFilterSetting.Defense:
                    case CardFilterSetting.PlayPointCost:
                        SVEFormulaParser.ParseValueAsMinMax(value, player, out int min, out int max);
                        string targetStat = setting switch
                        {
                            CardFilterSetting.Attack => SVEProperties.CardStats.Attack,
                            CardFilterSetting.Defense => SVEProperties.CardStats.Defense,
                            _ => SVEProperties.CardStats.Cost
                        };
                        // if checking cost on an evolved card, check the base card's cost instead
                        if(!card.namedStats.TryGetValue(targetStat, out Stat stat) && targetStat == SVEProperties.CardStats.Cost && player && card.IsEvolvedType())
                        {
                            RuntimeCard baseCard = card.GetAttachedCard(player.ZoneController.fieldZone.Runtime, clearAttachedCard: false);
                            stat = baseCard?.namedStats.GetValueOrDefault(targetStat);
                        }
                        if((stat != null && (stat.effectiveValue < min || stat.effectiveValue > max)) ^ inverse)
                            return false;
                        break;
                    case CardFilterSetting.PlayPointCostXor:
                        Debug.Assert(!inverse, "Filter type \"Play Point Cost - Exclusive OR\" does not support using inverse");
                        int playPointCost = card.namedStats.TryGetValue(SVEProperties.CardStats.Cost, out stat) ? stat.effectiveValue : -1;
                        string[] currentCosts = value?.Split('\n');
                        if(playPointCost == -1 || currentCosts != null && currentCosts.Any(x => x.Equals(playPointCost.ToString())))
                            return false;
                        break;
                    case CardFilterSetting.PlayPointCostSum:
                        Debug.Assert(!inverse, "Filter type \"Play Point Cost - Sum\" does not support using inverse");
                        if(!card.namedStats.TryGetValue(SVEProperties.CardStats.Cost, out Stat statCost))
                            return false;
                        int maxCost = SVEFormulaParser.ParseValue(value, player, card) -
                            SVEFormulaParser.ParseValue(filters.GetValueOrDefault(CardFilterSetting.PlayPointCostSumCurrent), player, card);
                        if(statCost.effectiveValue > maxCost)
                            return false;
                        break;
                    case CardFilterSetting.PlayPointCostSumCurrent:
                        // Do nothing, this is an internal data value
                        break;
                    case CardFilterSetting.EvolveCost:
                        SVEFormulaParser.ParseValueAsMinMax(value, player, out int minEvolveCost, out int maxEvolveCost);
                        int evolveCost = card.EvolveCost();
                        if((evolveCost < minEvolveCost || evolveCost > maxEvolveCost) ^ inverse)
                            return false;
                        break;
                    case CardFilterSetting.Racing:
                        if(!card.HasKeyword(SVEProperties.PassiveAbilities.IsRacing) ^ inverse)
                            return false;
                        break;

                    // Other
                    case CardFilterSetting.Advanced:
                        bool advancedFilterPassed = CheckAdvancedCardFilter(card, value, player);
                        if(!advancedFilterPassed ^ inverse)
                            return false;
                        break;
                    case CardFilterSetting.ExcludeSelf:
                        if(value.Equals(card.instanceId.ToString()) ^ inverse)
                            return false;
                        break;
                    case CardFilterSetting.InstanceID:
                        int[] instanceIds = value.IsNullOrWhiteSpace() ? new int[0] : value.Split(',').Select(x => int.Parse(x.Trim())).ToArray();
                        if(!instanceIds.Contains(card.instanceId) ^ inverse)
                            return false;
                        break;
                }
            }
            return true;
        }

        // -----

        /// <summary>
        /// Checks for if a card matches an Instance ID filter in a filter dictionary, if it has one
        /// Also returns true if the filter does not have an Instance ID filter
        /// </summary>
        public static bool MatchesInstanceId(this Dictionary<CardFilterSetting, string> filters, in CardObject card)
            => filters.MatchesInstanceId(card ? card.RuntimeCard : null);
        /// <summary>
        /// Checks for if a card matches an Instance ID filter in a filter dictionary, if it has one
        /// Also returns true if the filter does not have an Instance ID filter
        /// </summary>
        public static bool MatchesInstanceId(this Dictionary<CardFilterSetting, string> filters, in RuntimeCard card)
        {
            if(card == null)
                return false;
            if(filters == null || !filters.TryGetValue(CardFilterSetting.InstanceID, out string value) || value.IsNullOrWhiteSpace())
                return true;
            Dictionary<CardFilterSetting, string> idFilter = new() { { CardFilterSetting.InstanceID, value } };
            return idFilter.MatchesCard(card);
        }

        // -----

        public static bool HasExcludeSelf(this Dictionary<CardFilterSetting, string> filters) => filters.ContainsKey(CardFilterSetting.ExcludeSelf);

        public static bool HasDynamicFilter(this Dictionary<CardFilterSetting, string> filters) => filters.HasExclusiveOr() || filters.HasCostSumTotal();

        public static bool HasExclusiveOr(this Dictionary<CardFilterSetting, string> filters) => filters.HasNameExclusiveOr() || filters.HasCostExclusiveOr() || filters.HasClassExclusiveOr();
        public static bool HasNameExclusiveOr(this Dictionary<CardFilterSetting, string> filters) => filters.ContainsKey(CardFilterSetting.NameXor);
        public static bool HasCostExclusiveOr(this Dictionary<CardFilterSetting, string> filters) => filters.ContainsKey(CardFilterSetting.PlayPointCostXor);
        public static bool HasClassExclusiveOr(this Dictionary<CardFilterSetting, string> filters) => filters.ContainsKey(CardFilterSetting.ClassXor);

        public static bool HasCostSumTotal(this Dictionary<CardFilterSetting, string> filters) => filters.ContainsKey(CardFilterSetting.PlayPointCostSum);

        private static bool CheckAdvancedCardFilter(in RuntimeCard card, in string value, PlayerController player = null)
        {
            if(value.IsNullOrWhiteSpace())
                return true;
            string[] args = value.Split(',');
            if(args.Length == 0)
                return true;

            args[0] = args[0].Trim().ToLower();
            CardObject cardObject = CardManager.Instance.GetCardByInstanceId(card.instanceId);
            switch(args[0])
            {
                case "damagetakenthisturn":
                    int minDamage = 1;
                    int maxDamage = int.MaxValue;
                    if(args.Length > 1)
                        SVEFormulaParser.ParseValueAsMinMax(args[1].Trim(), player, card, out minDamage, out maxDamage);
                    if(!card.namedStats.TryGetValue(SVEProperties.CardStats.DamageTakenThisTurn, out Stat damageTakenStat))
                        return false;
                    int damageTaken = damageTakenStat.effectiveValue;
                    return damageTaken >= minDamage && damageTaken <= maxDamage;
                case "turnsonfield":
                    int minTurnsOnField = 0;
                    int maxTurnsOnField = 0;
                    if(args.Length > 1)
                        SVEFormulaParser.ParseValueAsMinMax(args[1].Trim(), player, card, out minTurnsOnField, out maxTurnsOnField);
                    int actualTurnsOnField = cardObject ? cardObject.NumberOfTurnsOnBoard : -1;
                    return actualTurnsOnField >= minTurnsOnField && actualTurnsOnField <= maxTurnsOnField;
                case "hasevolvedecktarget":
                    return cardObject.CurrentZone.ZoneController.EvolveDeckHasEvolvedVersionOf(card);
                default:
                    Debug.LogWarning($"Attempted to parse invalid advanced card filter \"{value}\" with invalid field {args[0]}");
                    return true;
            }
        }

		#endregion

        // ------------------------------

        #region Zone Counts

        public static int CountMatchingFilter(this List<CardObject> cards, Dictionary<CardFilterSetting, string> filters)
            => cards.Select(x => x.RuntimeCard).ToList().CountMatchingFilter(filters);
        public static int CountMatchingFilter(this List<RuntimeCard> cards, Dictionary<CardFilterSetting, string> filters)
        {
            if(cards is not { Count: > 0 } || filters == null || filters.Count == 0)
                return cards?.Count ?? 0;
            if(!filters.HasExclusiveOr())
                return cards.Count(x => filters.MatchesCard(x));

            // Handle XOR counting
            int count = 0;
            bool checkNames = filters.HasNameExclusiveOr();
            bool checkCosts = filters.HasCostExclusiveOr();
            bool checkClass = filters.HasClassExclusiveOr();
            foreach(RuntimeCard card in cards)
            {
                if(!filters.MatchesCard(card))
                    continue;
                if(checkNames)
                {
                    filters[CardFilterSetting.NameXor] = $"{filters[CardFilterSetting.NameXor]}" +
                        $"\n{LibraryCardCache.GetName(card.cardId)}";
                }
                if(checkCosts)
                {
                    if(!card.namedStats.TryGetValue(SVEProperties.CardStats.Cost, out Stat costStat))
                        continue;
                    filters[CardFilterSetting.PlayPointCostXor] = $"{filters[CardFilterSetting.PlayPointCostXor]}" +
                        $"\n{costStat.effectiveValue}";
                }
                if(checkClass)
                {
                    filters[CardFilterSetting.ClassXor] = $"{filters[CardFilterSetting.ClassXor]}" +
                        $"\n{LibraryCardCache.GetCard(card.cardId).TryGetStringProperty(SVEProperties.CardStats.Class)}";
                }
                count++;
            }

            if(checkNames)
                filters[CardFilterSetting.NameXor] = filters[CardFilterSetting.NameXor]?.Trim();
            if(checkCosts)
                filters[CardFilterSetting.PlayPointCostXor] = filters[CardFilterSetting.PlayPointCostXor]?.Trim();
            if(checkClass)
                filters[CardFilterSetting.ClassXor] = filters[CardFilterSetting.ClassXor]?.Trim();
            return count;
        }

        #endregion

        // ------------------------------

        #region Effect Targets

        public static bool IsLeader(this SVEProperties.SVEEffectTarget target) => target.IsLeader(out _, out _);
        public static bool IsLeader(this SVEProperties.SVEEffectTarget target, out bool localLeader, out bool opponentLeader)
        {
            localLeader = target is SVEProperties.SVEEffectTarget.Leader or SVEProperties.SVEEffectTarget.TargetPlayerCardOrLeader or SVEProperties.SVEEffectTarget.AllPlayerCardsAndLeader
                or SVEProperties.SVEEffectTarget.AllLeaders;
            opponentLeader = target is SVEProperties.SVEEffectTarget.OpponentLeader or SVEProperties.SVEEffectTarget.TargetOpponentCardOrLeader or SVEProperties.SVEEffectTarget.AllOpponentCardsAndLeader
                or SVEProperties.SVEEffectTarget.AllLeaders;
            return localLeader || opponentLeader;
        }

        public static bool IsFieldCard(this SVEProperties.SVEEffectTarget target)
        {
            return target is SVEProperties.SVEEffectTarget.AllPlayerCards or SVEProperties.SVEEffectTarget.TargetPlayerCard
                or SVEProperties.SVEEffectTarget.TargetPlayerCardOrLeader or SVEProperties.SVEEffectTarget.AllPlayerCardsAndLeader
                or SVEProperties.SVEEffectTarget.AllOpponentCards or SVEProperties.SVEEffectTarget.TargetOpponentCard
                or SVEProperties.SVEEffectTarget.TargetOpponentCardsDivided or SVEProperties.SVEEffectTarget.TargetOpponentCardOrLeader
                or SVEProperties.SVEEffectTarget.AllOpponentCardsAndLeader or SVEProperties.SVEEffectTarget.AllCards;
        }

        #endregion

        // ------------------------------

        #region Effect Parameters/Costs

        public static string[] AsNamedStatArray(this SVEProperties.StatBoostType boostType)
        {
            return boostType switch
            {
                SVEProperties.StatBoostType.Attack => new [] { SVEProperties.CardStats.Attack },
                SVEProperties.StatBoostType.Defense => new [] { SVEProperties.CardStats.Defense },
                SVEProperties.StatBoostType.AttackDefense => new [] { SVEProperties.CardStats.Attack, SVEProperties.CardStats.Defense },
                SVEProperties.StatBoostType.Cost => new [] { SVEProperties.CardStats.Cost },
                SVEProperties.StatBoostType.EvolveCost => new [] { SVEProperties.CardStats.EvolveCost },
                _ => null
            };
        }

        public static bool IsMultiFilter(this CheckTopDeckEffect.CheckCardAction action)
        {
            return action is CheckTopDeckEffect.CheckCardAction.HandMultiFilter or CheckTopDeckEffect.CheckCardAction.FieldMultiFilter or CheckTopDeckEffect.CheckCardAction.ExAreaMultiFilter;
        }

        public static bool IsQuickAbility(this ActivatedAbility ability)
        {
            return ability.costs.Any(x => x is QuickEffectAsCost);
        }

        public static List<Cost> ToCostList(this string input)
        {
            if(input.IsNullOrWhiteSpace())
                return null;

            try
            {
                JArray jArray = JArray.Parse(input);
                List<Cost> costList = new();

                foreach(JObject jObject in jArray.Children<JObject>())
                {
                    string rawType = jObject.GetValue("$type")?.Value<string>();
                    Debug.Assert(rawType != null);
                    Type type = Type.GetType(rawType);
                    Debug.Assert(type != null);
                    SveCost cost = Activator.CreateInstance(type) as SveCost;

                    FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public);
                    for(int i = 0; i < fields.Length; i++)
                    {
                        if(fields[i].FieldType == typeof(string))
                        {
                            string stringValue = jObject.GetValue(fields[i].Name)?.Value<string>();
                            fields[i].SetValue(cost, stringValue);
                        }
                        else if(fields[i].FieldType == typeof(int))
                        {
                            int intValue = int.Parse(jObject.GetValue(fields[i].Name)?.Value<string>() ?? "0");
                            fields[i].SetValue(cost, intValue);
                        }
                        else if(fields[i].FieldType == typeof(SVEProperties.SVEEffectTarget))
                        {
                            Enum.TryParse(jObject.GetValue(fields[i].Name)?.Value<string>(), out SVEProperties.SVEEffectTarget target);
                            fields[i].SetValue(cost, target);
                        }
                    }
                    costList.Add(cost);
                }

                return costList;
            }
            catch(Exception e)
            {
                Debug.LogError($"{e}\nAn error occurred while parsing cost list {input}");
                return null;
            }
        }

        #endregion

        // ------------------------------

        #region Attached Cards

        public static RuntimeCard GetAttachedCard(this RuntimeCard card, RuntimeZone cardZone, bool clearAttachedCard)
        {
            if(cardZone == null)
                return null;
            if(card.namedStats.TryGetValue(SVEProperties.CardStats.AttachedCardInstanceIDs, out Stat attachedCardInfo))
            {
                int attachedCardID = attachedCardInfo.baseValue;
                if(attachedCardID >= 0)
                {
                    RuntimeCard attachedCard = cardZone.cards.FirstOrDefault(x => x.instanceId == attachedCardID);
                    if(attachedCard != null)
                        return attachedCard;
                    else
                        Debug.LogError($"Failed to find attached card with instance ID {attachedCardID}");
                    if(clearAttachedCard)
                        attachedCardInfo.baseValue = -1;
                }
            }
            return null;
        }

        public static List<RuntimeCard> GetAllAttachedCards(this RuntimeCard card, RuntimeZone cardZone, bool clearAttachedCard)
        {
            List<RuntimeCard> cardList = new();
            RuntimeCard targetCard = card;
            while(targetCard != null)
            {
                targetCard = targetCard.GetAttachedCard(cardZone, clearAttachedCard);
                if(targetCard != null)
                    cardList.Add(targetCard);
            }
            return cardList;
        }

        #endregion

        // ------------------------------

        #region Copy SVE Effects with Modifications

        public static SveEffect CopyWithAddFilters(this SveEffect baseEffect, string additionalFilters = null)
        {
            Type type = baseEffect.GetType();
            SveEffect newEffect = Activator.CreateInstance(type) as SveEffect;
            FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public);
            for(int i = 0; i < fields.Length; i++)
            {
                if(fields[i].Name.Equals("filter"))
                {
                    string filter = fields[i].GetValue(baseEffect) as string;
                    filter = filter.IsNullOrWhiteSpace() ? additionalFilters : filter + additionalFilters;
                    fields[i].SetValue(newEffect, filter);
                    continue;
                }
                fields[i].SetValue(newEffect, fields[i].GetValue(baseEffect));
            }
            return newEffect;
        }

        public static SveEffect CopyWithOverrideTargetFilter(this SveEffect baseEffect, SVEProperties.SVEEffectTarget newTarget, string newFilter)
        {
            Type type = baseEffect.GetType();
            SveEffect newEffect = Activator.CreateInstance(type) as SveEffect;
            FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public);
            for(int i = 0; i < fields.Length; i++)
            {
                switch(fields[i].Name)
                {
                    case "target":
                        fields[i].SetValue(newEffect, newTarget);
                        continue;
                    case "filter":
                        fields[i].SetValue(newEffect, newFilter);
                        continue;
                    default:
                        fields[i].SetValue(newEffect, fields[i].GetValue(baseEffect));
                        continue;
                }
            }
            return newEffect;
        }

        public static SveEffect CopyWithOverrideAmount(this SveEffect baseEffect, string newAmount)
        {
            Type type = baseEffect.GetType();
            SveEffect newEffect = Activator.CreateInstance(type) as SveEffect;
            FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public);
            for(int i = 0; i < fields.Length; i++)
            {
                switch(fields[i].Name)
                {
                    case "amount":
                        fields[i].SetValue(newEffect, newAmount);
                        continue;
                    default:
                        fields[i].SetValue(newEffect, fields[i].GetValue(baseEffect));
                        continue;
                }
            }
            return newEffect;
        }

        public static SveTrigger CopyWithRemoveCostOfType<T>(this SveTrigger trigger) where T : Cost
        {
            Type type = trigger.GetType();
            SveTrigger newTrigger = Activator.CreateInstance(type) as SveTrigger;
            FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for(int i = 0; i < fields.Length; i++)
            {
                switch(fields[i].Name)
                {
                    case "_costList":
                        List<Cost> newCostList = trigger.Costs is not { Count: > 0 } ? new List<Cost>() : new List<Cost>(trigger.Costs);
                        for(int j = 0; j < newCostList.Count; j++)
                            if(newCostList[j] is T)
                                newCostList.RemoveAt(j--);
                        fields[i].SetValue(newTrigger, newCostList);
                        continue;
                    case "cost":
                        continue;
                    default:
                        fields[i].SetValue(newTrigger, fields[i].GetValue(trigger));
                        continue;
                }
            }
            return newTrigger;
        }

        #endregion
    }
}
