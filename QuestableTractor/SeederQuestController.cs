using System.Linq;
using StardewValley;
using StardewValley.Quests;
using static NermNermNerm.Stardew.LocalizeFromSource.SdvLocalize;

namespace NermNermNerm.Stardew.QuestableTractor
{
    internal class SeederQuestController
        : TractorPartQuestController<SeederQuestState>
    {
        public SeederQuestController(ModEntry mod) : base(mod) { }

        public override void Fix()
        {
            this.EnsureInventory(ObjectIds.BustedSeeder, this.OverallQuestState == OverallQuestState.InProgress && this.State < SeederQuestState.WaitForAlexDay1);
            this.EnsureInventory(ObjectIds.WorkingSeeder, this.OverallQuestState == OverallQuestState.InProgress && this.State == SeederQuestState.InstallPart);
        }

        protected override SeederQuestState AdvanceStateForDayPassing(SeederQuestState oldState)
        {
            return oldState switch
            {
                SeederQuestState.WaitForEvelyn => SeederQuestState.TalkToAlex1,
                SeederQuestState.WaitForHaleyDay1 => SeederQuestState.TalkToAlex2,
                SeederQuestState.WaitForAlexDay1 => SeederQuestState.WaitForAlexDay2,
                SeederQuestState.WaitForAlexDay2 => SeederQuestState.GetPartFromGeorge,
                _ => oldState
            };
        }

        protected override void OnStateChanged()
        {
            base.OnStateChanged();
            if (this.State == SeederQuestState.GetPartFromGeorge)
            {
                this.AddMailIfCorrectPlayer(MailKeys.AlexThankYouMail);
            }
        }

        protected override SeederQuest CreatePartQuest(Quest realQuest) => new SeederQuest(this, realQuest);

        protected override string QuestCompleteMessage => L("Awesome!  You've now got a way to plant and fertilize crops with your tractor!#$b#HINT: To use it, equip seeds or fertilizers while on the tractor.");

        public override string ModDataKey => ModDataKeys.SeederQuestStatus;

        protected override string WorkingAttachmentPartId => ObjectIds.WorkingSeeder;

        public override string BrokenAttachmentPartId => ObjectIds.BustedSeeder;

        public override string HintTopicConversationKey => ConversationKeys.SeederNotFound;

        protected override void OnDayStartedQuestNotStarted()
        {
            base.OnDayStartedQuestNotStarted();

            // Make sure we only send one of these
            if (Game1.player.getFriendshipHeartLevelForNPC("George") >= SeederQuest.GeorgeSendsBrokenPartHeartLevel
                && this.Mod.RestoreTractorQuestController.IsComplete
                && !Game1.getFarm().modData.ContainsKey(ModDataKeys.SeederQuestGeorgeSentMail))
            {
                var georgesFavorite = Game1.getOnlineFarmers()
                    .Where(f => f.getFriendshipHeartLevelForNPC("George") >= SeederQuest.GeorgeSendsBrokenPartHeartLevel)
                    .OrderByDescending(f => f.IsMainPlayer)
                    .ThenByDescending(f => f.getFriendshipLevelForNPC("George"))
                    .ThenBy(f => f.Name)
                    .FirstOrDefault();
                if (georgesFavorite == Game1.player)
                {
                    Game1.player.mailbox.Add(MailKeys.GeorgeSeederMail);
                    Game1.getFarm().modData[ModDataKeys.SeederQuestGeorgeSentMail] = Game1.player.Name;
                }
            }
        }

        protected override void OnDayStartedQuestInProgress()
        {
            base.OnDayStartedQuestInProgress();
            if (this.State == SeederQuestState.GetPartFromGeorge)
            {
                this.EnsureSomebodyIsOnTheQuest();
            }
        }
    }
}
