using System.Collections.Generic;

namespace SVESimulator
{
    public class MinusCostAllCardsEndOfTurnExEffect : MinusCostNextCardEndOfTurnExEffect
    {
        protected override MinusCostOtherPassive.ActiveConditionDelegate GetActiveCondition(PlayerController player, Dictionary<SVEFormulaParser.CardFilterSetting, string> filterDict)
        {
            return (_, _) => true;
        }
    }
}
