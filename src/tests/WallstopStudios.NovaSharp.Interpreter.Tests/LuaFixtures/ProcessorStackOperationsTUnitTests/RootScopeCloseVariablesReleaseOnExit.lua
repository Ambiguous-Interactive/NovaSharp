-- @lua-versions: 5.4+
-- @novasharp-only: false
-- @expects-error: false

local log = {}

local function closer(name)
    return setmetatable({}, {
        __close = function(_, err)
            log[#log + 1] = name .. (err == nil and "" or (":" .. tostring(err)))
        end,
    })
end

local function rootScoped()
    local a <close> = closer("a")
    local b <close> = closer("b")
    do
        local c <close> = closer("c")
    end
    return "root"
end

local function nestedOnly()
    do
        local d <close> = closer("d")
    end
    return "nested"
end

local function tailScoped()
    local e <close> = closer("e")
    return rootScoped()
end

local results = { rootScoped(), nestedOnly(), tailScoped() }
local summary = table.concat(results, "|") .. "|" .. table.concat(log, ",")
print(summary)
return summary
