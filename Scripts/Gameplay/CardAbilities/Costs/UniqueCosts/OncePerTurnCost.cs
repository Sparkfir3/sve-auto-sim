using CCGKit;

namespace SVESimulator
{
    public class OncePerTurnCost : XTimesPerTurnCost
    {
        protected override int TimesPerTurn => 1;

        public override string GetReadableString(GameConfiguration config)
        {
            return "Once Per Turn";
        }
    }
}
