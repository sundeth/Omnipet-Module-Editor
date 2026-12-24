using OmnipetModuleEditor.Models;
using OmnipetModuleEditor.Utils;
using System.Drawing;
using System.Windows.Forms;

namespace OmnipetModuleEditor.Tabs
{
    /// <summary>
    /// How the module's evolutions sound: the song the evolution cutscene
    /// plays for its evolutions, jogresses and item evolutions (module.json
    /// "evolution_music", "evolution_music_jogress", "evolution_music_item"):
    /// one of the module's own music/ files or one of the game's
    /// (assets/music/). (Default) keeps Digimon World's. The fields are set
    /// on the shared Module as they change; the Module tab writes them with
    /// module.json.
    /// </summary>
    public class CustomizationTab : UserControl
    {
        private static readonly (string Kind, string Label, string Tip)[] Kinds =
        {
            ("evolution", "Evolutions:",
             "The song of an evolution, every stage."),
            ("jogress", "Jogress Evolutions:",
             "The song of a jogress: two Digimon becoming one."),
            ("item", "Item Evolutions:",
             "The song of an evolution caused by an item, an armor evolution with a DigiMental too."),
        };

        private readonly ToolTip toolTip = new ToolTip
        {
            AutoPopDelay = 20000,
            InitialDelay = 300,
            ReshowDelay = 200,
            ShowAlways = true
        };
        private Module module;

        public CustomizationTab()
        {
            this.Name = "CustomizationTab";
            this.Dock = DockStyle.Fill;
        }

        /// <summary>
        /// Sets the module context for this tab and reads the game's song library.
        /// </summary>
        public void SetModule(string modulePath, Module module)
        {
            this.module = module;
            var library = EvolutionSongs.Load(modulePath);

            Controls.Clear();
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                ColumnCount = 2,
                AutoSize = true,
                Padding = new Padding(12)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            int row = 0;
            layout.Controls.Add(new Label
            {
                Text = "Evolution music",
                AutoSize = true,
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                Margin = new Padding(0, 0, 0, 6)
            }, 0, row);
            layout.SetColumnSpan(layout.GetControlFromPosition(0, row), 2);
            row++;

            foreach (var (kind, label, tip) in Kinds)
            {
                library.Defaults.TryGetValue(kind, out string defaultKey);
                string defaultTitle = library.Title(defaultKey) ?? defaultKey;
                string noneText = string.IsNullOrEmpty(defaultTitle) ? "(Default)" : $"(Default: {defaultTitle})";

                var lbl = new Label
                {
                    Text = label,
                    Anchor = AnchorStyles.Left,
                    AutoSize = true,
                    Margin = new Padding(0, 7, 0, 0)
                };
                var cmb = EvolutionSongs.MakeCombo(library, noneText, 320);
                cmb.Margin = new Padding(0, 4, 0, 0);
                EvolutionSongs.Select(cmb, GetSong(kind));
                cmb.SelectedIndexChanged += (s, e) => SetSong(kind, EvolutionSongs.SelectedKey(cmb));
                string fullTip = tip + " (Default) leaves the field out and plays the game's own song for it.";
                toolTip.SetToolTip(lbl, fullTip);
                toolTip.SetToolTip(cmb, fullTip);
                layout.Controls.Add(lbl, 0, row);
                layout.Controls.Add(cmb, 1, row);
                row++;
            }

            string note = (library.Found
                    ? "Songs: the module's own music/ folder (.ogg, .wav or .mp3; listed first, and used over " +
                      "a game song of the same name), then the game's, " + library.Path + "."
                    : "The game's music folder was not found" +
                      (library.Path != null ? " at " + library.Path : "") +
                      ": only the module's own music/ songs and its current choices can be picked.") +
                " A temporary evolution (Mode Change, DigiXros, Burst) picks its own song in its criteria.";
            var noteLabel = new Label
            {
                Text = note,
                AutoSize = true,
                MaximumSize = new Size(560, 0),
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(0, 12, 0, 0)
            };
            layout.Controls.Add(noteLabel, 0, row);
            layout.SetColumnSpan(noteLabel, 2);

            Controls.Add(layout);
        }

        private string GetSong(string kind)
        {
            if (module == null) return null;
            switch (kind)
            {
                case "jogress": return module.EvolutionMusicJogress;
                case "item": return module.EvolutionMusicItem;
                default: return module.EvolutionMusic;
            }
        }

        private void SetSong(string kind, string key)
        {
            if (module == null) return;
            switch (kind)
            {
                case "jogress": module.EvolutionMusicJogress = key; break;
                case "item": module.EvolutionMusicItem = key; break;
                default: module.EvolutionMusic = key; break;
            }
        }
    }
}
