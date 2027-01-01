-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoModuleTUnitTests.cs:407
-- @test: IoModuleTUnitTests.OpenFileNameStopsAtEmbeddedNul
local base = os.tmpname()
os.remove(base)
local nulName = base .. '\0suffix\0tail'

local writer = io.open(nulName, 'wb')
local wrote = writer ~= nil
if writer then
  writer:write('embedded')
  writer:close()
end
local reader = io.open(base, 'rb')
local content = reader and reader:read('*a') or 'nil'
if reader then reader:close() end
os.remove(base)

local missing, err = io.open(nulName, 'rb')
local missingOk = missing == nil
local errTruncated = type(err) == 'string'
  and string.sub(err, 1, #base) == base
  and string.find(err, 'suffix', 1, true) == nil
  and string.find(err, '\0', 1, true) == nil
if missing then missing:close() end

local normal = os.tmpname()
os.remove(normal)
local normalWriter = assert(io.open(normal, 'wb'))
normalWriter:write('normal')
normalWriter:close()
local normalReader = assert(io.open(normal, 'rb'))
local normalContent = normalReader:read('*a')
normalReader:close()
os.remove(normal)

local lineWriter = assert(io.open(base, 'wb'))
lineWriter:write('line1\nline2\n')
lineWriter:close()
local okLines, iterator = pcall(io.lines, nulName)
local line1 = 'nil'
if okLines and iterator then
  line1 = iterator()
  while iterator() do end
end
local linesOk = okLines and line1 == 'line1'
os.remove(base)

local okMissingLines, linesErr = pcall(io.lines, nulName)
local linesMissing = (not okMissingLines)
  and type(linesErr) == 'string'
  and string.find(linesErr, base, 1, true) ~= nil
  and string.find(linesErr, 'suffix', 1, true) == nil
  and string.find(linesErr, '\0', 1, true) == nil

local okMissingInput, inputErr = pcall(io.input, nulName)
local inputMissing = (not okMissingInput)
  and type(inputErr) == 'string'
  and string.find(inputErr, base, 1, true) ~= nil
  and string.find(inputErr, 'suffix', 1, true) == nil
  and string.find(inputErr, '\0', 1, true) == nil

local sep = base:match('[/\\]')
local outputMissingBase = base .. '_missing_dir' .. sep .. 'out.txt'
local okMissingOutput, outputErr = pcall(io.output, outputMissingBase .. '\0suffix')
local outputMissing = (not okMissingOutput)
  and type(outputErr) == 'string'
  and string.find(outputErr, outputMissingBase, 1, true) ~= nil
  and string.find(outputErr, 'suffix', 1, true) == nil
  and string.find(outputErr, '\0', 1, true) == nil

local inputWriter = assert(io.open(base, 'wb'))
inputWriter:write('input-data\n')
inputWriter:close()
local oldInput = io.input()
local okInput, inputFile = pcall(io.input, nulName)
local inputIsFile = okInput and io.type(inputFile) == 'file'
if inputIsFile then inputFile:close() end
io.input(oldInput)
os.remove(base)

local oldOutput = io.output()
local okOutput, outputFile = pcall(io.output, nulName)
local outputIsFile = okOutput and io.type(outputFile) == 'file'
if outputIsFile then
  outputFile:write('out')
  outputFile:close()
end
io.output(oldOutput)
local outputReader = io.open(base, 'rb')
local outputContent = outputReader and outputReader:read('*a') or 'nil'
if outputReader then outputReader:close() end
os.remove(base)

local summary = table.concat({
  'write=' .. tostring(wrote) .. ':' .. tostring(content),
  'missing=' .. tostring(missingOk) .. ':' .. tostring(errTruncated),
  'normal=' .. tostring(normalContent),
  'lines=' .. tostring(linesOk) .. ':' .. tostring(line1),
  'linesmissing=' .. tostring(linesMissing),
  'inputmissing=' .. tostring(inputMissing),
  'outputmissing=' .. tostring(outputMissing),
  'input=' .. tostring(inputIsFile),
  'output=' .. tostring(outputIsFile) .. ':' .. tostring(outputContent),
}, '|')
print(summary)
return summary
