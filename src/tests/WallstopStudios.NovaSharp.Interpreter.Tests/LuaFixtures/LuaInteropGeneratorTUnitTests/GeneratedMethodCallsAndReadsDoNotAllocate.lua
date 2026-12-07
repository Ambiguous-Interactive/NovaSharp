-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- Returns a loop over a generated PlayerApi binding (Health 0) that the host times for
-- allocations: each iteration looks up and calls a method and reads a property.
return function(player, count)
  local total = 0
  for _ = 1, count do
    total = total + player:move(0, 0) + player.Health
  end
  return total
end
