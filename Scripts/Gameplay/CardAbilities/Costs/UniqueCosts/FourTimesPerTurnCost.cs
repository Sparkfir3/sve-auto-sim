using CCGKit;

namespace SVESimulator
{
    public class FourTimesPerTurnCost : XTimesPerTurnCost
    {
        protected override int TimesPerTurn => 4;

        public override string GetReadableString(GameConfiguration config)
        {
            return "Four Times Per Turn";
        }
    }
}
