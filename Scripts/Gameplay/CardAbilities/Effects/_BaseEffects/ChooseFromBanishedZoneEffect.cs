namespace SVESimulator
{
    public abstract class ChooseFromBanishedZoneEffect : ChooseFromCardStackEffect
    {
        protected override void InitializeSelectionArea(PlayerController player, CardSelectionArea selectionArea)
        {
            int cardCount = player.ZoneController.banishedZone.AllCards.Count;
            selectionArea.Enable(CardSelectionArea.SelectionMode.SelectCardsFromBanishedZone, cardCount, cardCount, slotBackgroundsActive: false);
            selectionArea.SetFilter(filter);
            selectionArea.AddBanished();
        }
    }
}
