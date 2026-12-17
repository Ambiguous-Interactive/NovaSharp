-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The debug.debug prompt routes to StandardError even without host standard input.
debug.debug()
