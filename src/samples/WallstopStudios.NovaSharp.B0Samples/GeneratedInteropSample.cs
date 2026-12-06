namespace WallstopStudios.NovaSharp.B0Samples
{
    using Facade = global::NovaSharp;

    /// <summary>
    /// Host object that the <c>[LuaObject]</c> source generator binds to Lua.
    /// </summary>
    [Facade.LuaObject("player")]
    internal sealed partial class GeneratedPlayer
    {
        [Facade.LuaMember("name")]
        public string Name { get; set; }

        [Facade.LuaMember("health")]
        public int Health { get; set; }

        [Facade.LuaMember("damage")]
        public int Damage(int amount)
        {
            Health -= amount;
            return Health;
        }
    }

    internal static class GeneratedInteropSample
    {
        public static GeneratedInteropResult Run()
        {
            GeneratedPlayer player = new GeneratedPlayer { Name = "hero", Health = 100 };

            using Facade.LuaEngine lua = Facade.LuaEngine.Create();
            lua.Globals.Set("player", lua.CreateObject(player));
            Facade.LuaValue remaining = lua.Run(
                @"
player.name = 'champion'
return player:damage(player.health // 4)"
            );

            // A bound object is an ordinary value: pass it as a call argument.
            Facade.LuaFunction heal = lua.Run(
                    "return function(target, amount) target.health = target.health + amount; return target.health end"
                )
                .AsFunction();
            Facade.LuaValue healed = lua.Call(
                heal,
                lua.CreateObject(player),
                Facade.LuaValue.FromInteger(10)
            );

            return new GeneratedInteropResult(
                player.Name,
                remaining.AsInteger(),
                healed.AsInteger(),
                player.Health
            );
        }
    }

    internal sealed class GeneratedInteropResult
    {
        public GeneratedInteropResult(string name, long remaining, long healed, int health)
        {
            Name = name;
            Remaining = remaining;
            Healed = healed;
            Health = health;
        }

        public string Name { get; }

        public long Remaining { get; }

        public long Healed { get; }

        public int Health { get; }
    }
}
