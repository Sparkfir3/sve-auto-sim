using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Sparkfire.Utility;
using UnityEngine;
using static SVESimulator.SveScript.SveScriptKeywordCompiler;

namespace SVESimulator.SveScript
{
    internal static class SveScriptEffectCompiler
    {
        #region Parse Effect

        public static JObject ParseAbilityEffect(in string text, out string effectCcgType, out string keywords)
        {
            JObject effectData = new();
            keywords = null;

            // Get args
            int rightPointer = text.IndexOf('(');
            string effectType = text[..rightPointer].Trim()
                .Replace("Counters", "Counter");
            string mainEffectArgs = text.TextInsideParentheses(out _, out int pointer);
            pointer++; // move past close parentheses
            if(!StandardEffectInfoDictionary.TryGetValue(effectType, out EffectParams effectParams))
                throw new ArgumentException($"Invalid effect type provided: {effectType}\nParsed from: {effectType} effect. Raw text:\n{text}");
            effectCcgType = effectParams.ccgType;

            // Unique Case - Complex Effect (Function Parameter Type)
            if(effectParams.parameters.Length > 0 && effectParams.parameters[0] == EffectParameterType.Function)
            {
                ParseMainArgsArray(new [] { mainEffectArgs }, effectParams, ref effectData);
                return effectData;
            }

            // Parse additional args
            string[] additionalArgs = text[pointer..].Trim().Split();
            for(int i = 0; i < additionalArgs.Length; i++)
            {
                switch(additionalArgs[i])
                {
                    case "":
                        break;
                    case "to":
                        i++;
                        if(effectParams.hasTarget)
                            effectData.Add("target", additionalArgs[i++]);
                        if(effectParams.hasFilter)
                        {
                            string filter = additionalArgs[i..].Length > 0 ? string.Join(' ', additionalArgs[i..]) : null;
                            if(!filter.IsNullOrWhiteSpace())
                                effectData.Add("filter", filter);
                            i = additionalArgs.Length - 1;
                        }
                        break;
                    default:
                        throw new ArgumentException($"Invalid effect argument: {additionalArgs[i]}");
                }
            }
            if(effectParams.hasTarget)
                effectData.TryAdd("target", "Self");

            // Get Evolve keyword
            if(effectType.Equals("Evolve") && effectData.TryGetValue("target", out JToken target) && target.ToString().Equals("Self"))
                keywords = "Evolve";

            // Init parse main args
            string[] argsArray = SplitArgsArray(mainEffectArgs);

            // Parse main args - Standard
            ParseMainArgsArray(argsArray, effectParams, ref effectData);
            return effectData;
        }

        public static JObject ParsePassiveAbilityEffect(in string text, out string effectCcgType, JObject triggerData)
        {
            JObject effectData = new();

            // Get args
            int rightPointer = text.IndexOf('(');
            string effectType = text[..rightPointer].Trim();
            string mainEffectArgs = text.TextInsideParentheses(out _, out int pointer);
            pointer++; // move past close parentheses
            if(!PassiveEffectInfoDictionary.TryGetValue(effectType, out EffectParams effectParams))
                throw new ArgumentException($"Invalid effect type provided: {effectType}\nParsed from {effectType} effect. Raw text:\n{text}");
            effectCcgType = effectParams.ccgType;

            // Parse additional args
            string[] additionalArgs = text[pointer..].Trim().Split();
            for(int i = 0; i < additionalArgs.Length; i++)
            {
                switch(additionalArgs[i])
                {
                    case "":
                        break;
                    case "to":
                        i++;
                        triggerData.Add("target", additionalArgs[i++]);
                        triggerData.Add("filter", additionalArgs[i..].Length > 0 ? string.Join(' ', additionalArgs[i..]) : null);
                        i = additionalArgs.Length - 1;
                        break;
                    default:
                        throw new ArgumentException($"Invalid effect argument: {additionalArgs[i]}");
                }
            }
            triggerData.TryAdd("target", "Self");
            triggerData.TryAdd("filter", null);

            // Parse main args
            string[] argsArray = SplitArgsArray(mainEffectArgs);
            ParseMainArgsArray(argsArray, effectParams, ref effectData);
            return effectData;
        }

        #endregion

        // -----

        #region Parse Args Array

