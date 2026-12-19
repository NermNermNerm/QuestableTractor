using System;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace NermNermNerm.Stardew.QuestableTractor
{
    /// <summary>
    ///   A class for polling the Master Player's ModData collection
    /// </summary>
    public class MasterPlayerModDataMonitor : IDisposable
    {
        private readonly IModHelper helper;
        private readonly string key;
        private readonly PerScreen<string?> valueAtLastCheck = new();
        private readonly Action onChange;

        public MasterPlayerModDataMonitor(IModHelper helper, string key, Action onChanged)
        {
            this.helper = helper;
            this.key = key;
            this.onChange = onChanged;

            if (Game1.MasterPlayer is null || Game1.player is null || Game1.IsMasterGame || Context.ScreenId != 0)
            {
                this.valueAtLastCheck.Value = null;
            }
            else
            {
                Game1.MasterPlayer.modData.TryGetValue(key, out string? value);
                this.valueAtLastCheck.Value = value;
            }

            this.helper.Events.GameLoop.OneSecondUpdateTicked += this.GameLoop_OneSecondUpdateTicked;
        }

        private void GameLoop_OneSecondUpdateTicked(object? sender, StardewModdingAPI.Events.OneSecondUpdateTickedEventArgs e)
        {
            if (Game1.MasterPlayer is null || Game1.player is null || Game1.IsMasterGame)
            {
                this.valueAtLastCheck.Value = null;
            }
            else
            {
                Game1.MasterPlayer.modData.TryGetValue(this.key, out string? currentValue);
                if (currentValue != this.valueAtLastCheck.Value)
                {
                    this.valueAtLastCheck.Value = currentValue;
                    this.onChange();
                }
            }
        }

        public void Dispose()
        {
            this.helper.Events.GameLoop.OneSecondUpdateTicked -= this.GameLoop_OneSecondUpdateTicked;
        }
    }
}
