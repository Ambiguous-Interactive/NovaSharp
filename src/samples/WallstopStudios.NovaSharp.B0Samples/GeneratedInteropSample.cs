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
            GeneratedPlayer.__NovaSharpGeneratedRegister(lua, lua.Globals, player);
            Facade.LuaValue remaining = lua.Run(
                @"
player.name = 'champion'
return player.damage(player.health // 4)"
            );

            return new GeneratedInteropResult(player.Name, remaining.AsInteger(), player.Health);
        }
    }

    internal sealed class GeneratedInteropResult
    {
        public GeneratedInteropResult(string name, long remaining, int health)
        {
            Name = name;
            Remaining = remaining;
            Health = health;
        }

        public string Name { get; }

        public long Remaining { get; }

        public int Health { get; }
    }
}
