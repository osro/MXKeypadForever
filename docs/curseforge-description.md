# CurseForge project page (draft)

Text and settings to paste when creating the CurseForge project. Not published
anywhere yet.

## Settings

- **Name:** MX Keypad Forever
- **Summary** (one line): Put spells, items and macros on the Logitech MX Keypad,
  with their names and icons on the keys.
- **Game:** World of Warcraft, flavor WoW Forever
- **Categories:** Action Bars (main); also Miscellaneous (a key-binding tool for
  a hardware keypad).
- **License:** MIT License
- **Source:** https://github.com/osro/MXKeypadForever
- **Issues:** https://github.com/osro/MXKeypadForever/issues

## Images to prepare

- **Project avatar:** the addon's own keypad portrait
  (`addon/MXKeypadForever/Media/KeypadPortrait.tga`, exported as a 400x400 PNG).
  Our own art.
- **Screenshots** (later, taken in the game): the slot window with spells,
  the keypad in Options+ showing names and icons, and the page buttons. They
  show the game's own UI and icons; that's normal for screenshots on CurseForge,
  but keep them out of the GitHub repository.

## Description

**MX Keypad Forever** puts your spells, items and macros on the Logitech MX
Keypad's nine keys, and shows each one's name and icon on the key.

Drag a spell from the spellbook (or an item or macro) onto one of the nine slots
in the addon's window, click **Save & Reload**, and the matching key on the
keypad casts it, with the spell's name and icon on the key.

### Features

- A 3x3 window that matches the keypad (open it with `/mxk`, the minimap button
  or the addon compartment).
- Up to 5 pages of 9 keys, switched with the keypad's own page buttons; every key
  works instantly, even in combat.
- Drag slots onto other keys to move or swap them, as on the action bars.
- Slots are saved per character and spec.
- Spell, item and macro names and real icons on the keys.

### Requirements

- WoW Forever
- A **Logitech MX Keypad** with **Logi Options+**
- The **MX Keypad Forever plugin** for Options+, from the GitHub Releases page:
  https://github.com/osro/MXKeypadForever/releases/latest. CurseForge only has
  the addon; without the plugin, the keypad doesn't know your slots.

### Install

1. Install this addon (CurseForge app, or unzip it into `Interface/AddOns`).
2. Download `MXKeypadForever-plugin-vX.Y.Z.lplug4` from the GitHub Releases page
   and double-click it to install it in Options+.
3. In Options+, put the **Slot 1** … **Slot 9** actions (group **WoW Forever**)
   on the keypad's keys. The README has the full steps:
   https://github.com/osro/MXKeypadForever#readme

### Commands

`/mxk` opens the window. `/mxk set 1 Fireball`, `/mxk clear 1`, `/mxk key 1
ALT-CTRL-SHIFT-F1`, `/mxk page 2`, `/mxk pages 4`, `/mxk list`, `/mxk reload`,
`/mxk minimap`, `/mxk version`.

### Icons

The plugin downloads key icons from wago.tools, a public archive of the game's
files, and caches them on your computer. You can turn this off in the plugin's
settings; the keys then show names only.

### Notes

Tested on macOS; Windows is not tested yet. This is an unofficial fan project, not
made or endorsed by Logitech or Blizzard Entertainment.
