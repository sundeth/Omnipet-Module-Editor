using OmnipetModuleEditor.Models;
using OmnipetModuleEditor.Utils;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;

namespace OmnipetModuleEditor.Tabs
{
    /// <summary>
    /// The module's journeys (battle.json format 2): every enemy encounter
    /// is a journey of areas, rounds and pets. The list on the left, the
    /// selected journey's settings on the right; Edit Journey opens its
    /// areas, rounds and pets. A 1.0 battle.json ({"enemies": [...]}) is
    /// converted when the module is opened (an adventure and a special
    /// journey, as the game converts it) and saved as format 2. An unedited
    /// format-2 file is left as it is on disk.
    /// </summary>
    public partial class BattleTab : UserControl, IListClipboardTarget
    {
        private string modulePath;
        private Module module;
        private JourneyLoad loaded = new JourneyLoad();
        private List<Journey> journeys = new List<Journey>();
        /// <summary>Journeys added since the last save: only their id can
        /// change (events, items, cards, codes, unlocks and saved progress
        /// point at an id).</summary>
        private readonly HashSet<Journey> newJourneys = new HashSet<Journey>();
        private Journey selected;
        private Journey copied;
        private bool filling;

        private Dictionary<string, Image> iconThumbs = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        private Image battleIcon;
        private EvolutionSongs.Library songs = new EvolutionSongs.Library();

        private ListView lstJourneys;
        private ImageList journeyImages;
        private Button btnAdd, btnRemove, btnUp, btnDown, btnEdit;
        private TableLayoutPanel fields;
        private TextBox txtId, txtName;
        private ComboBox cmbType, cmbIcon, cmbUnlock, cmbMusic, cmbBossMusic, cmbBackground, cmbBossBackground, cmbStyle, cmbMinigame;
        private CheckBox chkSequential;
        private Label lblIdNote, lblSummary, lblLoadNote;
        private Panel iconHost, musicHost, bossMusicHost, backgroundHost, bossBackgroundHost;
        private List<string> backgrounds = new List<string>();

        private readonly ToolTip tips = new ToolTip
        {
            AutoPopDelay = 20000,
            InitialDelay = 300,
            ReshowDelay = 200,
            ShowAlways = true
        };

        public BattleTab()
        {
            InitializeComponent();
            // Unlocks may have been added on the Module tab since.
            VisibleChanged += (s, e) =>
            {
                if (Visible && !string.IsNullOrEmpty(modulePath))
                    FillUnlockCombo();
            };
        }

        #region Providers

        /// <summary>The Shop/Currencies tab's currency names, saved or not.
        /// Falls back to shop.json on disk.</summary>
        public Func<IEnumerable<string>> CurrencyNamesProvider { get; set; }

        /// <summary>The Module tab's unlock names, saved or not.</summary>
        public Func<IEnumerable<string>> UnlockNamesProvider { get; set; }

        /// <summary>The Items tab's item names, saved or not.</summary>
        public Func<IEnumerable<string>> ItemNamesProvider { get; set; }

        /// <summary>The Pet tab's pets, saved or not.</summary>
        public Func<List<Pet>> PetsProvider { get; set; }

        private IEnumerable<string> CurrencyNames()
        {
            if (CurrencyNamesProvider != null)
                return CurrencyNamesProvider();
            string path = Path.Combine(modulePath ?? "", "shop.json");
            if (!File.Exists(path))
                return Enumerable.Empty<string>();
            try
            {
                using (var doc = JsonDocument.Parse(File.ReadAllText(path)))
                {
                    if (!doc.RootElement.TryGetProperty("currency", out var list))
                        return Enumerable.Empty<string>();
                    return list.EnumerateArray()
                        .Select(c => c.TryGetProperty("name", out var n) ? n.GetString() : null)
                        .ToList();
                }
            }
            catch
            {
                return Enumerable.Empty<string>();
            }
        }

        private IEnumerable<string> UnlockNames()
        {
            if (UnlockNamesProvider != null)
                return UnlockNamesProvider();
            return (module?.Unlocks ?? new List<Unlock>()).Select(u => u.Name);
        }

