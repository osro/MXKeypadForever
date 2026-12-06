-- MX Keypad Forever: core logic.
--
-- Pages of nine slots (default 3 pages, up to 5), each slot holding a spell,
-- item or macro. Each slot on each page has its own key combo (page 1 default
-- ALT-CTRL-SHIFT-F1..F9, see DEFAULT_SETS), and all pages are bound at once,
-- so the MX Keypad's own page buttons switch pages in Options+. We bind that combo to a hidden secure
-- button that casts the slot. The Logi Options+ plugin presses the combo when
-- you press an MX Keypad key, and reads the slot names from this addon's
-- SavedVariables file to draw them on the key LCDs.
--
-- SavedVariables layout (account-wide, MXKeypadForeverDB):
--   version  = 1
--   addonVersion = "1.0.2"              -- this addon's version, so the plugin can warn when it is older
--   current  = "Name-Realm:specIndex"   -- profile of the last active character/spec
--   updated  = <time()>                  -- when `current` was last written
--   pages    = 3                        -- number of pages (1-5)
--   keys     = { "ALT-CTRL-SHIFT-F1", ... }  -- shared by all profiles, read by the plugin
--   profiles = { ["Name-Realm:1"] = { slots = { [n] = { type, id, name, icon, key } } } }
-- Slot and key indexes are flat: n = (page - 1) * 9 + slot, so page 1 is
-- n = 1..9 exactly as in version 1 files.
--   ui       = { point, x, y, shown }
--
-- WoW only writes SavedVariables on /reload, logout or exit, so the keypad
-- labels update after one of those.

local addonName, ns = ...

ns.SLOT_COUNT = 9          -- slots per page
ns.MAX_PAGES = 5
ns.DEFAULT_PAGES = 3
ns.DEFAULT_MODIFIERS = "ALT-CTRL-SHIFT-"
-- Default combo for slot s on page p: prefix .. s. Page 1 keeps the version 1
-- defaults. CTRL-SHIFT-F1..F9 is left free (another keypad addon uses it).
local DEFAULT_SETS = {
    "ALT-CTRL-SHIFT-F",
    "ALT-CTRL-F",
    "ALT-SHIFT-F",
    "ALT-CTRL-SHIFT-",
    "ALT-CTRL-SHIFT-NUMPAD",
}

local SLOT_COUNT = ns.SLOT_COUNT
local eventFrame = CreateFrame("Frame")
local buttons = {}
local pendingApply = false

local function Print(message)
    DEFAULT_CHAT_FRAME:AddMessage("|cff4fc3f7MX Keypad Forever:|r " .. tostring(message))
end
ns.Print = Print

-- Flat index <-> page and slot.
function ns.PageOf(index)
    return math.floor((index - 1) / SLOT_COUNT) + 1, (index - 1) % SLOT_COUNT + 1
end

function ns.FlatIndex(page, slot)
    return (page - 1) * SLOT_COUNT + slot
end

function ns.PageCount()
    local pages = MXKeypadForeverDB and tonumber(MXKeypadForeverDB.pages) or ns.DEFAULT_PAGES
    return math.max(1, math.min(ns.MAX_PAGES, math.floor(pages)))
end

function ns.TotalSlots()
    return ns.PageCount() * SLOT_COUNT
end

-- "Slot 4" with one page, "Page 2 slot 4" with more.
function ns.SlotLabel(index)
    local page, slot = ns.PageOf(index)
    if ns.PageCount() == 1 then
        return "Slot " .. slot
    end
    return "Page " .. page .. " slot " .. slot
end

-- F-key sets skip F4 (ALT+F4 closes the game window on Windows): slots 1-3 use
-- F1-F3, slots 4-9 use F5-F10. Other sets use the slot number as is.
local function DefaultKey(index, legacy)
    local page, slot = ns.PageOf(index)
    local set = DEFAULT_SETS[page] or DEFAULT_SETS[1]
    if not legacy and set:sub(-1) == "F" and slot >= 4 then
        slot = slot + 1
    end
    return set .. slot
end
ns.DefaultKey = DefaultKey

---------------------------------------------------------------------------
-- Profiles
---------------------------------------------------------------------------

