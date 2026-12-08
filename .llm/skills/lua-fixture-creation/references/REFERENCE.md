# Creating Lua Test Fixtures Reference

## Fixture Examples

### Basic (all versions)

```lua
-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local result = math.floor(3.7)
assert(result == 3, "Expected 3, got " .. tostring(result))
print("PASS")
```

### Version-Specific (5.3+)

```lua
-- @lua-versions: 5.3+
-- @novasharp-only: false
-- @expects-error: false

local result = 7 // 3
assert(result == 2, "Expected 2, got " .. tostring(result))
print("PASS")
```

### Error-Expecting

```lua
-- @lua-versions: 5.3+
-- @novasharp-only: false
-- @expects-error: true

return 1 // 0  -- Should error
```

### NovaSharp-Only (CLR interop)

```lua
-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

local Math = clr.import("System.Math")
assert(Math.Abs(-42) == 42)
print("PASS")
```

______________________________________________________________________

## Directory Structure

```text
src/tests/.../LuaFixtures/
├── MathModuleTUnitTests/
│   ├── FloorReturnsInteger.lua
│   └── FloorHandlesNegatives.lua
└── StringModuleTUnitTests/
    └── SubstringBasic.lua
```

______________________________________________________________________

## Validation Checklist

- [ ] Metadata at LINE 1 (no blank lines before)
- [ ] All three required fields present
- [ ] `@lua-versions` correct (use range syntax)
- [ ] `@novasharp-only: true` if using CLR/extensions
- [ ] `@expects-error` matches behavior
- [ ] Runs on reference Lua: `lua5.4 fixture.lua`
- [ ] Output is deterministic
- [ ] Corpus regenerated: `python3 tools/LuaCorpusExtractor/lua_corpus_extractor_v2.py`
- [ ] Every temporary file is closed before `os.remove`, and the removal's result is printed

## Temporary Files

Windows refuses to remove an open file, so a fixture that removes a file it
still holds open leaves the file behind while its test passes. Close every
handle before `os.remove`, and print the removal's result so a leaked handle
fails the comparison. Before 5.4, breaking out of an `io.lines(name)` loop or
discarding its iterator leaves the file open; reading to the end closes it on
every version.

## Output That Differs Across CI Platforms

CI's `lua-comparison` job enforces on Linux x86-64, macOS arm64, and Windows
MSVC. Print only output that C defines the same way on all three. Return the
following to the C# test instead of printing them:

- casts of out-of-range floats before Lua 5.3 (arm64 saturates them);
- anything that depends on C `long` width (32 bits on Windows, so Lua 5.1
  formats `%x` of -1 as `ffffffff`);
- the sign of `0/0`;
- NaN padding (Windows spells it `-nan(ind)`);
- `%a` digits;
- `%#g` when rounding carries into exponent form (glibc prints `1.e+03` for
  `%#.3g` of 999.9 where the C standard keeps `1.00e+03`);
- flag and conversion pairs that C leaves undefined, such as `0` with `%s`
  (glibc pads with spaces, while macOS and MSVC pad with zeros).

An error on one platform must also stay off the comparison. The Windows
reference builds Lua 5.3+ as C89, and its `%a` fallback raises
`modifiers for format '%a'/'%A' not implemented`, so call `%a` with any flag,
width, or precision through `pcall`.

For a NaN check that is the same on every host, format both `nan` and `-nan`
and sort the two results.