        private IEnumerable<string> ItemNames()
        {
            if (ItemNamesProvider != null)
                return ItemNamesProvider();
            string path = Path.Combine(modulePath ?? "", "item.json");
            if (!File.Exists(path))
                return Enumerable.Empty<string>();
            try
            {
                using (var doc = JsonDocument.Parse(File.ReadAllText(path)))
                {
                    if (!doc.RootElement.TryGetProperty("item", out var list))
                        return Enumerable.Empty<string>();
                    return list.EnumerateArray()
                        .Select(c => c.TryGetProperty("name", out var n) ? n.GetString() : null)
                        .ToList();
                }
            }
            catch
            {
                return Enumerable.Empty<string>();
            }
        }

        private List<Pet> Pets() => PetsProvider?.Invoke() ?? PetUtils.LoadPetsFromJson(modulePath);

        #endregion

        #region Layout

        private void InitializeComponent()
        {
            SuspendLayout();
            Name = "BattleTab";
            Size = new Size(800, 560);

            var mainLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(8),
                BackColor = SystemColors.Control
            };
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 430));
            mainLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            // Left: the journeys and their buttons.
            var left = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = SystemColors.ControlLight
            };
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 26F));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.Controls.Add(new Label
            {
                Text = "Journeys",
                Dock = DockStyle.Fill,
                Font = new Font(Font, FontStyle.Bold),
                Padding = new Padding(6, 5, 0, 0)
            }, 0, 0);

            journeyImages = new ImageList { ImageSize = new Size(32, 32), ColorDepth = ColorDepth.Depth32Bit };
            lstJourneys = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                HideSelection = false,
                MultiSelect = false,
                SmallImageList = journeyImages,
                HeaderStyle = ColumnHeaderStyle.Nonclickable
            };
            lstJourneys.Columns.Add("Name", 150);
            lstJourneys.Columns.Add("Id", 90);
            lstJourneys.Columns.Add("Type", 70);
            lstJourneys.Columns.Add("Areas", 46, HorizontalAlignment.Right);
            lstJourneys.Columns.Add("Rounds", 52, HorizontalAlignment.Right);
            lstJourneys.SelectedIndexChanged += (s, e) =>
            {
                if (lstJourneys.SelectedItems.Count > 0)
                    SelectJourney(lstJourneys.SelectedItems[0].Tag as Journey);
            };
            lstJourneys.DoubleClick += (s, e) => OpenJourneyEditor();
            left.Controls.Add(lstJourneys, 0, 1);

            btnAdd = new Button { Text = "Add" };
            btnRemove = new Button { Text = "Remove" };
            btnUp = new Button { Text = "Move Up" };
            btnDown = new Button { Text = "Move Down" };
            btnEdit = new Button { Text = "Edit Journey", Font = new Font(Font, FontStyle.Bold) };
            btnAdd.Click += (s, e) => AddJourney();
            btnRemove.Click += (s, e) => RemoveJourney();
            btnUp.Click += (s, e) => MoveJourney(-1);
            btnDown.Click += (s, e) => MoveJourney(1);
            btnEdit.Click += (s, e) => OpenJourneyEditor();
            left.Controls.Add(LayoutStandards.ListButtonRow(lstJourneys, btnAdd, btnRemove, btnUp, btnDown, btnEdit), 0, 2);
            mainLayout.Controls.Add(left, 0, 0);

            // Right: the selected journey's settings.
            var rightScroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            fields = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 2,
                Padding = new Padding(12, 8, 8, 8)
            };
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130F));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

            txtId = new TextBox { Width = 200 };
            txtName = new TextBox { Width = 320 };
            cmbType = new ComboBox { Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbType.Items.AddRange(Journey.Types);
            iconHost = new Panel { Width = 330, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            cmbUnlock = new ComboBox { Width = 320, DropDownStyle = ComboBoxStyle.DropDownList };
            musicHost = new Panel { Width = 330, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            bossMusicHost = new Panel { Width = 330, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            backgroundHost = new Panel { Width = 330, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            bossBackgroundHost = new Panel { Width = 330, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            cmbStyle = new ComboBox { Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbStyle.Items.AddRange(Journey.Styles);
            cmbMinigame = new ComboBox { Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
            chkSequential = new CheckBox { AutoSize = true, Text = "The rounds of an area are fought in a row" };
            lblIdNote = new Label { AutoSize = true, ForeColor = SystemColors.GrayText, MaximumSize = new Size(420, 0) };

            int row = 0;
            void AddRow(string label, Control control, string tip)
            {
                var lbl = new Label
                {
                    Text = label,
                    AutoSize = true,
                    Anchor = AnchorStyles.Left,
                    Margin = new Padding(0, 7, 4, 0)
                };
                control.Margin = new Padding(0, 4, 0, 0);
                fields.Controls.Add(lbl, 0, row);
                fields.Controls.Add(control, 1, row);
                row++;
                if (!string.IsNullOrEmpty(tip))
                {
                    tips.SetToolTip(lbl, tip);
                    tips.SetToolTip(control, tip);
                }
            }

            AddRow("Id:", txtId,
                "The journey's stable id: lower case, digits and _ (adventure, xa_xb, special). Events, items, cards, codes, unlocks, devices and saved progress point at it, so it can be set only while the journey is new (until the module is saved). Never reuse or rename an id.");
            fields.Controls.Add(lblIdNote, 1, row++);
            AddRow("Name:", txtName, "Shown in the game's menu.");
            AddRow("Type:", cmbType,
                "adventure: listed in Battle > Adventure for any pet (in Progress Mode, once the module is owned); a module with an adventure journey has an adventure.  event: fought only when the module's events start it (events.json journey); several rounds allowed.  special: started by events, items, cards and codes; one round per area; a win sets the pet's special encounter flag.  Event and special journeys need a party pet of the module that can battle.");
            AddRow("Icon:", iconHost,
                "A PNG of the module's icons folder: the journey's button in the menu. Empty: the module's BattleIcon.png.");
            AddRow("Unlock:", cmbUnlock,
                "A module unlock (Module tab > Unlocks) the player must hold to see the journey. Empty: always shown.");
            AddRow("Music:", musicHost,
                "The song of its battles: the module's music folder first, then the game's assets/music. A round's own song plays over it. Empty: no music.");
            AddRow("Boss Music:", bossMusicHost,
                "The song of its boss rounds. Empty: the journey's music.");
            AddRow("Background:", backgroundHost,
                "The background of its battles: a picture of the module's backgrounds folder (bg_<name>.png, or its _day, _dusk and _night pictures); it need not be one the player can pick. An area's and a round's own are shown over it. Empty: the player's own background.");
            AddRow("Boss Background:", bossBackgroundHost,
                "The background of its boss rounds, over an area's. Empty: the area's, then the journey's.");
            AddRow("Style:", cmbStyle,
                "How the menu reaches its areas (adventure journeys). Area Selection: any area won so far. Next and Reset: only the next one, and a loss starts again (DM20, DMOG). Random: a random area.");
            AddRow("Minigame:", cmbMinigame,
                "The battle minigame of its battles. (module default): the Module tab's Battle Minigame, which training uses too.");
            AddRow("Sequential Rounds:", chkSequential,
                "The rounds of an area are fought in a row and the menu lists areas only; off, each round is picked in the menu.");

            lblSummary = new Label { AutoSize = true, MaximumSize = new Size(480, 0), Margin = new Padding(0, 12, 0, 0) };
            fields.Controls.Add(lblSummary, 1, row++);
            lblLoadNote = new Label { AutoSize = true, MaximumSize = new Size(480, 0), ForeColor = Color.DarkGoldenrod, Margin = new Padding(0, 8, 0, 0) };
            fields.Controls.Add(lblLoadNote, 1, row++);

            txtId.Leave += (s, e) => CommitId();
            txtId.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { CommitId(); e.SuppressKeyPress = true; } };
            txtName.TextChanged += (s, e) =>
            {
                if (filling || selected == null) return;
                selected.Name = txtName.Text;
                RefreshItem(selected);
            };
            cmbType.SelectedIndexChanged += (s, e) =>
            {
                if (filling || selected == null) return;
                selected.Type = cmbType.SelectedItem as string ?? Journey.Adventure;
                cmbStyle.Enabled = selected.Type == Journey.Adventure;
                RefreshItem(selected);
                UpdateSummary();
            };
            cmbUnlock.SelectedIndexChanged += (s, e) =>
            {
                if (!filling && selected != null) selected.Unlock = cmbUnlock.SelectedItem as string ?? "";
            };
            cmbStyle.SelectedIndexChanged += (s, e) =>
            {
                if (!filling && selected != null) selected.Style = cmbStyle.SelectedItem as string ?? Journey.DefaultStyle;
            };
            cmbMinigame.SelectedIndexChanged += (s, e) =>
            {
                if (!filling && selected != null) selected.Minigame = JourneyData.SelectedKey(cmbMinigame);
            };
            chkSequential.CheckedChanged += (s, e) =>
            {
                if (!filling && selected != null) selected.SequentialRounds = chkSequential.Checked;
            };

            rightScroll.Controls.Add(fields);
            mainLayout.Controls.Add(rightScroll, 1, 0);
            Controls.Add(mainLayout);
            ResumeLayout(false);
        }

        /// <summary>The icon and song drop-downs depend on the module's files,
        /// so they are made when a module is set.</summary>
        private void BuildModuleCombos()
        {
            foreach (var host in new[] { iconHost, musicHost, bossMusicHost, backgroundHost, bossBackgroundHost })
            {
                foreach (Control c in host.Controls) c.Dispose();
                host.Controls.Clear();
            }
            cmbIcon = JourneyData.MakeIconCombo(iconThumbs, "(BattleIcon.png)", 320);
            cmbIcon.SelectedIndexChanged += (s, e) =>
            {
                if (filling || selected == null) return;
                selected.Icon = cmbIcon.SelectedItem as string ?? "";
                RefreshItem(selected);
            };
            iconHost.Controls.Add(cmbIcon);
            cmbMusic = EvolutionSongs.MakeCombo(songs, "(none)", 320);
            cmbMusic.SelectedIndexChanged += (s, e) =>
            {
                if (!filling && selected != null) selected.Music = EvolutionSongs.SelectedKey(cmbMusic) ?? "";
            };
            musicHost.Controls.Add(cmbMusic);
            cmbBossMusic = EvolutionSongs.MakeCombo(songs, "(none: the journey's music)", 320);
            cmbBossMusic.SelectedIndexChanged += (s, e) =>
            {
                if (!filling && selected != null) selected.BossMusic = EvolutionSongs.SelectedKey(cmbBossMusic) ?? "";
            };
            bossMusicHost.Controls.Add(cmbBossMusic);
            cmbBackground = JourneyData.MakeBackgroundCombo(backgrounds, "(none: the player's own)", 320);
            cmbBackground.SelectedIndexChanged += (s, e) =>
            {
                if (!filling && selected != null) selected.Background = JourneyData.SelectedKey(cmbBackground);
            };
            backgroundHost.Controls.Add(cmbBackground);
            cmbBossBackground = JourneyData.MakeBackgroundCombo(backgrounds, "(none: the area's, the journey's)", 320);
            cmbBossBackground.SelectedIndexChanged += (s, e) =>
            {
                if (!filling && selected != null) selected.BossBackground = JourneyData.SelectedKey(cmbBossBackground);
            };
            bossBackgroundHost.Controls.Add(cmbBossBackground);
            foreach (var c in new Control[] { cmbIcon, cmbMusic, cmbBossMusic, cmbBackground, cmbBossBackground })
                tips.SetToolTip(c, tips.GetToolTip(c.Parent));

            cmbMinigame.Items.Clear();
            string moduleGame = string.IsNullOrEmpty(module?.BattleMinigame) ? "None" : module.BattleMinigame;
            cmbMinigame.Items.Add(new JourneyData.Choice { Key = "", Text = "(module default: " + moduleGame + ")" });
            foreach (var game in ModuleTab.BattleMinigames)
                cmbMinigame.Items.Add(new JourneyData.Choice { Key = game, Text = game });
        }

        #endregion

        #region Public API

        /// <summary>Sets the module and reads its battle.json (converting a
        /// 1.0 one).</summary>
        public void SetModule(string modulePath, Module module)
        {
            this.modulePath = modulePath;
            this.module = module;
            foreach (var img in iconThumbs.Values) img?.Dispose();
            iconThumbs = JourneyData.LoadIconThumbs(modulePath);
            battleIcon?.Dispose();
            battleIcon = JourneyData.MakeThumb(Path.Combine(modulePath ?? "", "BattleIcon.png"), 32);
            songs = EvolutionSongs.Load(modulePath);
            backgrounds = JourneyData.LoadBackgroundNames(modulePath);
            BuildModuleCombos();

            loaded = JourneyData.Load(modulePath, module, PetUtils.LoadPetsFromJson(modulePath));
            journeys = loaded.File.Journeys;
            newJourneys.Clear();
            selected = null;
            FillUnlockCombo();
            PopulateList();
            if (journeys.Count > 0)
                SelectJourney(journeys[0]);
            else
                SelectJourney(null);
            UpdateLoadNote();
        }

        /// <summary>Updates the module the sprites are drawn with.</summary>
        public void RefreshSpriteFormat(Module updatedModule)
        {
            module = updatedModule;
        }

        /// <summary>The pets the 1.0 conversion added when the module was
        /// opened (enemies monster.json lacked, now Unobtainable): the Pet
        /// tab takes them.</summary>
        public List<Pet> ConvertedPets => loaded.AddedPets;

        /// <summary>The journeys as they stand, saved or not: devices, events,
        /// items, cards, codes and unlocks point at them.</summary>
        public List<JourneyRef> JourneyRefs() => JourneyData.Refs(journeys);

        /// <summary>Writes battle.json in format 2. An unedited format-2 file
        /// is not rewritten, and a module without one gets none until it has
        /// a journey.</summary>
        public void Save()
        {
            if (string.IsNullOrEmpty(modulePath))
                return;
            CommitId();
            loaded.File.Journeys = journeys;
            string json = JourneyData.Serialize(loaded.File);
            if (!loaded.Converted && json == loaded.LoadedJson)
                return;
            if (!loaded.Exists && journeys.Count == 0)
                return;
            try
            {
                File.WriteAllText(Path.Combine(modulePath, "battle.json"), json);
                loaded.LoadedJson = json;
                loaded.Converted = false;
                loaded.Exists = true;
                loaded.Error = null;
                newJourneys.Clear();
                if (selected != null)
                    SelectJourney(selected);
                UpdateLoadNote();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    string.Format(Properties.Resources.BattleTab_ErrorSaving ?? "Error saving battle.json: {0}", ex.Message),
                    Properties.Resources.Error ?? "Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        /// <summary>Edit menu, the Edit Journey button and a double click:
        /// the selected journey's areas, rounds and pets.</summary>
        public void OpenJourneyEditor()
        {
            if (selected == null)
            {
                if (journeys.Count == 0) return;
                SelectJourney(journeys[0]);
            }
            var context = MakeEditContext();
            using (var form = new EditJourneyForm(selected, context))
            {
                if (form.ShowDialog(this) != DialogResult.OK)
                    return;
                // The form edits a copy; the journey takes its areas.
                selected.Areas = form.Journey.Areas;
            }
            RefreshItem(selected);
            UpdateSummary();
        }

        internal JourneyEditContext MakeEditContext()
        {
            return new JourneyEditContext
            {
                ModulePath = modulePath,
                Module = module,
                Pets = Pets() ?? new List<Pet>(),
                Devices = JourneyData.LoadDevices(modulePath),
                Currencies = CurrencyNames().Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList(),
                Unlocks = UnlockNames().Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList(),
                Items = ItemNames().Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList(),
                CardPacks = CollectionFile.Load(modulePath).Packs
                    .Where(p => !string.IsNullOrWhiteSpace(p.Id)).Select(p => p.Id).Distinct().ToList(),
                Songs = songs,
                Backgrounds = backgrounds,
                IconThumbs = iconThumbs
            };
        }

        /// <summary>Ctrl+C: copy the selected journey.</summary>
        public void CopySelection()
        {
            if (selected != null)
                copied = selected.Clone();
        }

        /// <summary>Ctrl+V: a new journey like the copied one, with its own id.</summary>
        public void PasteClipboard()
        {
            if (copied == null) return;
            var journey = copied.Clone();
            journey.Id = UniqueId(journey.Id + "_copy");
            journey.Name = journey.Name + " (copy)";
            journeys.Add(journey);
            newJourneys.Add(journey);
            PopulateList();
            SelectJourney(journey);
        }

        #endregion

        #region List

        private void PopulateList()
        {
            lstJourneys.BeginUpdate();
            lstJourneys.Items.Clear();
            journeyImages.Images.Clear();
            if (battleIcon != null)
                journeyImages.Images.Add("battleicon", battleIcon);
            foreach (var kv in iconThumbs)
                if (kv.Value != null)
                    journeyImages.Images.Add("icon:" + kv.Key, kv.Value);
            foreach (var journey in journeys)
                lstJourneys.Items.Add(MakeItem(journey));
            lstJourneys.EndUpdate();
        }

        private ListViewItem MakeItem(Journey journey)
        {
            var item = new ListViewItem(new[] { "", "", "", "", "" }) { Tag = journey };
            FillItem(item, journey);
            return item;
        }

        private void FillItem(ListViewItem item, Journey journey)
        {
            item.SubItems[0].Text = string.IsNullOrEmpty(journey.Name) ? "(unnamed)" : journey.Name;
            item.SubItems[1].Text = journey.Id;
            item.SubItems[2].Text = journey.Type;
            item.SubItems[3].Text = journey.Areas.Count.ToString();
            item.SubItems[4].Text = journey.RoundCount.ToString();
            item.ImageKey = !string.IsNullOrEmpty(journey.Icon) && iconThumbs.ContainsKey(journey.Icon)
                ? "icon:" + journey.Icon : "battleicon";
        }

        private void RefreshItem(Journey journey)
        {
            foreach (ListViewItem item in lstJourneys.Items)
                if (ReferenceEquals(item.Tag, journey))
                    FillItem(item, journey);
        }

        private void SelectJourney(Journey journey)
        {
            if (!ReferenceEquals(journey, selected))
                CommitId();
            selected = journey;
            foreach (ListViewItem item in lstJourneys.Items)
            {
                bool match = ReferenceEquals(item.Tag, journey);
                if (item.Selected != match) item.Selected = match;
                if (match) item.EnsureVisible();
            }

            filling = true;
            bool has = journey != null;
            foreach (Control c in new Control[] { txtId, txtName, cmbType, cmbIcon, cmbUnlock, cmbMusic, cmbBossMusic, cmbBackground, cmbBossBackground, cmbStyle, cmbMinigame, chkSequential, btnRemove, btnUp, btnDown, btnEdit })
                if (c != null) c.Enabled = has;
            if (has)
            {
                txtId.Text = journey.Id;
                txtId.ReadOnly = !newJourneys.Contains(journey);
                txtId.BackColor = txtId.ReadOnly ? SystemColors.Control : SystemColors.Window;
                lblIdNote.Text = txtId.ReadOnly
                    ? "Saved journeys keep their id: other files point at it."
                    : "New journey: its id can change until the module is saved.";
                lblIdNote.ForeColor = SystemColors.GrayText;
                txtName.Text = journey.Name;
                JourneyData.SelectText(cmbType, journey.Type);
                JourneyData.SelectText(cmbIcon, journey.Icon);
                FillUnlockCombo();
                EvolutionSongs.Select(cmbMusic, journey.Music);
                EvolutionSongs.Select(cmbBossMusic, journey.BossMusic);
                JourneyData.SelectBackground(cmbBackground, journey.Background);
                JourneyData.SelectBackground(cmbBossBackground, journey.BossBackground);
                JourneyData.SelectText(cmbStyle, journey.Style);
                cmbStyle.Enabled = journey.Type == Journey.Adventure;
                JourneyData.SelectKey(cmbMinigame, journey.Minigame, key => key + " (unknown minigame)");
                chkSequential.Checked = journey.SequentialRounds;
            }
            else
            {
                txtId.Text = "";
                txtName.Text = "";
                lblIdNote.Text = journeys.Count == 0 ? "No journeys yet: Add creates one." : "";
            }
            filling = false;
            UpdateSummary();
        }

        private void FillUnlockCombo()
        {
            bool wasFilling = filling;
            filling = true;
            string current = selected?.Unlock ?? "";
            cmbUnlock.Items.Clear();
            cmbUnlock.Items.Add("");
            foreach (var name in UnlockNames().Where(n => !string.IsNullOrEmpty(n)).Distinct())
                cmbUnlock.Items.Add(name);
            JourneyData.SelectText(cmbUnlock, current);
            filling = wasFilling;
        }

        private void UpdateSummary()
        {
            if (selected == null)
            {
                lblSummary.Text = "";
                return;
            }
            var rounds = selected.Areas.SelectMany(a => a.Rounds).ToList();
            int pets = rounds.Sum(r => r.Pets.Count);
            var pairs = new List<string>
            {
                selected.Areas.Count + " area(s)",
                rounds.Count + " round(s)",
                pets + " pet(s)",
                rounds.Count(r => r.Boss) + " boss round(s)"
            };
            int feeding = rounds.Count(r => r.Feeding);
            if (feeding > 0) pairs.Add(feeding + " feeding stop(s)");
            int prizes = rounds.Sum(r => r.Prizes.Count);
            if (prizes > 0) pairs.Add(prizes + " prize(s)");
            lblSummary.Text = string.Join(", ", pairs) + ". Edit Journey opens its areas, rounds and pets.";
        }

        private void UpdateLoadNote()
        {
            if (loaded.Error != null)
                lblLoadNote.Text = "battle.json could not be read (" + loaded.Error + "). It is left as it is unless a journey is added.";
            else if (loaded.Converted)
            {
                lblLoadNote.Text = "This module's battle.json is in the 1.0 format (enemy rows). It was converted to journeys - an adventure journey and a special one, as the game converts it - and saving writes the new format. module.json's old Adventure Style, Sequential Rounds, Global Hit Points and Enable Feeding were read for it.";
                if (loaded.AddedPets.Count > 0)
                    lblLoadNote.Text += "\n\n" + loaded.AddedPets.Count + " enemies monster.json lacked were added to the Pet tab as Unobtainable pets, with the stats most of their rows had: "
                        + string.Join(", ", loaded.AddedPets.Select(p => p.Name + " v" + p.Version)) + ".";
            }
            else
                lblLoadNote.Text = "";
        }

        #endregion

        #region Editing

        private string UniqueId(string stem)
        {
            stem = new string((stem ?? "").ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) && c < 128 ? c : '_').ToArray());
            if (string.IsNullOrEmpty(stem)) stem = "journey";
            string id = stem;
            for (int n = 2; journeys.Any(j => j.Id == id); n++)
                id = stem + "_" + n;
            return id;
        }

        private void AddJourney()
        {
            CommitId();
            bool hasAdventure = journeys.Any(j => j.Type == Journey.Adventure);
            var journey = new Journey
            {
                Id = UniqueId(hasAdventure ? "journey" : JourneyData.LegacyAdventureId),
                Name = hasAdventure ? "New Journey" : "Adventure",
                Type = Journey.Adventure
            };
            journeys.Add(journey);
            newJourneys.Add(journey);
            PopulateList();
            SelectJourney(journey);
            txtId.Focus();
            txtId.SelectAll();
        }

        private void RemoveJourney()
        {
            if (selected == null) return;
            var answer = MessageBox.Show(
                $"Remove the journey \"{selected.Name}\" ({selected.Id}) with its {selected.Areas.Count} area(s)?\n\n" +
                "Devices, events, items, cards, codes and unlocks that name its id keep it; the module report lists them.",
                Properties.Resources.Confirmation ?? "Confirmation",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer != DialogResult.Yes) return;
            int index = journeys.IndexOf(selected);
            journeys.Remove(selected);
            newJourneys.Remove(selected);
            selected = null;
            PopulateList();
            SelectJourney(journeys.Count == 0 ? null : journeys[Math.Min(index, journeys.Count - 1)]);
        }

        private void MoveJourney(int direction)
        {
            if (selected == null) return;
            int index = journeys.IndexOf(selected);
            int target = index + direction;
            if (index < 0 || target < 0 || target >= journeys.Count) return;
            journeys.RemoveAt(index);
            journeys.Insert(target, selected);
            var journey = selected;
            PopulateList();
            SelectJourney(journey);
        }

        /// <summary>Takes the Id box's text when the journey is new and the id
        /// is valid and unused; otherwise puts the id back.</summary>
        private void CommitId()
        {
            if (filling || selected == null || txtId.ReadOnly) return;
            string id = txtId.Text.Trim();
            if (id == selected.Id) return;
            string problem = !JourneyData.IsValidId(id) ? "An id is lower case letters, digits and _ only."
                : journeys.Any(j => !ReferenceEquals(j, selected) && j.Id == id) ? "Another journey has the id \"" + id + "\"."
                : null;
            if (problem != null)
            {
                lblIdNote.Text = problem + " The id stays \"" + selected.Id + "\".";
                lblIdNote.ForeColor = Color.Firebrick;
                filling = true;
                txtId.Text = selected.Id;
                filling = false;
                return;
            }
            selected.Id = id;
            lblIdNote.Text = "New journey: its id can change until the module is saved.";
            lblIdNote.ForeColor = SystemColors.GrayText;
            RefreshItem(selected);
        }

        #endregion

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (var img in iconThumbs.Values) img?.Dispose();
                iconThumbs.Clear();
                battleIcon?.Dispose();
                tips.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
