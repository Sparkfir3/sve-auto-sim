namespace SVESimulator
{
    public class HandToFieldNoFanfareAndTargetEffect : HandToFieldAndTargetEffect
    {
        protected override string DebugName => nameof(HandToFieldNoFanfareAndTargetEffect);
        protected override bool TriggerFanfare => false;
    }
}
