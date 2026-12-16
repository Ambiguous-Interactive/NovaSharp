-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

assert(type(io) == "table", type(io))
assert(io.open == nil, "io.open should be absent on a limited platform")
assert(io.popen == nil, "io.popen should be absent on a limited platform")
assert(io.tmpfile == nil, "io.tmpfile should be absent on a limited platform")
assert(io.type(io.stdin) == "file")
assert(io.type(io.stdout) == "file")
assert(io.type(io.stderr) == "file")
assert(io.type(io.input()) == "file")
assert(io.type(io.output()) == "file")
assert(io.type({}) == nil)
assert(os.remove == nil and os.rename == nil and os.execute == nil)
assert(os.tmpname == nil and os.exit == nil)
assert(type(os.time) == "function" and type(os.date) == "function")

local first = io.read("*l")
assert(first == "first line", tostring(first))
local lines = {}
for line in io.lines() do
    lines[#lines + 1] = line
end
assert(#lines == 1 and lines[1] == "second line", table.concat(lines, "|"))
assert(io.read("*l") == nil, "standard input should be exhausted")

io.write("out:", first, "\n")
print("log:", first)
io.flush()
io.stderr:write("err:", lines[1], "\n")

local closed, closeError = io.close(io.stdout)
assert(
    closed == nil and closeError == "cannot close standard file",
    tostring(closeError)
)

local function denied(fn, argument, label)
    local ok, err = pcall(fn, argument)
    assert(not ok, label .. " should fail")
    assert(
        tostring(err):find("cannot open files on this platform", 1, true),
        label .. " error: " .. tostring(err)
    )
end

denied(io.input, "path", "io.input(string)")
denied(io.output, "path", "io.output(string)")
denied(io.lines, "path", "io.lines(string)")
denied(io.input, 123, "io.input(number)")
denied(io.output, 123, "io.output(number)")
denied(io.lines, 123, "io.lines(number)")

local ok, err = pcall(io.input, {})
assert(not ok and tostring(err):find("FILE*", 1, true), tostring(err))

return true