-- Spec index, with fallbacks because WoW Forever's API surface is a mix of
-- Classic and retail. Guess: one of these exists; otherwise everything is spec 1.
local function GetSpecIndex()
    local candidates = {
        function() return GetSpecialization and GetSpecialization() end,
        function() return C_SpecializationInfo and C_SpecializationInfo.GetActiveSpecGroup and C_SpecializationInfo.GetActiveSpecGroup() end,
        function() return GetActiveSpecGroup and GetActiveSpecGroup() end,
        function() return GetActiveTalentGroup and GetActiveTalentGroup() end,
    }
    for _, candidate in ipairs(candidates) do
        local ok, value = pcall(candidate)
        if ok and type(value) == "number" and value > 0 then
            return value
        end
    end
    return 1
end

-- First non-empty realm name. On WoW Forever GetNormalizedRealmName() can
-- return "" (seen in game: profile "Testchar-:1"), so try the others too.
local function RealmName()
    local candidates = {
        function() return GetNormalizedRealmName and GetNormalizedRealmName() end,
        function() return GetRealmName and GetRealmName() end,
        function() return UnitFullName and select(2, UnitFullName("player")) end,
    }
    for _, candidate in ipairs(candidates) do
        local ok, value = pcall(candidate)
        if ok and type(value) == "string" and value ~= "" then
            return (value:gsub("[%s%-]", ""))
        end
    end
end

-- "Name-Realm:spec", or "Name:spec" when the client gives no realm name.
local function ProfileKey()
    local name = UnitName("player") or "Unknown"
    local realm = RealmName()
    local spec = GetSpecIndex()
    return realm and (name .. "-" .. realm .. ":" .. spec) or (name .. ":" .. spec), name, spec
end

-- Version 0.1.0 saved profiles as "Name-:spec" when the realm was empty.
-- Move such a profile to the current key so its slots aren't lost.
local function MigrateProfile(db, key, name, spec)
    if db.profiles[key] then
        return
    end
    local old = name .. "-:" .. spec
    if old ~= key and db.profiles[old] then
        db.profiles[key] = db.profiles[old]
        db.profiles[old] = nil
    end
end

-- Spec name for the window footer, e.g. "Restoration". Guess: Forever has
-- retail-style GetSpecializationInfo; otherwise we show "Spec N".
local function SpecName(spec)
    local candidates = {
        function() return C_SpecializationInfo and C_SpecializationInfo.GetSpecializationInfo and select(2, C_SpecializationInfo.GetSpecializationInfo(spec)) end,
        function() return GetSpecializationInfo and select(2, GetSpecializationInfo(spec)) end,
    }
    for _, candidate in ipairs(candidates) do
        local ok, value = pcall(candidate)
        if ok and type(value) == "string" and value ~= "" then
            return value
        end
    end
    return "Spec " .. spec
end

-- Friendly label for the current profile, e.g. "Testchar · Restoration".
function ns.ProfileLabel()
    local _, name, spec = ProfileKey()
    return name .. " · " .. SpecName(spec)
end

function ns.Profile()
    local db = MXKeypadForeverDB
    local key, name, spec = ProfileKey()
    MigrateProfile(db, key, name, spec)
    db.profiles[key] = db.profiles[key] or { slots = {} }
    db.profiles[key].slots = db.profiles[key].slots or {}
    if db.current ~= key then
        db.current = key
        db.updated = time()
    end
    return db.profiles[key], key
end

function ns.Slot(index)
    return ns.Profile().slots[index]
end

function ns.Key(index)
    return MXKeypadForeverDB.keys[index] or DefaultKey(index)
end

---------------------------------------------------------------------------
-- Key strings
---------------------------------------------------------------------------

-- Keys the Logi plugin knows how to send (see KeyCombo.cs in the plugin).
local function IsSupportedBaseKey(key)
    return key:match("^F%d%d?$") and tonumber(key:sub(2)) <= 24
        or key:match("^NUMPAD%d$")
        or key:match("^[A-Z0-9]$")
end

