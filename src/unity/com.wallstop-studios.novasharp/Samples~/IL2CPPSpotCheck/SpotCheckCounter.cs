// The package's [LuaObject] source generator needs Unity 6 (Roslyn 4.3); earlier editors
// compile this sample without the generated-interop check.
#if UNITY_6000_0_OR_NEWER
namespace WallstopStudios.NovaSharp.Unity.Samples
{
    using global::NovaSharp;

    /// <summary>
    /// Host object that the package's <c>[LuaObject]</c> source generator binds to Lua.
    /// </summary>
    [LuaObject("counter")]
    public sealed partial class SpotCheckCounter
    {
        /// <summary>Gets the running total; Lua reads it as <c>counter.total</c>.</summary>
        [LuaMember("total")]
        public long Total { get; private set; }

        /// <summary>Adds to the total; Lua calls it as <c>counter:add(amount)</c>.</summary>
        [LuaMember("add")]
        public long Add(long amount)
        {
            Total += amount;
            return Total;
        }
    }
}
#endif
