using System;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Xna.Framework;
using StardewValley.Menus;
using StardewValley.Quests;
using static NermNermNerm.Stardew.LocalizeFromSource.SdvLocalize;

namespace NermNermNerm.Stardew.QuestableTractor
{
    /// <summary>
    ///   This class represents aspects of the class that need monitoring whether or not the player is
    ///   actually on the quest.  For example, if there are triggers that start the quest, the controller
    ///   will detect them.  The controller is also the place that knows whether the quest has been
    ///   completed or not.
    /// </summary>
    /// <remarks>
    ///   Quest Controllers should be constructed when the mod is initialized (in <code>Mod.Entry</code>)
    ///   and they are never destroyed.
    /// </remarks>
    public abstract class BaseQuestController : ISimpleLog
    {
        protected BaseQuestController(ModEntry mod)
        {
            this.Mod = mod;
        }

        public static readonly string QuestCompleteStateMagicWord = I("Complete");

        public ModEntry Mod { get; }

        public abstract string ModDataKey { get; }

        public bool IsStarted => this.OverallQuestState != OverallQuestState.NotStarted;
        public bool IsComplete => this.OverallQuestState == OverallQuestState.Completed;

        public static void Spout(string message)
        {
            Game1.DrawDialogue(new Dialogue(null, null, message));
        }

        /// <summary>
        ///   Attempt to fix a player in a broken state.
        /// </summary>
        public abstract void Fix();

        protected void EnsureInventory(string itemId, bool shouldContain)
        {
            if (shouldContain)
            {
                this.EnsureItemIsInInventory(itemId);
            }
            else
            {
                this.EnsureItemIsNotInInventory(itemId);
            }
        }

        private void EnsureItemIsInInventory(string itemId)
        {
            string qiid = ItemRegistry.QualifyItemId(itemId)!;
            if (!Game1.player.Items.Any(i => i?.QualifiedItemId == qiid))
            {
                var restoredItem = ItemRegistry.Create(qiid);
                if (restoredItem is StardewValley.Object o)
                {
                    o.questItem.Value = true;
                }
                Game1.player.addItemToInventory(restoredItem);
            }
        }

        private void EnsureItemIsNotInInventory(string itemId)
        {
            string qiid = ItemRegistry.QualifyItemId(itemId)!;
            while (Game1.player.Items.Any(i => i?.QualifiedItemId == qiid))
            {
                Game1.player.removeFirstOfThisItemFromInventory(qiid);
            }
        }

        /// <summary>
        ///   Conversation keys are managed mod-wide, as there's a complex interplay, where
        ///   the main-quest conversation key is thrown up until that one gets started,
        ///   and then the part quest hints get dribbled out later.
        /// </summary>
        public virtual string? HintTopicConversationKey { get; } = null;

        /// <summary>
        ///   Registers for watching for an item appearing in the player's inventory.
        ///   The assumption is that <paramref name="itemId"/> is a quest item, and
        ///   <paramref name="onItemAddedToHostPlayer"/> will only be called if the host player
        ///   gets the item.
        /// </summary>
        /// <param name="itemId">The item to watch for</param>
        /// <param name="onItemAddedToHostPlayer">A callback for when the host player gets the item.</param>
        protected void MonitorInventoryForItem(string itemId, Action<Item> onItemAddedToHostPlayer)
        {
            this.Mod.QuestControllers.MonitorInventoryForItem(itemId, onItemAddedToHostPlayer);
        }

        protected void StopMonitoringInventoryFor(string itemId)
        {
            this.Mod.QuestControllers.StopMonitoringInventoryFor(itemId);
        }

        [DisallowNull]
        protected string? RawQuestState
        {
            get
            {
                Game1.getFarm().modData.TryGetValue(this.ModDataKey, out string? oldValuePair);
                string[] pair = (oldValuePair ?? "").Split('\n', 2);
                return pair.Length == 2 ? pair[1] : null;
            }
            set
            {
                if (value is null)
                {
                    throw new InvalidOperationException(I("RawQuestState should never be set to null"));
                }

                Game1.getFarm().modData.TryGetValue(this.ModDataKey, out string? oldValuePair);
                string[] pair = (oldValuePair ?? "").Split('\n', 2);
                (string? oldSetter, string? oldValue) = pair.Length == 2 ? (pair[0], pair[1]) : (null, null);

                if (oldValue == value)
                {
                    return;
                }

                this.LogTrace($"Farm.ModData[{this.ModDataKey}] set to '{value}'");
                string newSetter = (!string.IsNullOrEmpty(oldSetter) && Game1.timeOfDay == 600) ? oldSetter : Game1.player.Name;
                Game1.getFarm().modData[this.ModDataKey] = newSetter + "\n" + value;
            }
        }

