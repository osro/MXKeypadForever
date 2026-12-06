# MX Keypad Forever

Cast spells in **World of Warcraft Forever** from the nine keys of a
**Logitech MX Keypad**. In the game you put a spell, item or macro into each of
nine slots, on up to five pages (three by default). Pressing a keypad key casts
that slot, the key's screen shows the slot's icon with its name underneath, and
the keypad's own page buttons switch between the pages.

It has two parts:

- **WoW addon** (`addon/MXKeypadForever`): a 3×3 slot window with a page
  selector, a minimap button, and hidden secure buttons bound to key combos, nine
  per page (page 1: `ALT-CTRL-SHIFT-F1` … `F10`, skipping F4, by default).
- **Logi Options+ plugin** (`plugin/MXKeypadForever`): actions **Slot 1** …
  **Slot 9** for page 1 and **More pages** › **Page 2 · Slot 1** … for the other
  pages. Each action sends its slot's key combo to WoW. The plugin also reads what
  the addon saved, so each key shows the right icon and name.

`plugin/KeypadTest` is a minimal plugin with one press-counter key. Use it to
check that Options+ plugins run on your MX Keypad at all.

> Unofficial fan project. It is not affiliated with or endorsed by Blizzard
> Entertainment or Logitech. "World of Warcraft" is a trademark of Blizzard
> Entertainment; "Logitech", "Logi", "Options+" and "MX Keypad" are trademarks of
> Logitech. Other names belong to their owners.

## Documentation

