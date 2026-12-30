using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.Quests;

namespace NermNermNerm.Stardew.QuestableTractor
{
    public abstract class BaseQuest : ISimpleLog
    {
        // TODO: Look at this.  static?  Does it even work?
        // Putting this implementation here denies a few other usages, and it also means that our suppressions are
        //  tied to the quest, and thus get tossed out every day.  I can't say if that's a bug or a feature right now.
        private static readonly HashSet<string> oldNews = new HashSet<string>();

        /// <summary>
        ///   Hacky way to know if the call to <see cref="CheckIfComplete(NPC, Item?)"/> resulted in a call to <see cref="Spout"/>.
        /// </summary>
        private bool didNpcTalk;

        /// <summary>
        ///   Hacky way to pass information to Spout about whether the player is trying to force a dialog about the quest
        ///   by holding the needed item.
        /// </summary>
        private bool isHeldItemRelatedToQuest;

        private readonly Quest realQuest;

        public Quest RealQuest => this.realQuest;

        protected BaseQuest(BaseQuestController controller, Quest realQuest)
        {
            this.Controller = controller;
            this.realQuest = realQuest;
        }

        /// <summary>
        ///   Called from an OnSaveLoad implementation.
        /// </summary>
        public static void ClearOldNews()
        {
            oldNews.Clear();
        }

        protected BaseQuestController Controller { get; }

        /// <summary>
        ///  Called on either actual or possible interaction with an NPC that could have bearing on a quest.
        /// </summary>
        /// <param name="n">The NPC the player is interacting with.</param>
        /// <param name="item">
        ///   Null if this is coming from <see cref="Quest.OnNpcSocialized"/> and non-null if coming from
        ///   <see cref="Quest.OnItemOfferedToNpc"/>.  Note that just because it's null doesn't mean the
        ///   player doesn't have something in their hand!
        /// </param>
        /// <param name="probe">
        ///     True if the player is hovering over the NPC and (Utility.checkForCharacterInteractionAtTile) and the
        ///     object the player is holding can be given as a gift to that NPC.
        /// </param>
        /// <returns>
        ///  <para>
        ///   Documentation exists for <paramref name="probe"/> in NPC.tryToReceiveActiveObject, which says, regarding the return:
        ///   Whether to return what the method would return if called normally, but without actually accepting the item or making
        ///   any changes to the NPC. This is used to accurately predict whether the NPC would accept or react to the offer.
        ///  </para>
        ///  <para>
        ///   In the case where <paramref name="probe"/> is false and there is a held <paramref name="item"/> and the item's
        ///   isQuest property is true, a false return value will trigger a "Wrong person" error to show up in the HUD.
        ///  </para>
        /// </returns>
        public bool checkIfComplete(NPC n, Item? item, bool probe)
        {
            // TODO: The name (including its odd capitalization) is a reflection of the old SDV method of the same
            //  name, which was really janky.
            // TODO: Look into this more closely, particularly w/r/t 'probe'.  The idea is that you can hover
            //  over the NPC with your mouse and the item selected and tell if they'll be interested in talking
            //  about that item.  Not sure if the game really does that right.
            //

            if (probe)
            {
                return item is not null && this.IsConversationPiece(item);
            }

            // Don't do quest conversations in events.  Surprisingly, the bse game doesn't do this -- if you've
            // got a quest to talk to an NPC, that will go through even in an event.  It does seem wrong and
            // users have complained about it, so we'll do what seems like the right thing.
            if (Game1.eventUp)
            {
                return false;
            }

            // What's especially odd is that Quest.OnNpcSocialized can be called even if the player is holding an
            // item.  This mod has code in it to look at the player's held item, whether or not item is anything.
            // My guess at this point is that we can go ahead and call our own methods with item set to the player's
            // heldItem, and disregard the 'item' coming in here unless it's a probe.  That's what this line
            // is doing:
            item ??= Game1.player.ActiveItem;

            if (item is not null && !this.IsConversationPiece(item) && item is not Tool)
            {
                return false;
            }

            if (Game1.activeClickableMenu is not null)
            {
                return false;
            }

            this.isHeldItemRelatedToQuest = item is not null && this.IsConversationPiece(item);
            this.didNpcTalk = false;
            this.CheckIfComplete(n, item);
            return this.didNpcTalk;
        }

