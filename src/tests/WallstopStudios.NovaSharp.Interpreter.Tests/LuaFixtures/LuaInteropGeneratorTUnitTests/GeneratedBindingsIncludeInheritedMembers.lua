-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host binds a generated BossApi as `boss`, the same object through
-- CreateObject<UnitApi> as `asUnit`, and a plain UnitApi as `unit`. BossApi derives from
-- EliteEnemy (no bindings), which derives from EnemyApi, which derives from UnitApi.
local function expect(actual, expected)
  assert(actual == expected, tostring(actual) .. " ~= " .. tostring(expected))
end

-- UnitApi's property, field, and enum table reach the derived value.
expect(boss.health, 100)
expect(boss.alias, "u")
expect(boss.kind, boss.Kind.Melee)
boss.kind = boss.Kind.Ranged
expect(boss.kind, 2)

-- EnemyApi overrides damage (double damage), so the virtual call dispatches there.
expect(boss:damage(5), 90)
-- EnemyApi hides describe with `new`; EliteEnemy hides it again without [LuaMember], and
-- the binding still calls the bound EnemyApi member.
expect(boss:describe(), "enemy")
expect(unit:describe(), "unit")

-- Overloads join across the hierarchy by argument count: BossApi adds hit(a, b, c),
-- EnemyApi's override of hit(a) replaces UnitApi's, and UnitApi's hit(a, b) remains.
expect(boss:hit(1), 10)
expect(boss:hit(1, 2), 3)
expect(boss:hit(1, 2, 3), 6)
expect(unit:hit(1), 1)
local ok, message = pcall(unit.hit, unit, 1, 2, 3)
expect(ok, false)
assert(string.find(message, "expects 1 or 2 argument(s)", 1, true), message)

-- EnemyApi's [LuaIgnore] override removes UnitApi's taunt binding, which virtual
-- dispatch would otherwise route to the ignored override.
expect(boss.taunt, nil)
expect(unit:taunt(), "unit")
-- An ignored generic Rally<T>(int) has another signature, so UnitApi's rally stays bound.
expect(boss:rally(1), 2)

-- A protected base overload joins a derived overload with a different argument count.
expect(boss:strike(3), 3)
expect(boss:strike(3, 4), 12)
expect(unit:strike(3), 3)

-- EnemyApi overrides only shield's getter; the setter it inherits stays writable.
expect(boss.shield, 20)
boss.shield = 3
expect(boss.shield, 30)

-- A protected base property is reachable; derived members bind beside inherited ones.
expect(boss.armor, 3)
boss.armor = 4
expect(boss.armor, 4)
expect(boss.loot, 5)
expect(boss.phase, 1)

-- Static members are shared by every bound value of the hierarchy.
boss.count = 7
expect(unit.count, 7)

-- CreateObject<UnitApi> binds the runtime type, so the base-typed value sees BossApi members.
expect(asUnit.phase, 1)
expect(asUnit:describe(), "enemy")
expect(asUnit.health, 90)
return boss.health