        private string? PlayerNameOfLastSetter
        {
            get
            {
                Game1.getFarm().modData.TryGetValue(this.ModDataKey, out string? oldValuePair);
                string[] pair = (oldValuePair ?? "").Split('\n', 2);
                return pair.Length == 2 ? pair[0] : null;
            }
        }

        public void MarkComplete()
        {
            this.RawQuestState = QuestCompleteStateMagicWord;
        }

        protected OverallQuestState OverallQuestState
        {
            get
            {
                string? state = this.RawQuestState;
                if (state is null)
                    return OverallQuestState.NotStarted;
                else if (state == QuestCompleteStateMagicWord)
                    return OverallQuestState.Completed;
                else
                    return OverallQuestState.InProgress;
            }
        }

        /// <summary>
        ///   This is a hacky way to deal with quest completion until something more clever can be thought up.
        ///   Right now this gets called in the 1-second-tick callback.
        /// </summary>
        public virtual void PlayerIsInGarage(Item itemInHand) {}

        public virtual void WriteToLog(string message, LogLevel level, bool isOnceOnly)
            => ((ISimpleLog)this.Mod).WriteToLog(message, level, isOnceOnly);

        /// <summary>
        ///   Creates a new instance of the Quest object, assuming the State is correct.
        /// </summary>
        /// <param name="realQuest"></param>
        /// <remarks>
        ///   Perhaps it should also take the role of ensuring that the state is actually valid
        ///   and correcting it if not.
        /// </remarks>
        public abstract BaseQuest CreateQuest(Quest realQuest);

        protected abstract string InitialQuestState { get; }

        /// <summary>
        ///   Makes the current player join the quest, in whatever state it's currently in.
        ///   If the player is on the quest, then it returns the existing quest.  It creates
        ///   a HUD message telling the player they joined the quest if the quest is already
        ///   underway.
        /// </summary>
        public BaseQuest JoinQuest()
        {
            var existingQuest = this.GetQuest();
            if (existingQuest is not null)
            {
                return existingQuest;
            }

            bool questWasStartedAlready = this.RawQuestState is not null;
            this.RawQuestState ??= this.InitialQuestState;

            var realQuest = new Quest { canBeCancelled = { Value = true } };
            var quest = this.CreateQuest(realQuest);
            quest.SetObjective();
            this.Mod.QuestControllers.AddQuestToPlayersLog(this, realQuest);
            if (questWasStartedAlready)
            {
                Game1.addHUDMessage(new HUDMessage(LF($"Quest joined: {quest.questTitle}")) { noIcon = true });
            }
            else
            {
                // The ceremony for starting the quest needs to be handled by a caller or something,
                // as it usually involves a starting item.
                quest.SetDisplayAsNew();
            }
            return quest;
        }

        /// <summary>
        ///   Gets a BaseQuest object for this quest if the player is on it, else it returns null.
        /// </summary>
        protected BaseQuest? GetQuest(Farmer? farmer = null)
        {
            var realQuest = this.Mod.QuestControllers.GetQuest(this, farmer);
            return realQuest is null ? null : this.CreateQuest(realQuest);
        }

        public bool IsOnQuest(Farmer? farmer = null)
        {
            return this.GetQuest(farmer) is not null;
        }


        public void HandleStateChanged()
        {
            this.OnStateChanged();

            // Convo topics should only be active when the quest isn't started, so any state change
            // implies it is started.
            if (this.HintTopicConversationKey is not null)
            {
                Game1.player.activeDialogueEvents.Remove(this.HintTopicConversationKey);
            }

            var quest = this.GetQuest();
            if (quest is null)
            {
                // Player's not on the quest
            }
            else if (this.RawQuestState == QuestCompleteStateMagicWord)
            {
                this.AddQuestProgressChatMessage();
                this.Mod.QuestControllers.RemoveQuest(this);
            }
            else
            {
                quest.SetObjective();
            }
        }

        public void AddQuestProgressChatMessage()
        {
            var quest = this.GetQuest();
            if (Game1.timeOfDay != 600 && quest is not null)
            {
                string? playerWhoDidIt = this.PlayerNameOfLastSetter;
                if (playerWhoDidIt != Game1.player.Name)
                {
                    string message = this.IsComplete
                        ? LF($"{playerWhoDidIt} completed the '{quest.questTitle}' quest!")
                        : LF($"{playerWhoDidIt} made progress on the '{quest.questTitle}' quest!");

                    Game1.chatBox.addInfoMessage(message);
                }
            }
        }

        protected void EnsureSomebodyIsOnTheQuest()
        {
            if (Game1.player.IsMainPlayer && !Game1.getOnlineFarmers().Any(this.IsOnQuest))
            {
                this.JoinQuest();
            }
        }

