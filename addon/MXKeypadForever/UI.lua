-- MX Keypad Forever: the 3x3 slot window.
-- Drag a spell, item or macro onto a slot. Right-click a slot to clear it.
-- The layout matches the MX Keypad: slot 1 top left, slot 9 bottom right.
--
-- Looks like the game's own windows (Spellbook style): Blizzard's
-- ButtonFrameTemplate with a round portrait, gold title, close button and an
-- inset, and slots drawn like classic action buttons. Other Forever addons
-- installed here use ButtonFrameTemplate / PortraitFrameTemplate, SetTitle and
-- SetPortraitToAsset, so these exist in the client; the fallbacks below are
-- for safety only.

local _, ns = ...

local PORTRAIT = "Interface\\AddOns\\MXKeypadForever\\Media\\KeypadPortrait"

local ICON = 42                     -- icon size inside a slot
local BORDER = ICON * 66 / 36       -- UI-Quickslot art is 66px around a 36px icon
-- Grid inside the inset: compact columns (92 px apart, names up to 88 px so
-- "Healing Touch" stays on one line). PADDING is the side margin to the outer
-- columns' name boxes; EDGE is the resulting gap from the inset edge to the
-- outer icons, and the same EDGE is used above the first row's icons and below
-- the last row's icons, so all four sides match when measured to the icons.
-- The height is constant; the bottom adds NAME_ROOM for the last row's names.
local PADDING = 28
local COL_PITCH = 92                -- icon centre to icon centre
local LABEL_W = 88                  -- name box under each icon
local CELL_H = 80                   -- row pitch: icon + name below
local INSET_W = 2 * PADDING + 2 * COL_PITCH + LABEL_W
local EDGE = PADDING + (LABEL_W - ICON) / 2   -- inset edge to icon edge (51)
-- The last row's names hang below its icons; the bottom gets that extra room
-- (4 px offset + one ~10 px line) so the gap below the names matches the top.
local NAME_ROOM = 14
local INSET_H = 2 * EDGE + 2 * CELL_H + ICON + NAME_ROOM
local FOOTER_H = 38                 -- bottom bar under the inset
local RELOAD_W, RELOAD_H, RELOAD_MARGIN = 116, 22, 8
-- ButtonFrameTemplate places its Inset at (4, -60) .. (-6, 26); we move the
-- bottom up to make a taller footer bar.
-- The inset starts lower than the template's (-60) to make room for the
-- character label row under the hint text (the page selector is in the footer).
local PAGER_H = 26
local INSET_LEFT, INSET_TOP, INSET_RIGHT, INSET_BOTTOM = 4, 60 + PAGER_H, 6, FOOTER_H

local frame
local slotButtons = {}

-- Page shown in the window (1..PageCount). Slot buttons show slots
-- (page - 1) * 9 + 1 .. + 9 of the flat slot list.
local function CurrentPage()
    local page = ns.currentPage or (MXKeypadForeverDB.ui and MXKeypadForeverDB.ui.page) or 1
    page = math.max(1, math.min(ns.PageCount(), page))
    ns.currentPage = page
    return page
end

local function FlatFor(position)
    return ns.FlatIndex(CurrentPage(), position)
end

---------------------------------------------------------------------------
-- Window
---------------------------------------------------------------------------

