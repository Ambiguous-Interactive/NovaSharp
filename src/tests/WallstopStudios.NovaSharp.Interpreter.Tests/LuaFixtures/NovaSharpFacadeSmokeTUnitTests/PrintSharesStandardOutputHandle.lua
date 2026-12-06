-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- print writes through io.stdout's handle. With stdout fully buffered, Lua 5.2+ print
-- flushes stdout after each line (lua_writeline), taking the buffered io.write output
-- with it; Lua 5.1 print does not flush. print ignores the default output file.
assert(io.stdout:setvbuf("full"))
io.write("a")
print("b")
io.output(io.tmpfile())
io.write("not stdout")
print("c")
return true
