-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local unpackValues = table.unpack or unpack

local function pack(...)
    return { n = select("#", ...), ... }
end

local function unpackPacked(values)
    return unpackValues(values, 1, values.n)
end

local function capture(...)
    local count = select("#", ...)
    local parts = { tostring(count) }
    for index = 1, count do
        parts[#parts + 1] = tostring(select(index, ...))
    end
    return table.concat(parts, ":")
end

local function empty() end

local function packedValues()
    return "p", 2, nil, 4
end

local log = {}

local function runRoundtrip(label, yieldArguments, resumeArguments)
    local worker = coroutine.create(function(...)
        log[#log + 1] = label .. "-in:" .. capture(...)
        local yielded = pack(coroutine.yield(unpackPacked(yieldArguments)))
        log[#log + 1] = label .. "-out:" .. capture(unpackPacked(yielded))
        return "done", unpackPacked(yielded)
    end)
    local first = pack(coroutine.resume(worker, "seed", 2))
    log[#log + 1] = label .. "-r1:" .. capture(unpackPacked(first))
    local second = pack(coroutine.resume(worker, unpackPacked(resumeArguments)))
    log[#log + 1] = label .. "-r2:" .. capture(unpackPacked(second))
    local third = pack(coroutine.resume(worker, "ignored"))
    log[#log + 1] = label .. "-r3:" .. capture(unpackPacked(third))
end

runRoundtrip("z", pack(), pack())
runRoundtrip("one", pack("y"), pack("r"))
runRoundtrip("two-three", pack("a", 2), pack("x", "y", "z"))
runRoundtrip("three-zero", pack("a", 2, true), pack())
runRoundtrip("four-five", pack(1, 2, 3, 4), pack("a", "b", "c", "d", "e"))
runRoundtrip("six-seven", pack("a", "b", "c", "d", "e", "f", "g"), pack(10, 20, 30, 40, 50, 60, 70))

local tupleWorker = coroutine.create(function(...)
    log[#log + 1] = "tuple-in:" .. capture(...)
    local a, b, c, d = coroutine.yield(packedValues())
    log[#log + 1] = "tuple-out:" .. capture(a, b, c, d)
    local e, f = coroutine.yield(empty())
    log[#log + 1] = "void-out:" .. capture(e, f)
    return "tuple-done"
end)
local tupleFirst = pack(coroutine.resume(tupleWorker))
log[#log + 1] = "tuple-r1:" .. capture(unpackPacked(tupleFirst))
local tupleSecond = pack(coroutine.resume(tupleWorker, packedValues()))
log[#log + 1] = "tuple-r2:" .. capture(unpackPacked(tupleSecond))
local tupleThird = pack(coroutine.resume(tupleWorker))
log[#log + 1] = "tuple-r3:" .. capture(unpackPacked(tupleThird))

local replacements = {}
local replaced = string.gsub("x1y2", "%d", function(digit)
    replacements[#replacements + 1] = digit
    return "[" .. digit .. "]"
end)
log[#log + 1] = "gsub:" .. replaced .. ":" .. table.concat(replacements, ",")
log[#log + 1] = table.concat(
    {
        string.sub("abcdef", 2, 5),
        ("abcdef"):sub(3, 4),
        ("abc"):upper(),
        string.format("%s=%d", "n", 7),
        string.gsub("a-b-c", "%-", "+"),
        table.concat({ 1, 2, 3 }, ","),
        tostring(math.max(1, 7, 3, 5)),
        tostring(math.min(1, 7, 3, 5)),
        tostring(select("#", "a", nil, "c")),
        tostring(select(2, "a", "b", "c")),
        tostring(tonumber("12.5")),
        tostring(string.len("abc")),
        tostring(pcall(string.sub)),
    },
    "|"
)

local summary = table.concat(log, "|")
print(summary)
return summary
