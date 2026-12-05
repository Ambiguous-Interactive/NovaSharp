namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Utilities
{
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Diagnostics;
    using WallstopStudios.NovaSharp.Interpreter.Platforms;

    internal sealed class EnumStringCacheTUnitTests
    {
        [global::TUnit.Core.Test]
        public async Task CachedNamesMatchEnumToStringForChangedPaths()
        {
            await AssertCachedName(DataType.String).ConfigureAwait(false);
            await AssertCachedName(DataType.Number).ConfigureAwait(false);
            await AssertCachedName(PerformanceCounter.Execution).ConfigureAwait(false);
            await AssertCachedName(StandardFileType.StdOut).ConfigureAwait(false);
            await AssertCachedName(LuaCompatibilityVersion.Lua54).ConfigureAwait(false);
            await AssertCachedName(LuaKind.Table).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task UnknownValuesUseTheToStringFallback()
        {
            DataType invalid = (DataType)999;

            await Assert
                .That(EnumStringCache<DataType>.GetName(invalid))
                .IsEqualTo(invalid.ToString())
                .ConfigureAwait(false);
            await Assert
                .That(invalid.ToLuaDebuggerString())
                .IsEqualTo(invalid.ToString())
                .ConfigureAwait(false);
        }

        private static async Task AssertCachedName<TEnum>(TEnum value)
            where TEnum : struct, System.Enum
        {
            await Assert
                .That(EnumStringCache<TEnum>.GetName(value))
                .IsEqualTo(value.ToString())
                .ConfigureAwait(false);
        }
    }
}
