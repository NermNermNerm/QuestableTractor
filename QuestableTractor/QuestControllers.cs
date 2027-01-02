using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Buildings;
using StardewValley.Quests;

using static NermNermNerm.Stardew.LocalizeFromSource.SdvLocalize;

namespace NermNermNerm.Stardew.QuestableTractor
{
    public class QuestControllers : ISimpleLog
    {
        private readonly IReadOnlyCollection<BaseQuestController> controllers;
        private readonly ModEntry mod;
        private const string QuestControllerModDataKey = "QuestableTractorMod.Controller";
        private bool hasHarmonyPatchBeenInstalled = false;
        private readonly PerScreen<Dictionary<string, string>?> lastRecordedState = new();
        private readonly Dictionary<string, Action<Item>> itemsToWatch = [];
        private bool isWatchingInventory;

        private static QuestControllers? instance = null;

        public QuestControllers(ModEntry mod, params BaseQuestController[] controllers)
        {
            if (instance is not null)
            {
                throw new InvalidOperationException(I("Expected only a single instance of this class to be created"));
            }
            instance = this;

            this.mod = mod;
            this.controllers = new List<BaseQuestController>(controllers);
            this.mod.Helper.Events.GameLoop.OneSecondUpdateTicked += this.GameLoop_OneSecondUpdateTicked;
        }

        public void HandleSaveLoaded()
        {
            if (Game1.player.IsMainPlayer)
            {
                this.MigrateQuestDataFrom2_0();
            }
            else
            {
                // For the master player, their state is guaranteed to be accurate to what was saved,
                // but non-local players may have missed some action.
                foreach (var controller in this.controllers.Where(c => c.IsStarted))
                {
                    if (controller.IsStarted)
                    {
                        controller.HandleStateChanged();
                    }
                }
            }

            // DayStarted events should populate this.
            this.itemsToWatch.Clear();
            this.mod.Helper.Events.Player.InventoryChanged -= this.Player_InventoryChanged;
            this.isWatchingInventory = false;

            if (Game1.player.questLog.Any(q => q.modData.ContainsKey(QuestControllerModDataKey)))
            {
                this.EnsureHarmonyPatchInstalled();
            }

            // TODO: Figure out if OnValueTargetUpdated *REALLY* doesn't work.  (It might have been
            //   actually working and the setObjective bug occluded it.)
            // Game1.getFarm().modData.OnValueTargetUpdated += ... was tried, but it didn't reliably
            // occur after modData was changed.  So we're doing some low-budget shenanigans in OneSecondTicked
            // to simulate the effect.
            this.lastRecordedState.Value ??= new();
            this.lastRecordedState.Value.Clear();
            var farmModData = Game1.getFarm().modData;
            foreach (var controller in this.controllers)
            {
                farmModData.TryGetValue(controller.ModDataKey, out string? currentValue);
                this.lastRecordedState.Value ??= new();
                this.lastRecordedState.Value[controller.ModDataKey] = currentValue;
            }
        }

        private void MigrateQuestDataFrom2_0()
        {
            if (Game1.player != Game1.MasterPlayer)
            {
                return;
            }

            foreach (var controller in this.controllers)
            {
                if (Game1.player.modData.TryGetValue(controller.ModDataKey, out string? value))
                {
                    Game1.getFarm().modData[controller.ModDataKey] = Game1.player.Name + "\n" + value;
                    if (value != BaseQuestController.QuestCompleteStateMagicWord)
                    {
                        controller.JoinQuest();
                    }
                    Game1.player.modData.Remove(controller.ModDataKey);
                }
            }
        }

        public void HandleDayStarted()
        {
            foreach (var qc in this.controllers)
            {
                // It's up to the QuestControllers to decide if their stuff matters for the current player.
                qc.HandleDayStarted();
            }
        }

