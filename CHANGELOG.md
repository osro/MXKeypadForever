# Changelog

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
