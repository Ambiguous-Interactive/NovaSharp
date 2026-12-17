-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- debug.debug reads commands from the engine's standard input and reports prompt and
-- errors on standard error, as reference Lua does.
debug.debug()
