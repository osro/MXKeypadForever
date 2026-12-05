-- MX Keypad Forever: core logic.
--
-- Nine slots, each holding a spell, item or macro. Each slot has a key combo
-- (default ALT-CTRL-SHIFT-F1..F9). We bind that combo to a hidden secure
-- button that casts the slot. The Logi Options+ plugin presses the combo when
-- you press an MX Keypad key, and reads the slot names from this addon's
-- SavedVariables file to draw them on the key LCDs.
--
-- SavedVariables layout (account-wide, MXKeypadForeverDB):
--   version  = 1
--   current  = "Name-Realm:specIndex"   -- profile of the last active character/spec
--   updated  = <time()>                  -- when `current` was last written
--   keys     = { "ALT-CTRL-SHIFT-F1", ... }  -- shared by all profiles, read by the plugin
--   profiles = { ["Name-Realm:1"] = { slots = { [n] = { type, id, name, icon, key } } } }
--   ui       = { point, x, y, shown }
--
-- WoW only writes SavedVariables on /reload, logout or exit, so the keypad
-- labels update after one of those.

local addonName, ns = ...

ns.SLOT_COUNT = 9
ns.DEFAULT_MODIFIERS = "ALT-CTRL-SHIFT-"

local SLOT_COUNT = ns.SLOT_COUNT
local eventFrame = CreateFrame("Frame")
local buttons = {}
local pendingApply = false

local function Print(message)
    DEFAULT_CHAT_FRAME:AddMessage("|cff4fc3f7MX Keypad Forever:|r " .. tostring(message))
end
ns.Print = Print

local function DefaultKey(index)
    return ns.DEFAULT_MODIFIERS .. "F" .. index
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

-- Rebind all nine keys to the current profile. Secure attributes and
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
    for index = 1, SLOT_COUNT do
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
    RemindReload(slot and ("Slot " .. index .. " set to " .. (slot.name or "?") .. ".") or ("Slot " .. index .. " cleared."))
end

function ns.SetKey(index, text)
    if not ns.CanEdit() then return end
    local key, reason = ns.NormalizeKey(text)
    if not key then
        Print("Slot " .. index .. ": " .. reason)
        return
    end
    for other = 1, SLOT_COUNT do
        if other ~= index and ns.Key(other) == key then
            Print("Slot " .. other .. " already uses " .. key .. ".")
            return
        end
    end
    MXKeypadForeverDB.keys[index] = key
    ns.Apply()
    local action = GetBindingAction(key)
    if action and action ~= "" then
        Print(key .. " is also bound to " .. action .. " in WoW; slot " .. index .. " overrides it while this addon is loaded.")
    end
    RemindReload("Slot " .. index .. " key set to " .. key .. ".")
end

-- Fill in item names that weren't cached when the slot was made.
local function RefreshItemNames()
    local changed = false
    for index = 1, SLOT_COUNT do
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
-- Events
---------------------------------------------------------------------------

local function InitDB()
    local db = type(MXKeypadForeverDB) == "table" and MXKeypadForeverDB or {}
    MXKeypadForeverDB = db
    db.version = 1
    db.profiles = db.profiles or {}
    db.keys = db.keys or {}
    for index = 1, SLOT_COUNT do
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

eventFrame:SetScript("OnEvent", function(_, event, arg1)
    if event == "ADDON_LOADED" then
        if arg1 == addonName then
            InitDB()
            eventFrame:UnregisterEvent("ADDON_LOADED")
        end
    elseif event == "PLAYER_LOGIN" then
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

local function SlotIndex(text)
    local index = tonumber(text)
    if index and index >= 1 and index <= SLOT_COUNT and index == math.floor(index) then
        return index
    end
    Print("Slot must be 1-" .. SLOT_COUNT .. ".")
end

local function List()
    local _, key = ns.Profile()
    Print("Profile " .. key)
    for index = 1, SLOT_COUNT do
        local slot = ns.Slot(index)
        Print(("%d  %s  %s"):format(index, ns.Key(index), slot and (slot.type .. ": " .. slot.name) or "-"))
    end
end

local function Help()
    Print("/mxk show | hide - toggle the 3x3 slot window")
    Print("/mxk set <n> <spell> - e.g. /mxk set 1 Fireball, /mxk set 2 item Hearthstone, /mxk set 3 macro Mount")
    Print("/mxk clear <n> - empty a slot")
    Print("/mxk key <n> <combo> - e.g. /mxk key 1 ALT-CTRL-SHIFT-F1")
    Print("/mxk keys reset - back to ALT-CTRL-SHIFT-F1..F9")
    Print("/mxk list - show slots and keys")
    Print("/mxk reload - Save & Reload: writes your slots to disk so the keypad updates")
    Print("/mxk minimap - show or hide the minimap button")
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
        for index = 1, SLOT_COUNT do
            MXKeypadForeverDB.keys[index] = DefaultKey(index)
        end
        ns.Apply()
        RemindReload("Keys reset.")
    elseif command == "list" then
        List()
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
