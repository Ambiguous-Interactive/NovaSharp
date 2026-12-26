namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution
{
    using System;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Interop;
    using WallstopStudios.NovaSharp.Interpreter.Options;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    internal sealed class ColonOperatorBehaviourTUnitTests
    {
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task TreatAsDotKeepsMethodCallForCallbacks(LuaCompatibilityVersion version)
        {
            Script script = new(version);
            bool? observed = null;
            DataType? firstArgumentType = null;

            LuaValue callback = LuaValue.NewCallback(
                (_, args) =>
                {
                    observed = args.IsMethodCall;
                    firstArgumentType = args.Count > 0 ? args[0].Type : null;
                    return LuaValue.NewNumber(args.Count);
                }
            );

            Table target = new(script);
            target.Set("invoke", callback);
            script.Globals["target"] = LuaValue.NewTable(target);
            script.Options.ColonOperatorClrCallbackBehaviour = ColonOperatorBehaviour.TreatAsDot;

            script.DoString("return target:invoke(123)");

            await Assert.That(observed).IsTrue().ConfigureAwait(false);
            await Assert.That(firstArgumentType).IsEqualTo(DataType.Table).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task TreatAsColonDisablesMethodCallFlag(LuaCompatibilityVersion version)
        {
            Script script = new(version);
            bool? observed = null;
            DataType? firstArgumentType = null;

            LuaValue callback = LuaValue.NewCallback(
                (_, args) =>
                {
                    observed = args.IsMethodCall;
                    firstArgumentType = args.Count > 0 ? args[0].Type : null;
                    return LuaValue.NewNumber(args.Count);
                }
            );

            Table target = new(script);
            target.Set("invoke", callback);
            script.Globals["target"] = LuaValue.NewTable(target);
            script.Options.ColonOperatorClrCallbackBehaviour = ColonOperatorBehaviour.TreatAsColon;

            script.DoString("return target:invoke(123)");

            await Assert.That(observed).IsFalse().ConfigureAwait(false);
            await Assert.That(firstArgumentType).IsEqualTo(DataType.Table).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task TreatAsDotKeepsMethodCallForCallbackViews(LuaCompatibilityVersion version)
        {
            Script script = new(version);
            bool? observed = null;
            DataType? firstArgumentType = null;

            LuaValue callback = LuaValue.NewCallbackView(
                (in ScriptExecutionContext _, in CallbackArgumentsView args) =>
                {
                    observed = args.IsMethodCall;
                    firstArgumentType = args.Count > 0 ? args[0].Type : null;
                    return LuaValue.NewNumber(args.Count);
                }
            );

            Table target = new(script);
            target.Set("invoke", callback);
            script.Globals["target"] = LuaValue.NewTable(target);
            script.Options.ColonOperatorClrCallbackBehaviour = ColonOperatorBehaviour.TreatAsDot;

            script.DoString("return target:invoke(123)");

            await Assert.That(observed).IsTrue().ConfigureAwait(false);
            await Assert.That(firstArgumentType).IsEqualTo(DataType.Table).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task TreatAsColonDisablesMethodCallFlagForCallbackViews(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version);
            bool? observed = null;
            DataType? firstArgumentType = null;

            LuaValue callback = LuaValue.NewCallbackView(
                (in ScriptExecutionContext _, in CallbackArgumentsView args) =>
                {
                    observed = args.IsMethodCall;
                    firstArgumentType = args.Count > 0 ? args[0].Type : null;
                    return LuaValue.NewNumber(args.Count);
                }
            );

            Table target = new(script);
            target.Set("invoke", callback);
            script.Globals["target"] = LuaValue.NewTable(target);
            script.Options.ColonOperatorClrCallbackBehaviour = ColonOperatorBehaviour.TreatAsColon;

            script.DoString("return target:invoke(123)");

            await Assert.That(observed).IsFalse().ConfigureAwait(false);
            await Assert.That(firstArgumentType).IsEqualTo(DataType.Table).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task TreatAsDotOnUserDataOnlyPreservesUserDataMethodCalls(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version);
            script.Options.ColonOperatorClrCallbackBehaviour =
                ColonOperatorBehaviour.TreatAsDotOnUserData;

            bool? tableCallFlag = null;

            LuaValue callback = LuaValue.NewCallback(
                (_, args) =>
                {
                    tableCallFlag = args.IsMethodCall;
                    return LuaValue.NewNumber(args.Count);
                }
            );

            Table tableTarget = new(script);
            tableTarget.Set("invoke", callback);
            script.Globals["tableTarget"] = LuaValue.NewTable(tableTarget);

            script.DoString("return tableTarget:invoke(123)");
            await Assert.That(tableCallFlag).IsFalse().ConfigureAwait(false);

            Probe probe = new();
            script.Globals["userTarget"] = UserData.Create(
                script,
                probe,
                new ProbeDescriptor(probe)
            );

            script.DoString("return userTarget:Invoke(456)");

            await Assert.That(probe.LastIsMethodCall).IsFalse().ConfigureAwait(false);
            await Assert
                .That(probe.LastFirstArgumentType)
                .IsEqualTo(DataType.Number)
                .ConfigureAwait(false);
        }

        private sealed class ProbeDescriptor : IUserDataDescriptor
        {
            private readonly Probe _probe;

            public ProbeDescriptor(Probe probe)
            {
                _probe = probe;
            }

            public string Name => "Probe";

            public Type Type => typeof(Probe);

            public bool TryIndex(
                Script script,
                object obj,
                LuaValue index,
                bool isDirectIndexing,
                out LuaValue value
            )
            {
                if (index.Type == DataType.String && index.String == "Invoke")
                {
                    value = LuaValue.NewCallback(script, (context, args) =>
                        _probe.Invoke(context, args.SkipMethodCall())
                    );
                    return true;
                }

                value = LuaValue.Nil;
                return false;
            }

            public bool SetIndex(
                Script script,
                object obj,
                LuaValue index,
                LuaValue value,
                bool isDirectIndexing
            )
            {
                return false;
            }

            public string AsString(object obj)
            {
                return obj?.ToString();
            }

            public bool TryMetaIndex(Script script, object obj, string metaname, out LuaValue value)
            {
                value = LuaValue.Nil;
                return false;
            }

            public bool IsTypeCompatible(Type type, object obj)
            {
                return type != null && type.IsInstanceOfType(obj);
            }
        }

        private sealed class Probe
        {
            public bool? LastIsMethodCall { get; private set; }

            public DataType? LastFirstArgumentType { get; private set; }

            public LuaValue Invoke(ScriptExecutionContext context, CallbackArguments args)
            {
                LastIsMethodCall = args.IsMethodCall;
                LastFirstArgumentType = args.Count > 0 ? args[0].Type : null;
                return LuaValue.NewNumber(args.Count);
            }
        }
    }
}
