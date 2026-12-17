-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local function report(ok, err)
    print(tostring(ok) .. "|" .. tostring(err))
end

report(pcall(tostring, setmetatable({}, { __tostring = 5 })))

local formatOk, formatError = pcall(
    string.format,
    "%s",
    setmetatable({}, { __tostring = 5 })
)
if _VERSION == "Lua 5.1" then
    print(
        tostring(formatOk)
            .. "|"
            .. tostring(tostring(formatError):find("string expected, got table", 1, true) ~= nil)
    )
else
    report(formatOk, formatError)
end