        /// <summary>
        ///   Ensures the Quest object has the required metadata to recieve future
        ///   interactions and puts it into the player's quest log.
        /// </summary>
        public void AddQuestToPlayersLog(BaseQuestController controller, Quest quest)
        {
            this.EnsureHarmonyPatchInstalled();
            quest.modData[QuestControllerModDataKey] = controller.GetType().Name;
            Game1.player.questLog.Add(quest);
        }

        /// <summary>
        ///   Runs <see cref="BaseQuestController.Fix"/> on all the controllers.
        /// </summary>
        public void Fix()
        {
            foreach (var qc in this.controllers)
            {
                qc.Fix();
            }
        }

        /// <summary>
        /// Removes any quests associated with this controller from the player's log.
        /// </summary>
        public void RemoveQuest(BaseQuestController controller)
        {
            // Should this call Quest.completeQuest?  I don't see anything in the game code that would suggest it was important.
            // Some quests force you to go into the log and remove them from the log.  Then there's Qi quests where you don't.
            Game1.player.questLog.RemoveWhere(q => q.modData.TryGetValue(QuestControllerModDataKey, out string? value) && value == controller.GetType().Name);
        }

        public Quest? GetQuest(BaseQuestController controller, Farmer? f = null)
        {
            return (f ?? Game1.player).questLog.FirstOrDefault(q => q.modData.TryGetValue(QuestControllerModDataKey, out string? value) && value == controller.GetType().Name);
        }

        private void GameLoop_OneSecondUpdateTicked(object? sender, OneSecondUpdateTickedEventArgs e)
        {
            if (!Game1.hasLoadedGame)
            {
                // vv - Needed (or perhaps just "one way to do it") because when a new game is started, 'HasLoadedGame' will be true
                //      while the intro event is playing, and the SaveLoaded event only fires when the intros are done playing.
                this.lastRecordedState.Value ??= new();
                this.lastRecordedState.Value.Clear();
                return;
            }

            bool IsPlayerInGarage(Character c, Stable b)
                => b.intersects(new Rectangle(new Point((int)c.Position.X, (int)c.Position.Y - 128), new Point(64, 128)));

            if (Game1.player is not null
                && Game1.player.currentLocation is Farm
                && Game1.player.CurrentItem is not null
                && Game1.player.currentLocation.buildings
                    .OfType<Stable>()
                    .Where(s => s.buildingType.Value == TractorModConfig.GarageBuildingId)
                    .Any(s => IsPlayerInGarage(Game1.player, s)))
            {
                foreach (var qc in this.controllers)
                {
                    qc.PlayerIsInGarage(Game1.player.CurrentItem);
                    if (Game1.player.CurrentItem == null)
                    {
                        break;
                    }
                }
            }

            var farmModData = Game1.getFarm().modData;
            this.lastRecordedState.Value ??= new();
            foreach (var controller in this.controllers)
            {
                this.lastRecordedState.Value.TryGetValue(controller.ModDataKey, out string? oldValue);
                farmModData.TryGetValue(controller.ModDataKey, out string? newValue);
                if (oldValue != newValue)
                {
                    this.lastRecordedState.Value[controller.ModDataKey] = newValue!;

                    oldValue = (oldValue ?? "").Replace("\n", ":");
                    newValue = (newValue ?? "").Replace("\n", ":");
                    this.LogTrace($"{Game1.player!.Name} observed change of '{controller.ModDataKey}': '{oldValue}'=>'{newValue}')");
                    controller.HandleStateChanged();
                }
            }
        }

        private void EnsureHarmonyPatchInstalled()
        {
            // This has guards on it such that it only does the patch if QTM needs it.  QTM gets run a lot on
            // games where the player hasn't even started the quests or has long since completed them.
            // This keeps our patch from slowing things down at all.
            if (this.hasHarmonyPatchBeenInstalled)
            {
                return;
            }

            var onItemOfferedToNpcMethod = typeof(Quest).GetMethod("OnItemOfferedToNpc");
            ModEntry.Instance.Harmony.Patch(onItemOfferedToNpcMethod, prefix: new HarmonyMethod(typeof(QuestControllers), nameof(Prefix_OnItemOfferedToNpc)));

            var onOnNpcSocializedMethod = typeof(Quest).GetMethod("OnNpcSocialized");
            ModEntry.Instance.Harmony.Patch(onOnNpcSocializedMethod, prefix: new HarmonyMethod(typeof(QuestControllers), nameof(Prefix_OnNpcSocialized)));

            this.hasHarmonyPatchBeenInstalled = true;
        }

