using System.Collections;
using System.Collections.Generic;
using CCGKit;
using SVESimulator.UI;
using UnityEngine;

namespace SVESimulator
{
    public class DynamicPlayPointCost : SveCost
    {
        public override string GetReadableString(GameConfiguration config)
        {
            return $"Dynamic Play Points";
        }

        public override bool CanPayCost(PlayerController player, RuntimeCard card, string abilityName)
        {
            return true;
        }

        public override IEnumerator PayCost(PlayerController player, CardObject card, string abilityName, PaidCostData_Raw costDataRaw)
        {
            int currentPlayPoints = player.GetPlayerInfo().namedStats[SVEProperties.PlayerStats.PlayPoints].effectiveValue;
            if(currentPlayPoints <= 0)
                yield break;
            bool waiting = true;

            GameUIManager.SelectAmount.Open(0, currentPlayPoints, "Select Amount of Play Points", null, selectedAmount =>
            {
                costDataRaw.PlayPoints = selectedAmount;
                waiting = false;
            });
            yield return new WaitUntil(() => !waiting);
            yield return null;
        }
    }
}
