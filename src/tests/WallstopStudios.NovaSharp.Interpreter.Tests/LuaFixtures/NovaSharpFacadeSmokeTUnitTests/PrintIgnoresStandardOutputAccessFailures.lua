-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host's standard output denies every write. Reference Lua's print ignores stdout
-- write failures, so the script continues.
print("denied")
return "after print"
