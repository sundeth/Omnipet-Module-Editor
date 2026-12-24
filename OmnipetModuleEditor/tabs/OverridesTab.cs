using OmnipetModuleEditor.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;

namespace OmnipetModuleEditor.Tabs
{
    /// <summary>
    /// What a module can replace of the game's own art and music, and what
    /// this module replaces (owner, 2026-11-26). Read-only: the files are the
    /// overrides, so this tab shows the module folder as the game reads it.
    ///
    ///   Basic art     modules/&lt;M&gt;/overrides/&lt;kind&gt;[_d&lt;D&gt;][_dot|_hd]_&lt;n&gt;.png over the
    ///                 game's assets/items/ (Food, Vitamin) or assets/pet/ (poop, marks, grave)
    ///                 &lt;kind&gt;[_dot|_hd]_&lt;n&gt;.png (src/utils/art_overrides.py): each kind its
    ///                 frames (KIND_FRAMES), a missing frame empty; for device D (devices.json's
    ///                 device_version, the device the Digimon hatched on) and format F the first set
    ///                 found wins: kind_dD_f, kind_dD, kind_f, kind, then the game's kind_f and kind.
    ///   Attack        atk/&lt;id&gt;.png and &lt;id&gt;_dot.png over assets/atk/ (BattleEncounter.get_attack_sprite)
    ///   Critical      atk_crit/ over assets/atk_crit/
    ///   Music         music/&lt;name&gt;.ogg|.wav|.mp3 over assets/music/&lt;name&gt; (ui/evolution/audio.song),
    ///                 named by module.json's evolution_music fields, battle.json's music and
    ///                 boss_music, a temporary evolution's music.
    ///
    /// The game is the modules folder's parent (as EvolutionSongs finds its music).
    /// </summary>
    public class OverridesTab : UserControl
    {
        /// <summary>The kinds the game draws through overrides/ and their frames
        /// (art_overrides.KIND_FRAMES).</summary>
        private static readonly (string Kind, string Label, int Frames)[] ArtKinds =
        {
            ("food", "Food", 4),
            ("vitamin", "Vitamin", 4),
            ("poop", "Poop", 2),
            ("jumbo_poop", "Jumbo Poop", 2),
            ("sleep", "Sleep", 2),
            ("mad", "Mad", 2),
            ("cheer", "Cheer", 2),
            ("sick", "Sickness", 2),
            ("injury", "Injury", 2),
            ("dead", "Grave", 1),
            ("hunger", "Hunger Meter", 3),
            ("thirst", "Thirst Meter", 3),
        };
        /// <summary>The kinds that are a meter's pictures (full, half, empty): with no set of
        /// the module's the game draws hearts (art_overrides.METER_KINDS).</summary>
        private static readonly string[] MeterKinds = { "hunger", "thirst" };
        /// <summary>The most frames a kind has (the frame columns).</summary>
        private const int Frames = 4;

        /// <summary>Where the game's own *kind* is: the items' frames or the pet's.</summary>
        private static string DefaultFolder(string kind) =>
            kind == "food" || kind == "vitamin" ? "items" : "pet";
        private static readonly (string Name, string Suffix)[] Formats =
        {
            ("Color", ""), ("Dot", "dot"), ("HD", "hd")
        };
        private static readonly string[] MusicExtensions = { ".ogg", ".wav", ".mp3" };
        private static readonly string[] MusicKeys =
        {
            "evolution_music", "evolution_music_jogress", "evolution_music_item", "music", "boss_music"
        };
        private static readonly Color OverriddenBack = Color.FromArgb(214, 240, 214);
        private static readonly Color ModuleOnlyBack = Color.FromArgb(214, 228, 248);
        private static readonly Color MissingBack = Color.FromArgb(250, 220, 210);
        /// <summary>The picture cells' size.</summary>
        private const int Cell = 48;

        private string modulePath;
        private string gameRoot;
        private readonly List<Image> owned = new List<Image>();
        private readonly Bitmap blank = new Bitmap(1, 1);

