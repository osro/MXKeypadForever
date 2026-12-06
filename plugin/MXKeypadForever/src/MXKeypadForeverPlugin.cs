namespace Loupedeck.MXKeypadForeverPlugin
{
    using System;

    // Plugin for the MX Keypad + the MX Keypad Forever WoW addon.
    // Nine actions (Slot 1..Slot 9) send the slot's key combo to WoW and show
    // the slot's spell name, read from the addon's SavedVariables file.
    public class MXKeypadForeverPlugin : Plugin
    {
        // We only use the plugin API (no external application API).
        public override Boolean UsesApplicationApiOnly => true;

        // Application plugin linked to WoW (see MXKeypadForeverApplication), so
        // Options+ can make a WoW-specific profile for the keypad.
        public override Boolean HasNoApplication => false;

        internal SlotStore Store { get; }

        // Real spell icons from wago.tools, cached in the plugin data directory
        // (see IconCache). Created in the constructor: Options+ loads the actions
        // (and their OnLoad subscribes to IconReady) before it calls Load().
        internal IconCache Icons { get; }

        public MXKeypadForeverPlugin()
        {
            PluginLog.Init(this.Log);
            PluginResources.Init(this.Assembly);
            this.Store = new SlotStore(() => this.TryGetPluginSetting("wowPath", out var value) ? value : null);
            this.Store.Changed += (_, _) => this.UpdateStatus();
            this.Store.Changed += (_, _) => this.PrefetchIcons();
            this.Icons = new IconCache(
                () => System.IO.Path.Combine(this.GetPluginDataDirectory(), "icons"),
                new IIconProvider[] { new WagoIconProvider(this.WebIconsEnabled) });
            // Read the addon's file now so pages and keys are known when Options+
            // loads the actions (their OnLoad runs before Load()).
            this.Store.Start();
        }

        public override void Load()
        {
            var version = typeof(MXKeypadForeverPlugin).Assembly.GetName().Version;
            PluginLog.Info($"MX Keypad Forever plugin {version?.ToString(3) ?? "?"} loaded");
            this.Store.Start();
            this.UpdateStatus();
        }

        public override void Unload()
        {
            this.Store.Dispose();
            this.Icons.Dispose();
        }

        // Fetch every slot's icon as soon as the addon's file is read, so keys
        // (including ones on pages Options+ isn't showing) have them ready.
        private void PrefetchIcons()
        {
            var ids = new System.Collections.Generic.List<Int64>();
            for (var i = 0; i < this.Store.PageCount * SlotStore.SlotCount; i++)
            {
                var icon = this.Store.GetSlot(i)?.Icon ?? 0;
                if (icon > 0)
                {
                    ids.Add(icon);
                }
            }
            this.Icons.Prefetch(ids);
        }

        // Web icons are on unless the plugin setting "webIcons" or the line
        // "webicons=off" in config.txt turns them off. Read on every fetch, so a
        // change applies without a restart.
        private Boolean WebIconsEnabled()
        {
            var value = this.TryGetPluginSetting("webIcons", out var setting) ? setting : SlotStore.ReadConfigValue("webicons");
            if (String.IsNullOrWhiteSpace(value))
            {
                return true;
            }
            value = value.Trim().ToLowerInvariant();
            return !(value == "off" || value == "false" || value == "0" || value == "no");
        }

        private void UpdateStatus()
        {
            if (this.Store.SourceFile == null)
            {
                this.OnPluginStatusChanged(Loupedeck.PluginStatus.Warning,
                    $"MXKeypadForever.lua not found. Install the addon, log in once, then /reload. Custom WoW folder: put wow=<path> in {SlotStore.ConfigFilePath()}");
            }
            else if (this.Store.CompareToAddon() is Int32 order && order != 0)
            {
                var message = order < 0
                    ? $"This plugin ({SlotStore.PluginVersion}) is older than the WoW addon ({this.Store.AddonVersion}). Update the plugin from https://github.com/osro/MXKeypadForever/releases"
                    : $"The WoW addon ({this.Store.AddonVersion}) is older than this plugin ({SlotStore.PluginVersion}). Update the addon from CurseForge or https://github.com/osro/MXKeypadForever/releases";
                PluginLog.Warning(message);
                this.OnPluginStatusChanged(Loupedeck.PluginStatus.Warning, message);
            }
            else
            {
                this.OnPluginStatusChanged(Loupedeck.PluginStatus.Normal, null);
            }
        }
    }
}
