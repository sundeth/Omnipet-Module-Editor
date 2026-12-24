using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Windows.Forms;

namespace OmnipetModuleEditor.Utils
{
    /// <summary>
    /// The songs a module can pick for its evolution cutscenes (Customization
    /// tab) and its temporary evolutions. A song is a name, looked up as the
    /// game looks sprites up: the module's own music/&lt;name&gt;.ogg (or .wav,
    /// .mp3) first, then the game's assets/music/ beside the modules folder,
    /// whose songs.json gives titles and each kind's default. A name neither
    /// has falls back to the default in the game.
    /// </summary>
    public static class EvolutionSongs
    {
        public static readonly string[] Extensions = { ".ogg", ".wav", ".mp3" };

        /// <summary>A song as the drop-downs list it: the name the module
        /// stores, the title shown.</summary>
        public class Choice
        {
            public string Key { get; set; }
            public string Text { get; set; }
            public override string ToString() => Text;
        }

        public class Library
        {
            /// <summary>The module's own songs, then the game's (songs.json's
            /// order, then any other file of assets/music/).</summary>
            public List<Choice> Songs { get; } = new List<Choice>();
            /// <summary>Kind ("evolution", "jogress", "item") -> the song it
            /// plays by default.</summary>
            public Dictionary<string, string> Defaults { get; } =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            /// <summary>The game's music folder; null without a module.</summary>
            public string Path { get; set; }
            /// <summary>Whether the game's music folder was found.</summary>
            public bool Found { get; set; }
            /// <summary>How many of Songs are the module's own.</summary>
            public int ModuleSongs { get; set; }

            public string Title(string key)
            {
                foreach (var song in Songs)
                    if (string.Equals(song.Key, key, StringComparison.OrdinalIgnoreCase))
                        return song.Text;
                return null;
            }
        }

        /// <summary>The music files' names in *folder*, sorted.</summary>
        private static List<string> SongFiles(string folder)
        {
            var names = new List<string>();
            if (!Directory.Exists(folder))
                return names;
            foreach (var file in Directory.GetFiles(folder))
            {
                string name = System.IO.Path.GetFileNameWithoutExtension(file);
                if (Array.IndexOf(Extensions, System.IO.Path.GetExtension(file).ToLowerInvariant()) >= 0 &&
                    !names.Contains(name))
                    names.Add(name);
            }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        /// <summary>The songs the module at *modulePath* can name: its own
        /// music/ and its game's assets/music/ (the modules folder's parent).</summary>
        public static Library Load(string modulePath)
        {
            var library = new Library();
            if (string.IsNullOrEmpty(modulePath))
                return library;
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in SongFiles(System.IO.Path.Combine(modulePath, "music")))
            {
                library.Songs.Add(new Choice { Key = name, Text = name + " (this module)" });
                taken.Add(name);
            }
            library.ModuleSongs = library.Songs.Count;

            var gameRoot = Directory.GetParent(modulePath)?.Parent?.FullName;
            if (gameRoot == null)
                return library;
            library.Path = System.IO.Path.Combine(gameRoot, "assets", "music");
            if (!Directory.Exists(library.Path))
                return library;
            library.Found = true;
            var files = SongFiles(library.Path);
            string listing = System.IO.Path.Combine(library.Path, "songs.json");
            try
            {
                if (File.Exists(listing))
                {
                    using (var doc = JsonDocument.Parse(File.ReadAllText(listing)))
                    {
                        var root = doc.RootElement;
                        if (root.TryGetProperty("songs", out var songs) && songs.ValueKind == JsonValueKind.Object)
                        {
                            foreach (var song in songs.EnumerateObject())
                            {
                                if (taken.Contains(song.Name) || !files.Contains(song.Name))
                                    continue;
                                string title = song.Value.ValueKind == JsonValueKind.Object &&
                                               song.Value.TryGetProperty("title", out var t) &&
                                               t.ValueKind == JsonValueKind.String
                                    ? t.GetString() : song.Name;
                                library.Songs.Add(new Choice { Key = song.Name, Text = title });
                                taken.Add(song.Name);
                            }
                        }
                        if (root.TryGetProperty("defaults", out var defaults) && defaults.ValueKind == JsonValueKind.Object)
                        {
                            foreach (var kind in defaults.EnumerateObject())
                                if (kind.Value.ValueKind == JsonValueKind.String)
                                    library.Defaults[kind.Name] = kind.Value.GetString();
                        }
                    }
                }
            }
            catch (Exception)
            {
                library.Defaults.Clear();
            }
            foreach (var name in files)
            {
                if (taken.Add(name))
                    library.Songs.Add(new Choice { Key = name, Text = name });
            }
            return library;
        }

        /// <summary>A drop-down of the library's songs, first *noneText* (the
        /// key "", which leaves the field out).</summary>
        public static ComboBox MakeCombo(Library library, string noneText, int width = 280)
        {
            var cmb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = width };
            cmb.Items.Add(new Choice { Key = "", Text = noneText });
            foreach (var song in library.Songs)
                cmb.Items.Add(song);
            cmb.SelectedIndex = 0;
            return cmb;
        }

        /// <summary>Selects *key*. A key the library lacks is kept as its own
        /// item, so saving does not drop it (the game ignores it until the
        /// library has the song).</summary>
        public static void Select(ComboBox cmb, string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                cmb.SelectedIndex = cmb.Items.Count > 0 ? 0 : -1;
                return;
            }
            foreach (var item in cmb.Items)
            {
                if (item is Choice choice && string.Equals(choice.Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    cmb.SelectedItem = item;
                    return;
                }
            }
            var unknown = new Choice { Key = key, Text = key + " (not in the game's song library)" };
            cmb.Items.Add(unknown);
            cmb.SelectedItem = unknown;
        }

        /// <summary>The selected song's key, or null for none.</summary>
        public static string SelectedKey(ComboBox cmb)
        {
            string key = (cmb.SelectedItem as Choice)?.Key;
            return string.IsNullOrEmpty(key) ? null : key;
        }
    }
}
