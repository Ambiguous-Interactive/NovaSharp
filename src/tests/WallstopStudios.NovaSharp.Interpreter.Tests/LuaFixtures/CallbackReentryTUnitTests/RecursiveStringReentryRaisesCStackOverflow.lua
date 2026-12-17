-- @lua-versions: 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false

local recursive = setmetatable({}, {
    __tostring = function(value)
        return string.format("%s", value)
    end,
})
local ok, err = pcall(string.format, "%s", recursive)
print(tostring(ok) .. "|" .. tostring(err))

local function replace()
    string.gsub("a", "a", function()
        replace()
    end)
end
ok, err = pcall(replace)
print(tostring(ok) .. "|" .. tostring(err))
