-- 个人自定义标点处理器：
-- 在小狼毫英文状态（ascii_mode 或 ascii_punct）下，将 < 转为成对书名号 《》、> 转为 》；
-- 与 default.custom.yaml 中中文半角 < -> <>、> -> > 配合实现中英反转。
-- 必须挂载于 engine/processors/@before 1（ascii_composer 之前），否则 ascii_mode 下
-- ascii_composer 会对普通键直接返回 kRejected 短路后续处理器。
-- 为防止按住 Shift+< 后松开 Shift 触发 ascii_composer 单按 Shift 切中英，脚本在拦截
-- < / > 后会记录标记，并在紧随其后的 Shift 抬起事件上返回 kRejected（交给系统抬起 Shift，
-- 同时阻断该抬起事件继续传入 ascii_composer）。
local M = {}

local XK_SHIFT_L = 0xffe1
local XK_SHIFT_R = 0xffe2
local XK_LESS = 0x3c
local XK_GREATER = 0x3e

local function get_keycode(key)
    local code = key.keycode
    if type(code) == "number" then
        return code
    end
    if type(code) == "function" then
        return key:keycode()
    end
    return nil
end

local TEMP_DIR = os.getenv("TEMP") or os.getenv("TMP")
local LEASE_PATH = TEMP_DIR and (TEMP_DIR .. "\\wolfff-game-guard.txt") or nil

-- Only inspect the short-lived RimeBar lease for a bare Shift press in ASCII mode.
-- No lease, mismatched foreground process or an unavailable Lua API => use normal Rime handling.
local function game_active(ctx)
    if not LEASE_PATH then return false end
    local f = io.open(LEASE_PATH, "rb")
    if not f then return false end
    local data = f:read(320)
    f:close()
    if not data then return false end
    local stamp, app = data:match("^(%d+)\n([^\r\n]+)$")
    if not stamp then return false end
    local age = os.time() - tonumber(stamp)
    return age >= 0 and age <= 3 and app == ctx:get_property("client_app")
end

function M.init(env)
    env.native_punct = env.engine.schema.config:get_bool("wolfff/native_punct") or false
    env.protected_shift = {}
end

function M.func(key, env)
    local code = get_keycode(key)

    if key:release() then
        if code and env.protected_shift[code] then
            env.protected_shift[code] = nil
            return 0
        end
        if env._swallow_shift_up then
            local is_shift = (code == XK_SHIFT_L or code == XK_SHIFT_R)
            if not is_shift and code == nil then
                local r = key:repr()
                is_shift = (r == "Release+Shift_L" or r == "Release+Shift_R" or r == "Shift_L" or r == "Shift_R")
            end
            if is_shift then
                env._swallow_shift_up = false
                return 0 -- kRejected: 放行 Shift 抬起给系统，同时阻止 ascii_composer 误切中英
            end
        end
        return 2 -- kNoop
    end

    -- 按下 Shift 本身时放行给 ascii_composer，同时保留已有的 _swallow_shift_up 标记（防止双 Shift 组合时提前清除）
    if code == XK_SHIFT_L or code == XK_SHIFT_R then
        local ctx = env.engine.context
        env.protected_shift[code] = nil
        if not key:ctrl() and not key:alt() and not (key.super and key:super())
           and ctx:get_option("ascii_mode") and not ctx:is_composing() then
            local ok, playing = pcall(game_active, ctx)
            if ok and playing then
                env.protected_shift[code] = true
                env._swallow_shift_up = false
                return 0
            end
        end
        return 2
    end

    if env.native_punct then return 2 end

    if key:ctrl() or key:alt() or (key.super and key:super()) then
        env._swallow_shift_up = false
        return 2
    end

    local ctx = env.engine.context
    if ctx:is_composing() then
        env._swallow_shift_up = false
        return 2
    end

    if ctx:get_option("ascii_mode") or ctx:get_option("ascii_punct") then
        if code == XK_LESS then
            env.engine:commit_text("《》")
            env._swallow_shift_up = true
            return 1 -- kAccepted
        elseif code == XK_GREATER then
            env.engine:commit_text("》")
            env._swallow_shift_up = true
            return 1 -- kAccepted
        elseif code == nil then
            local repr = key:repr()
            if repr == "less" or repr == "Shift+less" then
                env.engine:commit_text("《》")
                env._swallow_shift_up = true
                return 1
            elseif repr == "greater" or repr == "Shift+greater" then
                env.engine:commit_text("》")
                env._swallow_shift_up = true
                return 1
            end
        end
    end

    env._swallow_shift_up = false
    return 2
end

return M
