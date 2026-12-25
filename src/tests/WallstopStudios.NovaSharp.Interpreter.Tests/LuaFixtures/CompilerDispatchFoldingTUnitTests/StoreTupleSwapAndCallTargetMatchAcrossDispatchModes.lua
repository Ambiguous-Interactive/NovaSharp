-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local log = {}
local function push(value)
    log[#log + 1] = tostring(value)
end
local function triple()
    return 10, 20, 30
end
local function void()
end

-- Tuple and void results take the non-scalar local store path.
local a, b, c = triple()
push(a)
push(b)
push(c)
local missing = void()
push(tostring(missing))
a, b = void()
push(tostring(a))
push(tostring(b))

-- Tuple and void results also take the non-scalar upvalue store path.
local up1, up2, up3 = 0, 1, 2
local upMissing = 7
local function assignUpvalues()
    up1, up2, up3 = triple()
    upMissing = void()
end
assignUpvalues()
push(up1)
push(up2)
push(up3)
push(tostring(upMissing))

-- Colon calls and side-effecting right comparison operands use Swap.
local object = { value = 4 }
function object:add(right)
    return self.value + right
end
push(object:add(6))

local left = 5
local function right()
    left = 2
    return 3
end
push(left < right())
push(left)

-- Lua functions, CLR callbacks, and __call targets resolve through the call target peek.
local function add(a1, a2)
    return a1 + a2
end
push(add(2, 5))
push(pcall(function()
    return "ok"
end))

local callable = setmetatable({ base = 8 }, {
    __call = function(self, extra)
        return self.base + extra
    end,
})
push(callable(4))

local summary = table.concat(log, "|")
print(summary)
return summary
