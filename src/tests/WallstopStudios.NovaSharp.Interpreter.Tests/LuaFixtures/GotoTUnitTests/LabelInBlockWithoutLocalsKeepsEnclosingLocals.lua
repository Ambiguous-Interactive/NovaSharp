-- @lua-versions: 5.2+
-- @novasharp-only: false
-- @expects-error: false

-- A label whose block declares no locals of its own must not clear the slots of
-- enclosing locals when it is reached.
local outer = 10
do
    ::top::
    do
        local inner = 1
    end
    assert(outer == 10, "reaching the label cleared an enclosing local")
end

local function counter()
    local hits = 0
    local i = 0
    while i < 3 do
        i = i + 1
        do
            local scratch = i
            hits = hits + scratch
        end
        goto continue
        ::continue::
    end
    return hits, i
end
local hits, iterations = counter()
assert(hits == 6 and iterations == 3, "continue label cleared loop state")
assert(type(print) == "function", "globals stay reachable")
