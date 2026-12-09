using System;
using UnityEngine;
using CCGKit;

namespace SVESimulator
{
    public class CopyTokenEffect : SveEffect
    {
        [EnumField("Zone", width = 200), Order(1)]
        public SVEProperties.TokenCreationOption createTokenOption;

        [StringField("Amount", width = 100), Order(2)]
        public string amount = "1";

        [EnumField("Target", width = 200), Order(3)]
        public SVEProperties.SVEEffectTarget target = SVEProperties.SVEEffectTarget.Self;

        [StringField("Target Filter", width = 100), Order(4)]
        public string filter;

        // ------------------------------

        public override void Resolve(PlayerController player, int triggeringCardInstanceId, string triggeringCardZone, int sourceCardInstanceId, string sourceCardZone, Action onComplete = null)
        {
            int tokenCount = SVEFormulaParser.ParseValue(amount, player);
            ResolveOnTarget(player, triggeringCardInstanceId, triggeringCardZone, sourceCardInstanceId, sourceCardZone, target, filter, onTargetFound: targets =>
            {
                foreach(CardObject card in targets)
                {
                    string tokenName = LibraryCardCache.GetCard(card.RuntimeCard.cardId).name;
                    switch(createTokenOption)
                    {
                        case SVEProperties.TokenCreationOption.Field:
                        case SVEProperties.TokenCreationOption.ExArea:
                            for(int i = 0; i < tokenCount; i++)
                                player.LocalEvents.CreateToken(tokenName, createTokenOption);
                            break;
                        default:
                            Debug.LogError($"CopyTokenEffect - Token creation option {createTokenOption} not supported");
                            break;
                    }
                }
                onComplete?.Invoke();
            });
        }
    }
}
