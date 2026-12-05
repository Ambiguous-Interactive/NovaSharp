namespace WallstopStudios.NovaSharp.Interpreter.Modding
{
    using System;
    using System.IO;
    using Cysharp.Text;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;

    /// <summary>
    /// Represents the metadata stored in a NovaSharp mod manifest (JSON).
    /// </summary>
    internal sealed class ModManifest
    {
        public ModManifest(string name, string version, LuaCompatibilityVersion? luaCompatibility)
        {
            Name = name;
            Version = version;
            LuaCompatibility = luaCompatibility;
        }

        /// <summary>
        /// Gets the declared mod name (may be null/empty if not provided by the manifest).
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Gets the declared mod version (may be null/empty if not provided by the manifest).
        /// </summary>
        public string Version { get; }

        /// <summary>
        /// Gets the requested Lua compatibility version declared in the manifest, if any.
        /// </summary>
        public LuaCompatibilityVersion? LuaCompatibility { get; }

        /// <summary>
        /// Parses a manifest from a JSON string.
        /// </summary>
        public static ModManifest Parse(string json)
        {
            return ModManifestJson.Parse(json);
        }

        /// <summary>
        /// Parses a manifest from a stream containing UTF-8 JSON.
        /// </summary>
        public static ModManifest Load(Stream stream)
        {
            return ModManifestJson.Load(stream);
        }

        /// <summary>
        /// Attempts to parse a manifest from a JSON string, returning false when parsing fails.
        /// </summary>
        public static bool TryParse(string json, out ModManifest manifest, out string error)
        {
            try
            {
                manifest = Parse(json);
                error = null;
                return true;
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is ArgumentException)
            {
                manifest = null;
                error = ex.Message;
                return false;
            }
        }

        /// <summary>
        /// Applies the manifest's requested Lua compatibility version to the provided <see cref="ScriptOptions"/>.
        /// When the manifest targets a newer version than the host supports, the optional warning sink is notified.
        /// </summary>
        /// <param name="options">The script options the manifest should configure.</param>
        /// <param name="hostCompatibility">
        /// The maximum Lua version supported by the host. Defaults to <see cref="Script.GlobalOptions"/> when omitted.
        /// </param>
        /// <param name="warningSink">
        /// An optional callback that receives a warning message when the requested compatibility version
        /// is newer than the host supports.
        /// </param>
        public void ApplyCompatibility(
            ScriptOptions options,
            LuaCompatibilityVersion? hostCompatibility = null,
            Action<string> warningSink = null
        )
        {
            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            if (!LuaCompatibility.HasValue)
            {
                return;
            }

            LuaCompatibilityVersion requested = Normalize(LuaCompatibility.Value);
            options.CompatibilityVersion = LuaCompatibility.Value;

            LuaCompatibilityVersion effectiveHost = Normalize(
                hostCompatibility ?? Script.GlobalOptions.CompatibilityVersion
            );

            if (IsNewerThan(requested, effectiveHost))
            {
                warningSink?.Invoke(
                    BuildCompatibilityWarning(
                        requested,
                        effectiveHost,
                        string.IsNullOrWhiteSpace(Name)
                            ? "mod"
                            : ZString.Concat("mod \"", Name, "\"")
                    )
                );
            }
        }

        private static LuaCompatibilityVersion Normalize(LuaCompatibilityVersion version)
        {
            // Use ResolveForHighest for forward-compatibility checks in manifests
            return LuaVersionDefaults.ResolveForHighest(version);
        }

        private static bool IsNewerThan(
            LuaCompatibilityVersion requested,
            LuaCompatibilityVersion host
        )
        {
            return (int)requested > (int)host;
        }

        private static string BuildCompatibilityWarning(
            LuaCompatibilityVersion requested,
            LuaCompatibilityVersion host,
            string manifestLabel
        )
        {
            string requestedDisplay = LuaCompatibilityProfile.ForVersion(requested).DisplayName;
            string hostDisplay = LuaCompatibilityProfile.ForVersion(host).DisplayName;

            using Utf16ValueStringBuilder sb = ZString.CreateStringBuilder();
            sb.Append(manifestLabel);
            sb.Append(" targets ");
            sb.Append(requestedDisplay);
            sb.Append(", but the host default is ");
            sb.Append(hostDisplay);
            sb.Append('.');
            return sb.ToString();
        }
    }
}
