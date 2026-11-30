# Session 237 — Empty reference error ratchet

## Objective

Restore green `main` CI after `VmStackCeilingTUnitTests/InfiniteRecursionThrowsStackOverflow.lua`
changed the Lua 5.5 both-error signature on Windows with no reference stderr.

## RCA

The merged #268 head's Windows Lua 5.5 comparison produced one changed
both-error entry. The artifact showed the reference Lua process exited nonzero
with an **empty stderr** (`lua_error_sha256` was the SHA-256 of the empty
string), while the baseline contained the usual `stack overflow` traceback.
NovaSharp's error text was byte-identical to the baseline. The ratchet compared
the empty message hash with the baseline hash and reported a signature change,
even though the reference interpreter had crashed without emitting a message.

## Changes

- `tools/lua_error_ratchet.py`: `BothErrorEntry.same_signature` treats an empty
  **reference Lua** error excerpt as "no message to compare" only on Windows
  with Lua 5.5 for the known
  `VmStackCeilingTUnitTests/InfiniteRecursionThrowsStackOverflow.lua` fixture.
  A missing excerpt key is kept distinct from a recorded empty excerpt, so an
  altered baseline cannot gain the exception. Exit-code categories are still
  compared, NovaSharp error hashes stay strict, and all other reference
  failures keep exact message parity.
- `tools/test_lua_error_ratchet.py`: added controls for the allowlisted empty
  Lua error, an empty Lua error outside the allowlist, Linux and non-5.5
  scoping, a missing excerpt key, and a lost NovaSharp error message.

## Verification

- `python3 tools/test_lua_error_ratchet.py`: 34 passed.
- `python3 tools/test_compare_lua_outputs.py`: 9 passed.
- No C# or Lua runtime behavior changed; full interpreter build/tests are not
  required for this tooling-only fix, but CI will run them.
