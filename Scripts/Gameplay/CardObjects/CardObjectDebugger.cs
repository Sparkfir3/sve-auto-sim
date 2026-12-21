using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using CCGKit;
using Sirenix.OdinInspector;

namespace SVESimulator
{
    [RequireComponent(typeof(CardObject))]
    public class CardObjectDebugger : MonoBehaviour
    {
        [Serializable]
        private class SerializableRuntimeKeyword
        {
            public int keywordId;
            public int valueId;
            public string keywordName;

            public SerializableRuntimeKeyword(int keyword, int value)
            {
                keywordId = keyword;
                valueId = value;

                if(Enum.IsDefined(typeof(SVEProperties.DamageModifier), keyword))
                    keywordName = $"{(SVEProperties.DamageModifier)keyword} {value}";
                else if(Enum.IsDefined(typeof(SVEProperties.Counters), keyword))
                    keywordName = $"{CounterUtilities.FormatName(keyword)} {value}";
                else
                    keywordName = GameManager.Instance?.config?.keywords?[keywordId]?.values?[valueId]?.value ?? $"Undefined {keyword}-{value}";
            }
        }

        [SerializeField, Required]
        private CardObject card;

        [Title("Data"), ShowInInspector, ReadOnly, LabelText("Runtime Card Engaged")]
        private bool runtimeEngaged => card && card.Engaged;
        [ShowInInspector, ReadOnly, LabelText("Attached Card Instance IDs")]
        private string runtimeAttachedCards => card && card.RuntimeCard != null
            ? card.RuntimeCard.namedStats.TryGetValue(SVEProperties.CardStats.AttachedCardInstanceIDs, out Stat attachedStat) ? attachedStat.effectiveValue.ToString() : ""
            : "";
        [ShowInInspector, ReadOnly]
        private int damageTakenThisTurn => card && card.RuntimeCard != null
            ? card.RuntimeCard.namedStats.TryGetValue(SVEProperties.CardStats.DamageTakenThisTurn, out Stat damageTakenStat) ? damageTakenStat.effectiveValue : 0
            : -1;
        [ShowInInspector, TableList, ReadOnly]
        private List<SerializableRuntimeKeyword> keywords => card && card.RuntimeCard != null
            ? card.RuntimeCard.keywords?.Select(x => new SerializableRuntimeKeyword(x.keywordId, x.valueId))?.ToList()
            : new();

        // ------------------------------

#if UNITY_EDITOR
        [Title("Debug Buttons"), Button]
        private void TestFormulaIntParser(string formula, PlayerController player)
        {
            Debug.Log(SVEFormulaParser.ParseValue(formula, player, card.RuntimeCard));
        }

        private void OnValidate()
        {
            if(!card)
                card = GetComponent<CardObject>();
        }
#endif
    }
}
