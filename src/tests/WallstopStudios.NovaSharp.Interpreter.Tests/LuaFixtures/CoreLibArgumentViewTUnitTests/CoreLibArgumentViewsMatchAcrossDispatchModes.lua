-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false
local checks = 0
local function check(condition, message)
    if not condition then
        error(message or 'check failed', 2)
    end
    checks = checks + 1
end

local target = { alpha = 1 }
local meta = { marker = 'meta' }
check(rawget(target, 'alpha') == 1)
check(rawset(target, 'beta', 2) == target)
check(rawget(target, 'beta') == 2)
check(rawequal(target, target) and not rawequal(target, {}))
if rawlen then
    check(rawlen({ 1, 2, 3 }) == 3)
    check(rawlen('abcd') == 4)
end
check(setmetatable(target, meta) == target)
check(getmetatable(target) == meta)
check(setmetatable(target, nil) == target)
check(getmetatable(target) == nil)
local protected = setmetatable({}, { __metatable = 'locked' })
check(getmetatable(protected) == 'locked')
local protectedOk = pcall(setmetatable, protected, {})
check(protectedOk == false)

local pcallOk, pcallValue = pcall(function()
    return 42
end)
check(pcallOk and pcallValue == 42)
local pcallFail, pcallMessage = pcall(function()
    error('boom')
end)
check(not pcallFail and type(pcallMessage) == 'string')
local xpcallOk, xpcallValue = xpcall(function()
    return 42
end, function(message)
    return 'handled:' .. tostring(message)
end)
check(xpcallOk and xpcallValue == 42)
local xpcallFail, xpcallMessage = xpcall(function()
    error('boom')
end, function(message)
    return 'handled:' .. tostring(message)
end)
check(not xpcallFail and string.find(xpcallMessage, 'handled:', 1, true) == 1)

local loader = loadstring or load
local loadedChunk = loader('return 40 + 2')
check(type(loadedChunk) == 'function' and loadedChunk() == 42)
local readerDone = false
local readerChunk = load(function()
    if readerDone then
        return nil
    end
    readerDone = true
    return 'return 7'
end)
check(readerChunk ~= nil and readerChunk() == 7)
if loadsafe then
    local safeReaderDone = false
    local safeChunk = loadsafe(function()
        if safeReaderDone then
            return nil
        end
        safeReaderDone = true
        return 'return 11'
    end)
    check(safeChunk ~= nil and safeChunk() == 11)
end
local missingLoad, missingLoadError = loadfile('/nonexistent/novasharp/corelib-views.lua')
check(missingLoad == nil and type(missingLoadError) == 'string')
if loadfilesafe then
    local safeMissing, safeMissingError = loadfilesafe('/nonexistent/novasharp/corelib-views.lua')
    check(safeMissing == nil and type(safeMissingError) == 'string')
end
local dofileOk = pcall(dofile, '/nonexistent/novasharp/corelib-views.lua')
check(not dofileOk)

check(type(os.clock()) == 'number')
check(os.difftime(10, 4) == 6)
check(type(os.time({ year = 2000, month = 1, day = 1, hour = 0, min = 0, sec = 0 })) == 'number')
check(os.date('!%Y', 0) == '1970')
check(os.getenv('NOVASHARP_MISSING_ENV_VAR_FOR_CORELIB_VIEW_TEST') == nil)
check(os.setlocale() == 'n/a')
local temporaryPath = os.tmpname()
check(type(temporaryPath) == 'string')
os.remove(temporaryPath)
check(os.execute() == true)
local removed, removeMessage = os.remove('/nonexistent/novasharp/corelib-views.lua')
check(removed == nil and type(removeMessage) == 'string')
local renamed, renameMessage = os.rename(
    '/nonexistent/novasharp/corelib-views-a.lua',
    '/nonexistent/novasharp/corelib-views-b.lua'
)
check(renamed == nil and type(renameMessage) == 'string')

local parsedJson = json.parse('{"value":42}')
check(parsedJson.value == 42)
local serializedJson = json.serialize({ value = 42 })
check(json.parse(serializedJson).value == 42)
check(json.isnull(json.null()))
check(json.isnull(nil))
check(not json.isnull(false))

check(dynamic.eval('1 + 2') == 3)
local prepared = dynamic.prepare('6 * 7')
check(dynamic.eval(prepared) == 42)

if _VERSION ~= 'Lua 5.1' and _VERSION ~= 'Lua 5.2' then
    local packed = string.pack('<i4', 123)
    check(#packed == 4)
    check(string.unpack('<i4', packed) == 123)
    check(string.packsize('i4') == 4)
end

if utf8 then
    check(utf8.char(65, 66) == 'AB')
    check(utf8.len('hello') == 5)
    check(utf8.codepoint('A') == 65)
    check(utf8.offset('AB', 2) == 2)
    local codes = {}
    for position, codePoint in utf8.codes('AB') do
        codes[#codes + 1] = position .. ':' .. codePoint
    end
    check(table.concat(codes, ',') == '1:65,2:66')
end

check(checks > 30)
return 'ok'