        private static bool Prefix_OnNpcSocialized(Quest __instance, NPC npc, bool probe, ref bool __result)
        {
            if (!__instance.modData.TryGetValue(QuestControllerModDataKey, out string? value))
            {
                return true;
            }

            var controller = instance!.controllers.FirstOrDefault(c => c.GetType().Name == value);
            if (controller is null)
            {
                instance.LogError($"Quest '{__instance.questTitle}' has a controller id of '{value}' which is not recognized.");
                return true;
            }

            var modQuest = controller.CreateQuest(__instance);
            __result = modQuest.checkIfComplete(npc, null, probe);
            return false;
        }

        private static bool Prefix_OnItemOfferedToNpc(Quest __instance, NPC npc, Item item, bool probe, ref bool __result)
        {
            if (!__instance.modData.TryGetValue(QuestControllerModDataKey, out string? value))
            {
                return true;
            }

            var controller = instance!.controllers.FirstOrDefault(c => c.GetType().Name == value);
            if (controller is null)
            {
                instance.LogError($"Quest '{__instance.questTitle}' has a controller id of '{value}' which is not recognized.");
                return true;
            }

            var modQuest = controller.CreateQuest(__instance);
            __result = modQuest.checkIfComplete(npc, item, probe);
            return false;
        }


        /// <summary>
        ///   Registers for watching for an item appearing in the player's inventory.
        ///   The assumption is that <paramref name="itemId"/> is a quest item, and
        ///   <paramref name="onItemAddedToHostPlayer"/> will only be called if the host player
        ///   gets the item.
        /// </summary>
        /// <param name="itemId">The item to watch for</param>
        /// <param name="onItemAddedToHostPlayer">A callback for when the host player gets the item.</param>
        public void MonitorInventoryForItem(string itemId, Action<Item> onItemAddedToHostPlayer)
        {
            if (!this.isWatchingInventory)
            {
                this.LogTrace($"{this.GetType().Name} Started monitoring inventory changes");
                this.mod.Helper.Events.Player.InventoryChanged += this.Player_InventoryChanged;
                this.isWatchingInventory = true;
            }

            if (!this.itemsToWatch.ContainsKey(itemId))
            {
                this.LogTrace($"{this.GetType().Name} Started monitoring inventory for {itemId}");
            }

            this.itemsToWatch[itemId] = onItemAddedToHostPlayer;
        }

        public void StopMonitoringInventoryFor(string itemId)
        {
            if (this.itemsToWatch.Remove(itemId))
            {
                this.LogTrace($"{this.GetType().Name} Stopped monitoring inventory for {itemId}");
            }

            if (!this.itemsToWatch.Any() && this.isWatchingInventory)
            {
                this.LogTrace($"{this.GetType().Name} Stopped monitoring inventory changes");
                this.mod.Helper.Events.Player.InventoryChanged -= this.Player_InventoryChanged;
                this.isWatchingInventory = false;
            }
        }

        private void Player_InventoryChanged(object? sender, StardewModdingAPI.Events.InventoryChangedEventArgs e)
        {
            foreach (var item in e.Added)
            {
                if (this.itemsToWatch.TryGetValue(item.ItemId, out var handler))
                {
                    handler(item);
                }
            }
        }


        public void WriteToLog(string message, LogLevel level, bool isOnceOnly)
        {
            this.mod.WriteToLog(message, level, isOnceOnly);
        }
    }
}
