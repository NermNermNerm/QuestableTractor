using System.Linq;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.GameData.GarbageCans;
using StardewValley.Quests;
using StardewValley.TerrainFeatures;

using static NermNermNerm.Stardew.LocalizeFromSource.SdvLocalize;

namespace NermNermNerm.Stardew.QuestableTractor
{
    internal class LoaderQuestController
        : TractorPartQuestController<LoaderQuestState>
    {
        private static readonly Vector2 placeInMineForShoes = new Vector2(48, 8);

        public LoaderQuestController(ModEntry mod) : base(mod)
        {
            this.AddPetFinder();
        }

        protected override string QuestCompleteMessage => L("Sweet!  You've now got a front-end loader attachment for your tractor to clear out debris!#$b#HINT: To use it, equip the pick or the axe while on the tractor.");
        public override string ModDataKey => ModDataKeys.LoaderQuestStatus;
        protected override string WorkingAttachmentPartId => ObjectIds.WorkingLoader;
        public override string BrokenAttachmentPartId => ObjectIds.BustedLoader;
        public override string HintTopicConversationKey => ConversationKeys.LoaderNotFound;

        protected override LoaderQuest CreatePartQuest(Quest realQuest)
        {
            return new LoaderQuest(this, realQuest);
        }

        protected override void OnDayStartedQuestInProgress()
        {
            base.OnDayStartedQuestInProgress();
            if (!Game1.player.IsMainPlayer) { }
            else if (this.State is >= LoaderQuestState.SnagAlexsOldShoes and < LoaderQuestState.DisguiseTheShoes)
            {
                this.PlantShoesNextToDwarf();
            }
            else
            {
                this.RemoveShoesNearDwarf();
            }

            if (this.State is >= LoaderQuestState.FindSomeShoes and < LoaderQuestState.GiveShoesToClint)
            {
                this.MonitorInventoryForItem(ObjectIds.AlexesOldShoe, this.OnPlayerGotOldShoes);
                this.MonitorInventoryForItem(ObjectIds.DisguisedShoe, this.OnPlayerGotDisguisedShoes);
            }
            else
            {
                this.StopMonitoringInventoryFor(ObjectIds.AlexesOldShoe);
                this.StopMonitoringInventoryFor(ObjectIds.DisguisedShoe);
            }
        }

        public override void Fix()
        {
            // Assume that the player can't get the part because it's somewhere crazy - clear it off the farm because we're always going to start the quest.
            this.PickUpBrokenAttachmentPart();

            this.EnsureInventory(ObjectIds.BustedLoader, this.OverallQuestState == OverallQuestState.NotStarted
                || (this.OverallQuestState == OverallQuestState.InProgress && this.State < LoaderQuestState.WaitForClint1));
            this.EnsureInventory(ObjectIds.WorkingLoader, this.OverallQuestState == OverallQuestState.InProgress && this.State == LoaderQuestState.InstallTheLoader);
            this.EnsureInventory(ObjectIds.AlexesOldShoe, this.OverallQuestState == OverallQuestState.InProgress && this.State == LoaderQuestState.DisguiseTheShoes);
            this.EnsureInventory(ObjectIds.DisguisedShoe, this.OverallQuestState == OverallQuestState.InProgress && this.State == LoaderQuestState.GiveShoesToClint);
        }

        protected override LoaderQuestState AdvanceStateForDayPassing(LoaderQuestState oldState)
        {
            switch (oldState)
            {
                case LoaderQuestState.LinusSniffing1:
                    return LoaderQuestState.LinusSniffing2;
                case LoaderQuestState.LinusSniffing2:
                    return LoaderQuestState.LinusSniffing3;
                case LoaderQuestState.LinusSniffing3:
                    return LoaderQuestState.LinusSniffing4;
                case LoaderQuestState.LinusSniffing4:
                    return LoaderQuestState.LinusSniffing5;
                case LoaderQuestState.WaitForClint1:
                    return LoaderQuestState.WaitForClint2;
                case LoaderQuestState.WaitForClint2:
                    return LoaderQuestState.PickUpLoader;
                default:
                    return oldState;
            }
        }

        protected override void OnStateChanged()
        {
            base.OnStateChanged();

            this.InvalidateGarbageCanData(); // <- overkill, but safe.
            if (this.State == LoaderQuestState.LinusSniffing5)
            {
                this.AddMailIfCorrectPlayer(MailKeys.LinusFoundShoes);
            }

            if (this.State == LoaderQuestState.DisguiseTheShoes && Game1.player.IsMainPlayer)
            {
                this.RemoveShoesNearDwarf();
            }

            if (this.State is >= LoaderQuestState.FindSomeShoes and < LoaderQuestState.GiveShoesToClint)
            {
                this.MonitorInventoryForItem(ObjectIds.AlexesOldShoe, this.OnPlayerGotOldShoes);
                this.MonitorInventoryForItem(ObjectIds.DisguisedShoe, this.OnPlayerGotDisguisedShoes);
            }
            else
            {
                this.StopMonitoringInventoryFor(ObjectIds.AlexesOldShoe);
                this.StopMonitoringInventoryFor(ObjectIds.DisguisedShoe);
            }

            if (this.State == LoaderQuestState.PickUpLoader)
            {
                this.EnsureSomebodyIsOnTheQuest();
                if (this.IsOnQuest())
                {
                    Game1.addHUDMessage(new HUDMessage(L("Clint should be done fixing the loader by now.")) { noIcon = true });
                }
            }
        }

        private void PlantShoesNextToDwarf()
        {
            var mines = Game1.locations.FirstOrDefault(l => l.Name == "Mine");
            if (mines is null)
            {
                this.LogWarning($"Couldn't find the Mine?!");
                return;
            }

            var alreadyPlaced = mines.getObjectAtTile((int)placeInMineForShoes.X, (int)placeInMineForShoes.Y);
            if (alreadyPlaced is null)
            {
                var o = ItemRegistry.Create<StardewValley.Object>(ObjectIds.AlexesOldShoe);
                o.questItem.Value = true;
                o.Location = mines;
                o.TileLocation = placeInMineForShoes;
                this.LogInfo($"{ObjectIds.AlexesOldShoe} placed at {placeInMineForShoes.X},{placeInMineForShoes.Y}");
                o.IsSpawnedObject = true;
                mines.objects[o.TileLocation] = o;
            }
        }

        private void RemoveShoesNearDwarf()
        {
            var mines = Game1.locations.FirstOrDefault(l => l.Name == "Mine");
            var removedShoes = mines?.removeObject(placeInMineForShoes, showDestroyedObject: false);
            this.LogTrace($"In RemoveShoesNearDwarf, Shoes removed? {removedShoes}");
        }

        private void InvalidateGarbageCanData()
        {
            this.Mod.Helper.GameContent.InvalidateCache("Data/GarbageCans");
        }

        private void OnPlayerGotOldShoes(Item oldShoes)
        {
            if (this.IsComplete)
            {
                this.LogWarning($"Player found {oldShoes.ItemId} when the Loader quest was not active");
                return;
            }

            var quest = (LoaderQuest)(this.GetQuest() ?? this.JoinQuest());
            quest.OnPlayerGotOldShoes(oldShoes);
        }

        private void OnPlayerGotDisguisedShoes(Item dyedShoes)
        {
            this.StopMonitoringInventoryFor(ObjectIds.DisguisedShoe);
            if (this.IsComplete)
            {
                this.LogWarning($"Player found {dyedShoes.ItemId} when the Loader quest was not active");
                return;
            }

            var quest = (LoaderQuest)(this.GetQuest() ?? this.JoinQuest());
            quest.OnPlayerGotDisguisedShoes(dyedShoes);
        }

        protected override void HideStarterItemIfNeeded()
        {
            this.PlaceBrokenPartUnderClump(ResourceClump.boulderIndex);
        }

        internal void EditGarbageCanAsset(GarbageCanData gcd)
        {
            if (this.OverallQuestState == OverallQuestState.InProgress &&
                this.State >= LoaderQuestState.FindSomeShoes && this.State < LoaderQuestState.DisguiseTheShoes)
            {
                this.LogTrace($"Added shoes to trashcan loot table");
                gcd.GarbageCans["Evelyn"].Items.Add(new GarbageCanItemData()
                {
                    ItemId = ObjectIds.AlexesOldShoe,
                    IgnoreBaseChance = true,
                    Condition = I("RANDOM 0.3 @addDailyLuck"),
                    Id = "QuestableTractor.AlexesOldShoe",
                });
            }
            else
            {
                this.LogTrace($"Left Evelyn's garbage can alone");
            }
        }
    }
}
