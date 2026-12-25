namespace SVESimulator
{
    public class HandToFieldNoFanfareEffect : HandToFieldEffect
    {
        protected override string DebugName => nameof(HandToFieldNoFanfareEffect);
        protected override bool TriggerFanfare => false;
    }
}
