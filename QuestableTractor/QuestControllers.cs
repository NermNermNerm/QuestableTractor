using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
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
        private Dictionary<string, string> lastRecordedState = [];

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
            this.MigrateQuestDataFrom2_0();

            // For the master player, their state is guaranteed to be accurate to what was saved,
            // but non-local players may have missed some action.  So this is kinda a waste of time
            // for the master player.  Keeping it anyway.
            if (!Game1.player.IsMainPlayer)
            {
                foreach (var controller in this.controllers)
                {
                    controller.HandleStateChanged();
                }
            }

            if (Game1.player.questLog.Any(q => q.modData.ContainsKey(QuestControllerModDataKey)))
            {
                this.EnsureHarmonyPatchInstalled();
            }

            // TODO: Figure out if OnValueTargetUpdated *REALLY* doesn't work.  (It might have been
            //   actually working and the setObjective bug occluded it.)
            // Game1.getFarm().modData.OnValueTargetUpdated += ... was tried, but it didn't reliably
            // occur after modData was changed.  So we're doing some low-budget shenanigans in OneSecondTicked
            // to simulate the effect.
            this.lastRecordedState.Clear();
            var farmModData = Game1.getFarm().modData;
            foreach (var controller in this.controllers)
            {
                farmModData.TryGetValue(controller.ModDataKey, out string? currentValue);
                this.lastRecordedState[controller.ModDataKey] = currentValue;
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
                    Game1.getFarm().modData[controller.ModDataKey] = value;
                    if (value != BaseQuestController.QuestCompleteStateMagicWord)
                    {
                        controller.JoinQuest();
                    }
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
            Game1.player.questLog.RemoveWhere(q => q.modData.TryGetValue(QuestControllerModDataKey, out string? value) && value == controller.GetType().Name);
        }

        public Quest? GetQuest(BaseQuestController controller)
        {
            return Game1.player.questLog.FirstOrDefault(q => q.modData.TryGetValue(QuestControllerModDataKey, out string? value) && value == controller.GetType().Name);
        }

        public bool IsOnQuest(Farmer farmer, BaseQuestController controller)
        {
            return farmer.questLog.Any(q => q.modData.TryGetValue(QuestControllerModDataKey, out string? value) && value == controller.GetType().Name);
        }


        private void GameLoop_OneSecondUpdateTicked(object? sender, OneSecondUpdateTickedEventArgs e)
        {
            if (!Game1.hasLoadedGame)
            {
                return;
            }

            if (Context.IsMainPlayer)
            {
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
            }

            var farmModData = Game1.getFarm().modData;
            foreach (var controller in this.controllers)
            {
                this.lastRecordedState.TryGetValue(controller.ModDataKey, out string? oldValue);
                farmModData.TryGetValue(controller.ModDataKey, out string? newValue);
                if (oldValue != newValue)
                {
                    farmModData.TryGetValue(controller.LastTouchedModDataKey, out string? byWhom);
                    this.LogWarning($"FarmModData for '{controller.ModDataKey}' changed: '{oldValue}'=>'{newValue}' by '{byWhom}')");
                    controller.HandleStateChanged();
                    this.lastRecordedState[controller.ModDataKey] = newValue;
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

        public void WriteToLog(string message, LogLevel level, bool isOnceOnly)
        {
            this.mod.WriteToLog(message, level, isOnceOnly);
        }
    }
}