        public static string[] SplitArgsArray(in string args)
        {
            List<string> output = new();
            string currentArg = "";
            int openParenCount = 0, closeParenCount = 0, quoteCount = 0;
            for(int i = 0; i < args.Length; i++)
            {
                switch(args[i])
                {
                    case '(':
                        openParenCount++;
                        break;
                    case ')':
                        closeParenCount++;
                        break;
                    case '\"':
                        quoteCount++;
                        break;
                    case ',':
                        if(openParenCount == closeParenCount && quoteCount % 2 == 0)
                        {
                            currentArg = currentArg.Trim();
                            if(currentArg.StartsWith('\"') && currentArg.EndsWith('\"'))
                                currentArg = currentArg[1..^1];
                            output.Add(currentArg);
                            currentArg = "";
                            continue;
                        }
                        break;
                }
                currentArg += args[i];
            }

            currentArg = currentArg.Trim();
            if(currentArg.StartsWith('\"') && currentArg.EndsWith('\"'))
                currentArg = currentArg[1..^1];
            output.Add(currentArg);
            return output.ToArray();
        }

        private static void ParseMainArgsArray(in string[] argsArray, in EffectParams effectParams, ref JObject effectData)
        {
            for(int i = 0; i < effectParams.parameters.Length; i++)
            {
                string argument = i < argsArray.Length ? argsArray[i] : null;
                if(argument.IsNullOrWhiteSpace() && effectParams.parameters[i] is EffectParameterType.Amount or EffectParameterType.Amount2)
                    argument = "1";
                if(argument == null && effectParams.parameters[i] is not EffectParameterType.AmountDefaultNull and not EffectParameterType.Amount2DefaultNull
                   and not EffectParameterType.FilterOptional and not EffectParameterType.PassiveDuration)
                {
                    SveScriptDebugger.LogWarning($"Invalid argument: did not find an argument at index {i} (of expected type {effectParams.parameters[i].ToString()}) for effect of type {effectParams.ccgType}" +
                        $"{(effectParams.parameters.Length > 0 ? $"\nExpected parameters of type(s): {string.Join(", ", effectParams.parameters)}" : "")}" +
                        $"\nReceived: ({string.Join(", ", argsArray)})");
                }

                switch(effectParams.parameters[i])
                {
                    case EffectParameterType.Amount:
                    case EffectParameterType.Amount2:
                    case EffectParameterType.SearchDeckAction:
                    case EffectParameterType.CreateTokenOption:
                    case EffectParameterType.TokenName:
                    case EffectParameterType.Name:
                    case EffectParameterType.Trait:
                    case EffectParameterType.Filter:
                        string keyName = effectParams.parameters[i].ToString();
                        keyName = char.ToLowerInvariant(keyName[0]) + keyName[1..];
                        effectData.Add(keyName, argument);
                        break;
                    case EffectParameterType.AmountDefaultNull:
                        if(!argument.IsNullOrWhiteSpace())
                            effectData.Add("amount", argument);
                        break;
                    case EffectParameterType.Amount2DefaultNull:
                        if(!argument.IsNullOrWhiteSpace())
                            effectData.Add("amount2", argument);
                        break;
                    case EffectParameterType.FilterOptional:
                        if(!argument.IsNullOrWhiteSpace())
                            effectData.Add("filter", argument);
                        break;
                    case EffectParameterType.Keyword:
                        Keyword keyword = GetKeyword(argument);
                        effectData.Add("keywordType", keyword.keywordId);
                        effectData.Add("keywordValue", keyword.valueId);
                        break;
                    case EffectParameterType.StatType:
                        effectData.Add("targetStats", StatTypeDictionary.GetValueOrDefault(argument, ""));
                        break;
                    case EffectParameterType.PassiveDuration:
                        effectData.Add("duration", argument ?? "WhileOnField");
                        break;
                    case EffectParameterType.SingleEffect:
                        if(!argument.IsNullOrWhiteSpace())
                            effectData.Add("effectName", argument);
                        break;
                    case EffectParameterType.Function:
                        effectData.Add("function", argument != null ? string.Join("\n", argument.Trim().Split("\n").Select(x => x.Trim())) : null);
                        break;

                    // Dynamic length arguments - must always be the last argument in the list
                    case EffectParameterType.AmountFilterPairList:
                        ParseAmountFilterPairList(argsArray[i..], ref effectData);
                        return;
                    case EffectParameterType.FilteredSearchDeckActionsList:
                        ParseFilteredSearchDeckActionsList(argsArray[i..], ref effectData);
                        return;
                    case EffectParameterType.CheckCardActions:
                        ParseCheckTopArgsArray(argsArray[i..], ref effectData);
                        return;
                    case EffectParameterType.ListOfEffects:
                    case EffectParameterType.ListOfEffects6:
                        int listAmount = effectParams.parameters[i] == EffectParameterType.ListOfEffects6 ? 6 : 5;
                        listAmount = Mathf.Min(listAmount, argsArray.Length - i);
                        for(int j = 0; j < listAmount; j++)
                            effectData.Add($"effectName{j + 1}", (i + j) < argsArray.Length ? argsArray[i + j] : null);
                        return;
                }
            }
        }