-- Saved by the top-left corner, so the window grows and shrinks downwards
-- (its height follows the last row's names, see UpdateHeight).
local function SavePosition()
    local left, top = frame:GetLeft(), frame:GetTop()
    if not left or not top then
        return
    end
    local ui = MXKeypadForeverDB.ui
    ui.point, ui.x, ui.y = "TOPLEFT", left, top - UIParent:GetHeight()
end

-- Use the first template the client has; a plain dialog box if none.
local function CreateWindow(width, height)
    for _, template in ipairs({ "ButtonFrameTemplate", "PortraitFrameTemplate" }) do
        local ok, created = pcall(CreateFrame, "Frame", "MXKeypadForeverFrame", UIParent, template)
        if ok and created then
            created.templated = true
            return created
        end
    end
    local plain = CreateFrame("Frame", "MXKeypadForeverFrame", UIParent, "BackdropTemplate")
    plain:SetBackdrop({
        bgFile = "Interface\\DialogFrame\\UI-DialogBox-Background-Dark",
        edgeFile = "Interface\\DialogFrame\\UI-DialogBox-Border",
        tile = true, tileSize = 32, edgeSize = 32,
        insets = { left = 11, right = 12, top = 12, bottom = 11 },
    })
    return plain
end

local function SetWindowTitle(text)
    if frame.SetTitle then
        frame:SetTitle(text)
        return
    end
    local title = frame.TitleText or (frame.TitleContainer and frame.TitleContainer.TitleText)
    if not title then
        title = frame:CreateFontString(nil, "OVERLAY", "GameFontNormal")
        title:SetPoint("TOP", 0, -16)
        frame.TitleText = title
    end
    title:SetText(text)
end

local function SetWindowPortrait()
    if frame.SetPortraitToAsset then
        -- Draws the texture through the round portrait mask.
        frame:SetPortraitToAsset(PORTRAIT)
    elseif frame.SetPortraitTextureRaw then
        frame:SetPortraitTextureRaw(PORTRAIT)
    else
        local portrait = frame.portrait or (frame.PortraitContainer and frame.PortraitContainer.portrait)
        if portrait and SetPortraitToTexture then
            SetPortraitToTexture(portrait, PORTRAIT)
        end
    end
end

---------------------------------------------------------------------------
-- Slots
---------------------------------------------------------------------------

local function ShowTooltip(button)
    local index = FlatFor(button.index)
    local slot = ns.Slot(index)
    GameTooltip:SetOwner(button, "ANCHOR_RIGHT")
    if slot and slot.type == "spell" and GameTooltip.SetSpellByID then
        GameTooltip:SetSpellByID(slot.id)
    elseif slot and slot.type == "item" and GameTooltip.SetItemByID then
        GameTooltip:SetItemByID(slot.id)
    else
        GameTooltip:SetText(slot and slot.name or ns.SlotLabel(index), 1, 1, 1)
    end
    GameTooltip:AddLine("Keypad page " .. CurrentPage() .. ", key " .. button.index .. "  (" .. ns.Key(index) .. ")", 0.6, 0.8, 1)
    GameTooltip:AddLine(slot and "Drag it to another key to move or swap it. Right-click to clear."
        or "Drag a spell, item or macro here.", 0.7, 0.7, 0.7, true)
    GameTooltip:Show()
end

-- Action-button look with classic art that still ships with the game:
-- UI-Quickslot (empty slot), UI-Quickslot2 (border), UI-Quickslot-Depress
-- (pressed) and ButtonHilight-Square (hover). Guess: these paths exist in
-- the Forever client; if one is missing that layer is simply blank.
local function CreateSlotButton(index, parent)
    local column = (index - 1) % 3
    local row = math.floor((index - 1) / 3)

    local button = CreateFrame("Button", "MXKeypadForeverSlot" .. index, parent)
    button.index = index
    button:SetSize(ICON, ICON)
    button:SetPoint("TOP", parent, "TOPLEFT",
        PADDING + LABEL_W / 2 + column * COL_PITCH, -(EDGE + row * CELL_H))
    button:RegisterForClicks("LeftButtonUp", "RightButtonUp")
    button:RegisterForDrag("LeftButton")

    button.empty = button:CreateTexture(nil, "BACKGROUND")
    button.empty:SetTexture("Interface\\Buttons\\UI-Quickslot")
    button.empty:SetSize(BORDER, BORDER)
    button.empty:SetPoint("CENTER")

    button.icon = button:CreateTexture(nil, "ARTWORK")
    button.icon:SetAllPoints()
    button.icon:SetTexCoord(0.07, 0.93, 0.07, 0.93)

    button.border = button:CreateTexture(nil, "OVERLAY")
    button.border:SetTexture("Interface\\Buttons\\UI-Quickslot2")
    button.border:SetSize(BORDER, BORDER)
    button.border:SetPoint("CENTER")

    button:SetPushedTexture("Interface\\Buttons\\UI-Quickslot-Depress")
    button:GetPushedTexture():SetAllPoints()
    button:SetHighlightTexture("Interface\\Buttons\\ButtonHilight-Square", "ADD")
    button:GetHighlightTexture():SetAllPoints()

    -- Slot number where an action button shows its hotkey.
    button.hotkey = button:CreateFontString(nil, "OVERLAY", "NumberFontNormalSmallGray")
    button.hotkey:SetPoint("TOPRIGHT", -2, -3)
    button.hotkey:SetText(index)

    -- Name under the icon, so it never covers the icon.
    button.label = button:CreateFontString(nil, "OVERLAY", "GameFontHighlightSmall")
    button.label:SetPoint("TOP", button, "BOTTOM", 0, -4)
    button.label:SetWidth(LABEL_W)
    button.label:SetMaxLines(2)
    button.label:SetJustifyH("CENTER")
    button.label:SetJustifyV("TOP")

    button:SetScript("OnDragStart", function() ns.PickupFromSlot(FlatFor(index)) end)
    button:SetScript("OnReceiveDrag", function() ns.DropOnSlot(FlatFor(index)) end)
    button:SetScript("OnClick", function(_, mouseButton)
        if mouseButton == "RightButton" then
            if ns.Slot(FlatFor(index)) then ns.SetSlot(FlatFor(index), nil) end
        elseif GetCursorInfo() then
            ns.DropOnSlot(FlatFor(index)) -- a click drops too, like action bars
        end
    end)
    button:SetScript("OnEnter", ShowTooltip)
    button:SetScript("OnLeave", function() GameTooltip:Hide() end)
    slotButtons[index] = button
end

---------------------------------------------------------------------------

local function CreateMainFrame()
    local insetW = INSET_W
    local insetH = INSET_H
    local width = insetW + INSET_LEFT + INSET_RIGHT
    local height = insetH + INSET_TOP + INSET_BOTTOM

    frame = CreateWindow(width, height)
    frame:SetSize(width, height)
    frame:SetFrameStrata("HIGH")
    frame:SetToplevel(true)
    frame:SetClampedToScreen(true)
    frame:SetMovable(true)
    frame:EnableMouse(true)
    frame:RegisterForDrag("LeftButton")
    frame:SetScript("OnDragStart", frame.StartMoving)
    frame:SetScript("OnDragStop", function()
        frame:StopMovingOrSizing()
        SavePosition()
    end)
    if UISpecialFrames then
        tinsert(UISpecialFrames, "MXKeypadForeverFrame") -- Escape closes it
    end

    local ui = MXKeypadForeverDB.ui
    frame:ClearAllPoints()
    frame:SetPoint(ui.point or "CENTER", UIParent, ui.point or "CENTER", ui.x or 0, ui.y or 0)

    SetWindowTitle("MX Keypad Forever")
    SetWindowPortrait()

    local close = frame.CloseButton
        or (frame.TitleContainer and frame.TitleContainer.CloseButton)
    if not close then
        close = CreateFrame("Button", nil, frame, "UIPanelCloseButton")
        close:SetPoint("TOPRIGHT", -4, -4)
    end
    close:SetScript("OnClick", function() ns.ToggleUI(false) end)
    -- Escape (UISpecialFrames) hides without ToggleUI; remember that too,
    -- but not when the whole UI is hidden with Alt+Z.
    frame:HookScript("OnHide", function()
        if UIParent:IsShown() then
            MXKeypadForeverDB.ui.shown = false
        end
    end)

    -- Content area: the template's Inset if there is one.
    local inset = frame.Inset or CreateFrame("Frame", nil, frame)
    inset:ClearAllPoints()
    inset:SetPoint("TOPLEFT", INSET_LEFT, -INSET_TOP)
    inset:SetPoint("BOTTOMRIGHT", -INSET_RIGHT, INSET_BOTTOM)
    frame.content = inset

    -- Footer bar: the strip between the inset and the window's bottom border.
    -- Anchored to the inset and the frame edges (not fixed offsets), so the
    -- label stays centred if the window size changes. FOOTER_BORDER is the
    -- template's bottom border thickness (guess: ~3 px).
    local FOOTER_BORDER, SIDE = 3, 5
    local footer = CreateFrame("Frame", nil, frame)
    footer:SetPoint("TOP", inset, "BOTTOM")
    footer:SetPoint("BOTTOM", frame, "BOTTOM", 0, FOOTER_BORDER)
    footer:SetPoint("LEFT", frame, "LEFT", SIDE, 0)
    footer:SetPoint("RIGHT", frame, "RIGHT", -SIDE, 0)
    frame.footer = footer

    -- Profile label ("Name · Class"), shown in the header under the hint (see
    -- below); very long names end in "...".
    frame.status = frame:CreateFontString(nil, "OVERLAY", "GameFontNormalLarge")
    frame.status:SetJustifyH("CENTER")
    frame.status:SetJustifyV("MIDDLE")
    frame.status:SetWordWrap(false)

    -- Reload UI button at the right end of the footer bar. A reload writes
    -- SavedVariables, so the MX Keypad labels update right after.
    local reload = CreateFrame("Button", "MXKeypadForeverReloadButton", footer, "UIPanelButtonTemplate")
    reload:SetSize(RELOAD_W, RELOAD_H)
    reload:SetPoint("RIGHT", footer, "RIGHT", -RELOAD_MARGIN, 0) -- vertically centred in the bar
    reload:SetText("Save & Reload")
    reload:SetScript("OnClick", function()
        if not InCombatLockdown() then
            ReloadUI()
        end
    end)
    reload:SetScript("OnEnter", function(self)
        GameTooltip:SetOwner(self, "ANCHOR_TOP")
        GameTooltip:SetText("Save & Reload", 1, 1, 1)
        GameTooltip:AddLine("Writes your slots to disk by reloading the UI, so the MX Keypad labels and icons update.", 0.8, 0.8, 0.8, true)
        if ns.dirty then
            GameTooltip:AddLine("You have unsaved changes.", 1, 0.82, 0, true)
        end
        if InCombatLockdown() then
            GameTooltip:AddLine("Not available in combat.", 1, 0.3, 0.3, true)
        end
        GameTooltip:Show()
    end)
    reload:SetScript("OnLeave", function() GameTooltip:Hide() end)
    reload:SetEnabled(not InCombatLockdown())
    reload:RegisterEvent("PLAYER_REGEN_DISABLED")
    reload:RegisterEvent("PLAYER_REGEN_ENABLED")
    reload:SetScript("OnEvent", function(self, event)
        self:SetEnabled(event == "PLAYER_REGEN_ENABLED")
    end)
    frame.reload = reload

    -- Unsaved changes: a soft pulsing highlight over the button and white text
    -- (the template's text is gold; the disabled font still applies in combat). Hidden again after a reload.
    local glow = reload:CreateTexture(nil, "OVERLAY")
    glow:SetTexture("Interface\\Buttons\\UI-Panel-Button-Highlight")
    glow:SetTexCoord(0, 0.625, 0, 0.6875)
    glow:SetBlendMode("ADD")
    glow:SetAllPoints()
    glow:Hide()
    if glow.CreateAnimationGroup then
        local pulse = glow:CreateAnimationGroup()
        pulse:SetLooping("BOUNCE")
        local fade = pulse:CreateAnimation("Alpha")
        if fade then
            fade:SetFromAlpha(0.15)
            fade:SetToAlpha(0.8)
            fade:SetDuration(0.9)
            fade:SetSmoothing("IN_OUT")
        end
        glow.pulse = pulse
    end
    reload.glow = glow
    -- Character label in the header row under the hint, centred on the whole
    -- window like the title (the row is below the round portrait).
    frame.status:SetPoint("CENTER", frame, "TOP", 0, -(60 + PAGER_H / 2))
    frame.status:SetWidth(INSET_W - 24)

    -- Short hint at the top, beside the portrait.
    frame.hint = frame:CreateFontString(nil, "OVERLAY", "GameFontHighlightSmall")
    frame.hint:SetPoint("TOPLEFT", 66, -32)
    frame.hint:SetPoint("TOPRIGHT", -10, -32)
    frame.hint:SetJustifyH("LEFT")
    frame.hint:SetText("Drag spells, items or macros onto the keys.\nRight-click clears. Then Save & Reload.")

    -- Page selector between the hint and the slots: < Page 1 of 3 >, using
    -- the spellbook's page arrows. Guess: those textures exist in Forever.
    -- In the footer bar, left of Save & Reload: "< Page 1 of 3 >".
    local PAGER_W, ARROW = 150, 30
    local pager = CreateFrame("Frame", nil, footer)
    pager:SetSize(PAGER_W, PAGER_H)
    pager:SetPoint("LEFT", footer, "LEFT", 6, 0) -- vertically centred in the bar
    pager.text = pager:CreateFontString(nil, "OVERLAY", "GameFontNormal")
    pager.text:SetPoint("CENTER", 0, 0)
    local function Arrow(direction, x)
        local arrow = CreateFrame("Button", nil, pager)
        arrow:SetSize(ARROW, ARROW)
        arrow:SetPoint("CENTER", x, 0)
        local base = "Interface\\Buttons\\UI-SpellbookIcon-" .. direction .. "Page-"
        arrow:SetNormalTexture(base .. "Up")
        arrow:SetPushedTexture(base .. "Down")
        arrow:SetDisabledTexture(base .. "Disabled")
        arrow:SetHighlightTexture("Interface\\Buttons\\UI-Common-MouseHilight", "ADD")
        return arrow
    end
    -- All three on the bar's midline (y 0), like Save & Reload.
    pager.prev = Arrow("Prev", -(PAGER_W - ARROW) / 2)
    pager.next = Arrow("Next", (PAGER_W - ARROW) / 2)
    pager.prev:SetScript("OnClick", function() ns.ShowPage(CurrentPage() - 1) end)
    pager.next:SetScript("OnClick", function() ns.ShowPage(CurrentPage() + 1) end)
    -- Dragging a slot onto an arrow turns the page and keeps it on the cursor,
    -- so it can be dropped on another page.
    pager.prev:SetScript("OnReceiveDrag", function() ns.ShowPage(CurrentPage() - 1) end)
    pager.next:SetScript("OnReceiveDrag", function() ns.ShowPage(CurrentPage() + 1) end)
    frame.pager = pager

    for index = 1, ns.SLOT_COUNT do
        CreateSlotButton(index, inset)
    end
end

-- Show page `page` of the slots in the window (the keypad itself switches
-- pages with its own page buttons in Options+).
function ns.ShowPage(page)
    page = math.max(1, math.min(ns.PageCount(), tonumber(page) or 1))
    ns.currentPage = page
    MXKeypadForeverDB.ui.page = page
    ns.RefreshUI()
end

function ns.RefreshUI()
    if not frame then
        return
    end
    local page = CurrentPage()
    local pages = ns.PageCount()
    frame.pager.text:SetText("Page " .. page .. " of " .. pages)
    frame.pager.prev:SetEnabled(page > 1)
    frame.pager.next:SetEnabled(page < pages)
    for index, button in ipairs(slotButtons) do
        local slot = ns.Slot(FlatFor(index))
        if slot then
            button.icon:SetTexture(slot.icon or 134400) -- 134400 = question mark icon
            button.icon:Show()
            button.border:Show()
            button.empty:Hide()
            button.label:SetText(slot.name)
        else
            button.icon:Hide()
            button.border:Hide()
            button.empty:Show()
            button.label:SetText("")
        end
    end
    frame.status:SetText(ns.ProfileLabel())
    ns.UpdateReloadButton()
    ns.UpdateHeight()
end

-- Constant height (see EDGE); kept as a function so callers stay unchanged.
function ns.UpdateHeight()
    if not frame then
        return
    end
    frame:SetHeight(math.floor(INSET_H + INSET_TOP + INSET_BOTTOM + 0.5))
end

-- Pulse the Save & Reload button while there are unsaved changes.
function ns.UpdateReloadButton()
    local reload = frame and frame.reload
    if not reload then
        return
    end
    if ns.dirty then
        reload.glow:Show()
        if reload.glow.pulse then reload.glow.pulse:Play() end
        reload:SetNormalFontObject("GameFontHighlight")
    else
        if reload.glow.pulse then reload.glow.pulse:Stop() end
        reload.glow:Hide()
        reload:SetNormalFontObject("GameFontNormal")
    end
end

function ns.ToggleUI(show)
    if not frame then
        CreateMainFrame()
    end
    if show == nil then
        show = not frame:IsShown()
    end
    frame:SetShown(show)
    MXKeypadForeverDB.ui.shown = show
    if show then
        ns.RefreshUI()
    end
end

function ns.InitUI()
    if MXKeypadForeverDB.ui.shown then
        ns.ToggleUI(true)
    end
end
