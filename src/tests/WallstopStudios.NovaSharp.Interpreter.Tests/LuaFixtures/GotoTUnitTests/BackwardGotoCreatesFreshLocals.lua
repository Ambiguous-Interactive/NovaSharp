-- @lua-versions: 5.2+
-- @novasharp-only: false
-- @expects-error: false

-- A backward goto leaves the scope of the locals declared after its label, so each
-- pass declares new variables (Lua 5.4 manual, section 3.3.4).
local captured = {}
do
    local k = 0
    ::top::
    local v = k
    local unset
    assert(unset == nil, "uninitialized local kept a previous value")
    unset = k
    captured[#captured + 1] = function() return v end
    k = k + 1
    if k < 3 then
        goto top
    end
end
assert(captured[1]() == 0 and captured[2]() == 1 and captured[3]() == 2, "fresh captures")
