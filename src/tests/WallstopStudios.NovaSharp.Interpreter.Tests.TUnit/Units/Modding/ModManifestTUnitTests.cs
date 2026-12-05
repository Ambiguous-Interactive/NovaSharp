namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Modding
{
    using System;
    using System.Globalization;
    using System.IO;
    using System.Text;
    using System.Threading.Tasks;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.Modding;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.Scopes;

    [ScriptGlobalOptionsIsolation]
    internal sealed class ModManifestTUnitTests
    {
        [global::TUnit.Core.Test]
        public async Task ParseAcceptsNumericCompatibilityTokens()
        {
            ModManifest manifest = ModManifest.Parse("{ \"luaCompatibility\": \"5.4\" }");

            await Assert
                .That(manifest.LuaCompatibility)
                .IsEqualTo(LuaCompatibilityVersion.Lua54)
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task TryParseReturnsFalseForInvalidCompatibility()
        {
            bool parsed = ModManifest.TryParse(
                "{ \"luaCompatibility\": \"boom\" }",
                out ModManifest manifest,
                out string error
            );

            await Assert.That(parsed).IsFalse().ConfigureAwait(false);
            await Assert.That(manifest).IsNull().ConfigureAwait(false);
            await Assert.That(error).Contains("Unable to parse").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task TryParseReturnsTrueForValidManifest()
        {
            bool parsed = ModManifest.TryParse(
                "{ \"name\": \"sample\", \"luaCompatibility\": \"Lua54\" }",
                out ModManifest manifest,
                out string error
            );

            await Assert.That(parsed).IsTrue().ConfigureAwait(false);
            await Assert.That(manifest.Name).IsEqualTo("sample").ConfigureAwait(false);
            await Assert.That(error).IsNull().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public void ParseThrowsWhenJsonEmpty()
        {
            Assert.Throws<ArgumentException>(() => ModManifest.Parse(" "));
        }

        [global::TUnit.Core.Test]
        public void LoadThrowsWhenStreamNull()
        {
            Assert.Throws<ArgumentNullException>(() => ModManifest.Load(null));
        }

        [global::TUnit.Core.Test]
        public async Task ApplyCompatibilityDoesNothingWhenManifestHasNoVersion()
        {
            ModManifest manifest = new(null, null, null);
            ScriptOptions options = new(Script.DefaultOptions);

            manifest.ApplyCompatibility(options, LuaCompatibilityVersion.Lua54, warningSink: null);

            await Assert
                .That(options.CompatibilityVersion)
                .IsEqualTo(Script.DefaultOptions.CompatibilityVersion)
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ApplyCompatibilityWarnsWhenRequestedVersionNewerThanHost()
        {
            ModManifest manifest = new("Example", "1.0", LuaCompatibilityVersion.Latest);
            ScriptOptions options = new(Script.DefaultOptions);
            string warning = null;

            manifest.ApplyCompatibility(
                options,
                hostCompatibility: LuaCompatibilityVersion.Lua53,
                warningSink: message => warning = message
            );

            await Assert
                .That(options.CompatibilityVersion)
                .IsEqualTo(LuaCompatibilityVersion.Latest)
                .ConfigureAwait(false);
            await Assert.That(warning).Contains("Example").ConfigureAwait(false);
            await Assert.That(warning).Contains("Lua 5.5").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ApplyCompatibilityDoesNotWarnWhenHostSupportsRequestedVersion()
        {
            ModManifest manifest = new("Example", "1.0", LuaCompatibilityVersion.Lua53);
            ScriptOptions options = new(Script.DefaultOptions);
            bool warned = false;

            manifest.ApplyCompatibility(
                options,
                hostCompatibility: LuaCompatibilityVersion.Lua55,
                warningSink: _ => warned = true
            );

            await Assert
                .That(options.CompatibilityVersion)
                .IsEqualTo(LuaCompatibilityVersion.Lua53)
                .ConfigureAwait(false);
            await Assert.That(warned).IsFalse().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public void ApplyCompatibilityThrowsWhenOptionsNull()
        {
            ModManifest manifest = new("Example", "1.0", LuaCompatibilityVersion.Lua53);

            Assert.Throws<ArgumentNullException>(() => manifest.ApplyCompatibility(null));
        }

        [global::TUnit.Core.Test]
        public void ParseThrowsWhenCompatibilityDigitsMissing()
        {
            Assert.Throws<InvalidDataException>(() =>
                ModManifest.Parse("{ \"luaCompatibility\": \"???\" }")
            );
        }

        [global::TUnit.Core.Test]
        public async Task LoadParsesManifestFromStream()
        {
            using MemoryStream stream = new MemoryStream(
                Encoding.UTF8.GetBytes(
                    "{ \"name\": \"streamed\", \"version\": \"2.0\", \"luaCompatibility\": \"Lua52\" }"
                )
            );

            ModManifest manifest = ModManifest.Load(stream);

            await Assert.That(manifest.Name).IsEqualTo("streamed").ConfigureAwait(false);
            await Assert.That(manifest.Version).IsEqualTo("2.0").ConfigureAwait(false);
            await Assert
                .That(manifest.LuaCompatibility)
                .IsEqualTo(LuaCompatibilityVersion.Lua52)
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task TryParseReturnsFalseWhenJsonWhitespace()
        {
            bool parsed = ModManifest.TryParse("  ", out ModManifest manifest, out string error);

            await Assert.That(parsed).IsFalse().ConfigureAwait(false);
            await Assert.That(manifest).IsNull().ConfigureAwait(false);
            await Assert.That(error).Contains("cannot be empty").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task TryParseReturnsFalseWhenJsonMalformed()
        {
            bool parsed = ModManifest.TryParse(
                "{ invalid",
                out ModManifest manifest,
                out string error
            );

            await Assert.That(parsed).IsFalse().ConfigureAwait(false);
            await Assert.That(manifest).IsNull().ConfigureAwait(false);
            await Assert.That(error).IsNotNull().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public void ParseThrowsWhenJsonResolvesToNullDocument()
        {
            Assert.Throws<InvalidDataException>(() => ModManifest.Parse("null"));
        }

        [global::TUnit.Core.Test]
        public async Task TryParseReturnsFalseWhenJsonResolvesToNullDocument()
        {
            bool parsed = ModManifest.TryParse("null", out ModManifest manifest, out string error);

            await Assert.That(parsed).IsFalse().ConfigureAwait(false);
            await Assert.That(manifest).IsNull().ConfigureAwait(false);
            await Assert
                .That(error)
                .IsEqualTo("Manifest JSON resolved to an empty document.")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ApplyCompatibilityUsesGenericLabelWhenNameMissing()
        {
            ModManifest manifest = new(null, "1.0", LuaCompatibilityVersion.Latest);
            ScriptOptions options = new(Script.DefaultOptions);
            string warning = null;

            manifest.ApplyCompatibility(
                options,
                hostCompatibility: LuaCompatibilityVersion.Lua54,
                warningSink: message => warning = message
            );

            await Assert
                .That(options.CompatibilityVersion)
                .IsEqualTo(LuaCompatibilityVersion.Latest)
                .ConfigureAwait(false);
            await Assert
                .That(warning.StartsWith("mod targets", StringComparison.OrdinalIgnoreCase))
                .IsTrue()
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ApplyCompatibilityFallsBackToGlobalOptionsWhenHostOmitted()
        {
            ModManifest manifest = new("Compat", "1.0", LuaCompatibilityVersion.Lua54);
            ScriptOptions options = new(Script.DefaultOptions);
            using ScriptGlobalOptionsScope globalScope = ScriptGlobalOptionsScope.Override(opts =>
                opts.CompatibilityVersion = LuaCompatibilityVersion.Lua53
            );

            string warning = null;
            manifest.ApplyCompatibility(options, hostCompatibility: null, warningSink: message =>
                warning = message
            );

            await Assert
                .That(options.CompatibilityVersion)
                .IsEqualTo(LuaCompatibilityVersion.Lua54)
                .ConfigureAwait(false);
            await Assert.That(warning).Contains("Lua 5.3").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ParseAcceptsCommentsAndCaseInsensitiveKeys()
        {
            ModManifest manifest = ModManifest.Parse(
                @"{
                    // line comment
                    ""NAME"": ""sample"",
                    /* block
                       comment */
                    ""LuaCompatibility"": ""Lua53""
                }"
            );

            await Assert.That(manifest.Name).IsEqualTo("sample").ConfigureAwait(false);
            await Assert
                .That(manifest.LuaCompatibility)
                .IsEqualTo(LuaCompatibilityVersion.Lua53)
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ParseSkipsUnknownPropertiesOfEveryJsonType()
        {
            ModManifest manifest = ModManifest.Parse(
                @"{
                    ""name"": ""sample"",
                    ""enabled"": true,
                    ""count"": -12.5e3,
                    ""ratio"": 0,
                    ""tags"": [""a"", 1, false, null, { ""nested"": [1, 2] }],
                    ""meta"": { ""deep"": { ""deeper"": ""value"" }, ""empty"": {} },
                    ""version"": ""2.0""
                }"
            );

            await Assert.That(manifest.Name).IsEqualTo("sample").ConfigureAwait(false);
            await Assert.That(manifest.Version).IsEqualTo("2.0").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ParseDecodesEscapesAndUnicode()
        {
            ModManifest manifest = ModManifest.Parse(
                @"{ ""name"": ""tab\tquote\""slash\\solidus\/\u0041\u00e9"", ""version"": null }"
            );

            await Assert
                .That(manifest.Name)
                .IsEqualTo("tab\tquote\"slash\\solidus/A\u00e9")
                .ConfigureAwait(false);
            await Assert.That(manifest.Version).IsNull().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ParseKeepsLastDuplicateKey()
        {
            ModManifest manifest = ModManifest.Parse(
                @"{ ""name"": ""first"", ""NAME"": ""second"", ""version"": ""1"" }"
            );

            await Assert.That(manifest.Name).IsEqualTo("second").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task LoadSkipsUtf8ByteOrderMark()
        {
            byte[] body = Encoding.UTF8.GetBytes(@"{ ""name"": ""bom"" }");
            byte[] payload = new byte[body.Length + 3];
            payload[0] = 0xEF;
            payload[1] = 0xBB;
            payload[2] = 0xBF;
            Array.Copy(body, 0, payload, 3, body.Length);
            using MemoryStream stream = new(payload);

            ModManifest manifest = ModManifest.Load(stream);

            await Assert.That(manifest.Name).IsEqualTo("bom").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ParseRejectsMalformedDocuments()
        {
            string[] invalid =
            {
                "{ \"name\": \"unterminated }",
                "{ \"name\": \"a\", }",
                "{ \"name\": 5 }",
                "[1, 2, 3]",
                "{ /* unterminated",
                "{ \"name\": \"bad\\qescape\" }",
                "{ \"name\": \"a\" } trailing",
            };

            foreach (string json in invalid)
            {
                bool parsed = ModManifest.TryParse(
                    json,
                    out ModManifest manifest,
                    out string error
                );
                await Assert.That(parsed).IsFalse().ConfigureAwait(false);
                await Assert.That(manifest).IsNull().ConfigureAwait(false);
                await Assert.That(error).IsNotNull().ConfigureAwait(false);
            }
        }

        [global::TUnit.Core.Test]
        public async Task ParseRejectsDeeplyNestedDocuments()
        {
            StringBuilder builder = new("{ \"name\": \"deep\", \"meta\": ");
            for (int depth = 0; depth < 100; depth++)
            {
                builder.Append('[');
            }

            for (int depth = 0; depth < 100; depth++)
            {
                builder.Append(']');
            }

            builder.Append(" }");

            bool parsed = ModManifest.TryParse(
                builder.ToString(),
                out ModManifest manifest,
                out string error
            );

            await Assert.That(parsed).IsFalse().ConfigureAwait(false);
            await Assert.That(manifest).IsNull().ConfigureAwait(false);
            await Assert.That(error).Contains("nesting depth").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ParseRejectsCommentsBetweenNameAndColon()
        {
            bool parsed = ModManifest.TryParse(
                "{ \"name\" /* note */ : \"mod\" }",
                out ModManifest manifest,
                out string error
            );

            await Assert.That(parsed).IsFalse().ConfigureAwait(false);
            await Assert.That(manifest).IsNull().ConfigureAwait(false);
            await Assert.That(error).IsNotNull().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ParseEndsLineCommentsAtCarriageReturn()
        {
            ModManifest manifest = ModManifest.Parse("// leading note\r{ \"name\": \"mod\" }");

            await Assert.That(manifest.Name).IsEqualTo("mod").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ParseRejectsUnicodeLineSeparatorsInLineComments()
        {
            string[] invalid =
            {
                "// note\u2028{ \"name\": \"mod\" }",
                "// note\u2029{ \"name\": \"mod\" }",
            };

            foreach (string json in invalid)
            {
                bool parsed = ModManifest.TryParse(
                    json,
                    out ModManifest manifest,
                    out string error
                );
                await Assert.That(parsed).IsFalse().ConfigureAwait(false);
                await Assert.That(manifest).IsNull().ConfigureAwait(false);
                await Assert.That(error).Contains("separator").ConfigureAwait(false);
            }
        }

        [global::TUnit.Core.Test]
        public async Task ParseAcceptsUnicodeSeparatorsInBlockComments()
        {
            string[] valid =
            {
                "/* note\u2028 */ { \"name\": \"mod\" }",
                "/* note\u2029 */ { \"name\": \"mod\" }",
            };

            foreach (string json in valid)
            {
                ModManifest manifest = ModManifest.Parse(json);
                await Assert.That(manifest.Name).IsEqualTo("mod").ConfigureAwait(false);
            }
        }

        [global::TUnit.Core.Test]
        public async Task ParseRejectsRawUnpairedSurrogates()
        {
            string[] invalid =
            {
                "{ \"name\": \"" + '\uD800' + "\" }",
                "{ \"name\": \"" + '\uDC00' + "\" }",
                "{ \"name\": \"" + '\uD800' + "x\" }",
            };

            foreach (string json in invalid)
            {
                bool parsed = ModManifest.TryParse(
                    json,
                    out ModManifest manifest,
                    out string error
                );
                await Assert.That(parsed).IsFalse().ConfigureAwait(false);
                await Assert.That(manifest).IsNull().ConfigureAwait(false);
                await Assert.That(error).Contains("surrogate").ConfigureAwait(false);
                await Assert.That(error).Contains("character 11").ConfigureAwait(false);
            }
        }

        [global::TUnit.Core.Test]
        public async Task ParseAcceptsRawSurrogatePairs()
        {
            ModManifest manifest = ModManifest.Parse(
                "{ \"name\": \"" + char.ConvertFromUtf32(0x1F600) + "\" }"
            );

            await Assert.That(manifest.Name).IsEqualTo("\U0001F600").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ParseRejectsUnpairedSurrogateEscapes()
        {
            string[] invalid =
            {
                "{ \"name\": \"\\uD800\" }",
                "{ \"name\": \"\\uDC00\" }",
                "{ \"name\": \"\\uD800x\" }",
                "{ \"name\": \"\\uD800\\u0041\" }",
            };

            foreach (string json in invalid)
            {
                bool parsed = ModManifest.TryParse(
                    json,
                    out ModManifest manifest,
                    out string error
                );
                await Assert.That(parsed).IsFalse().ConfigureAwait(false);
                await Assert.That(manifest).IsNull().ConfigureAwait(false);
                await Assert.That(error).Contains("surrogate").ConfigureAwait(false);
            }
        }

        [global::TUnit.Core.Test]
        public async Task ParseAcceptsPairedSurrogateEscapes()
        {
            ModManifest manifest = ModManifest.Parse("{ \"name\": \"\\uD83D\\uDE00\" }");

            await Assert.That(manifest.Name).IsEqualTo("\U0001F600").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ParseDistinguishesBareNullFromNullWithTrailingContent()
        {
            bool bareParsed = ModManifest.TryParse("null", out _, out string bareError);
            await Assert.That(bareParsed).IsFalse().ConfigureAwait(false);
            await Assert
                .That(bareError)
                .IsEqualTo("Manifest JSON resolved to an empty document.")
                .ConfigureAwait(false);

            bool trailingParsed = ModManifest.TryParse("null {}", out _, out string trailingError);
            await Assert.That(trailingParsed).IsFalse().ConfigureAwait(false);
            await Assert.That(trailingError).Contains("trailing").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ParseCountsTheRootObjectTowardTheDepthLimit()
        {
            string atLimit =
                "{ \"name\": \"d\", \"meta\": " + new string('[', 63) + new string(']', 63) + " }";
            string overLimit =
                "{ \"name\": \"d\", \"meta\": " + new string('[', 64) + new string(']', 64) + " }";

            await Assert
                .That(ModManifest.TryParse(atLimit, out ModManifest manifest, out _))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(manifest.Name).IsEqualTo("d").ConfigureAwait(false);

            await Assert
                .That(ModManifest.TryParse(overLimit, out ModManifest rejected, out string error))
                .IsFalse()
                .ConfigureAwait(false);
            await Assert.That(rejected).IsNull().ConfigureAwait(false);
            await Assert.That(error).Contains("nesting depth").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task LoadRejectsUtf16ByteOrderMarks()
        {
            byte[] preamble = Encoding.Unicode.GetPreamble();
            byte[] body = Encoding.Unicode.GetBytes("{ \"name\": \"utf16\" }");
            byte[] payload = new byte[preamble.Length + body.Length];
            Array.Copy(preamble, 0, payload, 0, preamble.Length);
            Array.Copy(body, 0, payload, preamble.Length, body.Length);
            using MemoryStream stream = new(payload);

            Assert.Throws<InvalidDataException>(() => ModManifest.Load(stream));
            await Task.CompletedTask.ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task LoadRejectsInvalidUtf8()
        {
            byte[] prefix = Encoding.UTF8.GetBytes("{ \"name\": \"");
            byte[] suffix = Encoding.UTF8.GetBytes("\" }");
            byte[] payload = new byte[prefix.Length + 1 + suffix.Length];
            Array.Copy(prefix, 0, payload, 0, prefix.Length);
            payload[prefix.Length] = 0xFF;
            Array.Copy(suffix, 0, payload, prefix.Length + 1, suffix.Length);
            using MemoryStream stream = new(payload);

            InvalidDataException error = Assert.Throws<InvalidDataException>(() =>
                ModManifest.Load(stream)
            );
            await Assert.That(error.Message).Contains("character 11").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ParseAcceptsUnpairedSurrogateEscapesInSkippedValues()
        {
            ModManifest manifest = ModManifest.Parse(
                "{ \"name\": \"mod\", \"extra\": \"\\uD800\" }"
            );
            ModManifest nested = ModManifest.Parse(
                "{ \"name\": \"mod\", \"extra\": { \"deep\": \"\\uDC00\" }, \"list\": [ \"\\uD800\" ] }"
            );

            await Assert.That(manifest.Name).IsEqualTo("mod").ConfigureAwait(false);
            await Assert.That(nested.Name).IsEqualTo("mod").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task LoadAcceptsManifestsLargerThanOneMebibyte()
        {
            string metadata = new string('x', (1024 * 1024) + 64);
            string json = "{ \"name\": \"large\", \"meta\": \"" + metadata + "\" }";
            using MemoryStream stream = new(Encoding.UTF8.GetBytes(json));

            ModManifest manifest = ModManifest.Load(stream);

            await Assert.That(manifest.Name).IsEqualTo("large").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task LoadSkipsLargeLeadingWhitespace()
        {
            string json = new string(' ', 2 * 1024 * 1024) + "{ \"name\": \"spaced\" }";
            using MemoryStream stream = new(Encoding.UTF8.GetBytes(json));

            ModManifest manifest = ModManifest.Load(stream);

            await Assert.That(manifest.Name).IsEqualTo("spaced").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task LoadReportsPositionsRelativeToTheOriginalStream()
        {
            string trimmed = "{ \"name\": 5 }";
            bool parsed = ModManifest.TryParse(trimmed, out _, out string relativeError);
            await Assert.That(parsed).IsFalse().ConfigureAwait(false);

            const string marker = "character ";
            int start = relativeError.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
            int end = relativeError.IndexOf(':', start);
            int relativePosition = int.Parse(
                relativeError.AsSpan(start, end - start),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture
            );

            using MemoryStream stream = new(Encoding.UTF8.GetBytes("   " + trimmed));
            InvalidDataException error = Assert.Throws<InvalidDataException>(() =>
                ModManifest.Load(stream)
            );

            await Assert
                .That(error.Message)
                .Contains(
                    "character "
                        + (relativePosition + 3).ToString(CultureInfo.InvariantCulture)
                        + ":"
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task LoadCountsBomAndWhitespaceInReportedPosition()
        {
            string trimmed = "{ \"name\": 5 }";
            bool parsed = ModManifest.TryParse(trimmed, out _, out string relativeError);
            await Assert.That(parsed).IsFalse().ConfigureAwait(false);

            const string marker = "character ";
            int start = relativeError.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
            int end = relativeError.IndexOf(':', start);
            int relativePosition = int.Parse(
                relativeError.AsSpan(start, end - start),
                NumberStyles.Integer,
                CultureInfo.InvariantCulture
            );

            byte[] preamble = Encoding.UTF8.GetPreamble();
            byte[] body = Encoding.UTF8.GetBytes(trimmed);
            byte[] payload = new byte[preamble.Length + body.Length];
            Array.Copy(preamble, payload, preamble.Length);
            Array.Copy(body, 0, payload, preamble.Length, body.Length);
            using MemoryStream stream = new(payload);

            InvalidDataException error = Assert.Throws<InvalidDataException>(() =>
                ModManifest.Load(stream)
            );

            await Assert
                .That(error.Message)
                .Contains(
                    "character "
                        + (relativePosition + 1).ToString(CultureInfo.InvariantCulture)
                        + ":"
                )
                .ConfigureAwait(false);
        }
    }
}