        #endregion

        // -----

        #region Parse Special Args

        private static void ParseAmountFilterPairList(in string[] argsArray, ref JObject effectData)
        {
            if(argsArray.Length > 6)
                throw new ArgumentException($"Invalid argument array: received ({string.Join(",", argsArray)}) with {argsArray.Length} parameters, but no more than 6 are supported for AmountFilterPair effect argument");

            for(int i = 0; i < 3; i++)
            {
                string amount, filter;
                int amountIndex = i * 2;
                int filterIndex = amountIndex + 1;
                if(filterIndex > argsArray.Length)
                {
                    amount = null;
                    filter = null;
                }
                else
                {
                    amount = argsArray[amountIndex];
                    filter = argsArray[filterIndex];
                }

                if(!amount.IsNullOrWhiteSpace())
                    effectData.Add($"amount{(i == 0 ? "" : (i + 1).ToString())}", amount);
                if(!filter.IsNullOrWhiteSpace())
                    effectData.Add($"filter{(i == 0 ? "" : (i + 1).ToString())}", filter);
            }
        }

        private static void ParseFilteredSearchDeckActionsList(in string[] argsArray, ref JObject effectData)
        {
            if(argsArray.Length > 6)
                throw new ArgumentException($"Invalid argument array: received ({string.Join(",", argsArray)}) with {argsArray.Length} parameters, but no more than 6 are supported for SearchDeckFilteredOptions effect");

            for(int i = 0; i < 3; i++)
            {
                string filter, action;
                int filterIndex = i * 2;
                int actionIndex = filterIndex + 1;
                if(actionIndex > argsArray.Length)
                {
                    filter = null;
                    action = "None";
                }
                else
                {
                    filter = argsArray[filterIndex];
                    action = argsArray[actionIndex];
                }

                if(!filter.IsNullOrWhiteSpace())
                    effectData.Add($"filter{(i == 0 ? "" : (i + 1).ToString())}", filter);
                effectData.Add($"searchDeckAction{(i == 0 ? "" : (i + 1).ToString())}", action);
            }
        }

        private static void ParseCheckTopArgsArray(in string[] argsArray, ref JObject effectData)
        {
            if(argsArray.Length > 4)
                throw new ArgumentException($"Invalid argument array: received ({string.Join(",", argsArray)}) with {argsArray.Length} parameters, but no more than 4 (1+3) are supported for CheckTop effect");

            // Amount is a generic parameter, but we don't generically parse it since we have to uniquely handle the rest anyways
            effectData.Add("amount", argsArray[0]);
            for(int i = 1; i <= 3; i++)
            {
                string action, filter, amount, parameters;
                if(i >= argsArray.Length)
                {
                    action = "None";
                    filter = null;
                    amount = null;
                    parameters = null;
                }
                else
                {
                    string arg = argsArray[i].Trim();
                    if(arg[0] == '(' && arg[^1] == ')')
                        arg = arg[1..^1];
                    string[] subArgsArray = SplitArgsArray(arg);
                    action = subArgsArray[0];
                    filter = subArgsArray.Length >= 3 ? subArgsArray[1] : null;
                    amount = subArgsArray.Length >= 3 ? subArgsArray[2]
                        : (subArgsArray.Length == 2 ? subArgsArray[1] : null);
                    parameters = subArgsArray.Length >= 4 ? subArgsArray[3] : null;
                }

                effectData.Add($"checkAction{i}", action);
                if(!filter.IsNullOrWhiteSpace())
                    effectData.Add($"checkFilter{i}", filter);
                if(!amount.IsNullOrWhiteSpace())
                    effectData.Add($"checkAmount{i}", amount);
                if(!parameters.IsNullOrWhiteSpace())
                    effectData.Add($"checkParams{i}", parameters);
            }
        }

