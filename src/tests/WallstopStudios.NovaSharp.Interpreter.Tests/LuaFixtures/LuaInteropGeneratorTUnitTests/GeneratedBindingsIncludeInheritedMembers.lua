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
