namespace WallstopStudios.NovaSharp.B0Samples
{
    using System.Globalization;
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

        // Lua's tostring reaches this through the type's shared metatable.
        [Facade.LuaMetamethod(Facade.LuaMetamethodKind.ToString)]
        public string Describe()
        {
            return Name + " at " + Health.ToString(CultureInfo.InvariantCulture);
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

            Facade.LuaValue described = lua.Run("return tostring(player)");

            // A host callback receives the bound object and reads it back without reflection.
            lua.Globals.Set(
                "readHealth",
                lua.CreateCallback(
                    (context, args) =>
                    {
                        if (args.Length == 0 || !args[0].TryGetObject(out GeneratedPlayer received))
                        {
                            throw new Facade.LuaRuntimeException("expected a bound player");
                        }

                        return Facade.LuaValue.FromInteger(received.Health);
                    },
                    "readHealth"
                )
            );
            Facade.LuaValue callbackHealth = lua.Run("return readHealth(player)");

            return new GeneratedInteropResult(
                player.Name,
                remaining.AsInteger(),
                healed.AsInteger(),
                player.Health,
                described.AsString(),
                callbackHealth.AsInteger()
            );
        }
    }

    internal sealed class GeneratedInteropResult
    {
        public GeneratedInteropResult(
            string name,
            long remaining,
            long healed,
            int health,
            string described,
            long callbackHealth
        )
        {
            Name = name;
            Remaining = remaining;
            Healed = healed;
            Health = health;
            Described = described;
            CallbackHealth = callbackHealth;
        }

        public string Name { get; }

        public long Remaining { get; }

        public long Healed { get; }

        public int Health { get; }

        public string Described { get; }

        public long CallbackHealth { get; }
    }
}
