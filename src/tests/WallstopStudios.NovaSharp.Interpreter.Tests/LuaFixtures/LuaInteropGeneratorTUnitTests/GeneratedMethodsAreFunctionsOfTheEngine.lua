-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host binds a generated PlayerApi instance (Health 0) as `player`, and a callback
-- `apply` that reads its first argument as a host LuaFunction and calls it with the rest. A
-- generated method is a function value of this engine, so host code can hold and call it.
assert(type(player.move) == "function")
assert(rawequal(player.move, player.move))
return apply(player.move, player, 3, 4)
