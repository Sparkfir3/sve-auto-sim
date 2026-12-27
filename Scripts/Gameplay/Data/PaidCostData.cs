using System.Collections.Generic;

namespace SVESimulator
{
    // a struct w/ arrays (no lists) to prevent excess network garbage
    public struct PaidCostData
    {
        public int PlayPoints;
        public MoveCardToZoneData[] CardsToMove;
        public MoveCardToZoneData[] FusedCards;
        public RemoveCounterData[] CountersToRemove;
        public int[] EngagedCardsInstanceIds;
        public bool ShuffleDeck;
    }

    // class w/ lists version for initial creation
    public class PaidCostData_Raw
    {
        public int PlayPoints;
        public List<MoveCardToZoneData> CardsToMove = new();
        public List<MoveCardToZoneData> FusedCards = new();
        public List<RemoveCounterData> CountersToRemove = new();
        public List<int> EngagedCardsInstanceIds = new();
        public bool ShuffleDeck = false;

        public PaidCostData ToStruct()
        {
            return new PaidCostData
            {
                PlayPoints = PlayPoints,
                CardsToMove = CardsToMove.ToArray(),
                FusedCards = FusedCards.ToArray(),
                CountersToRemove = CountersToRemove.ToArray(),
                EngagedCardsInstanceIds = EngagedCardsInstanceIds.ToArray(),
                ShuffleDeck = ShuffleDeck
            };
        }
    }
}
