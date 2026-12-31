-- 按 my_phrases.txt 表头的 # wolfff-pos 标记，将个人快捷词放到指定候选位置（如第 2、3 位）
-- 未设置自定义位置的编码走 O(1) 快速路径；候选总数不足时顺延到末尾，不会丢失词条。
local M = {}

local function load_rules()
    local rules = {}
    if not rime_api or not rime_api.get_user_data_dir then
        return rules
    end
    local dir = rime_api:get_user_data_dir()
    if not dir or dir == "" then
        return rules
    end
    local f = io.open(dir .. "/my_phrases.txt", "rb")
    if not f then
        return rules
    end
    local first = true
    for raw in f:lines() do
        local line = raw:gsub("\r$", "")
        if first then
            line = line:gsub("^\239\187\191", "")
            first = false
        end
        if line:sub(1, 1) ~= "#" and line:match("%S") then
            break
        end
        local code, text, pos_str = line:match("^# wolfff%-pos\t([^\t]+)\t([^\t]+)\t(%d+)%s*$")
        if code and text and pos_str then
            local pos = tonumber(pos_str)
            if pos and pos >= 1 then
                local map = rules[code]
                if not map then
                    map = {}
                    rules[code] = map
                end
                map[text] = pos
            end
        end
    end
    f:close()
    return rules
end

function M.init(env)
    env.rules = load_rules()
end

function M.func(input, env)
    local rules = env.rules
    local code = env.engine.context.input
    local slots = rules and rules[code]
    if not slots then
        for cand in input:iter() do
            yield(cand)
        end
        return
    end

    local code_len = #code
    local remaining = 0
    for _ in pairs(slots) do
        remaining = remaining + 1
    end

    local placed = {}
    local seen = {}
    local max_slot = 0
    local out_pos = 1

    local function flush_ready()
        while placed[out_pos] do
            yield(placed[out_pos])
            placed[out_pos] = nil
            out_pos = out_pos + 1
        end
    end

    for cand in input:iter() do
        local matched = false
        if remaining > 0 and (cand._end == nil or cand._end == code_len) then
            local genuine = cand:get_genuine()
            local gtext = genuine and genuine.text or cand.text
            local key = slots[cand.text] and cand.text or (slots[gtext] and gtext or nil)
            if key and not seen[key] then
                seen[key] = true
                remaining = remaining - 1
                local target = slots[key]
                if target <= out_pos then
                    flush_ready()
                    yield(cand)
                    out_pos = out_pos + 1
                elseif not placed[target] then
                    placed[target] = cand
                    if target > max_slot then
                        max_slot = target
                    end
                else
                    flush_ready()
                    yield(cand)
                    out_pos = out_pos + 1
                end
                matched = true
            end
        end

        if not matched then
            flush_ready()
            yield(cand)
            out_pos = out_pos + 1
        end
        flush_ready()
    end

    for slot = 1, max_slot do
        if placed[slot] then
            yield(placed[slot])
            placed[slot] = nil
        end
    end
end

return M