The [wiki](https://github.com/osro/MXKeypadForever/wiki) has step-by-step pages:
installation, getting started, pages and keypad setup, commands, key combos,
spell icons, troubleshooting, FAQ and releasing.

## Requirements

- macOS or Windows (tested on macOS and Windows 11).
- World of Warcraft Forever (the `_forever_` client).
- Logitech MX Keypad and Logi Options+ with plugin support (Logi Plugin Service 6.4 or newer).
- To build the plugin from source: the [.NET 10 SDK](https://dotnet.microsoft.com/download)
  and the Logi plugin tool (`dotnet tool install --global LogiPluginTool`).

## How it works

```
MX Keypad key ──► Options+ action "Slot 3" ──► sends ALT-CTRL-SHIFT-F3
                                                   │
WoW: override binding ALT-CTRL-SHIFT-F3 ──► hidden secure button 3 ──► casts slot 3

WoW writes WTF/Account/<ACCOUNT>/SavedVariables/MXKeypadForever.lua
   on /reload, logout or exit ──► plugin re-reads it ──► key shows the icon and name
```

Casting works right away after you change a slot. The icons and names on the keys
update when WoW writes its saved file, which happens only on `/reload`, logout or
exit. That's why the window has a **Save & Reload** button: dragging a spell onto a
slot is not enough on its own for the keypad.

## Install

The easiest way is a release: get the two files from the
[Releases page](https://github.com/osro/MXKeypadForever/releases/latest).

### 1. The addon

**From a release.** Download `MXKeypadForever-addon-vX.Y.Z.zip` and unzip it into
WoW Forever's AddOns folder, so you end up with an `AddOns/MXKeypadForever/` folder:

- macOS: `/Applications/World of Warcraft/_forever_/Interface/AddOns/`
- Windows: `C:\Program Files (x86)\World of Warcraft\_forever_\Interface\AddOns\`

**From source.** Copy (or symlink) the `addon/MXKeypadForever` folder into the same
AddOns folder. macOS example, run from the repository folder:

```bash
ln -s "$PWD/addon/MXKeypadForever" "/Applications/World of Warcraft/_forever_/Interface/AddOns/MXKeypadForever"
```

Start WoW Forever and enable **MX Keypad Forever** in the AddOns list.

### 2. The plugin

**From a release.** Download `MXKeypadForever-plugin-vX.Y.Z.lplug4` and double-click
it. On macOS, `.lplug4` files open in Logitech's LogiPluginServiceTool (installed
with Options+), which installs the plugin. (Checked: the file type belongs to that
tool on a Mac with Options+. Not checked: the install from a release file itself,
and that install on Windows.)

**From source.** Building also installs the plugin for you: it writes a link file
into the Logi Plugin Service's Plugins folder and asks the service to reload the plugin.

- macOS: `~/Library/Application Support/Logi/LogiPluginService/Plugins/`
- Windows: `%LOCALAPPDATA%\Logi\LogiPluginService\Plugins\`

```bash
cd plugin/MXKeypadForever
```

```bash
dotnet build -c Release
```

**As a package.** `tools/build-release.sh` builds the same files as a release
into `dist/` (see [Releases](#releases)); double-click the `.lplug4` to install it.

If the plugin doesn't appear, restart the Logi Plugin Service (or Options+).

### 3. Options+

1. Open Logi Options+ and select the MX Keypad. **MX Keypad Forever** is listed
   among the installed plugins.
2. The plugin is linked to World of Warcraft, so Options+ can keep a WoW-specific
   profile for the keypad.
3. On the keypad's first page, drag **Slot 1** … **Slot 9** (group **WoW Forever**)
   onto the keys, left to right and top to bottom, to match the 3×3 window in the game.
4. For more pages, add a page to the keypad in Options+ (the keypad's page buttons
   flip between them). On keypad page 2, drag **More pages** › **Page 2** ›
   **Page 2 · Slot 1** … **Slot 9** onto the keys the same way; on keypad page 3
   use **Page 3**, and so on. The **More pages** list only shows the pages the
   addon uses, so log in and Save & Reload once after installing or changing
   `/mxk pages`.

Every slot on every page has its own key combo and all of them are bound in WoW
at the same time, so the keypad's page buttons work instantly, even in combat;
nothing has to be synced. The plugin can't place the actions for you: a plugin
can't ship a ready-made keypad layout for Options+ that's reliable, so this is a
one-time drag.

## Assigning spells

1. Open the window: click the keypad button on the minimap rim, type `/mxk`, or use
   the addon compartment menu next to the minimap. Drag the minimap button to move
   it around the rim. Drag the window by its background to move it. Escape closes it.
2. Pick a page with the arrows at the bottom left (**Page 1/3**), then drag a spell
   (from the spellbook), an item (from your bags) or a macro onto a slot.
   Right-click a slot to clear it.

   To move a slot, drag it onto another key, like on the action bars: an
   empty key takes it, a taken key swaps with it. To move it to another page,
   drag it onto the page arrow (the page turns and it stays on the cursor),
   then drop it on a key. Dropping it anywhere else leaves its old key
   empty. A spell dropped from the spellbook onto a taken key replaces it,
   and the old one goes onto the cursor. Key combos stay with the key
   positions, so after a move each key casts what is now in it. Slots can't
   be moved in combat.
3. Click **Save & Reload** at the bottom right (or type `/mxk reload`) so the keypad
   keys update. The button pulses while you have unsaved changes and is disabled
   in combat.

Slots are saved per character and spec. The current profile (`Name · Spec`) is
shown under the hint at the top of the window. Key combos are shared by all characters. The keypad always shows
the character that was played most recently.

## Key combos

Default combos, slot *n* = 1–9 on each page. The F-key pages skip F4 (ALT+F4 closes
the game window on Windows), so slots 4–9 use F5–F10 instead of F4–F9:

| Page | Default combo |
|---|---|
| 1 | `ALT-CTRL-SHIFT-F`*n* |
| 2 | `ALT-CTRL-F`*n* |
| 3 | `ALT-SHIFT-F`*n* |
| 4 | `ALT-CTRL-SHIFT-`*n* (number row) |
| 5 | `ALT-CTRL-SHIFT-NUMPAD`*n* |

`CTRL-SHIFT-F1..F9` is left free on purpose. You can change any combo with `/mxk key`.
A combo is any of `ALT`, `CTRL` and `SHIFT` plus one of `F1`–`F24`, `A`–`Z`, `0`–`9`
or `NUMPAD0`–`NUMPAD9`. The plugin reads the combos from the same saved file, so both
sides always agree. The addon warns you if a combo is also bound to something else in WoW.

Nothing can be changed in combat: slot and binding changes wait until combat ends.

## Slash commands

`/mxk` (or `/mxkeypadforever`):

| Command | What it does |
|---|---|
| `/mxk`, `/mxk show`, `/mxk hide` | Toggle, show or hide the window |
| `/mxk set 1 Fireball` | Put a spell (name or ID) in slot 1 of the page shown in the window |
| `/mxk set 2:4 Moonfire` | Put a spell in page 2, slot 4 (`page:slot` works in every command) |
| `/mxk set 2 item Hearthstone` | Put an item (name or ID; a name must be cached) in slot 2 |
| `/mxk set 3 macro Mount` | Put a macro in slot 3 |
| `/mxk clear 4` | Empty slot 4 |
| `/mxk key 5 CTRL-SHIFT-F5` | Change slot 5's key combo |
| `/mxk keys reset` | Back to the default combos for every page |
| `/mxk page 2` | Show page 2 in the window |
| `/mxk pages 4` | Use 4 pages (1–5; default 3) |
| `/mxk list` | Print every page's slots and keys |
| `/mxk reload` | Save & Reload: reload the UI so WoW writes your slots and the keypad updates |
| `/mxk minimap` | Show or hide the minimap button |
| `/mxk version` | Show the addon version |

## Icons on the keys

Each key shows the slot's real WoW icon, with a thin frame and the slot number in
the top-left corner. Options+ prints the spell name under the key.

The addon saves each slot's icon file ID. The plugin downloads that icon once from
[wago.tools](https://wago.tools), a free community site that serves WoW's game
files by file ID, including WoW Forever builds:

```
https://wago.tools/api/casc/<iconFileId>?product=wowf
```

- **What is sent:** no account, no key and nothing about you. The requests use a
  generic User-Agent.
- **Request limits:** one request per icon, ever, and at most two at a time, each
  with a 10-second timeout and two retries. If an icon fails, it isn't requested
  again for ten minutes.
- **Decoding:** the plugin turns the icon (Blizzard's BLP format) into a PNG
  itself and caches it in the plugin's data folder:
  - macOS: `~/Library/Application Support/Logi/LogiPluginService/PluginData/MXKeypadForever/icons/`
  - Windows: the same `PluginData\MXKeypadForever\icons\` folder under the Logi Plugin Service data folder.

  Delete a file there to fetch that icon again.
- **When there's no icon:** cached icons work offline. The plugin fetches every
  slot's icon as soon as it reads the addon's file, so keys usually have theirs
  before you see them. Until an icon is there, or if it can't be fetched, the key
  is a plain dark tile with just its slot label (three small dots while it's
  downloading). Empty slots look the same, without the dots. The key switches to
  the real icon by itself when it arrives. A failed icon is tried again after ten
  minutes, or right away after your next Save & Reload.
- **Turning downloads off:** set the plugin setting `webIcons` to `off`, or add
  `webicons=off` to the config file (see below). Icons already cached are still shown.
- **Key labels:** the small chip in the corner is the slot number on page 1 and
  `page·slot` (for example `2·3`) on later pages.

The icon art belongs to Blizzard Entertainment. It is downloaded to your own
computer only and is not part of this repository or of the plugin package.
wago.tools is an independent community site and publishes no terms or rate limits
for its API; if it goes away, icons not yet cached stay plain tiles.

## Plugin settings and the WoW folder

The plugin looks for `_forever_/WTF/Account/*/SavedVariables/MXKeypadForever.lua`
in this order:

1. The plugin setting `wowPath`.
2. The environment variable `MXKEYPADFOREVER_WOW`.
3. The config file:
   - macOS: `~/Library/Application Support/MXKeypadForever/config.txt`
   - Windows: `%APPDATA%\MXKeypadForever\config.txt`

   ```
   # The WoW install folder, the _forever_ folder, or the .lua file itself
   wow=D:\Games\World of Warcraft
   # Optional: use only this account folder
   account=MYACCOUNT
   # Optional: don't download icons from wago.tools
   webicons=off
   ```

4. The default install folders: `/Applications/World of Warcraft` (macOS);
   `C:\Program Files (x86)\World of Warcraft`, `C:\Program Files\World of Warcraft`
   and `D:\World of Warcraft` (Windows).

If several accounts have the file, the newest one wins. The plugin notices changes
with a file watcher and also checks every 2 seconds.

## Troubleshooting

- **The plugin doesn't show in Options+.** Restart the Logi Plugin Service or
  Options+. Check that KeypadTest works, to rule out plugin support on the device.
  The plugin shows a warning status if it can't find `MXKeypadForever.lua`. Log
  in to WoW once with the addon enabled, `/reload`, or set the WoW folder (see above).
- **Pressing a key doesn't cast.** WoW must be the frontmost app. Check
  `/mxk list` for the slot's combo, and check that nothing else on your system
  uses that combo. As a fallback, assign the same combo to the key as a plain
  keyboard shortcut in Options+ (for example `⌃⌥⇧F1`). The key keeps casting but
  loses the live icon.
- **The keypad's page buttons don't change pages.** They only flip between pages
  that exist in the Options+ profile that is active, and while WoW is in front
  that is the **MX Keypad Forever** (World of Warcraft) profile, not the global
  one. A new profile has a single page, so the buttons do nothing until you add
  more:
  1. In WoW, `/reload` once, so the plugin knows how many pages the addon uses.
  2. In Options+, select the MX Keypad and pick the **MX Keypad Forever** profile
     in the profile/application selector at the top (not "All applications").
  3. Add a page to that profile (the page control next to the keys; on this Mac
     the profile is stored with a single "Page (1)" until you do).
  4. On the new page, drag **More pages › Page 2 › Page 2 · Slot 1 … Slot 9**
     onto the keys. Repeat for page 3.
  5. With WoW in front, the page buttons now switch between the pages.
- **The key still shows the old spell.** Click **Save & Reload** in the window. WoW only
  writes its saved file on reload, logout or exit.
- **Nothing changes in combat.** WoW blocks binding and secure-button changes in
  combat. The addon applies them when combat ends.
- **Plugin log:**
  - macOS: `~/Library/Application Support/Logi/LogiPluginService/Logs/plugin_logs/MXKeypadForever.log`
  - Windows: the matching `Logs\plugin_logs` folder under `%LOCALAPPDATA%\Logi\LogiPluginService\`.

## Known limitations and unverified guesses

- **Pages are Options+ pages.** The plugin can't flip pages itself or ship a ready
  keypad layout, so you place each page's actions once (see Options+ above).
  A plugin "dynamic folder" could page its own nine keys, but it would take over
  the keypad and use on-screen next/previous keys instead of the hardware page
  buttons, so it isn't used.
- **Combos on pages 2–5** (`ALT-CTRL-F`*n*, `ALT-SHIFT-F`*n*, …) are assumed to be
  free in macOS and WoW; check `/mxk list` and change any that clash.

These are also marked in the code.

- **Windows is tested, with gaps.** Tested on Windows 11 with the plugin built from
  source: pages 1-3, key presses and icons. Not verified there:
  - installing from the `.lplug4` release file;
  - the WoW Forever process names (`Wow`, `WowClassic`, `WowForever`, `Wow-64`),
    which are used only to link the Options+ profile to the game.
- **No device list in the plugin package.** The Logi SDK has no device value for
  the MX Keypad, so `supportedDevices` is left out of the package file. It works on
  the MX Keypad tested so far.
- **`SendKeyboardShortcut`** sends to the frontmost app. If your modifiers arrive
  differently, use the plain-shortcut fallback above.
- **Spec detection.** The addon tries several spec APIs and falls back to spec 1.
  The footer may show the class name instead of the spec name.
- **Interface version.** The TOC says `## Interface: 16001` (client 1.60.1). Update
  it, or enable "Load out of date AddOns", after a client update.
- **Icon source.** Icons depend on wago.tools being reachable for icons not yet cached.

## Development

```
addon/MXKeypadForever/      WoW addon (TOC, Core.lua, UI.lua, Minimap.lua, Media/)
plugin/MXKeypadForever/     Options+ plugin (C#, Logi Plugin SDK)
  src/Actions/              Slot 1..9 (page 1) and More pages (pages 2-5) actions
  src/Wow/                  SavedVariables reader, key combos, key drawing
  src/Icons/                wago.tools provider, icon cache, BLP decoder, PNG writer
plugin/KeypadTest/          one-key test plugin
tools/make_portrait.py      paints Media/KeypadPortrait.tga (the window portrait)
tools/set-version.sh        stamps VERSION into the TOC, plugin package and csproj
tools/build-release.sh      builds the release files into dist/
.github/workflows/          the release workflow
docs/                       preview of the window portrait (our own art)
```

The window portrait is our own painting of the MX Keypad in a WoW icon style. No
Logitech photo or logo is used. To regenerate it:

```bash
python3 -m venv .venv && .venv/bin/pip install Pillow
```

```bash
.venv/bin/python tools/make_portrait.py
```

WoW only loads a changed texture after a full restart of the game; `/reload` is not enough.

## Releases

`VERSION` holds the version (semver, `1.2.3`). The addon's TOC, the plugin's
`LoupedeckPackage.yaml` and its assembly version are stamped from it by
`tools/set-version.sh`; `/mxk version` and the plugin log show it. Changes are
listed in [CHANGELOG.md](CHANGELOG.md).

To cut a release, add a CHANGELOG section for the new version, then:

```bash
tools/set-version.sh 1.2.3
```

Commit, then tag and push the tag:

```bash
git tag v1.2.3 && git push origin v1.2.3
```

The [Release workflow](.github/workflows/release.yml) builds the files with
`tools/build-release.sh` and publishes a GitHub Release with the addon zip, the
`.lplug4` and `checksums.txt`. A tag is enough on its own (the workflow stamps the
tag's version into the build), but bumping `VERSION` keeps local builds in step.
Running the workflow by hand from the Actions tab builds without publishing.

To build the same files locally (needs the .NET 10 SDK, `dotnet tool install
--global LogiPluginTool`, and `zip`):

```bash
tools/build-release.sh
```

### CurseForge

The same workflow can also publish the addon to CurseForge with the
[BigWigsMods packager](https://github.com/BigWigsMods/packager), using
[.pkgmeta](.pkgmeta). The Options+ plugin can't go on CurseForge, so it stays on
the GitHub Releases page, and the CurseForge description links to it.

The CurseForge project ID is `1853816`, set in the TOC as
`## X-Curse-Project-ID:`. Uploads need the CurseForge API token saved as the
repository secret `CF_API_KEY`; without it, a run only packages the addon (no
upload).

Every run checks that the CurseForge zip has the same files as the GitHub zip.
Pushing a `vX.Y.Z` tag publishes to GitHub Releases and CurseForge, with
CHANGELOG.md as the CurseForge changelog. The packager reads `## Interface: 16001`
and files the upload under CurseForge's WoW Forever game version. A draft of the
project page text is in [docs/curseforge-description.md](docs/curseforge-description.md).

## License

Our code and art are released under the [MIT License](LICENSE), © 2026 osro.

- **Logi Plugin SDK:** the plugin builds against Logitech's `LogiPluginApi` NuGet
  package, used under Logitech's own terms. It is not included in this repository.
- **WoW icons:** downloaded at runtime and owned by Blizzard Entertainment. None
  are included here.
