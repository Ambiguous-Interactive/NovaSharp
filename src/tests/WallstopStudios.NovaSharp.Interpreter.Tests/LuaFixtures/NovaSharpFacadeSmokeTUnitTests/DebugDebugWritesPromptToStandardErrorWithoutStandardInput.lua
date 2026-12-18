-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The debug.debug prompt routes to StandardError and flushes before input is read,
-- even when io.stderr is fully buffered.
assert(io.stderr:setvbuf("full"))
debug.debug()
