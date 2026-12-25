using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace OmnipetModuleEditor.Utils
{
    /// <summary>
    /// The lowest Omnipet game a module runs on: module.json's
    /// "min_game_version" (from 1.1; Omnipet's
    /// utilities/claude/docs/plan-module-min-version.md). The game's
    /// src/utils/game_version.py is the authority: this mirrors its parse,
    /// compare and floor rules. Keep the two in step, as KunFormat.cs follows
    /// kun_format.py.
    ///
    /// A version is one to three dot-separated whole numbers, missing parts 0
    /// ("1.1" is 1.1.0); anything after the first space is ignored ("1.1.0
    /// Beta 1" is 1.1.0); anything else cannot be read. A missing, null or
    /// empty minimum is no minimum: every 1.0 module.
    /// </summary>
    public static class GameVersion
    {
        /// <summary>The newest game this editor writes for. It is sent to
        /// Omninet as X-Omnipet-Version, so listings and downloads give it
        /// module versions it can read.</summary>
        public const string EditorGameVersion = "1.1.0";

        /// <summary>What Omninet counts a client that sends no version as
        /// (LEGACY_CLIENT_VERSION): every 1.0 game, 1.0.0 and 1.0.1 alike.</summary>
        public const string LegacyClientVersion = "1.0.1";

        /// <summary>module.json's name_format when it has none: the Digimon
        /// frames, which every game reads.</summary>
        public const string DefaultNameFormat = "$_dmc";

        /// <summary>The version in <paramref name="text"/> as major.minor.patch,
        /// or null when it is empty or cannot be read (tell the two apart
        /// with <see cref="IsBlank"/>).</summary>
        public static Version Parse(string text)
        {
            if (text == null) return null;
            string s = text.Trim();
            for (int i = 0; i < s.Length; i++)
            {
                if (char.IsWhiteSpace(s[i]))
                {
                    s = s.Substring(0, i);
                    break;
                }
            }
            if (s.Length == 0) return null;
            string[] parts = s.Split('.');
            if (parts.Length > 3) return null;
            var numbers = new int[3];
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                if (part.Length == 0 || part.Any(c => c < '0' || c > '9')) return null;
                if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i])) return null;
            }
            return new Version(numbers[0], numbers[1], numbers[2]);
        }

        /// <summary>No minimum: null, empty or only spaces.</summary>
        public static bool IsBlank(string text) => string.IsNullOrWhiteSpace(text);

        /// <summary>A version written in full: "1.1.0".</summary>
        public static string Format(Version version) =>
            version == null ? "" : version.Major + "." + version.Minor + "." + version.Build;

        /// <summary>Below 0 when <paramref name="a"/> is the older game, 0 when
        /// they are the same, null when either cannot be read.</summary>
        public static int? Compare(string a, string b)
        {
            var va = Parse(a);
            var vb = Parse(b);
            if (va == null || vb == null) return null;
            return va.CompareTo(vb);
        }

        /// <summary>The game <paramref name="gameVersion"/> runs a module that
        /// asks for <paramref name="minimum"/>: no minimum always runs, one
        /// that cannot be read never does.</summary>
        public static bool Satisfies(string gameVersion, string minimum)
        {
            if (IsBlank(minimum)) return true;
            int? order = Compare(gameVersion, minimum);
            return order.HasValue && order.Value >= 0;
        }

        // ------------------------------------------------------- the floor

        /// <summary>What the floor rules read from a module.</summary>
        public sealed class Content
        {
            /// <summary>battle.json's format: 1 for a 1.0 file or none.</summary>
            public int BattleFormat { get; set; } = 1;
            /// <summary>module.json's name_format (null or empty: $_dmc).</summary>
            public string NameFormat { get; set; }
            /// <summary>The module's HD folder holds a `_vb` or `_vbegg` set (VbFormat).</summary>
            public bool CardSets { get; set; }
            /// <summary>module.json's non_combat.</summary>
            public bool NonCombat { get; set; }
            /// <summary>An item in item.json is permanent.</summary>
            public bool PermanentItems { get; set; }
            /// <summary>module.json's min_game_version as written ("" for none).</summary>
            public string DeclaredMinimum { get; set; } = "";

            /// <summary>Reads module.json, battle.json and item.json from the
            /// module folder (a file that is missing or cannot be read adds
            /// nothing). With <paramref name="asEditorSaves"/>, a 1.0
            /// battle.json ({"enemies": [...]}) counts as format 2: the Battle
            /// tab converts it and saves it so.</summary>
            public static Content Read(string modulePath, bool asEditorSaves = false)
            {
                var content = new Content();
                if (string.IsNullOrEmpty(modulePath)) return content;

                string hd = Path.Combine(modulePath, "monsters_hidef");
                content.CardSets = Directory.Exists(hd)
                    && Directory.EnumerateFileSystemEntries(hd).Any(entry => VbFormat.Of(entry) != null);

                WithRoot(Path.Combine(modulePath, "module.json"), root =>
                {
                    if (root.TryGetProperty("name_format", out var nameFormat) && nameFormat.ValueKind == JsonValueKind.String)
                        content.NameFormat = nameFormat.GetString();
                    if (root.TryGetProperty("non_combat", out var nonCombat))
                        content.NonCombat = Truthy(nonCombat);
                    if (root.TryGetProperty("min_game_version", out var minimum))
                        content.DeclaredMinimum = minimum.ValueKind == JsonValueKind.String ? minimum.GetString() ?? ""
                            : minimum.ValueKind == JsonValueKind.Number ? minimum.GetRawText() : "";
                });

                WithRoot(Path.Combine(modulePath, "battle.json"), root =>
                {
                    int format = 1;
                    if (root.TryGetProperty("format", out var value))
                    {
                        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out double number))
                            format = (int)Math.Floor(number);
                        else if (value.ValueKind == JsonValueKind.String
                                 && int.TryParse(value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                            format = parsed;
                    }
                    if (asEditorSaves && format < 2 && root.TryGetProperty("enemies", out var enemies)
                        && enemies.ValueKind == JsonValueKind.Array)
                        format = 2;
                    content.BattleFormat = format;
                });

                WithRoot(Path.Combine(modulePath, "item.json"), root =>
                {
                    if (root.TryGetProperty("item", out var items) && items.ValueKind == JsonValueKind.Array)
                        content.PermanentItems = items.EnumerateArray().Any(item =>
                            item.ValueKind == JsonValueKind.Object
                            && item.TryGetProperty("permanent", out var permanent) && Truthy(permanent));
                });

                return content;
            }

            private static void WithRoot(string path, Action<JsonElement> read)
            {
                if (!File.Exists(path)) return;
                try
                {
                    using (var doc = JsonDocument.Parse(File.ReadAllText(path)))
                    {
                        if (doc.RootElement.ValueKind == JsonValueKind.Object)
                            read(doc.RootElement);
                    }
                }
                catch { }
            }

            /// <summary>A JSON value as Python's bool() reads it.</summary>
            private static bool Truthy(JsonElement value)
            {
                switch (value.ValueKind)
                {
                    case JsonValueKind.True: return true;
                    case JsonValueKind.Number: return value.TryGetDouble(out double number) && number != 0;
                    case JsonValueKind.String: return (value.GetString() ?? "").Length > 0;
                    case JsonValueKind.Array: return value.GetArrayLength() > 0;
                    case JsonValueKind.Object: return value.EnumerateObject().Any();
                    default: return false;
                }
            }
        }

        /// <summary>The lowest game a module's content needs, and why.</summary>
        public sealed class Floor
        {
            /// <summary>"1.1.0"; null when no rule applies (no minimum).</summary>
            public string Version { get; set; }
            /// <summary>The rules that set it: "battle.json format 2 (journeys)" ...</summary>
            public List<string> Reasons { get; set; } = new List<string>();
            public bool Any => Version != null;
        }

        /// <summary>The floor rules (game_version's table), oldest game
        /// first: the game each needs and the reason it gives, or null where
        /// it does not apply. Each release adds its own rows.</summary>
        private static readonly (string Version, Func<Content, string> Reason)[] Rules =
        {
            ("1.1.0", c => c.BattleFormat >= 2 ? "battle.json format " + c.BattleFormat + " (journeys)" : null),
            ("1.1.0", c => !string.IsNullOrEmpty(c.NameFormat) && c.NameFormat != DefaultNameFormat ? "sprite format " + c.NameFormat : null),
            ("1.1.0", c => c.CardSets ? "Vital Bracelet sprite sets (_vb)" : null),
            ("1.1.0", c => c.NonCombat ? "non_combat" : null),
            ("1.1.0", c => c.PermanentItems ? "permanent items" : null),
        };

        /// <summary>The floor of <paramref name="content"/>: the highest game
        /// a rule that applies needs, with those rules' reasons; no rule, no
        /// minimum.</summary>
        public static Floor FloorOf(Content content)
        {
            var floor = new Floor();
            if (content == null) return floor;
            Version highest = null;
            var applying = new List<(Version Version, string Reason)>();
            foreach (var rule in Rules)
            {
                string reason = rule.Reason(content);
                if (reason == null) continue;
                var version = Parse(rule.Version);
                applying.Add((version, reason));
                if (highest == null || version.CompareTo(highest) > 0)
                    highest = version;
            }
            if (highest == null) return floor;
            floor.Version = Format(highest);
            floor.Reasons = applying.Where(a => a.Version.CompareTo(highest) == 0).Select(a => a.Reason).ToList();
            return floor;
        }

        /// <summary>The floor of the module folder as it is on disk
        /// (game_version.module_floor).</summary>
        public static Floor ModuleFloor(string modulePath) => FloorOf(Content.Read(modulePath));

        /// <summary>"Content needs 1.1.0: battle.json format 2 (journeys)", or
        /// that it needs no minimum.</summary>
        public static string Describe(Floor floor) =>
            floor == null || !floor.Any
                ? "Content needs no minimum: it runs on Omnipet 1.0 too"
                : "Content needs " + floor.Version + ": " + string.Join(", ", floor.Reasons);

        // ------------------------------------------- a declared minimum

        public enum Standing
        {
            /// <summary>Readable, and at or above the floor.</summary>
            Fine,
            /// <summary>Not empty and not a version.</summary>
            Unreadable,
            /// <summary>No minimum, or one below what the content needs.</summary>
            BelowFloor,
            /// <summary>Above the newest game this editor knows.</summary>
            AboveEditor
        }

        /// <summary>How a declared minimum stands against the content's floor
        /// and this editor.</summary>
        public static Standing Judge(string declared, Floor floor)
        {
            var version = Parse(declared);
            if (!IsBlank(declared) && version == null) return Standing.Unreadable;
            if (floor != null && floor.Any && (version == null || version.CompareTo(Parse(floor.Version)) < 0))
                return Standing.BelowFloor;
            if (version != null && version.CompareTo(Parse(EditorGameVersion)) > 0)
                return Standing.AboveEditor;
            return Standing.Fine;
        }
    }
}
