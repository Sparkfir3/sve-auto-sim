using System.Linq;
using CCGKit;

namespace SVESimulator
{
    public class XTimesPerTurnCost : SveCost
    {
        [StringField("Amount", width = 100), Order(3)]
        public string amount;

        public override bool IsInternalCost => true;
        protected virtual int TimesPerTurn => SVEFormulaParser.ParseValue(amount);

        public override string GetReadableString(GameConfiguration config)
        {
            return $"{amount} Times Per Turn";
        }

        public override bool CanPayCost(PlayerController player, RuntimeCard card, string abilityName)
        {
            return player.AdditionalStats.AbilitiesUsedThisTurn.Count(x => x.instanceId == card.instanceId && x.cardId == card.cardId
                && x.abilityName.Equals(abilityName)) < TimesPerTurn;
        }
    }
}