-- Normalize "shift-ctrl-f1" into WoW's canonical "CTRL-SHIFT-F1"
-- (modifier order ALT, CTRL, SHIFT). Returns nil, reason on bad input.
function ns.NormalizeKey(text)
    if type(text) ~= "string" then
        return nil, "no key given"
    end
    local parts = {}
    for part in text:upper():gsub("%s+", ""):gmatch("[^-]+") do
        parts[#parts + 1] = part
    end
    if #parts == 0 then
        return nil, "no key given"
    end
    local base = table.remove(parts)
    local mods = {}
    for _, mod in ipairs(parts) do
        if mod == "CONTROL" then mod = "CTRL" end
        if mod == "OPTION" or mod == "OPT" then mod = "ALT" end
        if mod ~= "ALT" and mod ~= "CTRL" and mod ~= "SHIFT" then
            return nil, "unknown modifier " .. mod .. " (use ALT, CTRL, SHIFT)"
        end
        mods[mod] = true
    end
    if not IsSupportedBaseKey(base) then
        return nil, "unsupported key " .. base .. " (use F1-F24, A-Z, 0-9 or NUMPAD0-9)"
    end
    local out = ""
    for _, mod in ipairs({ "ALT", "CTRL", "SHIFT" }) do
        if mods[mod] then out = out .. mod .. "-" end
    end
    return out .. base
end

---------------------------------------------------------------------------
-- Looking up spells, items and macros
---------------------------------------------------------------------------

local function SpellNameAndIcon(spellID)
    if C_Spell and C_Spell.GetSpellName then
        return C_Spell.GetSpellName(spellID), C_Spell.GetSpellTexture(spellID)
    end
    if GetSpellInfo then
        local name, _, icon = GetSpellInfo(spellID)
        return name, icon
    end
end

local function ItemNameAndIcon(itemID)
    local name, icon
    if C_Item and C_Item.GetItemNameByID then
        name = C_Item.GetItemNameByID(itemID)
    end
    if C_Item and C_Item.GetItemIconByID then
        icon = C_Item.GetItemIconByID(itemID)
    end
    if not name and GetItemInfo then
        local itemName, _, _, _, _, _, _, _, _, itemIcon = GetItemInfo(itemID)
        name, icon = itemName, icon or itemIcon
    end
    return name, icon
end

function ns.MakeSpellSlot(spellID)
    local name, icon = SpellNameAndIcon(spellID)
    if not name then
        return nil, "unknown spell " .. tostring(spellID)
    end
    return { type = "spell", id = spellID, name = name, icon = icon }
end

function ns.MakeItemSlot(itemID)
    local name, icon = ItemNameAndIcon(itemID)
    -- Item data may not be cached yet; keep the slot and fill the name later.
    return { type = "item", id = itemID, name = name or ("Item " .. itemID), icon = icon }
end

function ns.MakeMacroSlot(macro)
    local name, icon = GetMacroInfo(macro)
    if not name then
        return nil, "unknown macro " .. tostring(macro)
    end
    -- Macros are cast by name, because macro indexes shift when macros are added or removed.
    return { type = "macro", id = name, name = name, icon = icon }
end

-- Turn "/mxk set" text into a slot: "item Hearthstone", "item 6948",
-- "macro MyMacro", "spell Fireball" or just "Fireball" / "133".
function ns.SlotFromText(text)
    text = (text or ""):gsub("^%s+", ""):gsub("%s+$", "")
    local kind, rest = text:match("^(%a+)%s+(.+)$")
    kind = kind and kind:lower()
    if kind == "item" then
        local itemID = tonumber(rest)
        if not itemID and C_Item and C_Item.GetItemInfoInstant then
            itemID = C_Item.GetItemInfoInstant(rest)
        elseif not itemID and GetItemInfoInstant then
            itemID = GetItemInfoInstant(rest)
        end
        if not itemID then
            return nil, "unknown item " .. rest .. " (it has to be in your bags or cache; try the item ID)"
        end
        return ns.MakeItemSlot(itemID)
    elseif kind == "macro" then
        return ns.MakeMacroSlot(tonumber(rest) or rest)
    elseif kind == "spell" then
        text = rest
    end
    local spellID = tonumber(text)
    if not spellID then
        if C_Spell and C_Spell.GetSpellInfo then
            local info = C_Spell.GetSpellInfo(text)
            spellID = info and info.spellID
        elseif GetSpellInfo then
            spellID = select(7, GetSpellInfo(text))
        end
    end
    if not spellID then
        return nil, "unknown spell " .. text .. " (check spelling, or use the spell ID)"
    end
    return ns.MakeSpellSlot(spellID)
end

-- Turn whatever is on the cursor into a slot. Returns nil, reason.
function ns.SlotFromCursor()
    local cursorType, a, b, c = GetCursorInfo()
    if not cursorType then
        return nil
    end
    if cursorType == "spell" then
        -- a = spellbook slot, b = book type, c = spellID (modern clients)
        local spellID = c
        if not spellID and C_SpellBook and C_SpellBook.GetSpellBookItemInfo and Enum.SpellBookSpellBank then
            local info = C_SpellBook.GetSpellBookItemInfo(a, Enum.SpellBookSpellBank.Player)
            spellID = info and info.spellID
        end
        if not spellID then
            return nil, "could not read that spell"
        end
        if C_Spell and C_Spell.IsSpellPassive and C_Spell.IsSpellPassive(spellID) then
            return nil, "passive spells can't be cast"
        end
        return ns.MakeSpellSlot(spellID)
    elseif cursorType == "item" then
        return ns.MakeItemSlot(a)
    elseif cursorType == "macro" then
        return ns.MakeMacroSlot(a)
    end
    return nil, "drag a spell, item or macro (" .. cursorType .. " isn't supported)"
end

---------------------------------------------------------------------------
-- Secure buttons and bindings
---------------------------------------------------------------------------

local function GetButton(index)
    if buttons[index] then
        return buttons[index]
    end
    local button = CreateFrame("Button", "MXKeypadForeverButton" .. index, UIParent, "SecureActionButtonTemplate")
    button:SetSize(1, 1)
    button:SetPoint("BOTTOMLEFT")
    button:EnableMouse(false)
    -- Register both directions; SecureActionButton runs the action only on
    -- the one that matches the ActionButtonUseKeyDown CVar, so it fires once.
    -- (Guess based on retail's SecureActionButton_OnClick; verify in game.)
    button:RegisterForClicks("AnyUp", "AnyDown")
    buttons[index] = button
    return button
end

local function ConfigureButton(button, slot)
    button:SetAttribute("type", nil)
    button:SetAttribute("spell", nil)
    button:SetAttribute("item", nil)
    button:SetAttribute("macro", nil)
    if not slot then
        return
    end
    button:SetAttribute("type", slot.type)
    if slot.type == "spell" then
        button:SetAttribute("spell", slot.id)
    elseif slot.type == "item" then
        button:SetAttribute("item", "item:" .. slot.id)
    elseif slot.type == "macro" then
        button:SetAttribute("macro", slot.id)
    end
end

-- Rebind every slot of every page to the current profile. Secure attributes and
-- bindings can't change in combat, so we queue it until combat ends.
function ns.Apply()
    if not MXKeypadForeverDB then
        return
    end
    if InCombatLockdown() then
        pendingApply = true
        return
    end
    pendingApply = false
    local profile = ns.Profile()
    ClearOverrideBindings(eventFrame)
    for index = ns.TotalSlots() + 1, SLOT_COUNT * ns.MAX_PAGES do
        if buttons[index] then
            ConfigureButton(buttons[index], nil) -- pages that were removed
        end
    end
    for index = 1, ns.TotalSlots() do
        local slot = profile.slots[index]
        local button = GetButton(index)
        ConfigureButton(button, slot)
        if slot then
            slot.key = ns.Key(index) -- copy for the plugin and for readers of the file
            SetOverrideBindingClick(eventFrame, false, ns.Key(index), button:GetName(), "LeftButton")
        end
    end
    if ns.RefreshUI then
        ns.RefreshUI()
    end
end

function ns.CanEdit()
    if InCombatLockdown() then
        Print("Can't change slots in combat.")
        return false
    end
    return true
end

-- Slots or keys changed since this UI session started: WoW hasn't written
-- them to disk yet, so the keypad doesn't know. Not saved; a reload clears it.
ns.dirty = false

function ns.MarkDirty()
    ns.dirty = true
    if ns.UpdateReloadButton then
        ns.UpdateReloadButton()
    end
end

local function RemindReload(what)
    ns.MarkDirty()
    Print((what and (what .. " ") or "") .. "Click Save & Reload (or type /mxk reload) so the keypad updates.")
end

function ns.SetSlot(index, slot)
    if not ns.CanEdit() then return end
    ns.Profile().slots[index] = slot
    ns.Apply()
    RemindReload(slot and (ns.SlotLabel(index) .. " set to " .. (slot.name or "?") .. ".") or (ns.SlotLabel(index) .. " cleared."))
end

---------------------------------------------------------------------------
-- Dragging between slots (like action bars)
---------------------------------------------------------------------------

-- The slot being dragged from our window: { index = flat slot, slot = table }.
-- Its slot is already empty (action bars clear the source when you pick it
-- up); dropping on another slot moves it there or swaps the two.
ns.dragSource = nil

-- Put a slot's spell, item or macro on the cursor. True if the cursor holds
-- something afterwards. Guess: C_Spell.PickupSpell / C_Item.PickupItem exist
-- in Forever (modern client); the old globals are the fallback.
local function PickupSlot(slot)
    if slot.type == "spell" then
        if C_Spell and C_Spell.PickupSpell then
            C_Spell.PickupSpell(slot.id)
        elseif PickupSpell then
            PickupSpell(slot.id)
        end
    elseif slot.type == "item" then
        if C_Item and C_Item.PickupItem then
            C_Item.PickupItem(slot.id)
        elseif PickupItem then
            PickupItem(slot.id)
        end
    elseif slot.type == "macro" and PickupMacro then
        PickupMacro(slot.id)
    end
    return GetCursorInfo() ~= nil
end

-- Does the cursor still hold what was picked up from `slot`? Read the cursor
-- the same way a drop does; spells can come back as their override ID, so a
-- matching name counts too.
local function CursorHolds(slot)
    local held = slot and GetCursorInfo() and ns.SlotFromCursor()
    return held ~= nil and held.type == slot.type and (held.id == slot.id or held.name == slot.name)
end

-- Start dragging slot `index`: its content goes on the cursor and the slot
-- empties. Not in combat (bindings can't change then).
function ns.PickupFromSlot(index)
    local slot = ns.Slot(index)
    if not slot or GetCursorInfo() then
        return
    end
    if InCombatLockdown() then
        Print("Can't move slots in combat.")
        return
    end
    if not PickupSlot(slot) then
        Print("Couldn't pick up " .. (slot.name or "that") .. ".")
        return
    end
    ns.dragSource = { index = index, slot = slot }
    ns.Profile().slots[index] = nil
    ns.Apply()
    ns.MarkDirty()
end

-- Drop the cursor on slot `index`. From one of our slots: move it here, or
-- swap if this slot is taken. From the spellbook, bags or macros: set it, and
-- like action bars the slot's old content goes onto the cursor.
function ns.DropOnSlot(index)
    if not ns.CanEdit() then
        return
    end
    local source = ns.dragSource
    if source and not CursorHolds(source.slot) then
        source, ns.dragSource = nil, nil
    end
    local slot, reason
    if source then
        slot = source.slot
    else
        slot, reason = ns.SlotFromCursor()
    end
    if not slot then
        if reason then
            Print(reason)
        end
        return
    end
    local slots = ns.Profile().slots
    local old = slots[index]
    ns.dragSource = nil
    ClearCursor()
    slots[index] = slot
    local message
    if source and source.index == index then
        message = nil -- put back where it came from
    elseif source and old then
        slots[source.index] = old
        message = "Swapped " .. ns.SlotLabel(source.index) .. " and " .. ns.SlotLabel(index) .. "."
    elseif source then
        message = "Moved " .. (slot.name or "?") .. " to " .. ns.SlotLabel(index) .. "."
    else
        message = ns.SlotLabel(index) .. " set to " .. (slot.name or "?") .. "."
    end
    ns.Apply()
    if old and not source then
        PickupSlot(old)
    end
    if message then
        RemindReload(message)
    else
        ns.MarkDirty()
    end
end

-- The cursor changed: if it no longer holds the dragged slot (dropped on the
-- world or another frame, or swapped for something else), the drag is over
-- and the source slot stays empty, as on action bars.
function ns.OnCursorChanged()
    local source = ns.dragSource
    if source and not CursorHolds(source.slot) then
        ns.dragSource = nil
        RemindReload(ns.SlotLabel(source.index) .. " left empty (" .. (source.slot.name or "?") .. " wasn't dropped on a key).")
    end
end

function ns.SetKey(index, text)
    if not ns.CanEdit() then return end
    local key, reason = ns.NormalizeKey(text)
    if not key then
        Print(ns.SlotLabel(index) .. ": " .. reason)
        return
    end
    for other = 1, ns.TotalSlots() do
        if other ~= index and ns.Key(other) == key then
            Print(ns.SlotLabel(other) .. " already uses " .. key .. ".")
            return
        end
    end
    MXKeypadForeverDB.keys[index] = key
    ns.Apply()
    local action = GetBindingAction(key)
    if action and action ~= "" then
        Print(key .. " is also bound to " .. action .. " in WoW; " .. ns.SlotLabel(index):lower() .. " overrides it while this addon is loaded.")
    end
    RemindReload(ns.SlotLabel(index) .. " key set to " .. key .. ".")
end

function ns.SetPageCount(count)
    if not ns.CanEdit() then return end
    count = tonumber(count)
    if not count or count < 1 or count > ns.MAX_PAGES or count ~= math.floor(count) then
        Print("Pages must be 1-" .. ns.MAX_PAGES .. ".")
        return
    end
    MXKeypadForeverDB.pages = count
    if (ns.currentPage or 1) > count then
        ns.currentPage = count
    end
    ns.Apply()
    RemindReload("Using " .. count .. (count == 1 and " page." or " pages."))
end

-- Fill in item names that weren't cached when the slot was made.
local function RefreshItemNames()
    local changed = false
    for index = 1, ns.TotalSlots() do
        local slot = ns.Slot(index)
        if slot and slot.type == "item" and slot.name == "Item " .. slot.id then
            local name, icon = ItemNameAndIcon(slot.id)
            if name then
                slot.name, slot.icon = name, icon or slot.icon
                changed = true
            end
        end
    end
    if changed and ns.RefreshUI then
        ns.RefreshUI()
    end
end

---------------------------------------------------------------------------
-- Version check
---------------------------------------------------------------------------
-- The plugin writes its version into PluginInfo.lua (next to this file) while
-- Options+ runs; WoW loads it on login/reload. We write ours to SavedVariables,
-- which the plugin reads. So each side can warn about the other being outdated.

local RELEASES_URL = "github.com/osro/MXKeypadForever/releases"

function ns.AddonVersion()
    local getMeta = (C_AddOns and C_AddOns.GetAddOnMetadata) or GetAddOnMetadata
    local ok, version = pcall(getMeta, addonName, "Version")
    return ok and type(version) == "string" and version or nil
end

-- "1.2.3" -> 1, 2, 3 ; nil when it doesn't look like a version.
local function ParseVersion(text)
    local a, b, c = tostring(text or ""):match("^v?(%d+)%.(%d+)%.(%d+)")
    if a then
        return tonumber(a), tonumber(b), tonumber(c)
    end
end

-- -1 if x < y, 1 if x > y, 0 if equal, nil if either isn't a version.
function ns.CompareVersions(x, y)
    local x1, x2, x3 = ParseVersion(x)
    local y1, y2, y3 = ParseVersion(y)
    if not x1 or not y1 then
        return nil
    end
    local xs, ys = { x1, x2, x3 }, { y1, y2, y3 }
    for i = 1, 3 do
        if xs[i] ~= ys[i] then
            return xs[i] < ys[i] and -1 or 1
        end
    end
    return 0
end

-- Returns the plugin's version and a warning text (nil when versions match or
-- no plugin has reported in). Also kept in ns.versionWarning for the UI.
function ns.CheckPluginVersion()
    local info = _G.MXKeypadForeverPluginInfo
    local plugin = type(info) == "table" and info.version or nil
    local addon = ns.AddonVersion()
    ns.pluginVersion = plugin
    ns.versionWarning = nil
    local order = ns.CompareVersions(plugin, addon)
    if order == -1 then
        ns.versionWarning = ("The Options+ plugin (%s) is older than this addon (%s). Update the plugin: %s"):format(plugin, addon, RELEASES_URL)
    elseif order == 1 then
        ns.versionWarning = ("This addon (%s) is older than the Options+ plugin (%s). Update the addon from CurseForge or %s"):format(addon, plugin, RELEASES_URL)
    end
    return plugin, ns.versionWarning
end

---------------------------------------------------------------------------
-- Events
---------------------------------------------------------------------------

local function InitDB()
    local db = type(MXKeypadForeverDB) == "table" and MXKeypadForeverDB or {}
    MXKeypadForeverDB = db
    db.version = 1
    db.addonVersion = ns.AddonVersion()
    db.profiles = db.profiles or {}
    db.pages = tonumber(db.pages) or ns.DEFAULT_PAGES
    db.keys = db.keys or {}
    -- 1.0.2: combos that were still the old F4-based defaults move to the new ones.
    if (tonumber(db.keysVersion) or 1) < 2 then
        for index = 1, SLOT_COUNT * ns.MAX_PAGES do
            if db.keys[index] == DefaultKey(index, true) then
                db.keys[index] = DefaultKey(index)
            end
        end
        db.keysVersion = 2
    end
    for index = 1, SLOT_COUNT * ns.MAX_PAGES do
        db.keys[index] = db.keys[index] or DefaultKey(index)
    end
    db.ui = db.ui or {}
end

eventFrame:RegisterEvent("ADDON_LOADED")
eventFrame:RegisterEvent("PLAYER_LOGIN")
eventFrame:RegisterEvent("PLAYER_REGEN_ENABLED")
eventFrame:RegisterEvent("PLAYER_LOGOUT")
eventFrame:RegisterEvent("GET_ITEM_INFO_RECEIVED")
-- Spec switches. Not every event exists in every client, so register safely.
for _, event in ipairs({ "PLAYER_SPECIALIZATION_CHANGED", "ACTIVE_TALENT_GROUP_CHANGED", "ACTIVE_PLAYER_SPECIALIZATION_CHANGED" }) do
    pcall(eventFrame.RegisterEvent, eventFrame, event)
end
-- Guess: CURSOR_CHANGED exists in Forever (modern clients); CURSOR_UPDATE is older.
if not pcall(eventFrame.RegisterEvent, eventFrame, "CURSOR_CHANGED") then
    pcall(eventFrame.RegisterEvent, eventFrame, "CURSOR_UPDATE")
end

eventFrame:SetScript("OnEvent", function(_, event, arg1)
    if event == "ADDON_LOADED" then
        if arg1 == addonName then
            InitDB()
            eventFrame:UnregisterEvent("ADDON_LOADED")
        end
    elseif event == "PLAYER_LOGIN" then
        local _, warning = ns.CheckPluginVersion()
        if warning then
            Print("|cffffd100" .. warning .. "|r")
        end
        ns.Apply()
        if ns.InitUI then
            ns.InitUI()
        end
        if ns.InitMinimap then
            ns.InitMinimap()
        end
    elseif event == "PLAYER_REGEN_ENABLED" then
        if pendingApply then
            ns.Apply()
        end
    elseif event == "PLAYER_LOGOUT" then
        -- Make sure the plugin sees this character as the most recent one.
        ns.Profile()
        MXKeypadForeverDB.updated = time()
    elseif event == "GET_ITEM_INFO_RECEIVED" then
        RefreshItemNames()
    elseif event == "CURSOR_CHANGED" or event == "CURSOR_UPDATE" then
        ns.OnCursorChanged()
    elseif event == "PLAYER_SPECIALIZATION_CHANGED" and arg1 and arg1 ~= "player" then
        -- another unit's spec changed; ignore
    else
        -- A spec switch: change profile (Apply queues itself in combat). The
        -- keypad still shows the old profile until the next save.
        ns.Apply()
        ns.MarkDirty()
    end
end)

---------------------------------------------------------------------------
-- Slash commands
---------------------------------------------------------------------------

-- "4" = slot 4 on the page shown in the window; "2:4" = page 2, slot 4.
local function SlotIndex(text)
    local page, slot = (text or ""):match("^(%d+)[:.](%d+)$")
    page, slot = tonumber(page), tonumber(slot or text)
    page = page or ns.currentPage or (MXKeypadForeverDB.ui and MXKeypadForeverDB.ui.page) or 1
    if slot and slot >= 1 and slot <= SLOT_COUNT and slot == math.floor(slot)
        and page >= 1 and page <= ns.PageCount() then
        return ns.FlatIndex(page, slot)
    end
    Print("Slot must be 1-" .. SLOT_COUNT .. ", or page:slot like 2:4 (pages 1-" .. ns.PageCount() .. ").")
end

local function List()
    local _, key = ns.Profile()
    Print("Version " .. ns.Version() .. ". Profile " .. key .. ", " .. ns.PageCount() .. " page(s)")
    for index = 1, ns.TotalSlots() do
        local slot = ns.Slot(index)
        local page, s = ns.PageOf(index)
        Print(("%d:%d  %s  %s"):format(page, s, ns.Key(index), slot and (slot.type .. ": " .. slot.name) or "-"))
    end
end

-- The addon's version from its TOC (stamped by tools/set-version.sh).
function ns.Version()
    local get = (C_AddOns and C_AddOns.GetAddOnMetadata) or GetAddOnMetadata
    return get and get(addonName, "Version") or "?"
end

local function Help()
    Print("Version " .. ns.Version())
    Print("/mxk show | hide - toggle the 3x3 slot window")
    Print("/mxk set <n> <spell> - e.g. /mxk set 1 Fireball, /mxk set 2:3 item Hearthstone (page 2), /mxk set 3 macro Mount")
    Print("/mxk clear <n> - empty a slot (n or page:n)")
    Print("/mxk key <n> <combo> - e.g. /mxk key 1 ALT-CTRL-SHIFT-F1, /mxk key 2:1 ALT-CTRL-F1")
    Print("/mxk keys reset - back to the default combos for every page")
    Print("/mxk page <n> - show page n in the window")
    Print("/mxk pages <count> - use 1-" .. ns.MAX_PAGES .. " pages")
    Print("/mxk list - show slots and keys")
    Print("/mxk reload - Save & Reload: writes your slots to disk so the keypad updates")
    Print("/mxk minimap - show or hide the minimap button")
    Print("/mxk version - show the addon version")
end

SLASH_MXKEYPADFOREVER1 = "/mxk"
SLASH_MXKEYPADFOREVER2 = "/mxkeypadforever"
SlashCmdList.MXKEYPADFOREVER = function(input)
    local command, rest = (input or ""):match("^%s*(%S*)%s*(.-)%s*$")
    command = command:lower()
    if command == "" or command == "show" or command == "toggle" then
        if ns.ToggleUI then ns.ToggleUI(command == "show" or nil) end
    elseif command == "hide" then
        if ns.ToggleUI then ns.ToggleUI(false) end
    elseif command == "set" then
        local n, what = rest:match("^(%S+)%s+(.+)$")
        local index = SlotIndex(n)
        if not index then return end
        local slot, reason = ns.SlotFromText(what)
        if not slot then
            Print(reason)
            return
        end
        ns.SetSlot(index, slot)
    elseif command == "clear" then
        local index = SlotIndex(rest)
        if index then ns.SetSlot(index, nil) end
    elseif command == "key" then
        if rest:lower() == "reset" then
            return SlashCmdList.MXKEYPADFOREVER("keys reset")
        end
        local n, combo = rest:match("^(%S+)%s+(%S+)$")
        local index = SlotIndex(n)
        if index then ns.SetKey(index, combo) end
    elseif command == "keys" and rest:lower() == "reset" then
        if not ns.CanEdit() then return end
        for index = 1, SLOT_COUNT * ns.MAX_PAGES do
            MXKeypadForeverDB.keys[index] = DefaultKey(index)
        end
        ns.Apply()
        RemindReload("Keys reset.")
    elseif command == "list" then
        List()
    elseif command == "page" then
        local page = tonumber(rest)
        if page and page >= 1 and page <= ns.PageCount() and page == math.floor(page) then
            if ns.ShowPage then ns.ShowPage(page) else ns.currentPage = page end
        else
            Print("Page must be 1-" .. ns.PageCount() .. ".")
        end
    elseif command == "pages" then
        ns.SetPageCount(rest)
    elseif command == "version" then
        Print("Version " .. ns.Version())
    elseif command == "minimap" then
        if ns.ToggleMinimapButton then ns.ToggleMinimapButton() end
    elseif command == "reload" then
        if InCombatLockdown() then
            Print("Can't reload in combat.")
        else
            ReloadUI() -- also writes SavedVariables, so the keypad labels update
        end
    else
        Help()
    end
end
