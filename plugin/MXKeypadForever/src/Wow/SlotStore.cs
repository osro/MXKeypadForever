namespace Loupedeck.MXKeypadForeverPlugin
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;

    internal sealed class SlotInfo
    {
        public String Type { get; set; }

        public String Name { get; set; }

        // Icon file ID the addon saved (0 if missing). Only used to pick a stable colour.
        public Int64 Icon { get; set; }
    }

    // Reads the MX Keypad Forever addon's SavedVariables file
    //   <WoW>/_forever_/WTF/Account/<ACCOUNT>/SavedVariables/MXKeypadForever.lua
    // and keeps the slot names and key combos of the current profile, for every
    // page. Slots and keys are flat: index = (page - 1) * 9 + slot - 1 here
    // (the file uses 1-based n = (page - 1) * 9 + slot; page 1 = 1..9, as in
    // files written before pages existed, which have no "pages" field).
    // WoW rewrites that file on /reload, logout and exit; we notice through a
    // FileSystemWatcher and, as a fallback, by polling the file's timestamp.
    internal sealed class SlotStore : IDisposable
    {
        public const Int32 SlotCount = 9;       // per page

        public const Int32 MaxPages = 5;

        public const Int32 DefaultPages = 3;    // the addon's default (DEFAULT_PAGES in Core.lua)

        public const Int32 MaxSlots = SlotCount * MaxPages;

        // Default combo prefix per page; slot number appended. Must match
        // DEFAULT_SETS in the addon's Core.lua.
        private static readonly String[] DefaultSets =
        {
            "ALT-CTRL-SHIFT-F", "ALT-CTRL-F", "ALT-SHIFT-F", "ALT-CTRL-SHIFT-", "ALT-CTRL-SHIFT-NUMPAD",
        };

        private const String FileName = "MXKeypadForever.lua";
        private const String FlavorFolder = "_forever_"; // WoW Forever's folder inside the WoW install

        private readonly Object _lock = new Object();
        private readonly List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();
        private readonly Func<String> _settingOverride;
        private Timer _timer;
        private String _signature = "";
        private DateTime _lastWatcherSetup = DateTime.MinValue;

        private SlotInfo[] _slots = new SlotInfo[MaxSlots];
        private String[] _keys = DefaultKeys();

        public SlotStore(Func<String> settingOverride)
        {
            this._settingOverride = settingOverride;
        }

        // Raised (on a timer thread) when slot names, keys or the file changed.
        public event EventHandler Changed;

        public String SourceFile { get; private set; }

        public String Profile { get; private set; }

        // Version the addon wrote to its SavedVariables ("addonVersion"); null for addons before 1.1.0.
        public String AddonVersion { get; private set; }

        // The plugin's own version, as written to the addon's PluginInfo.lua.
        public static String PluginVersion =>
            typeof(SlotStore).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

        // -1 plugin older than addon, 1 plugin newer, 0 same, null unknown (no addon version yet).
        public Int32? CompareToAddon()
        {
            return Version.TryParse(this.AddonVersion, out var addon) && Version.TryParse(PluginVersion, out var plugin)
                ? plugin.CompareTo(addon) switch { < 0 => -1, > 0 => 1, _ => 0 }
                : null;
        }

        // Pages in use (1..MaxPages); 1 for files without a "pages" field.
        public Int32 PageCount { get; private set; } = 1;

        public void Start()
        {
            if (this._timer != null)
            {
                return;
            }
            this.Check(force: true);
            this._timer = new Timer(_ => this.Check(force: false), null, TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(2));
        }

        public void Dispose()
        {
            this._timer?.Dispose();
            lock (this._lock)
            {
                this.DisposeWatchers();
            }
        }

        public SlotInfo GetSlot(Int32 index)
        {
            lock (this._lock)
            {
                return index >= 0 && index < MaxSlots ? this._slots[index] : null;
            }
        }

        public String GetKey(Int32 index)
        {
            lock (this._lock)
            {
                return index >= 0 && index < MaxSlots ? this._keys[index] : null;
            }
        }

        // F-key sets skip F4 (ALT+F4 closes the game window on Windows): slots 1-3 use
        // F1-F3, slots 4-9 F5-F10. Must match DefaultKey in the addon's Core.lua.
        internal static String DefaultKey(Int32 index)
        {
            var set = DefaultSets[index / SlotCount];
            var slot = (index % SlotCount) + 1;
            if (set.EndsWith("F", StringComparison.Ordinal) && slot >= 4)
            {
                slot++;
            }
            return set + slot;
        }

        private static String[] DefaultKeys() =>
            Enumerable.Range(0, MaxSlots).Select(DefaultKey).ToArray();

        // ---- Finding the file ------------------------------------------------

        // Where to look. First match wins for overrides; otherwise default installs.
        // Override order: plugin setting "wowPath", env MXKEYPADFOREVER_WOW,
        // then "wow=" line in the config file (see ConfigFilePath).
        private IEnumerable<String> CandidateRoots()
        {
            var overrides = new[]
            {
                SafeCall(this._settingOverride),
                Environment.GetEnvironmentVariable("MXKEYPADFOREVER_WOW"),
                ReadConfigValue("wow"),
            };
            foreach (var path in overrides.Where(p => !String.IsNullOrWhiteSpace(p)))
            {
                yield return ExpandHome(path.Trim());
            }

            if (OperatingSystem.IsWindows())
            {
                // Every fixed drive, in the usual places (e.g. C:\Games\World of Warcraft).
                DriveInfo[] drives;
                try
                {
                    drives = DriveInfo.GetDrives();
                }
                catch
                {
                    drives = new DriveInfo[0];
                }
                var roots = drives.Where(d => d.DriveType == DriveType.Fixed).Select(d => d.Name).ToList();
                if (roots.Count == 0)
                {
                    roots.Add(@"C:\");
                }
                foreach (var sub in new[] { "", "Games", "Program Files (x86)", "Program Files", "Blizzard", "Games\\Blizzard" })
                {
                    foreach (var drive in roots)
                    {
                        yield return Path.Combine(drive, sub, "World of Warcraft");
                    }
                }
            }
            else
            {
                yield return "/Applications/World of Warcraft";
                yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Applications", "World of Warcraft");
            }
        }

        public static String ConfigFilePath()
        {
            var baseDir = OperatingSystem.IsWindows()
                ? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "Application Support");
            return Path.Combine(baseDir, "MXKeypadForever", "config.txt");
        }

        internal static String ReadConfigValue(String name)
        {
            try
            {
                var path = ConfigFilePath();
                if (!File.Exists(path))
                {
                    return null;
                }
                foreach (var raw in File.ReadAllLines(path))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    var eq = line.IndexOf('=');
                    if (eq > 0 && line.Substring(0, eq).Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
                    {
                        return line.Substring(eq + 1).Trim().Trim('"');
                    }
                }
            }
            catch (Exception ex)
            {
                PluginLog.Warning(ex, "Could not read config file");
            }
            return null;
        }

        private static String SafeCall(Func<String> f)
        {
            try
            {
                return f?.Invoke();
            }
            catch
            {
                return null;
            }
        }

        private static String ExpandHome(String path) =>
            path.StartsWith("~", StringComparison.Ordinal)
                ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + path.Substring(1)
                : path;

        // A root may be the SavedVariables file itself, the _forever_ folder or the WoW install folder.
        private static String FlavorDir(String root)
        {
            if (Directory.Exists(Path.Combine(root, "WTF")))
            {
                return root;
            }
            var flavor = Path.Combine(root, FlavorFolder);
            return Directory.Exists(Path.Combine(flavor, "WTF")) ? flavor : null;
        }

        private static IEnumerable<String> SavedVariablesDirs(String flavorDir)
        {
            var accounts = Path.Combine(flavorDir, "WTF", "Account");
            if (!Directory.Exists(accounts))
            {
                yield break;
            }
            foreach (var account in Directory.EnumerateDirectories(accounts))
            {
                var sv = Path.Combine(account, "SavedVariables");
                if (Directory.Exists(sv))
                {
                    yield return sv;
                }
            }
        }

        // Returns the newest MXKeypadForever.lua and the folders worth watching.
        private (String file, List<String> dirs) Locate()
        {
            var dirs = new List<String>();
            var files = new List<String>();
            var account = ReadConfigValue("account");
            foreach (var root in CandidateRoots())
            {
                try
                {
                    if (File.Exists(root))
                    {
                        files.Add(root);
                        dirs.Add(Path.GetDirectoryName(root));
                        break;
                    }
                    var flavor = FlavorDir(root);
                    if (flavor == null)
                    {
                        continue;
                    }
                    foreach (var sv in SavedVariablesDirs(flavor))
                    {
                        if (account != null && !String.Equals(Path.GetFileName(Path.GetDirectoryName(sv)), account, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        dirs.Add(sv);
                        var file = Path.Combine(sv, FileName);
                        if (File.Exists(file))
                        {
                            files.Add(file);
                        }
                    }
                    if (dirs.Count > 0)
                    {
                        break; // first root that is a WoW install wins
                    }
                }
                catch (Exception ex)
                {
                    PluginLog.Verbose(ex, $"Skipping {root}");
                }
            }
            var newest = files.OrderByDescending(f => File.GetLastWriteTimeUtc(f)).FirstOrDefault();
            return (newest, dirs);
        }

        // ---- Watching ---------------------------------------------------------

        private void SetupWatchers(List<String> dirs)
        {
            var current = this._watchers.Select(w => w.Path).OrderBy(p => p).ToList();
            if (current.SequenceEqual(dirs.OrderBy(p => p)))
            {
                return;
            }
            this.DisposeWatchers();
            foreach (var dir in dirs)
            {
                try
                {
                    var watcher = new FileSystemWatcher(dir, FileName)
                    {
                        NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
                    };
                    watcher.Changed += (_, _) => this.CheckSoon();
                    watcher.Created += (_, _) => this.CheckSoon();
                    watcher.Renamed += (_, _) => this.CheckSoon();
                    watcher.EnableRaisingEvents = true;
                    this._watchers.Add(watcher);
                }
                catch (Exception ex)
                {
                    PluginLog.Warning(ex, $"Could not watch {dir}; polling only");
                }
            }
        }

        private void DisposeWatchers()
        {
            foreach (var watcher in this._watchers)
            {
                watcher.Dispose();
            }
            this._watchers.Clear();
        }

        // WoW writes the file in several steps; wait a moment before reading.
        private void CheckSoon() => this._timer?.Change(TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(2));

        private void Check(Boolean force)
        {
            try
            {
                Boolean changed;
                lock (this._lock)
                {
                    var (file, dirs) = this.Locate();
                    this.WritePluginInfo(file);
                    if (force || DateTime.UtcNow - this._lastWatcherSetup > TimeSpan.FromSeconds(30))
                    {
                        this.SetupWatchers(dirs);
                        this._lastWatcherSetup = DateTime.UtcNow;
                    }
                    var signature = file == null ? "" : $"{file}|{File.GetLastWriteTimeUtc(file).Ticks}|{new FileInfo(file).Length}";
                    if (!force && signature == this._signature)
                    {
                        return;
                    }
                    var result = this.Load(file);
                    if (result == null)
                    {
                        return; // file busy; the signature stays old, so the next tick retries
                    }
                    changed = result.Value;
                    this._signature = signature;
                }
                if (changed)
                {
                    this.Changed?.Invoke(this, EventArgs.Empty);
                }
            }
            catch (Exception ex)
            {
                PluginLog.Warning(ex, "Slot check failed");
            }
        }

        // ---- Reading ----------------------------------------------------------

        // Returns true if anything visible changed, null if the file couldn't be read. Called with _lock held.
        private Boolean? Load(String file)
        {
            var slots = new SlotInfo[MaxSlots];
            var keys = DefaultKeys();
            var pages = 1;
            String profileKey = null;
            String addonVersion = null;

            if (file != null)
            {
                String text;
                try
                {
                    using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        text = reader.ReadToEnd();
                    }
                }
                catch (IOException ex)
                {
                    PluginLog.Verbose(ex, "File busy, retrying later");
                    return null;
                }

                var globals = LuaTableParser.ParseFile(text);
                if (globals.TryGetValue("MXKeypadForeverDB", out var dbObject) && dbObject is LuaTable db)
                {
                    if (db.Get("pages") is Double p && p >= 1)
                    {
                        pages = (Int32)Math.Min(MaxPages, Math.Floor(p));
                    }
                    var keyTable = db.GetTable("keys");
                    for (var i = 0; i < MaxSlots; i++)
                    {
                        if (keyTable?.GetString(i + 1) is String key && key.Length > 0)
                        {
                            keys[i] = key;
                        }
                    }

                    addonVersion = db.GetString("addonVersion");
                    profileKey = db.GetString("current");
                    var slotTable = db.GetTable("profiles")?.GetTable(profileKey ?? "")?.GetTable("slots");
                    for (var i = 0; i < pages * SlotCount; i++)
                    {
                        if (slotTable?.GetTable(i + 1) is LuaTable slot)
                        {
                            slots[i] = new SlotInfo { Type = slot.GetString("type"), Name = slot.GetString("name"), Icon = slot.Get("icon") is Double icon ? (Int64)icon : 0 };
                        }
                    }
                }
                else
                {
                    PluginLog.Warning($"No MXKeypadForeverDB in {file}");
                }
            }

            var changed = file != this.SourceFile
                || addonVersion != this.AddonVersion
                || profileKey != this.Profile
                || pages != this.PageCount
                || !keys.SequenceEqual(this._keys)
                || !slots.Select(s => s?.Name + "|" + s?.Type + "|" + s?.Icon).SequenceEqual(this._slots.Select(s => s?.Name + "|" + s?.Type + "|" + s?.Icon));

            this._slots = slots;
            this._keys = keys;
            this.Profile = profileKey;
            this.AddonVersion = addonVersion;
            this.PageCount = pages;
            if (file != this.SourceFile)
            {
                PluginLog.Info(file == null ? "MXKeypadForever.lua not found" : $"Reading {file}");
            }
            this.SourceFile = file;
            if (changed)
            {
                PluginLog.Info($"Profile {profileKey ?? "(none)"}, {pages} page(s): " + String.Join(", ", slots.Take(pages * SlotCount).Select((s, i) => $"{(i / SlotCount) + 1}:{(i % SlotCount) + 1}={s?.Name ?? "-"}")));
            }
            return changed;
        }

        // Tell the addon which plugin version is running: write
        //   <WoW>/_forever_/Interface/AddOns/MXKeypadForever/PluginInfo.lua
        // (the addon's TOC loads it, so it shows up after the next /reload).
        // Only rewritten when the content differs; never fails the check.
        private String _pluginInfoWritten;

        private void WritePluginInfo(String savedVariablesFile)
        {
            try
            {
                if (savedVariablesFile == null)
                {
                    return;
                }
                // .../_forever_/WTF/Account/<ACCOUNT>/SavedVariables/MXKeypadForever.lua
                var dir = Path.GetDirectoryName(savedVariablesFile);
                for (var i = 0; i < 4 && dir != null; i++)
                {
                    dir = Path.GetDirectoryName(dir);
                }
                var addonDir = dir == null ? null : Path.Combine(dir, "Interface", "AddOns", "MXKeypadForever");
                if (addonDir == null || !Directory.Exists(addonDir))
                {
                    return;
                }
                var target = Path.Combine(addonDir, "PluginInfo.lua");
                var content = "-- Written by the MX Keypad Forever Logi Options+ plugin; the addon reads it to check versions.\n"
                    + $"MXKeypadForeverPluginInfo = {{ version = \"{PluginVersion}\" }}\n";
                var key = target + "|" + content;
                if (key == this._pluginInfoWritten)
                {
                    return;
                }
                if (!File.Exists(target) || File.ReadAllText(target) != content)
                {
                    File.WriteAllText(target, content);
                    PluginLog.Info($"Wrote plugin version {PluginVersion} to {target}");
                }
                this._pluginInfoWritten = key;
            }
            catch (Exception ex)
            {
                PluginLog.Verbose(ex, "Could not write PluginInfo.lua");
            }
        }
    }
}
