using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Sparkfire.Utility;
using UnityEngine;
using CCGKit;

namespace SVESimulator
{
    public partial class ComplexEffect : SveEffect
    {
        #region Variables

        [StringField("Function", width = 200), Order(1)]
        public string function;

        [NonSerialized]
        private PlayerController player;
        [NonSerialized]
        private int pointerL = 0, pointerR = 0;
        [NonSerialized]
        private int triggerInstanceId, sourceInstanceId;
        [NonSerialized]
        private string triggerZone, sourceZone;
        [NonSerialized]
        private bool forceExit;
        
        private Dictionary<string, CE_Object> variables = new();

        #endregion

        // ------------------------------

        #region Main Resolve

        public override void Resolve(PlayerController player, int triggeringCardInstanceId, string triggeringCardZone, int sourceCardInstanceId, string sourceCardZone, Action onComplete = null)
        {
            ComplexLog(LogMode.Main, $"{function}\nLength = {function.Length}");

            this.player = player;
            triggerInstanceId = triggeringCardInstanceId;
            triggerZone = triggeringCardZone;
            sourceInstanceId = sourceCardInstanceId;
            sourceZone = sourceCardZone;
            SVEEffectPool.Instance.StartCoroutine(ResolveOverTime(onComplete));
        }

        private IEnumerator ResolveOverTime(Action onComplete)
        {
            variables.Clear();
            pointerL = 0;
            pointerR = 0;
            forceExit = false;

            while(pointerL < function.Length)
            {
                if(function[pointerL] == ' ' || function[pointerL] == '\n' || function[pointerL] == '\t' || function[pointerL] == '\r' || function[pointerL] == ';')
                {
                    pointerL++;
                    continue;
                }

                string token = function.NextWord(pointerL, out pointerR).ToLower();
                ComplexLog(LogMode.Main, $"Token: {token}");
                pointerL = pointerR;
                switch(token)
                {
                    // Variables
                    case "let":
                        yield return ParseNewVariable();
                        break;

                    // Perform effect
                    case "perform":
                        yield return PerformEffect();
                        break;
                    case "performcostless":
                        yield return PerformEffect(ignoreCosts: true);
                        break;
                    case "performif":
                        yield return PerformIfElse();
                        break;

                    // Other
                    default:
                        break;
                }

                if(forceExit)
                {
                    ComplexLog(LogMode.Main, $"Ending Resolve via forced exit");
                    onComplete?.Invoke();
                    yield break;
                }

                pointerL = pointerR + 1;
                yield return new WaitForEndOfFrame();
            }

            yield return new WaitForEndOfFrame();
            ComplexLog(LogMode.Main, $"Ending Resolve");
            onComplete?.Invoke();
        }

        #endregion

        // ------------------------------

        #region Variable Parsing

        private IEnumerator ParseNewVariable()
        {
            string variableName = function.NextWord(pointerL, out pointerL);
            ComplexLog(LogMode.Value, $"Variable Name = {variableName}");
            if(!function.NextWord(pointerL, out pointerL).Trim().Equals("="))
            {
                pointerR = pointerL;
                yield break;
            }

            pointerR = function.IndexOf('\n', pointerL);
            if(pointerR < pointerL)
                pointerR = function.Length - 1;
            string line = function[pointerL..pointerR].Trim();
            ComplexLog(LogMode.Value, $"Line = {line}");

            Task<CE_Object> task = ParseValue(line);
            yield return new WaitUntil(() => task.IsCompleted);
            CE_Object value = task.Result;

            variables[variableName] = value;
            ComplexLog(LogMode.Value, $"var {variableName} = {(value is CE_Value ce_value ? ce_value?.value : value.GetType())}");
        }

        // this function fucking sucks, who wrote this garbage? ...me? fuck
        private async Task<CE_Object> ParseValue(string line)
        {
            // Init
            int pointer = line.IndexOf('.'); // TODO - better token reading
            if(pointer < 0)
                pointer = line.Length;
            string token = line[..pointer].Trim();
            ComplexLog(LogMode.Value, $"Parsing raw token {token} // {pointer}");

            string args = null;
            if(token.Contains('('))
            {
                args = token.TextInsideParentheses(out int left, out _);
                token = token[..left];
            }
            ComplexLog(LogMode.Value, $"Parsing token {token} // {pointer}");

            // Get root object
            CE_Object obj = token switch
            {
                "revealTopDeck" =>              await RevealTopDeck(),
                "revealTopDeckCount" =>         await RevealTopDeckCount(args),
                "revealTopDeckUntilValue" =>    await RevealTopDeckUntilValue(args),
                "mill" =>                       await MillDeck(args),
                "millDeck" =>                   await MillDeck(args),
                "payCost" =>                    await PayEffectCost(args, true),
                "mayPayCost" =>                 await PayEffectCost(args, false),
                "getTargetPlayerCard" =>        await GetTargetCard(args, SVEProperties.SVEEffectTarget.TargetPlayerCard),
                "getTargetOpponentCard" =>      await GetTargetCard(args, SVEProperties.SVEEffectTarget.TargetOpponentCard),
                "getAllPlayerCards" =>          await GetTargetCards(args, SVEProperties.SVEEffectTarget.AllPlayerCards),
                "getAllOpponentCards" =>        await GetTargetCards(args, SVEProperties.SVEEffectTarget.AllOpponentCards),
                "getCardFromVar" =>             variables.GetValueOrDefault(args, null) as CE_Card,
                "parseValue" =>                 new CE_Value(SVEFormulaParser.ParseValue(args, player, sourceInstanceId, sourceZone).ToString()),
                _ => null
            };
            if(obj == null)
                return new CE_Value(ReplaceWithVariableValues(line));

            // Handle object properties/functions
            while(obj != null && obj is not CE_Value && !forceExit && pointer < line.Length)
            {
                switch(obj)
                {
                    case CE_Card:
                    case CE_CardList:
                    case CE_EffectCost:
                        token = null;
                        string[] parameters = null;
                        for(int i = ++pointer; token == null && i < line.Length; i++)
                        {
                            switch(line[i])
                            {
                                case '.':
                                    token = line[pointer..i];
                                    pointer = i;
                                    break;
                                case '(':
                                    token = line[pointer..i];
                                    parameters = line[i..].TextInsideParentheses(out _, out int length).Split();
                                    pointer = i + length;
                                    break;
                                default:
                                    continue;
                            }
                        }
                        if(token == null)
                        {
                            token = line[pointer..];
                            pointer = line.Length;
                        }
                        ComplexLog(LogMode.Value, $"Line = {line}" +
                            $"\nToken = {token} // Parameters = {(parameters != null ? string.Join(" ", parameters) : null)}" +
                            $"\nLine Pointer at {pointer}");
                        obj = await obj.GetValue(player, token, parameters);
                        break;

                    default:
                        break;
                }
            }
            return obj ?? new CE_Value("");
        }

        #endregion
    }
}
