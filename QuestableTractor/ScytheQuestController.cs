using StardewValley.Quests;
using StardewValley.TerrainFeatures;

using static NermNermNerm.Stardew.LocalizeFromSource.SdvLocalize;

namespace NermNermNerm.Stardew.QuestableTractor
{
    public class ScytheQuestController : TractorPartQuestController<ScytheQuestState>
    {
        public ScytheQuestController(ModEntry mod) : base(mod)
        {
            this.AddPetFinder();
        }

        public override void Fix()
        {
            // Assume that the player can't get the part because it's somewhere crazy
            this.PickUpBrokenAttachmentPart();
            this.EnsureInventory(ObjectIds.WorkingScythe, this.OverallQuestState == OverallQuestState.InProgress && this.State.Progress == ScytheQuestStateProgress.InstallPart);
            this.EnsureInventory(ObjectIds.BustedScythe, this.OverallQuestState == OverallQuestState.NotStarted
                || (this.OverallQuestState == OverallQuestState.InProgress && this.State.Progress < ScytheQuestStateProgress.InstallPart));
            this.EnsureInventory(ObjectIds.ScythePart1, this.OverallQuestState == OverallQuestState.InProgress && this.State is { Progress: < ScytheQuestStateProgress.InstallPart, VincentPartGot: true });
            this.EnsureInventory(ObjectIds.ScythePart2, this.OverallQuestState == OverallQuestState.InProgress && this.State is { Progress: < ScytheQuestStateProgress.InstallPart, JasPartGot: true });
        }

        protected override ScytheQuest CreatePartQuest(Quest realQuest) => new ScytheQuest(this, realQuest);
        protected override string WorkingAttachmentPartId => ObjectIds.WorkingScythe;
        public override string BrokenAttachmentPartId => ObjectIds.BustedScythe;
        public override string HintTopicConversationKey => ConversationKeys.ScytheNotFound;
        protected override string QuestCompleteMessage => L("Sweet!  You've now got a harvester attachment for your tractor!#$b#HINT: To use it, equip the scythe while on the tractor.");
        public override string ModDataKey => ModDataKeys.ScytheQuestStatus;
        protected override void HideStarterItemIfNeeded() => base.PlaceBrokenPartUnderClump(ResourceClump.hollowLogIndex);
        protected override ScytheQuestState AdvanceStateForDayPassing(ScytheQuestState oldState) => oldState;
        protected override bool TryParse(string rawState, out ScytheQuestState result) => ScytheQuestState.TryParse(rawState, out result);
    }
}
