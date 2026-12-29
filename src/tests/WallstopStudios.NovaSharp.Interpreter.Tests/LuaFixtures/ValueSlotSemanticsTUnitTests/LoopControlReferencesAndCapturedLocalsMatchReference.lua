-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local out = {}
local function rec(value)
    out[#out + 1] = tostring(value)
end

local data = { 10, 20, 30 }
local cursor = 2
local function nextCursor()
    cursor = cursor + 1
    return cursor
end
rec(data[cursor])
rec(data[nextCursor()])
rec(data[cursor])

local readers = {}
for i = 1, 3 do
    readers[i] = function()
        return i
    end
end
rec(readers[1]())
rec(readers[2]())
rec(readers[3]())

readers = {}
for i = 5, 1, -2 do
    readers[#readers + 1] = function()
        return i
    end
end
rec(readers[1]())
rec(readers[2]())
rec(readers[3]())

readers = {}
for i = 1.0, 2.0, 0.5 do
    readers[#readers + 1] = function()
        return i
    end
end
rec(readers[1]() == 1.0)
rec(readers[2]() == 1.5)
rec(readers[3]() == 2.0)
rec(readers[1]() + readers[2]() + readers[3]())

local pairsOut = {}
for index, value in ipairs({ "a", "b" }) do
    pairsOut[index] = function()
        return index, value
    end
end
local index, value = pairsOut[1]()
rec(index)
rec(value)
index, value = pairsOut[2]()
rec(index)
rec(value)

local matrix = { { 1, 2 }, { 3, 4 } }
local rowReaders = {}
for row = 1, 2 do
    local current = matrix[row]
    rowReaders[row] = function()
        return current[2]
    end
end
rec(rowReaders[1]())
rec(rowReaders[2]())

local summary = table.concat(out, "|")
print(summary)
return summary
