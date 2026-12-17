-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local function report(ok, err)
    print(tostring(ok) .. "|" .. tostring(err))
end

if _VERSION == "Lua 5.1" then
    local ok, err = pcall(
        string.format,
        "%s",
        setmetatable({}, { __tostring = function() return "" end })
    )
    print(
        tostring(ok)
            .. "|"
            .. tostring(tostring(err):find("string expected, got table", 1, true) ~= nil)
    )
else
    local recursive = setmetatable({}, {
        __tostring = function(value)
            return string.format("%s", value)
        end,
    })
    report(pcall(string.format, "%s", recursive))
end

local function compare()
    local values = { 3, 1, 2 }
    table.sort(values, function(left, right)
        return compare() or left < right
    end)
end
report(pcall(compare))

local function replace()
    string.gsub("a", "a", function()
        replace()
    end)
end
report(pcall(replace))