        protected abstract void CheckIfComplete(NPC n, Item? item);

        /// <summary>
        ///   Returns true if the player holding the item indicates that the player wants to talk about this quest.
        /// </summary>
        protected abstract bool IsConversationPiece(Item item);

        public void IndicateQuestHasMadeProgress()
        {
            Game1.playSound("questcomplete"); // Note documentation suggests it's for quest complete and "journal update".  That's what we are using it for.
        }

        public abstract void SetObjective();

        public void Spout(NPC n, string message)
        {
            if (oldNews.Add(n.Name + message) || this.isHeldItemRelatedToQuest)
            {
                this.didNpcTalk = true;
                Game1.DrawDialogue(new Dialogue(n, null, message));
            }
        }

        public void Spout(string message) => BaseQuestController.Spout(message);

        protected void AddQuestItemToInventory(string itemId)
        {
            var item = ItemRegistry.Create<StardewValley.Object>(itemId);
            item.questItem.Value = true;
            Game1.player.addItemByMenuIfNecessary(item, null, forceQueue:true);
        }

        protected bool TryTakeItemsFromPlayer(string itemId, int count = 1)
        {
            // This is busted for partial stacks e.g. 2 silver and one base item.
            string qualifiedItemId = ItemRegistry.IsQualifiedItemId(itemId) ? itemId : "(O)" + itemId;
            if (Game1.player.Items.Where(i => i?.QualifiedItemId == qualifiedItemId).Sum(c => c.Stack) < count)
            {
                return false;
            }

            Game1.player.Items.ReduceId(qualifiedItemId, count);
            return true;
        }

        protected bool TryTakeItemsFromPlayer(string item1Id, int count1, string item2Id, int count2)
        {
            string qualifiedItem1Id = ItemRegistry.IsQualifiedItemId(item1Id) ? item1Id : "(O)" + item1Id;
            string qualifiedItem2Id = ItemRegistry.IsQualifiedItemId(item2Id) ? item2Id : "(O)" + item2Id;

            if (Game1.player.Items.Where(i => i?.QualifiedItemId == qualifiedItem1Id).Sum(c => c.Stack) < count1
                || Game1.player.Items.Where(i => i?.QualifiedItemId == qualifiedItem2Id).Sum(c => c.Stack) < count2)
            {
                return false;
            }

            Game1.player.Items.ReduceId(qualifiedItem1Id, count1);
            Game1.player.Items.ReduceId(qualifiedItem2Id, count2);
            return true;
        }

        public void SetDisplayAsNew()
        {
            this.realQuest.showNew.Value = true;
        }

        public string questTitle { get => this.realQuest.questTitle; set => this.realQuest.questTitle = value; }
        public string questDescription { get => this.realQuest.questDescription; set => this.realQuest.questDescription = value; }
        public string CurrentObjective
        {
            get => this.realQuest.currentObjective;
            set
            {
                if (this.realQuest.currentObjective != value)
                {
                    if (!string.IsNullOrEmpty(this.realQuest.currentObjective))
                    {
                        // Quest title and objective are not sent over the wire from the host, and so are empty.
                        this.Controller.AddQuestProgressChatMessage();
                    }
                    this.realQuest.currentObjective = value;
                }
            }
        }

        public void MarkAsViewed() => this.realQuest.MarkAsViewed();

        public virtual void WriteToLog(string message, StardewModdingAPI.LogLevel level, bool isOnceOnly)
            => this.Controller.WriteToLog(message, level, isOnceOnly);
    }

    public abstract class BaseQuest<TState> : BaseQuest
        where TState : struct
    {
        protected BaseQuest(BaseQuestController<TState> controller, Quest realQuest) : base(controller, realQuest) { }

        protected new BaseQuestController<TState> Controller => (BaseQuestController<TState>)base.Controller;

        public TState State
        {
            get => this.Controller.State;
            protected set
            {
                if (!this.State.Equals(value))
                {
                    this.IndicateQuestHasMadeProgress();
                    this.Controller.State = value;
                    this.SetObjective();
                }
            }
        }
    }
}
