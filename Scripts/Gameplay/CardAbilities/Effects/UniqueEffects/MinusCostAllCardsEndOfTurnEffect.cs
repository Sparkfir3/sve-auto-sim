using System.Collections.Generic;

namespace SVESimulator
{
    public class MinusCostAllCardsEndOfTurnEffect : MinusCostNextCardEndOfTurnEffect
    {
        protected override MinusCostOtherPassive.ActiveConditionDelegate GetActiveCondition(PlayerController player, Dictionary<SVEFormulaParser.CardFilterSetting, string> filterDict)
        {
            return (_, _) => true;
        }
    }
}