        private readonly Label summary = new Label { AutoSize = true, Margin = new Padding(0, 8, 12, 0) };
        private readonly CheckBox chkEveryVersion = new CheckBox { Text = "Show every device", AutoSize = true };
        private readonly CheckBox chkAtkOnly = new CheckBox { Text = "Only the module's sprites", AutoSize = true };
        private readonly CheckBox chkCritOnly = new CheckBox { Text = "Only the module's sprites", AutoSize = true };
        private readonly CheckBox chkMusicOnly = new CheckBox { Text = "Only songs the module has or names", AutoSize = true };
        private DataGridView gridArt, gridAtk, gridCrit, gridMusic;

        public OverridesTab()
        {
            Name = "OverridesTab";
            Dock = DockStyle.Fill;
            BuildLayout();
        }

        /// <summary>Sets the module and reads its folder and the game's.</summary>
        public void SetModule(string modulePath, Module module)
        {
            this.modulePath = modulePath;
            gameRoot = string.IsNullOrEmpty(modulePath) ? null : Directory.GetParent(modulePath)?.Parent?.FullName;
            Reload();
        }

        // ------------------------------------------------------------------ layout
        private void BuildLayout()
        {
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(8, 6, 8, 2) };
            var btnRefresh = new Button { Text = "Refresh", AutoSize = true };
            btnRefresh.Click += (s, e) => Reload();
            var btnOpen = new Button { Text = "Open Module Folder", AutoSize = true };
            btnOpen.Click += (s, e) =>
            {
                if (!string.IsNullOrEmpty(modulePath) && Directory.Exists(modulePath))
                    Process.Start("explorer.exe", "\"" + modulePath + "\"");
            };
            top.Controls.Add(btnRefresh);
            top.Controls.Add(btnOpen);
            top.Controls.Add(summary);

            var tabs = new TabControl { Dock = DockStyle.Fill };
            gridArt = MakeGrid();
            gridAtk = MakeGrid();
            gridCrit = MakeGrid();
            gridMusic = MakeGrid();
            tabs.TabPages.Add(Page("Basic Art", gridArt, chkEveryVersion,
                "The game's basic art as each Digimon shows it: Food, Vitamin, poop, the marks over it and its " +
                "grave, each kind its frames, one file a frame (a missing frame is empty); and the Hunger and Thirst " +
                "meters' pictures (full, half, empty; without them, hearts). The module's " +
                "overrides/<kind>[_d<device>][_dot|_hd]_<n>.png replace the game's assets/items/ and assets/pet/ " +
                "frames; for a device (devices.json's device_version, the one the Digimon hatched on) and a sprite " +
                "format the first set found wins: that device and format, that device, that format, every device, " +
                "then the game's. Green: the module's own. Without \"Show every device\" only the devices with a " +
                "set of their own are listed."));
            tabs.TabPages.Add(Page("Attack Sprites", gridAtk, chkAtkOnly,
                "The module's atk/<id>.png and <id>_dot.png are drawn for its Digimon instead of the game's " +
                "assets/atk/ sprite of the same id (the dot one for Digimon drawn in Dot). Green: replaced by the " +
                "module; blue: only the module has it."));
            tabs.TabPages.Add(Page("Critical Sprites", gridCrit, chkCritOnly,
                "The module's atk_crit/ over the game's assets/atk_crit/, as attack sprites."));
            tabs.TabPages.Add(Page("Music", gridMusic, chkMusicOnly,
                "A song is a name: the module's music/<name>.ogg, .wav or .mp3 is played instead of the game's " +
                "assets/music/ song of the same name. The module names songs for its evolutions (Customization " +
                "tab), its journeys, areas and rounds (Battle tab) and its temporary evolutions. Green: replaced " +
                "by the module; blue: only the module has it; red: named but in neither folder (the game plays " +
                "nothing or the default)."));

