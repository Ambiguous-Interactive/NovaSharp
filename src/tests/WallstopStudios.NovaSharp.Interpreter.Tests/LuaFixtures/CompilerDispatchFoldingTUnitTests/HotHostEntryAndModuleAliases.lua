-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false
local function inner(value)
    if value == "fail" then
        error("host boom")
    end
    return value + 1
end
host_inner = inner
host_identity = function(value)
    return value
end

local ok1, value1 = pcall(host_roundtrip, inner, 41)
local ok2, value2 = pcall(host_roundtrip, inner, "fail")
local aliases = {
    type(table.insert),
    type(table.concat),
    type(string.gsub),
    type(string.Gsub),
    type(string.len),
    type(string.Len),
    type(string.format),
    type(string.Format),
    type(math.abs),
    type(math.Abs),
}
local summary = table.concat({
    tostring(ok1),
    tostring(value1),
    tostring(ok2),
    tostring(string.find(tostring(value2), "host boom", 1, true) ~= nil),
    table.concat(aliases, ","),
}, "|")
print(summary)
return summary
