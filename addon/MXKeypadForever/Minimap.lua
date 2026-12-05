-- MX Keypad Forever: minimap button and addon compartment entry.
--
-- Built the way LibDBIcon-1.0 builds its buttons (no library needed): a
-- 31x31 button on the Minimap with a dark round background, our round
-- portrait as the icon and the gold tracking-border ring. The texture file IDs
-- and sizes are the ones LibDBIcon (bundled with Questie here) uses, so they
-- exist in the Forever client. Left-click toggles the window, drag moves the
-- button around the minimap rim. Position is saved in
-- MXKeypadForeverDB.minimap = { angle = 225, hide = false }.

local _, ns = ...

local ICON = "Interface\\AddOns\\MXKeypadForever\\Media\\KeypadPortrait"
local RADIUS = 5 -- how far outside the minimap edge, as LibDBIcon's default

local button

local function IsMainline()
    return WOW_PROJECT_ID and WOW_PROJECT_MAINLINE and WOW_PROJECT_ID == WOW_PROJECT_MAINLINE
end

-- Which quadrants of each minimap shape are round (LibDBIcon's table).
local SHAPES = {
    ["ROUND"] = { true, true, true, true },
    ["SQUARE"] = { false, false, false, false },
    ["CORNER-TOPLEFT"] = { false, false, false, true },
    ["CORNER-TOPRIGHT"] = { false, false, true, false },
    ["CORNER-BOTTOMLEFT"] = { false, true, false, false },
    ["CORNER-BOTTOMRIGHT"] = { true, false, false, false },
    ["SIDE-LEFT"] = { false, true, false, true },
    ["SIDE-RIGHT"] = { true, false, true, false },
    ["SIDE-TOP"] = { false, false, true, true },
    ["SIDE-BOTTOM"] = { true, true, false, false },
    ["TRICORNER-TOPLEFT"] = { false, true, true, true },
    ["TRICORNER-TOPRIGHT"] = { true, false, true, true },
    ["TRICORNER-BOTTOMLEFT"] = { true, true, false, true },
    ["TRICORNER-BOTTOMRIGHT"] = { true, true, true, false },
}

local function Settings()
    local db = MXKeypadForeverDB
    db.minimap = type(db.minimap) == "table" and db.minimap or {}
    db.minimap.angle = tonumber(db.minimap.angle) or 225
    return db.minimap
end

local function UpdatePosition()
    local angle = math.rad(Settings().angle)
    local x, y, q = math.cos(angle), math.sin(angle), 1
    if x < 0 then q = q + 1 end
    if y > 0 then q = q + 2 end
    local shape = GetMinimapShape and GetMinimapShape() or "ROUND"
    local round = (SHAPES[shape] or SHAPES.ROUND)[q]
    local w = Minimap:GetWidth() / 2 + RADIUS
    local h = Minimap:GetHeight() / 2 + RADIUS
    if round then
        x, y = x * w, y * h
    else
        local dw = math.sqrt(2 * w ^ 2) - 10
        local dh = math.sqrt(2 * h ^ 2) - 10
        x = math.max(-w, math.min(x * dw, w))
        y = math.max(-h, math.min(y * dh, h))
    end
    button:ClearAllPoints()
    button:SetPoint("CENTER", Minimap, "CENTER", x, y)
end

local function OnDragUpdate()
    local mx, my = Minimap:GetCenter()
    local px, py = GetCursorPosition()
    local scale = Minimap:GetEffectiveScale()
    px, py = px / scale, py / scale
    Settings().angle = math.deg(math.atan2(py - my, px - mx)) % 360
    UpdatePosition()
end

local function ShowTooltip(self)
    GameTooltip:SetOwner(self, "ANCHOR_LEFT")
    GameTooltip:SetText("MX Keypad Forever", 1, 1, 1)
    GameTooltip:AddLine("Left-click: show/hide window", 0.8, 0.8, 0.8)
    GameTooltip:AddLine("Drag: move button", 0.8, 0.8, 0.8)
    GameTooltip:Show()
end

local function CreateButton()
    button = CreateFrame("Button", "MXKeypadForeverMinimapButton", Minimap)
    button:SetFrameStrata("MEDIUM")
    if button.SetFixedFrameStrata then button:SetFixedFrameStrata(true) end
    button:SetFrameLevel(8)
    if button.SetFixedFrameLevel then button:SetFixedFrameLevel(true) end
    button:SetSize(31, 31)
    button:RegisterForClicks("AnyUp")
    button:RegisterForDrag("LeftButton")
    button:SetHighlightTexture(136477) -- Interface\Minimap\UI-Minimap-ZoomButton-Highlight

    local mainline = IsMainline()

    local background = button:CreateTexture(nil, "BACKGROUND")
    background:SetTexture(136467) -- Interface\Minimap\UI-Minimap-Background
    if mainline then
        background:SetSize(24, 24)
        background:SetPoint("CENTER")
    else
        background:SetSize(20, 20)
        background:SetPoint("TOPLEFT", 7, -5)
    end

    -- The portrait is already round with a transparent outside, so no mask is needed.
    local icon = button:CreateTexture(nil, "ARTWORK")
    icon:SetTexture(ICON)
    if mainline then
        icon:SetSize(20, 20)
        icon:SetPoint("CENTER")
    else
        icon:SetSize(19, 19)
        icon:SetPoint("TOPLEFT", 6, -5)
    end
    button.icon = icon

    local border = button:CreateTexture(nil, "OVERLAY")
    border:SetTexture(136430) -- Interface\Minimap\MiniMap-TrackingBorder
    border:SetSize(mainline and 50 or 53, mainline and 50 or 53)
    border:SetPoint("TOPLEFT")

    -- Nudge the icon while pressed, like LibDBIcon.
    button:SetScript("OnMouseDown", function() icon:SetVertexColor(0.8, 0.8, 0.8) end)
    button:SetScript("OnMouseUp", function() icon:SetVertexColor(1, 1, 1) end)

    button:SetScript("OnClick", function(_, mouseButton)
        if mouseButton == "LeftButton" or mouseButton == "RightButton" then
            ns.ToggleUI()
        end
    end)
    button:SetScript("OnDragStart", function(self)
        self:LockHighlight()
        GameTooltip:Hide()
        self:SetScript("OnUpdate", OnDragUpdate)
    end)
    button:SetScript("OnDragStop", function(self)
        self:SetScript("OnUpdate", nil)
        self:UnlockHighlight()
        icon:SetVertexColor(1, 1, 1)
    end)
    button:SetScript("OnEnter", ShowTooltip)
    button:SetScript("OnLeave", function() GameTooltip:Hide() end)
end

function ns.InitMinimap()
    if not Minimap then
        return
    end
    if not button then
        CreateButton()
    end
    UpdatePosition()
    button:SetShown(not Settings().hide)
end

-- /mxk minimap: show or hide the button (saved).
function ns.ToggleMinimapButton()
    local settings = Settings()
    settings.hide = not settings.hide
    ns.InitMinimap()
    ns.Print(settings.hide and "Minimap button hidden. /mxk minimap shows it again."
        or "Minimap button shown.")
end

-- Addon compartment (the addons dropdown by the minimap), named in the TOC.
function MXKeypadForever_OnAddonCompartmentClick()
    ns.ToggleUI()
end