        #endregion

        // ------------------------------

        #region Effect Parameter Definitions

        private enum EffectParameterType
        {
            // Standard parameters
            Amount,
            Amount2,
            AmountDefaultNull,
            Amount2DefaultNull,
            Keyword,
            StatType,
            Filter,
            FilterOptional,

            // Unique effect parameters
            SearchDeckAction,
            FilteredSearchDeckActionsList,
            AmountFilterPairList,
            CheckCardActions, // parser includes "amount" field as part of this
            CreateTokenOption,

            // Effect names
            SingleEffect,
            ListOfEffects,
            ListOfEffects6,

            // Other
            TokenName,
            Name,
            Trait,
            Function,
            PassiveDuration
        }

        private readonly struct EffectParams
        {
            public readonly string ccgType;
            public readonly EffectParameterType[] parameters;
            public readonly bool hasTarget, hasFilter;

            public EffectParams(string ccgType, params EffectParameterType[] parameters) : this(ccgType, true, true, parameters) { }
            public EffectParams(string ccgType, bool hasTarget, bool hasFilter, params EffectParameterType[] parameters)
            {
                this.ccgType = $"SVESimulator.{ccgType}";
                this.parameters = parameters;
                this.hasTarget = hasTarget;
                this.hasFilter = hasFilter;
            }
        }

        private static Dictionary<string, string> StatTypeDictionary = new()
        {
            { "Atk", "Attack" },
            { "Attack", "Attack" },
            { "Def", "Defense" },
            { "Defense", "Defense" },
            { "AtkDef", "AttackDefense" },
            { "AttackDefense", "AttackDefense" },
            { "Cost", "Cost" },
            { "EvolveCost", "EvolveCost" },

            { "MaxPlayPoint", "MaxPlayPoint"},
            { "MaxPlayPoints", "MaxPlayPoint"},
            { "MaxPP", "MaxPlayPoint"},
            { "PlayPoint", "PlayPoint"},
            { "PlayPoints", "PlayPoint"},
            { "PP", "PlayPoint"},
            { "EvolvePoint", "EvolvePoint"},
            { "EP", "EvolvePoint"},
        };

        #endregion

        // ------------------------------

        #region Effect Parameters List

