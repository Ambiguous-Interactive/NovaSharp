-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false
local function sample()
    local t = host_create()
    local total = 0
    for i = 1, 4 do
        if t.value ~= nil then
            total = total + 1
        end
    end
    return total
end
local count = sample()
assert(count == 4)
return host_check()