        /// <summary>
        ///   Called when the current player or another player does something that changes the quest state.
        ///   It is also called whenever a farmhand joins the game, so ensure any 'if state==' actions
        ///   can be run more than once.
        /// </summary>
        protected virtual void OnStateChanged() { }

        /// <summary>
        ///   Adds the given mail key if the current player is the right one to get the mail
        ///   (last one to interact with the quest line).  It can only sensibly be called
        ///   from <see cref="OnStateChanged"/> to work correctly because that runs for
        ///   all online players, and it runs at start-of-day.  It adds mail to farmhands
        ///   if they were the ones that initiated the mail.  It adds mail to the master
        ///   player if they initiated the mail or the player that did initiate it is offline.
        /// </summary>
        /// <remarks>
        ///  <para>
        ///   Note that this activity used to be initiated by the state-change code, which
        ///   exclusively runs on the host game.  But it seems that changing another player's
        ///   mail queue doesn't work.
        ///  </para>
        ///  <para>
        ///   There are several places where NPC's will respond overnight, and for those,
        ///   right now, we're just immediately loading it into the player's mailForNextDay.
        ///   These risk problems if the player disconnects for a long period after
        ///   setting that in motion.  However, I *think* that none of those mails contain
        ///   crucial quest parts, and the quest can be carried on without them.
        ///  </para>
        /// </remarks>
        protected void AddMailIfCorrectPlayer(string mailKey)
        {
            string? lastActivePlayer = this.PlayerNameOfLastSetter;
            if (Game1.player.Name == lastActivePlayer
                || (Game1.player == Game1.MasterPlayer && !Game1.getOnlineFarmers().Any(f => f.Name == lastActivePlayer)))
            {
                // This method is often called from OnStateChanged, which is called from OnDayStart among other places.
                // The goal is to ensure that it somebody can advance the quest if 'lastActivePlayer' isn't around.
                // Checking MasterPlayer as well as the current player tries to prevent multiple copies of the letter
                // arriving, but it doesn't fully guarantee it, and it could be that fully guaranteeing it would be
                // worse than not.  E.g. Player gets the mail, but then goes offline before reading the mail.
                if (!Game1.player.hasOrWillReceiveMail(mailKey) && !Game1.MasterPlayer.hasOrWillReceiveMail(mailKey))
                {
                    this.JoinQuest();
                    Game1.player.mailbox.Add(mailKey);
                }
            }
        }

        /// <summary>
        ///   Called once at the start of every day when the quest is not started.
        /// </summary>
        /// <remarks>
        ///   Implementations should ensure that the triggers necessary to start the quest are present.
        /// </remarks>
        protected virtual void OnDayStartedQuestNotStarted() { }

        /// <summary>
        ///   Called once at the start of every day when the quest is in progress.
        /// </summary>
        /// <remarks>
        ///   Implementations should use this to ensure that items are placed correctly and do any
        ///   day-over-day quest advancements.
        /// </remarks>
        protected virtual void OnDayStartedQuestInProgress() { }

        public void HandleDayStarted()
        {
            switch (this.OverallQuestState)
            {
                case OverallQuestState.NotStarted:
                    this.OnDayStartedQuestNotStarted();
                    break;
                case OverallQuestState.InProgress:
                    this.OnDayStartedQuestInProgress();
                    break;
                default:
                case OverallQuestState.Completed:
                    // We don't have any quests that could use an on-complete event...
                    break;
            }
        }
    }

    public abstract class BaseQuestController<TQuestState>
        : BaseQuestController
        where TQuestState : struct
    {
        protected BaseQuestController(ModEntry mod) : base(mod) { }

        protected override string InitialQuestState => default(TQuestState).ToString()!;

        public TQuestState State
        {
            get => this.GetState();
            set { this.RawQuestState = value.ToString()!; }
        }

        public TQuestState GetState()
        {
            string? rawState = this.RawQuestState;
            if (rawState == null)
            {
                throw new InvalidOperationException(I("State should not be queried when the quest isn't started"));
            }

            if (!this.TryParse(rawState, out TQuestState result))
            {
                // Part of the design of the state enums should include making sure that the default value of
                // the enum is the starting condition of the quest, so we can possibly recover from this error.
                this.LogError($"{this.GetType().Name} quest has invalid state: {rawState}");
            }

            return result;
        }

        protected virtual bool TryParse(string rawState, out TQuestState result) => Enum.TryParse(rawState, out result);

        protected override void OnDayStartedQuestInProgress()
        {
            if (Game1.player == Game1.MasterPlayer)
            {
                this.State = this.AdvanceStateForDayPassing(this.State);
            }
        }

        protected abstract TQuestState AdvanceStateForDayPassing(TQuestState oldState);
    }
}