        private static Dictionary<string, EffectParams> StandardEffectInfoDictionary = new()
        {
            // Movement - Deck to Zone
            { "DeckToField", new EffectParams("DeckToFieldEffect",                          true, false) },
            { "Draw", new EffectParams("DrawCardEffect",                                    true, false, EffectParameterType.Amount) },
            { "DrawCard", new EffectParams("DrawCardEffect",                                true, false, EffectParameterType.Amount) },
            { "BanishTopDeck", new EffectParams("BanishTopDeckEffect",                      false, false, EffectParameterType.Amount) },
            { "Mill", new EffectParams("MillDeckEffect",                                    false, false, EffectParameterType.Amount) },
            { "RedrawHand", new EffectParams("RedrawHandEffect",                            false, false, EffectParameterType.AmountDefaultNull) },
            { "Search", new EffectParams("SearchDeckEffect",                                false, false, EffectParameterType.Amount, EffectParameterType.Filter, EffectParameterType.SearchDeckAction) },
            { "SearchFilteredOptions", new EffectParams("SearchDeckFilteredOptionsEffect",  false, false, EffectParameterType.Amount, EffectParameterType.FilteredSearchDeckActionsList) },
            { "SearchMultiFilter", new EffectParams("SearchMultiFilterEffect",  			false, false, EffectParameterType.SearchDeckAction, EffectParameterType.AmountFilterPairList) },
            { "SearchAndTarget", new EffectParams("SearchDeckAndTargetEffect",              false, false, EffectParameterType.Amount, EffectParameterType.Filter, EffectParameterType.SearchDeckAction, EffectParameterType.ListOfEffects) },
            { "TopDeckToEx", new EffectParams("TopDeckToExEffect",                          false, false, EffectParameterType.Amount) },
            { "TopDeckToExArea", new EffectParams("TopDeckToExEffect",                      false, false, EffectParameterType.Amount) },
            { "TopDeckToExAndTarget", new EffectParams("TopDeckToExAndTargetEffect",        false, false, EffectParameterType.Amount, EffectParameterType.ListOfEffects) },

            // Movement - Field/EX to Zone
            { "Banish", new EffectParams("BanishCardEffect")                                },
            { "BanishCard", new EffectParams("BanishCardEffect")                            },
            { "BottomDeck", new EffectParams("SendToBottomDeckEffect",                      EffectParameterType.AmountDefaultNull) },
            { "Destroy", new EffectParams("DestroyCardEffect")                              },
            { "DestroyCard", new EffectParams("DestroyCardEffect")                          },
            { "PutExToFieldAndTarget", new EffectParams("PutExToFieldAndTargetEffect",      EffectParameterType.ListOfEffects) },
            { "ReturnToHand", new EffectParams("ReturnToHandEffect")                        },
            { "SendToCemetery", new EffectParams("SendToCemeteryEffect")                    },
            { "SendToEx", new EffectParams("SendToExAreaEffect")                            },
            { "SendToExArea", new EffectParams("SendToExAreaEffect")                        },
            { "TopDeck", new EffectParams("SendToTopDeckEffect",                            EffectParameterType.AmountDefaultNull) },
            { "TopOrBottomDeck", new EffectParams("SendToTopOrBottomDeckEffect",            EffectParameterType.AmountDefaultNull) },

            // Movement - Hand to Zone
            { "DiscardHand", new EffectParams("DiscardHandEffect",                                      true, false) },
            { "DiscardRandomCard", new EffectParams("DiscardRandomCardEffect",                          true, false, EffectParameterType.Amount) },
            { "DiscardRandomCards", new EffectParams("DiscardRandomCardEffect",                         true, false, EffectParameterType.Amount) },
            { "Discard", new EffectParams("DiscardEffect",                                              false, false, EffectParameterType.Amount, EffectParameterType.FilterOptional) },
            { "DiscardFromOpponentHand", new EffectParams("DiscardFromOpponentHandEffect",              false, false, EffectParameterType.Amount, EffectParameterType.FilterOptional) },
            { "DiscardToBottomDeck", new EffectParams("DiscardToBottomDeckEffect",                      false, false, EffectParameterType.Amount, EffectParameterType.FilterOptional) },
            { "HandToEx", new EffectParams("HandToExAreaEffect",                                        false, false, EffectParameterType.Amount, EffectParameterType.FilterOptional) },
            { "HandToExArea", new EffectParams("HandToExAreaEffect",                                    false, false, EffectParameterType.Amount, EffectParameterType.FilterOptional) },
            { "HandToExAndTarget", new EffectParams("HandToExAreaAndTargetEffect",                      false, false, EffectParameterType.Amount, EffectParameterType.Filter, EffectParameterType.ListOfEffects) },
            { "HandToExAreaAndTarget", new EffectParams("HandToExAreaAndTargetEffect",                  false, false, EffectParameterType.Amount, EffectParameterType.Filter, EffectParameterType.ListOfEffects) },
            { "HandToField", new EffectParams("HandToFieldEffect",                                      false, false, EffectParameterType.Amount, EffectParameterType.FilterOptional) },
            { "HandToFieldAndTarget", new EffectParams("HandToFieldAndTargetEffect",                    false, false, EffectParameterType.Amount, EffectParameterType.Filter, EffectParameterType.ListOfEffects) },
            { "HandToFieldNoFanfare", new EffectParams("HandToFieldNoFanfareEffect",                    false, false, EffectParameterType.Amount, EffectParameterType.FilterOptional) },
            { "HandToFieldNoFanfareAndTarget", new EffectParams("HandToFieldNoFanfareAndTargetEffect",  false, false, EffectParameterType.Amount, EffectParameterType.Filter, EffectParameterType.ListOfEffects) },

            // Movement - Cemetery to Zone
            { "CemeteryToDeckAndShuffle", new EffectParams("CemeteryToDeckAndShuffleEffect",            true,  false, EffectParameterType.Amount, EffectParameterType.FilterOptional) },
            { "CemeteryToExArea", new EffectParams("CemeteryToExAreaEffect",                            true,  false, EffectParameterType.Amount, EffectParameterType.FilterOptional) },
            { "CemeteryToExAreaAndTarget", new EffectParams("CemeteryToExAreaAndTargetEffect",          true,  false, EffectParameterType.Amount, EffectParameterType.Filter, EffectParameterType.ListOfEffects) },
            { "CemeteryToField", new EffectParams("CemeteryToFieldEffect",                              true,  false, EffectParameterType.Amount, EffectParameterType.FilterOptional) },
            { "CemeteryToFieldAndTarget", new EffectParams("CemeteryToFieldAndTargetEffect",            true,  false, EffectParameterType.Amount, EffectParameterType.Filter, EffectParameterType.ListOfEffects) },
            { "CemeteryToFieldNoFanfare", new EffectParams("CemeteryToFieldNoFanfareEffect",            true,  false, EffectParameterType.Amount, EffectParameterType.FilterOptional) },
            { "PlayCardFromCemeterySetCost", new EffectParams("PlayCardFromCemeterySetCostEffect",      false, false, EffectParameterType.Filter, EffectParameterType.Amount2) },
            { "PlaySpellFromCemetery", new EffectParams("PlaySpellFromCemeteryEffect",                  false, false, EffectParameterType.Filter) },
            { "PlaySpellFromCemeterySetCost", new EffectParams("PlaySpellFromCemeterySetCostEffect",    false, false, EffectParameterType.Filter, EffectParameterType.Amount2) },
            { "Salvage", new EffectParams("SalvageCardEffect",                                          false, false, EffectParameterType.Amount, EffectParameterType.Filter) },

            // Movement - Evolve Deck to Zone
            { "SummonFromEvolveDeck", new EffectParams("SummonFromEvolveDeckEffect",                    false, false, EffectParameterType.Filter, EffectParameterType.Amount) },

            // Movement - Banished Zone to Zone
            { "BanishedZoneToExArea", new EffectParams("BanishedZoneToExAreaEffect",                    true,  false, EffectParameterType.Amount, EffectParameterType.FilterOptional) },
            { "BanishedZoneToExAreaAndTarget", new EffectParams("BanishedZoneToExAreaAndTargetEffect",  true,  false, EffectParameterType.Amount, EffectParameterType.Filter, EffectParameterType.ListOfEffects) },

            // ------------------------------

            // Stat Effects
            { "DealDamage", new EffectParams("DealDamageEffect",                            EffectParameterType.Amount) },
            { "Engage", new EffectParams("EngageCardEffect")                                },
            { "EngageCard", new EffectParams("EngageCardEffect")                            },
            { "GiveStat", new EffectParams("GiveStatBoostEffect",                           EffectParameterType.StatType, EffectParameterType.Amount, EffectParameterType.Amount2DefaultNull) },
            { "GiveStatEndOfTurn", new EffectParams("GiveStatEndOfTurnEffect",              EffectParameterType.StatType, EffectParameterType.Amount, EffectParameterType.Amount2DefaultNull) },
            { "Refresh", new EffectParams("ReserveCardEffect")                              },
            { "Reserve", new EffectParams("ReserveCardEffect")                              },
            { "ReserveCard", new EffectParams("ReserveCardEffect")                          },
            { "ResetStat", new EffectParams("ResetStatEffect",                              EffectParameterType.StatType) },
            { "SetStat", new EffectParams("SetStatEffect",                                  EffectParameterType.StatType, EffectParameterType.Amount) },
            { "SetStatEndOfTurn", new EffectParams("SetStatEndOfTurnEffect",                EffectParameterType.StatType, EffectParameterType.Amount) },
            { "DealDamageDivided", new EffectParams("DealDamageDividedEffect",              false, true, EffectParameterType.Amount) },

            // Keyword Effects
            { "GiveKeyword", new EffectParams("GiveKeywordEffect",                                  EffectParameterType.Keyword) },
            { "GiveKeywordEndOfTurn", new EffectParams("GiveKeywordEndOfTurnEffect",                EffectParameterType.Keyword) },
            { "GiveKeywordEndOfNextTurn", new EffectParams("GiveKeywordEndOfNextTurnEffect",        EffectParameterType.Keyword) },

            // Counter Effects
            { "GiveCounter", new EffectParams("GiveCounterEffect",                          EffectParameterType.Keyword, EffectParameterType.Amount) },
            { "MoveCounter", new EffectParams("MoveCountersEffect",                         EffectParameterType.Keyword, EffectParameterType.AmountDefaultNull) },
            { "RemoveCounter", new EffectParams("RemoveCounterEffect",                      EffectParameterType.Keyword, EffectParameterType.AmountDefaultNull) },

            // ------------------------------

            // Token Effects
            { "CopyToken", new EffectParams("CopyTokenEffect",                              EffectParameterType.CreateTokenOption, EffectParameterType.Amount) },
            { "Transform", new EffectParams("TransformCardEffect",                          EffectParameterType.TokenName) },
            { "SummonToken", new EffectParams("SummonTokenEffect",                          false, false, EffectParameterType.TokenName, EffectParameterType.CreateTokenOption, EffectParameterType.Amount) },
            { "SummonTokenAndTarget", new EffectParams("SummonTokenAndTargetEffect",        false, false, EffectParameterType.TokenName, EffectParameterType.CreateTokenOption, EffectParameterType.Amount, EffectParameterType.ListOfEffects) },

            // ------------------------------

            // Effect Sequencing - Ordered Sequence
            { "DestroyAndControllerPerformEffect", new EffectParams("DestroyAndControllerPerformEffect",        EffectParameterType.SingleEffect) },
            { "OpponentPerformEffect", new EffectParams("OpponentPerformEffect",                                EffectParameterType.SingleEffect) },
            { "PerformAsEachTarget", new EffectParams("PerformAsEachTargetEffect",                              EffectParameterType.SingleEffect) },
            { "OrderedTargetForSequence", new EffectParams("OrderedTargetForEffectSequence",                    EffectParameterType.ListOfEffects) },
            { "PerformWithTargetAmount", new EffectParams("PerformWithTargetAmountEffect",                      EffectParameterType.Amount, EffectParameterType.ListOfEffects) },
            { "TargetForEffectSequence", new EffectParams("TargetForEffectSequence",                            EffectParameterType.ListOfEffects) },
            { "TargetForSequence", new EffectParams("TargetForEffectSequence",                                  EffectParameterType.ListOfEffects) },
            { "TargetForSequenceWithTargetAmount", new EffectParams("TargetForEffectSequenceWithTargetAmount",  EffectParameterType.Amount, EffectParameterType.ListOfEffects) },
            { "Sequence", new EffectParams("EffectSequence",                                                    false, false, EffectParameterType.ListOfEffects) },

            // Effect Sequencing - Choose From List
            { "ChooseAmountFromList", new EffectParams("ChooseAmountFromList",                              false, false, EffectParameterType.Amount, EffectParameterType.ListOfEffects) },
            { "ChooseAmountFromListWithRepeats", new EffectParams("ChooseAmountFromListWithRepeats",        false, false, EffectParameterType.Amount, EffectParameterType.ListOfEffects) },
            { "ChooseFromList", new EffectParams("ChooseEffectFromList",                                    false, false, EffectParameterType.ListOfEffects) },
            { "RollDiceForEffect", new EffectParams("RollDiceForEffect",                                    false, false, EffectParameterType.ListOfEffects6) },

            // ------------------------------

            // Other Effects
            { "Evolve", new EffectParams("EvolveEffect")                                                },
            { "EvolveNotOncePerTurn", new EffectParams("EvolveNotOncePerTurnEffect")                    },
            { "GiveAbility", new EffectParams("GiveAbilityEffect",                                      EffectParameterType.SingleEffect) },
            { "GiveAbilityEndOfTurn", new EffectParams("GiveAbilityEndOfTurnEffect",                    EffectParameterType.SingleEffect) },
            { "GiveTrait", new EffectParams("GiveTraitEffect",                                          EffectParameterType.Trait) },
            { "Steal", new EffectParams("StealCardEffect")                                              },
            { "StealAndTarget", new EffectParams("StealCardAndTargetEffect",                            EffectParameterType.ListOfEffects) },
            { "Shuffle", new EffectParams("ShuffleDeckEffect",                                          true, false) },
            { "ShuffleDeck", new EffectParams("ShuffleDeckEffect",                                      true, false) },
            { "CheckTop", new EffectParams("CheckTopDeckEffect",                                        false, false, EffectParameterType.CheckCardActions) },
            { "Complex", new EffectParams("ComplexEffect",                                              false, false, EffectParameterType.Function) },
            { "ComplexEffect", new EffectParams("ComplexEffect",                                        false, false, EffectParameterType.Function) },
            { "EvolveSelectTarget", new EffectParams("EvolveSelectTargetEffect",                        false, false, EffectParameterType.Filter) },
            { "ExtraTurn", new EffectParams("ExtraTurnEffect",                                          false, false) },
            { "FlipEvolveDeckFaceDown", new EffectParams("FlipEvolveDeckFaceDownEffect",                false, false, EffectParameterType.FilterOptional, EffectParameterType.AmountDefaultNull) },
            { "Fuse", new EffectParams("FuseEffect",                                                    false, false, EffectParameterType.ListOfEffects) },
            { "MinusCostAllCardsEndOfTurn", new EffectParams("MinusCostAllCardsEndOfTurnEffect",        false, false, EffectParameterType.Amount, EffectParameterType.FilterOptional) },
            { "MinusCostAllCardsEndOfTurnEx", new EffectParams("MinusCostAllCardsEndOfTurnExEffect",    false, false, EffectParameterType.Amount, EffectParameterType.FilterOptional) },
            { "MinusCostNextCardEndOfTurn", new EffectParams("MinusCostNextCardEndOfTurnEffect",        false, false, EffectParameterType.Amount, EffectParameterType.FilterOptional) },
            { "MinusCostNextCardEndOfTurnEx", new EffectParams("MinusCostNextCardEndOfTurnExEffect",    false, false, EffectParameterType.Amount, EffectParameterType.FilterOptional) },
            { "MinusNextLeaderDamageThisTurn", new EffectParams("MinusNextLeaderDamageThisTurnEffect",  false, false, EffectParameterType.Amount) },
            { "RevealTop", new EffectParams("RevealTopDeckEffect",                                      false, false, EffectParameterType.CheckCardActions) },
            { "RollDice", new EffectParams("RollDiceEffect",                                            false, false, EffectParameterType.Amount) },

            // ------------------------------

            // Passive - Modified Cost
            { "AdditionalCost", new EffectParams("AdditionalCostEffect",                    false, false) },
            { "AlternateCost", new EffectParams("AlternateCostEffect",                      false, false) },
            { "ReducedCost", new EffectParams("ReducedCostEffect",                          false, false, EffectParameterType.Amount) },
            { "ReducedCostFromEx", new EffectParams("ReducedCostFromExEffect",              false, false, EffectParameterType.Amount) },
        };

