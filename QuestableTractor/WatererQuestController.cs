using StardewValley;
using StardewValley.Quests;
using static NermNermNerm.Stardew.LocalizeFromSource.SdvLocalize;

namespace NermNermNerm.Stardew.QuestableTractor
{
    public class WatererQuestController
        : TractorPartQuestController<WatererQuestState>
    {
        public WatererQuestController(ModEntry mod) : base(mod) { }

        public override void Fix()
        {
            this.EnsureInventory(ObjectIds.BustedWaterer, this.OverallQuestState == OverallQuestState.InProgress && this.State < WatererQuestState.WaitForMaruDay1);
            this.EnsureInventory(ObjectIds.WorkingWaterer, this.OverallQuestState == OverallQuestState.InProgress && this.State == WatererQuestState.InstallPart);
        }

        protected override WatererQuest CreatePartQuest(Quest realQuest) => new WatererQuest(this, realQuest);

        protected override string QuestCompleteMessage => L("Awesome!  You've now got a way to water your crops with your tractor!#$b#HINT: To use it, equip the watering can while on the tractor.");

        public override string ModDataKey => ModDataKeys.WateringQuestStatus;

        protected override string WorkingAttachmentPartId => ObjectIds.WorkingWaterer;

        public override string BrokenAttachmentPartId => ObjectIds.BustedWaterer;

        public override string HintTopicConversationKey => ConversationKeys.WatererNotFound;

        protected override void AnnounceGotBrokenPart(Item brokenPart)
        {
            // We want to act a lot differently than we do in the base class, as we got the item through fishing, holding it up would look dumb
            Spout(L("Whoah that was heavy!  Looks like an irrigator attachment for a tractor under all that mud!"));
        }

        protected override WatererQuestState AdvanceStateForDayPassing(WatererQuestState oldState)
        {
            return oldState switch
            {
                WatererQuestState.WaitForMaruDay1 => WatererQuestState.WaitForMaruDay2,
                WatererQuestState.WaitForMaruDay2 => WatererQuestState.WaitForMaruGetMail,
                _ => oldState
            };
        }

        protected override void OnStateChanged()
        {
            base.OnStateChanged();
            if (this.State == WatererQuestState.WaitForMaruGetMail)
            {
                this.AddMailIfCorrectPlayer(MailKeys.WatererRepaired);
            }
        }
    }
}
