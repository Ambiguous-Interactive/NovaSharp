-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local function capture(...)
    local count = select("#", ...)
    local parts = { tostring(count) }
    for i = 1, count do
        parts[#parts + 1] = tostring(select(i, ...))
    end
    return table.concat(parts, ":")
end

-- Coroutine argument/resume shapes through the host argument path.
local log = {}
local results = {}
local worker = coroutine.create(function(...)
    results[#results + 1] = "start:" .. capture(...)
    local a, b, c, d, e, f, g = coroutine.yield("yielded")
    results[#results + 1] = "resumed:" .. capture(a, b, c, d, e, f, g)
    return "done", a, g
end)

local ok, first = coroutine.resume(worker)
log[#log + 1] = tostring(ok) .. "/" .. capture(first)
local doneOk, done1, done2, done3 = coroutine.resume(worker, 1, 2, 3, 4, 5, 6, 7)
log[#log + 1] = tostring(doneOk) .. "/" .. capture(done1, done2, done3)
local deadOk = coroutine.resume(worker)
log[#log + 1] = tostring(deadOk)

local passthrough = coroutine.create(function(a, b, c, d, e, f, g)
    return capture(a, b, c, d, e, f, g)
end)
local passOk, passText = coroutine.resume(passthrough, "a", 2, true, nil, 5, 6, 7)
log[#log + 1] = tostring(passOk) .. "/" .. tostring(passText)
log[#log + 1] = table.concat(results, ";")

-- Dense integer writes, sparse/hash routes, and nil replacement.
local values = {}
for i = 1, 8 do
    values[i] = i * 2
end
values[1] = nil
local present = 0
for i = 1, 8 do
    if values[i] ~= nil then
        present = present + 1
    end
end
values[1] = 11
values[2] = values[2] + 1
values[100] = 50
values[100] = values[100] + 1
values[-1] = 7
values[2.5] = 9
values.x = "y"
log[#log + 1] = table.concat(
    { present, values[1], values[2], values[100], values[-1], values[2.5], values.x },
    "/"
)

local nanTable = { 10, 20, 30 }
nanTable[2] = 0 / 0
nanTable[2] = 25
log[#log + 1] = tostring(nanTable[2]) .. "/" .. tostring(#nanTable)

local sparseConstructor = { 1, nil, 3 }
sparseConstructor[2] = 20
sparseConstructor[1] = 10
log[#log + 1] = tostring(sparseConstructor[1])
    .. "/"
    .. tostring(sparseConstructor[2])
    .. "/"
    .. tostring(sparseConstructor[3])

-- Module names that take the ascii normalization fast paths.
log[#log + 1] = table.concat(
    {
        tostring(string.gsub("a-b", "-", "+")),
        tostring(string.len("abc")),
        table.concat({ 1, 2, 3 }, ","),
        tostring(math.abs(-4)),
        type(os.time),
        type(string.format),
        type(table.insert),
    },
    "/"
)

local summary = table.concat(log, "|")
print(summary)
return summary