        private static Dictionary<string, EffectParams> PassiveEffectInfoDictionary = new()
        {
            { "GiveAbility", new EffectParams("GiveAbilityPassive",                         false, true, EffectParameterType.SingleEffect, EffectParameterType.PassiveDuration) },
            { "GiveKeyword", new EffectParams("GiveKeywordPassive",                         false, true, EffectParameterType.Keyword, EffectParameterType.PassiveDuration) },
            { "GiveName", new EffectParams("AddNamePassive",                                false, true, EffectParameterType.Name, EffectParameterType.PassiveDuration) },
            { "GiveStat", new EffectParams("GiveStatBoostPassive",                          false, true, EffectParameterType.StatType, EffectParameterType.Amount, EffectParameterType.PassiveDuration) },
            { "GiveTrait", new EffectParams("AddTraitPassive",                              false, true, EffectParameterType.Trait, EffectParameterType.PassiveDuration) },
            { "MinusCostOther", new EffectParams("MinusCostOtherPassive",                   false, true, EffectParameterType.Amount, EffectParameterType.PassiveDuration) },
            { "MinusCostOtherEx", new EffectParams("MinusCostOtherExPassive",               false, true, EffectParameterType.Amount, EffectParameterType.PassiveDuration) },

            { "DynamicPlusAbilityDamage", new EffectParams("DynamicPlusAbilityDamagePassive",   false, false, EffectParameterType.Amount, EffectParameterType.PassiveDuration) },
        };

        #endregion
    }
}