            chkEveryVersion.CheckedChanged += (s, e) => FillArt();
            chkAtkOnly.CheckedChanged += (s, e) => FillSprites(gridAtk, "atk", chkAtkOnly.Checked);
            chkCritOnly.CheckedChanged += (s, e) => FillSprites(gridCrit, "atk_crit", chkCritOnly.Checked);
            chkMusicOnly.CheckedChanged += (s, e) => FillMusic();
            foreach (var grid in new[] { gridArt, gridAtk, gridCrit, gridMusic })
                grid.CellDoubleClick += (s, e) => ShowFile(s as DataGridView, e.RowIndex);

            Controls.Add(top);
            Controls.Add(tabs);
            tabs.BringToFront();
        }

        private static TabPage Page(string title, DataGridView grid, CheckBox filter, string note)
        {
            var page = new TabPage(title);
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(4) };
            bar.Controls.Add(filter);
            bar.Controls.Add(new Label
            {
                Text = note + " Double-click a row to show its file.",
                AutoSize = true,
                MaximumSize = new Size(900, 0),
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(12, 3, 0, 0)
            });
            page.Controls.Add(bar);
            page.Controls.Add(grid);
            grid.BringToFront();
            return page;
        }

        private static DataGridView MakeGrid()
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                RowHeadersVisible = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                BackgroundColor = SystemColors.Window,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None
            };
            grid.RowTemplate.Height = Cell + 4;
            // No row chosen: the selection's colour would hide a row's green or blue.
            grid.VisibleChanged += (s, e) => grid.ClearSelection();
            grid.RowsAdded += (s, e) => grid.ClearSelection();
            return grid;
        }

        private DataGridViewImageColumn ImageColumn(string header)
        {
            var col = new DataGridViewImageColumn
            {
                HeaderText = header,
                Width = Cell + 24,
                ImageLayout = DataGridViewImageCellLayout.Normal,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            col.DefaultCellStyle.NullValue = blank;
            col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            col.DefaultCellStyle.BackColor = Color.FromArgb(96, 96, 112);
            return col;
        }

        private static DataGridViewTextBoxColumn TextColumn(string header, int width, bool fill = false)
        {
            var col = new DataGridViewTextBoxColumn
            {
                HeaderText = header,
                Width = width,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };
            col.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            if (fill)
                col.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            return col;
        }

        // ------------------------------------------------------------------ reading
        private void Reload()
        {
            foreach (var grid in new[] { gridArt, gridAtk, gridCrit, gridMusic })
                grid.Rows.Clear();
            foreach (var image in owned)
                image.Dispose();
            owned.Clear();
            if (string.IsNullOrEmpty(modulePath))
            {
                summary.Text = "No module.";
                return;
            }
            FillArt();
            FillSprites(gridAtk, "atk", chkAtkOnly.Checked);
            FillSprites(gridCrit, "atk_crit", chkCritOnly.Checked);
            FillMusic();
            foreach (var grid in new[] { gridArt, gridAtk, gridCrit, gridMusic })
                grid.ClearSelection();
            summary.Text = Summary();
        }

        private string Summary()
        {
            int art = CountSets(), atk = CountFiles("atk"), crit = CountFiles("atk_crit"), music = CountFiles("music");
            string game = gameRoot != null && Directory.Exists(Path.Combine(gameRoot, "assets"))
                ? "" : "  The game's assets folder was not found beside the modules folder: only the module's side is shown.";
            return $"This module overrides: {art} basic art set(s), {atk} attack sprite file(s), " +
                   $"{crit} critical sprite file(s), {music} song(s).{game}";
        }

        private int CountSets()
        {
            string folder = Path.Combine(modulePath, "overrides");
            if (!Directory.Exists(folder))
                return 0;
            var sets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in Directory.GetFiles(folder, "*.png"))
            {
                string stem = Path.GetFileNameWithoutExtension(file);
                int cut = stem.LastIndexOf('_');
                if (cut > 0)
                    sets.Add(stem.Substring(0, cut));
            }
            return sets.Count;
        }

        private int CountFiles(string sub)
        {
            string folder = Path.Combine(modulePath, sub);
            return Directory.Exists(folder) ? Directory.GetFiles(folder).Length : 0;
        }

        private Image Picture(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return null;
            try
            {
                using (var ms = new MemoryStream(File.ReadAllBytes(path)))
                using (var source = Image.FromStream(ms))
                {
                    var shown = Fit(source, Cell);
                    owned.Add(shown);
                    return shown;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>*source* in a *box* square: pixel art enlarged by whole
        /// pixels (nearest neighbour), larger art shrunk to fit.</summary>
        private static Bitmap Fit(Image source, int box)
        {
            int side = Math.Max(1, Math.Max(source.Width, source.Height));
            double factor = side <= box ? Math.Max(1, box / side) : (double)box / side;
            int w = Math.Max(1, (int)(source.Width * factor)), h = Math.Max(1, (int)(source.Height * factor));
            var bmp = new Bitmap(box, box);
            using (var g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = factor >= 1 ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(source, new Rectangle((box - w) / 2, (box - h) / 2, w, h));
            }
            return bmp;
        }

        // ------------------------------------------------------------------ basic art
        /// <summary>The module's devices: device_version -> name (devices.json). The art
        /// is the device's (owner, 2026-11-26): a Digimon takes its device's set.</summary>
        private SortedDictionary<int, string> Devices()
        {
            var names = new SortedDictionary<int, string>();
            try
            {
                string path = Path.Combine(modulePath, "devices.json");
                if (!File.Exists(path))
                    return names;
                using (var doc = JsonDocument.Parse(File.ReadAllText(path)))
                {
                    if (!doc.RootElement.TryGetProperty("devices", out var devices) || devices.ValueKind != JsonValueKind.Array)
                        return names;
                    foreach (var device in devices.EnumerateArray())
                    {
                        if (device.ValueKind != JsonValueKind.Object ||
                            !device.TryGetProperty("device_version", out var dv) ||
                            dv.ValueKind != JsonValueKind.Number || !dv.TryGetInt32(out int n) || names.ContainsKey(n))
                            continue;
                        names[n] = device.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String
                            ? name.GetString() : "Device " + n.ToString(CultureInfo.InvariantCulture);
                    }
                }
            }
            catch (Exception) { }
            return names;
        }

        private static string FramePath(string set, int n) => set + "_" + n.ToString(CultureInfo.InvariantCulture) + ".png";

        private static bool SetExists(string set)
        {
            for (int n = 1; n <= Frames; n++)
                if (File.Exists(FramePath(set, n)))
                    return true;
            return false;
        }

        /// <summary>The set the game draws *kind* from for *device* (null:
        /// every device) in format *suffix*, and whether it is the module's.</summary>
        private (string Set, bool Module) Resolve(string kind, int? device, string suffix)
        {
            var names = new List<string>();
            if (device.HasValue)
            {
                if (suffix.Length > 0)
                    names.Add($"{kind}_d{device}_{suffix}");
                names.Add($"{kind}_d{device}");
            }
            if (suffix.Length > 0)
                names.Add($"{kind}_{suffix}");
            names.Add(kind);
            foreach (var name in names)
            {
                string set = Path.Combine(modulePath, "overrides", name);
                if (SetExists(set))
                    return (set, true);
            }
            if (gameRoot != null)
            {
                string items = Path.Combine(gameRoot, "assets", DefaultFolder(kind));
                if (suffix.Length > 0 && SetExists(Path.Combine(items, $"{kind}_{suffix}")))
                    return (Path.Combine(items, $"{kind}_{suffix}"), false);
                if (SetExists(Path.Combine(items, kind)))
                    return (Path.Combine(items, kind), false);
            }
            return (null, false);
        }

        private bool HasOwnDevice(string kind, int device)
        {
            string folder = Path.Combine(modulePath, "overrides");
            foreach (var (_, suffix) in Formats)
            {
                string name = suffix.Length > 0 ? $"{kind}_d{device}_{suffix}" : $"{kind}_d{device}";
                if (SetExists(Path.Combine(folder, name)))
                    return true;
            }
            return false;
        }

        private void FillArt()
        {
            var grid = gridArt;
            grid.Rows.Clear();
            if (grid.Columns.Count == 0)
            {
                grid.Columns.Add(TextColumn("Kind", 70));
                grid.Columns.Add(TextColumn("Devices", 130));
                grid.Columns.Add(TextColumn("Format", 60));
                for (int n = 1; n <= Frames; n++)
                    grid.Columns.Add(ImageColumn("Frame " + n));
                grid.Columns.Add(TextColumn("Drawn from", 300, fill: true));
            }
            if (string.IsNullOrEmpty(modulePath))
                return;
            var devices = Devices();
            foreach (var (kind, label, frames) in ArtKinds)
            {
                var scopes = new List<int?> { null };
                foreach (int d in devices.Keys)
                    if (chkEveryVersion.Checked || HasOwnDevice(kind, d))
                        scopes.Add(d);
                foreach (var device in scopes)
                {
                    string scope = device.HasValue ? $"{devices[device.Value]} (d{device})" : "Every device";
                    foreach (var (format, suffix) in Formats)
                    {
                        var (set, mine) = Resolve(kind, device, suffix);
                        var cells = new List<object> { label, scope, format };
                        for (int n = 1; n <= Frames; n++)
                            cells.Add(set == null || n > frames ? null : Picture(FramePath(set, n)));
                        cells.Add(set == null
                            ? (MeterKinds.Contains(kind) ? "The game's hearts" : "Nothing: the game's frames were not found")
                            : (mine ? "This module: " : "The game: ") + Relative(set)
                              + (frames == 1 ? "_1.png" : "_1.." + frames.ToString(CultureInfo.InvariantCulture) + ".png"));
                        int index = grid.Rows.Add(cells.ToArray());
                        var row = grid.Rows[index];
                        row.Tag = set == null ? null : FirstFrame(set);
                        if (mine)
                            row.DefaultCellStyle.BackColor = OverriddenBack;
                    }
                }
            }
        }

        private static string FirstFrame(string set)
        {
            for (int n = 1; n <= Frames; n++)
                if (File.Exists(FramePath(set, n)))
                    return FramePath(set, n);
            return null;
        }

        private string Relative(string path)
        {
            foreach (var root in new[] { modulePath, gameRoot })
            {
                if (string.IsNullOrEmpty(root))
                    continue;
                string full = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (path.StartsWith(full, StringComparison.OrdinalIgnoreCase))
                    return path.Substring(full.Length).Replace('\\', '/');
            }
            return path;
        }

        // ------------------------------------------------------------------ attack sprites
        /// <summary>id -> {"": normal file, "dot": dot file} in *folder*.</summary>
        private static SortedDictionary<int, Dictionary<string, string>> SpriteFiles(string folder)
        {
            var found = new SortedDictionary<int, Dictionary<string, string>>();
            if (folder == null || !Directory.Exists(folder))
                return found;
            foreach (var file in Directory.GetFiles(folder, "*.png"))
            {
                string stem = Path.GetFileNameWithoutExtension(file);
                string variant = "";
                if (stem.EndsWith("_dot", StringComparison.OrdinalIgnoreCase))
                {
                    variant = "dot";
                    stem = stem.Substring(0, stem.Length - 4);
                }
                if (!int.TryParse(stem, NumberStyles.None, CultureInfo.InvariantCulture, out int id))
                    continue;
                if (!found.TryGetValue(id, out var entry))
                    found[id] = entry = new Dictionary<string, string>();
                entry[variant] = file;
            }
            return found;
        }

        private void FillSprites(DataGridView grid, string sub, bool onlyModule)
        {
            grid.Rows.Clear();
            if (grid.Columns.Count == 0)
            {
                grid.Columns.Add(TextColumn("Id", 50));
                grid.Columns.Add(ImageColumn("Game"));
                grid.Columns.Add(ImageColumn("Game (dot)"));
                grid.Columns.Add(ImageColumn("Module"));
                grid.Columns.Add(ImageColumn("Module (dot)"));
                grid.Columns.Add(TextColumn("Drawn for this module's Digimon", 300, fill: true));
            }
            if (string.IsNullOrEmpty(modulePath))
                return;
            var game = SpriteFiles(gameRoot == null ? null : Path.Combine(gameRoot, "assets", sub));
            var mine = SpriteFiles(Path.Combine(modulePath, sub));
            foreach (int id in game.Keys.Union(mine.Keys).OrderBy(i => i))
            {
                game.TryGetValue(id, out var g);
                mine.TryGetValue(id, out var m);
                if (onlyModule && m == null)
                    continue;
                string Get(Dictionary<string, string> d, string k) => d != null && d.TryGetValue(k, out string p) ? p : null;
                string status;
                Color? back = null;
                if (m == null)
                    status = "The game's";
                else if (g == null)
                {
                    status = "Only this module's";
                    back = ModuleOnlyBack;
                }
                else
                {
                    var parts = new List<string>();
                    if (Get(m, "") != null) parts.Add(Get(g, "") != null ? "replaced" : "added");
                    if (Get(m, "dot") != null) parts.Add(Get(g, "dot") != null ? "dot replaced" : "dot added");
                    status = "This module's (" + string.Join(", ", parts) + ")";
                    back = OverriddenBack;
                }
                int index = grid.Rows.Add(id.ToString(CultureInfo.InvariantCulture),
                    Picture(Get(g, "")), Picture(Get(g, "dot")), Picture(Get(m, "")), Picture(Get(m, "dot")), status);
                var row = grid.Rows[index];
                row.Tag = Get(m, "") ?? Get(m, "dot") ?? Get(g, "") ?? Get(g, "dot");
                if (back.HasValue)
                    row.DefaultCellStyle.BackColor = back.Value;
            }
        }

        // ------------------------------------------------------------------ music
        private static Dictionary<string, string> MusicFiles(string folder)
        {
            var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (folder == null || !Directory.Exists(folder))
                return files;
            foreach (var file in Directory.GetFiles(folder))
            {
                if (Array.IndexOf(MusicExtensions, Path.GetExtension(file).ToLowerInvariant()) < 0)
                    continue;
                string name = Path.GetFileNameWithoutExtension(file);
                if (!files.ContainsKey(name))
                    files[name] = file;
            }
            return files;
        }

        private Dictionary<string, string> SongTitles()
        {
            var titles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string path = gameRoot == null ? null : Path.Combine(gameRoot, "assets", "music", "songs.json");
                if (path == null || !File.Exists(path))
                    return titles;
                using (var doc = JsonDocument.Parse(File.ReadAllText(path)))
                {
                    if (doc.RootElement.TryGetProperty("songs", out var songs) && songs.ValueKind == JsonValueKind.Object)
                        foreach (var song in songs.EnumerateObject())
                            if (song.Value.ValueKind == JsonValueKind.Object && song.Value.TryGetProperty("title", out var t) &&
                                t.ValueKind == JsonValueKind.String)
                                titles[song.Name] = t.GetString();
                }
            }
            catch (Exception) { }
            return titles;
        }

        /// <summary>Song name -> where the module names it ("module.json:
        /// evolution_music", "battle.json: Area 2 > boss_music"...).</summary>
        private Dictionary<string, List<(string File, string Context, string Key)>> NamedSongs()
        {
            var named = new Dictionary<string, List<(string File, string Context, string Key)>>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in new[] { "module.json", "battle.json", "monster.json" })
            {
                string path = Path.Combine(modulePath, file);
                if (!File.Exists(path))
                    continue;
                try
                {
                    using (var doc = JsonDocument.Parse(File.ReadAllText(path)))
                        Walk(doc.RootElement, file, "", named);
                }
                catch (Exception) { }
            }
            return named;
        }

        private static void Walk(JsonElement element, string file, string context,
                                 Dictionary<string, List<(string File, string Context, string Key)>> named)
        {
            if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in element.EnumerateArray())
                    Walk(item, file, context, named);
                return;
            }
            if (element.ValueKind != JsonValueKind.Object)
                return;
            string here = context;
            foreach (var key in new[] { "name", "id" })
                if (element.TryGetProperty(key, out var label) && label.ValueKind == JsonValueKind.String &&
                    !string.IsNullOrEmpty(label.GetString()))
                {
                    here = string.IsNullOrEmpty(context) ? label.GetString() : context + " > " + label.GetString();
                    break;
                }
            foreach (var prop in element.EnumerateObject())
            {
                if (prop.Value.ValueKind == JsonValueKind.String && Array.IndexOf(MusicKeys, prop.Name) >= 0)
                {
                    string song = prop.Value.GetString();
                    if (string.IsNullOrEmpty(song))
                        continue;
                    if (!named.TryGetValue(song, out var places))
                        named[song] = places = new List<(string File, string Context, string Key)>();
                    places.Add((file, here, prop.Name));
                }
                else
                    Walk(prop.Value, file, here, named);
            }
        }

        private void FillMusic()
        {
            var grid = gridMusic;
            grid.Rows.Clear();
            if (grid.Columns.Count == 0)
            {
                grid.RowTemplate.Height = 24;
                grid.Columns.Add(TextColumn("Song", 160));
                grid.Columns.Add(TextColumn("Title", 200));
                grid.Columns.Add(TextColumn("Played", 210));
                grid.Columns.Add(TextColumn("Named by this module", 300, fill: true));
                grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            }
            if (string.IsNullOrEmpty(modulePath))
                return;
            var game = MusicFiles(gameRoot == null ? null : Path.Combine(gameRoot, "assets", "music"));
            var mine = MusicFiles(Path.Combine(modulePath, "music"));
            var titles = SongTitles();
            var named = NamedSongs();
            var names = new List<string>();
            foreach (var name in mine.Keys.Concat(named.Keys).Concat(titles.Keys).Concat(game.Keys))
                if (!names.Contains(name, StringComparer.OrdinalIgnoreCase))
                    names.Add(name);
            foreach (var name in names)
            {
                bool own = mine.ContainsKey(name), theirs = game.ContainsKey(name), isNamed = named.ContainsKey(name);
                if (chkMusicOnly.Checked && !own && !isNamed)
                    continue;
                if (!own && !theirs && !isNamed)
                    continue;           // songs.json lists it, but no file is there
                string played;
                Color? back = null;
                if (own && theirs)
                {
                    played = "This module's (replaces the game's)";
                    back = OverriddenBack;
                }
                else if (own)
                {
                    played = "This module's";
                    back = ModuleOnlyBack;
                }
                else if (theirs)
                    played = "The game's";
                else
                {
                    played = "Missing: in neither music folder";
                    back = MissingBack;
                }
                titles.TryGetValue(name, out string title);
                int index = grid.Rows.Add(name, title ?? "", played,
                    isNamed ? Places(named[name]) : "");
                var row = grid.Rows[index];
                row.Tag = own ? mine[name] : theirs ? game[name] : null;
                if (back.HasValue)
                    row.DefaultCellStyle.BackColor = back.Value;
            }
        }

        /// <summary>Where a song is named, a line per file and field; more
        /// than three places of one field are counted (DMXW's 32 DigiXroses).</summary>
        private static string Places(List<(string File, string Context, string Key)> places)
        {
            var lines = new List<string>();
            foreach (var group in places.GroupBy(p => (p.File, p.Key)))
            {
                var where = group.Select(p => string.IsNullOrEmpty(p.Context) ? "" : p.Context).ToList();
                if (where.Count <= 3)
                    lines.AddRange(where.Select(w => group.Key.File + ": " + (w.Length > 0 ? w + " > " : "") + group.Key.Key));
                else
                    lines.Add($"{group.Key.File}: {group.Key.Key} in {where.Count} places " +
                              $"({string.Join(", ", where.Where(w => w.Length > 0).Distinct().Take(3))}...)");
            }
            return string.Join(Environment.NewLine, lines);
        }

        // ------------------------------------------------------------------ actions
        private static void ShowFile(DataGridView grid, int rowIndex)
        {
            if (grid == null || rowIndex < 0 || rowIndex >= grid.Rows.Count)
                return;
            if (grid.Rows[rowIndex].Tag is string path && File.Exists(path))
                Process.Start("explorer.exe", "/select,\"" + path + "\"");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (var image in owned)
                    image.Dispose();
                owned.Clear();
                blank.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
