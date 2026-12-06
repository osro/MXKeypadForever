# Changelog

## Unreleased

- **Version check between addon and plugin.** The addon saves its version in its
  SavedVariables and the plugin writes its own into the addon's `PluginInfo.lua`.
  If they differ, the addon prints a warning in chat at login (after the plugin
  has run once and you `/reload`), and Options+ shows a plugin warning that names
  which side is older.

## 1.0.2

- **Windows fix:** slot 4 sent ALT+F4 and closed WoW. The F-key default combos now
  skip F4 (slots 4-9 use F5-F10). Combos still at the old defaults are moved
  automatically; combos you set yourself are left alone.
- **Windows fix:** the plugin now finds WoW on any fixed drive (e.g.
  `C:\Games\World of Warcraft`), so pages 2+ and the spell icons show up.
- Pages 2-3 are offered in Options+ even before the addon's file has been read.

## 1.0.1

- Release builds are also published to CurseForge (project 1853816).
- The release zip now includes the LICENSE file.
- Documentation moved to the GitHub wiki (installation, setup, commands,
  troubleshooting, FAQ); the README links to it.
- No gameplay changes since 1.0.0.

## 1.0.0

First release.

- **Addon** for WoW Forever: a 3x3 window (`/mxk`, minimap button, addon
  compartment) where you drag spells, items or macros onto nine keys.
- **Pages:** up to 5 pages of 9 keys (3 by default), each with its own key combo,
  all bound at once so the keypad's page buttons work instantly, even in combat.
- **Drag between keys:** move or swap slots like on the action bars, also across
  pages; a spellbook or bag drop on a taken key puts the old one on the cursor.
- **Save & Reload** button that pulses while there are unsaved changes.
- Slots saved per character and spec; key combos shared by all characters.
- **Options+ plugin** for the Logitech MX Keypad: one action per slot, each
  showing the slot's name and real WoW icon (fetched from wago.tools and cached),
  plus "More pages" actions for pages 2-5.
- Chat commands: `/mxk set`, `clear`, `key`, `keys reset`, `page`, `pages`,
  `list`, `reload`, `minimap`, `version`.
