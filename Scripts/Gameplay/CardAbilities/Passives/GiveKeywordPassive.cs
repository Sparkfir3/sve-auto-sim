using UnityEngine;
using Sirenix.OdinInspector;
using System.Collections;
using CCGKit;

namespace SVESimulator
{
    public class GiveKeywordPassive : SvePassiveEffect
    {
        [KeywordTypeField("Type"), Order(1)]
        public int keywordType;

        [KeywordValueField("Value"), Order(2)]
        public int keywordValue;

        // ------------------------------

        public override void ApplyPassive(RuntimeCard card, PlayerController player)
        {
            if(CCGKitExtensions.IsDamageModifier(keywordType))
                player.LocalEvents.AddDamageModifierToCard(card, (SVEProperties.DamageModifier)keywordType, keywordValue);
            else
                player.LocalEvents.ApplyKeywordToCard(card, keywordType, keywordValue, true);
        }

        public override void RemovePassive(RuntimeCard card, PlayerController player)
        {
            if(!player.GetPlayerInfo().namedZones[SVEProperties.Zones.Field].cards.Contains(card) && !player.GetOpponentInfo().namedZones[SVEProperties.Zones.Field].cards.Contains(card))
                return;
            if(CCGKitExtensions.IsDamageModifier(keywordType))
                player.LocalEvents.RemoveDamageModifierFromCard(card, (SVEProperties.DamageModifier)keywordType, keywordValue);
            else
                player.LocalEvents.ApplyKeywordToCard(card, keywordType, keywordValue, false);
        }
    }
}
