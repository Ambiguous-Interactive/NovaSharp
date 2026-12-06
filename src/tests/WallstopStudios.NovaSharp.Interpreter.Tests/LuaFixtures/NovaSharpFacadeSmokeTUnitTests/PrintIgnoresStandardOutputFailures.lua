-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host stream is already disposed. Reference Lua's print ignores stdout write
-- failures, so the script continues.
print("lost")
return "after print"
