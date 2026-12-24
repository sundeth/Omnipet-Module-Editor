using OmnipetModuleEditor.Models;
using OmnipetModuleEditor.Utils;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace OmnipetModuleEditor.Tabs
{
    /// <summary>What the Edit Journey form offers: the module's pets,
    /// devices, currencies, unlocks, items, card packs, songs and icons.</summary>
    public class JourneyEditContext
    {
        public string ModulePath { get; set; }
        public Module Module { get; set; }
        public List<Pet> Pets { get; set; } = new List<Pet>();
        public List<DeviceDefinition> Devices { get; set; } = new List<DeviceDefinition>();
        public List<string> Currencies { get; set; } = new List<string>();
        public List<string> Unlocks { get; set; } = new List<string>();
        public List<string> Items { get; set; } = new List<string>();
        public List<string> CardPacks { get; set; } = new List<string>();
        public EvolutionSongs.Library Songs { get; set; } = new EvolutionSongs.Library();
        public List<string> Backgrounds { get; set; } = new List<string>();
        public Dictionary<string, Image> IconThumbs { get; set; } = new Dictionary<string, Image>();
    }

    /// <summary>
    /// A journey's areas, rounds and pets. The module's pets are on the left
    /// (unobtainable ones too); the journey is the tree in the middle,
    /// journey > areas > rounds > pets; the selected area, round or pet is
    /// edited on the right. Pets are dragged from the list onto a round (or
    /// onto an area, which gets a new round). Right-click a pet to remove
    /// it, a round or an area to delete it, an area to add a round, the
    /// journey or empty space to add an area. Area and round numbers are
    /// data (routes, unlocks, events and cards name them): adding appends
    /// the next number and deleting renumbers nothing. The form edits a
    /// copy: Cancel leaves the journey as it was.
    /// </summary>
    public class EditJourneyForm : Form
    {
        private readonly JourneyEditContext context;
        private readonly string protocol;
        private readonly Dictionary<string, Pet> petsByKey = new Dictionary<string, Pet>();
        private JourneyRound copiedRound;
        private bool filling;
        private CancellationTokenSource spriteCts;
        private readonly List<Image> thumbs = new List<Image>();

        /// <summary>The edited copy of the journey.</summary>
        public Journey Journey { get; }

        private TextBox txtSearch;
        private ListView lstPets;
        private ImageList petImages;
        private TreeView tree;
        private Panel rightHost;
        private Label lblStatus;
        private readonly ToolTip tips = new ToolTip { AutoPopDelay = 20000, InitialDelay = 300, ReshowDelay = 200, ShowAlways = true };

        // Journey (root) panel
        private Panel rootPanel;
        private Label lblRoot;

        // Area panel
        private Panel areaPanel;
        private NumericUpDown numArea, numEntryCost, numWeight;
        private TextBox txtAreaName;
        private ComboBox cmbAreaIcon, cmbAreaUnlock, cmbAreaBackground, cmbCurrency;

        // Round panel
        private Panel roundPanel;
        private NumericUpDown numRound;
        private CheckBox chkBoss, chkFeeding;
        private ComboBox cmbRoundMusic, cmbRoundBackground;
        private DataGridView dgvPrizes;
        private Label lblRoundNote;

        // Pet panel
        private Panel petPanel;
        private Label lblPetName, lblPetStats;
        private PictureBox pbPet;
        private ComboBox cmbDevice;
        private CheckBox chkPower, chkHp, chkHandicap, chkExperience, chkFriend, chkFriendChance;
        private NumericUpDown numPower, numHp, numHandicap, numExperience, numFriendChance;
        private TextBox txtFriends;
        private Label lblHpDefault;
        private TextBox txtPattern;

        public EditJourneyForm(Journey journey, JourneyEditContext context)
        {
            this.context = context ?? new JourneyEditContext();
            Journey = journey.Clone();
            Journey.Normalize();
            protocol = this.context.Module?.BattleProtocol;
            foreach (var pet in this.context.Pets ?? new List<Pet>())
            {
                if (pet?.Name == null) continue;
                string key = PetKey(pet.Name, pet.Version);
                if (!petsByKey.ContainsKey(key)) petsByKey[key] = pet;
            }
            InitializeComponent();
            FillPetList();
            BuildTree();
            ShowPanel(null);
        }

        private static string PetKey(string name, int version) => name + "\u0001" + version;

        private Pet FindPet(RoundPet rp) =>
            rp != null && petsByKey.TryGetValue(PetKey(rp.Name, rp.Version), out var pet) ? pet : null;

        #region Layout

        private void InitializeComponent()
        {
            Text = "Edit Journey: " + (string.IsNullOrEmpty(Journey.Name) ? Journey.Id : Journey.Name);
            Size = new Size(1320, 800);
            MinimumSize = new Size(1000, 600);
            StartPosition = FormStartPosition.CenterParent;
            // On a screen smaller than the minimum the window fits the
            // screen and its content scrolls.
            FormFit.FitOnLoad(this);
            LayoutStandards.ScrollBelow(this, new Size(980, 500));
            ShowInTaskbar = false;
            MinimizeBox = false;

            var main = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2, Padding = new Padding(6) };
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 380));
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45F));
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55F));
            main.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            main.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));

            // --- Left: the module's pets ---
            var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
            left.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            left.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            var searchRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
            searchRow.Controls.Add(new Label { Text = "Search:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
            txtSearch = new TextBox { Width = 300 };
            txtSearch.TextChanged += (s, e) => FillPetList();
            searchRow.Controls.Add(txtSearch);
            left.Controls.Add(searchRow, 0, 0);

            petImages = new ImageList { ImageSize = new Size(32, 32), ColorDepth = ColorDepth.Depth32Bit };
            lstPets = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                HideSelection = false,
                MultiSelect = true,
                SmallImageList = petImages
            };
            lstPets.Columns.Add("Name", 150);
            lstPets.Columns.Add("Ver", 36, HorizontalAlignment.Right);
            lstPets.Columns.Add("Stage", 72);
            lstPets.Columns.Add("Availability", 82);
            lstPets.ItemDrag += (s, e) =>
            {
                var picked = lstPets.SelectedItems.Cast<ListViewItem>().Select(i => i.Tag as Pet).Where(p => p != null).ToList();
                if (picked.Count > 0)
                    lstPets.DoDragDrop(picked, DragDropEffects.Copy);
            };
            lstPets.DoubleClick += (s, e) => AddSelectedPetsToSelection();
            left.Controls.Add(lstPets, 0, 1);
            left.Controls.Add(new Label
            {
                Text = "Drag pets onto a round, or onto an area for a new round. A double click adds them to the selected round.",
                AutoSize = true,
                MaximumSize = new Size(370, 0),
                ForeColor = SystemColors.GrayText,
                Margin = new Padding(2, 4, 2, 0)
            }, 0, 2);
            main.Controls.Add(left, 0, 0);

            // --- Middle: the journey ---
            tree = new TreeView
            {
                Dock = DockStyle.Fill,
                HideSelection = false,
                AllowDrop = true,
                FullRowSelect = true,
                ShowNodeToolTips = true
            };
            tree.AfterSelect += (s, e) => ShowPanel(e.Node);
            tree.NodeMouseClick += (s, e) =>
            {
                if (e.Button != MouseButtons.Right) return;
                tree.SelectedNode = e.Node;
                ShowMenu(e.Node, e.Location);
            };
            tree.MouseUp += (s, e) =>
            {
                if (e.Button == MouseButtons.Right && tree.GetNodeAt(e.Location) == null)
                    ShowMenu(null, e.Location);
            };
            tree.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Delete && tree.SelectedNode != null)
                {
                    DeleteNode(tree.SelectedNode);
                    e.Handled = true;
                }
            };
            tree.DragOver += Tree_DragOver;
            tree.DragDrop += Tree_DragDrop;
            main.Controls.Add(tree, 1, 0);

            // --- Right: the selected node ---
            rightHost = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(8, 0, 0, 0) };
            BuildRootPanel();
            BuildAreaPanel();
            BuildRoundPanel();
            BuildPetPanel();
            main.Controls.Add(rightHost, 2, 0);

            // --- Bottom ---
            lblStatus = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.DarkSlateGray };
            main.Controls.Add(lblStatus, 0, 1);
            main.SetColumnSpan(lblStatus, 2);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
            var btnCancel = new Button { Text = "Cancel", Width = 90, Height = 30, DialogResult = DialogResult.Cancel };
            var btnOk = new Button { Text = "OK", Width = 90, Height = 30, DialogResult = DialogResult.OK };
            buttons.Controls.Add(btnCancel);
            buttons.Controls.Add(btnOk);
            main.Controls.Add(buttons, 2, 1);
            AcceptButton = btnOk;
            CancelButton = btnCancel;

            Controls.Add(main);
            FormClosed += (s, e) => spriteCts?.Cancel();
        }

        private static TableLayoutPanel MakeFields()
        {
            var fields = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110F));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            return fields;
        }

        private void AddField(TableLayoutPanel fields, string label, Control control, string tip)
        {
            int row = fields.RowCount;
            var lbl = new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 7, 4, 0) };
            control.Margin = new Padding(0, 4, 0, 0);
            fields.Controls.Add(lbl, 0, row);
            fields.Controls.Add(control, 1, row);
            fields.RowCount = row + 1;
            if (!string.IsNullOrEmpty(tip))
            {
                tips.SetToolTip(lbl, tip);
                tips.SetToolTip(control, tip);
            }
        }

        private Panel WrapPanel(string title, TableLayoutPanel fields)
        {
            var panel = new Panel { Dock = DockStyle.Fill, Visible = false, AutoScroll = true };
            panel.Controls.Add(fields);
            panel.Controls.Add(new Label
            {
                Text = title,
                Dock = DockStyle.Top,
                Height = 26,
                Font = new Font(Font, FontStyle.Bold)
            });
            rightHost.Controls.Add(panel);
            return panel;
        }

        private void BuildRootPanel()
        {
            var fields = MakeFields();
            lblRoot = new Label { AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(0, 4, 0, 0) };
            fields.Controls.Add(lblRoot, 0, 0);
            fields.SetColumnSpan(lblRoot, 2);
            rootPanel = WrapPanel("Journey", fields);
        }

        private void BuildAreaPanel()
        {
            var fields = MakeFields();
            numArea = new NumericUpDown { Minimum = 0, Maximum = 99999, Width = 90 };
            txtAreaName = new TextBox { Width = 260 };
            cmbAreaIcon = JourneyData.MakeIconCombo(context.IconThumbs ?? new Dictionary<string, Image>(), "(default building)", 260);
            cmbAreaUnlock = new ComboBox { Width = 260, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbAreaBackground = JourneyData.MakeBackgroundCombo(context.Backgrounds, "(the journey's background)", 260);
            cmbCurrency = new ComboBox { Width = 200, DropDownStyle = ComboBoxStyle.DropDownList };
            numEntryCost = new NumericUpDown { Minimum = 0, Maximum = 9999999, Width = 100 };
            numWeight = new NumericUpDown { Minimum = 0, Maximum = 100000, DecimalPlaces = 2, Increment = 1, Width = 100 };

            AddField(fields, "Number:", numArea,
                "The area's number, unique in the journey. Evolution routes, module unlocks, events and cards compare area numbers, so changing one moves what points at it.");
            AddField(fields, "Name:", txtAreaName, "Shown instead of the number (\"F\" for a device's last area). Empty: the number.");
            AddField(fields, "Icon:", cmbAreaIcon, "A PNG of the module's icons folder, drawn on the battle's level screen. Empty: the default building.");
            AddField(fields, "Unlock:", cmbAreaUnlock, "A module unlock needed to enter the area (module.json unlocks_area still locks areas too).");
            AddField(fields, "Background:", cmbAreaBackground, "The background of the area's battles, over the journey's: a picture of the module's backgrounds folder. A boss round shows the journey's boss background, a round its own. Empty: the journey's, else the player's own.");
            AddField(fields, "Currency:", cmbCurrency, "The currency of the entry fee (Shop/Currencies tab).");
            AddField(fields, "Entry Cost:", numEntryCost, "What entering the area (its round 1) costs, paid from the module's wallet. 0: free.");
            AddField(fields, "Random Weight:", numWeight, "A Random journey's odds: each battle round of this area is drawn with this weight against the other areas' rounds. 1 everywhere: equal odds. 0: never drawn. XWM writes per-mille chances (91 = 9.1%). Other styles ignore it.");

            numArea.ValueChanged += (s, e) =>
            {
                if (filling || !(tree.SelectedNode?.Tag is JourneyArea area)) return;
                int value = (int)numArea.Value;
                if (Journey.Areas.Any(a => !ReferenceEquals(a, area) && a.Area == value))
                {
                    Status("Area " + value + " is already in the journey: the number stays " + area.Area + ".");
                    SetValue(numArea, area.Area);
                    return;
                }
                area.Area = value;
                RefreshNode(tree.SelectedNode);
            };
            txtAreaName.TextChanged += (s, e) =>
            {
                if (filling || !(tree.SelectedNode?.Tag is JourneyArea area)) return;
                area.Name = txtAreaName.Text;
                RefreshNode(tree.SelectedNode);
            };
            cmbAreaIcon.SelectedIndexChanged += (s, e) =>
            {
                if (!filling && tree.SelectedNode?.Tag is JourneyArea area) area.Icon = cmbAreaIcon.SelectedItem as string ?? "";
            };
            cmbAreaUnlock.SelectedIndexChanged += (s, e) =>
            {
                if (filling || !(tree.SelectedNode?.Tag is JourneyArea area)) return;
                area.Unlock = cmbAreaUnlock.SelectedItem as string ?? "";
                RefreshNode(tree.SelectedNode);
            };
            cmbAreaBackground.SelectedIndexChanged += (s, e) =>
            {
                if (filling || !(tree.SelectedNode?.Tag is JourneyArea area)) return;
                area.Background = JourneyData.SelectedKey(cmbAreaBackground);
                RefreshNode(tree.SelectedNode);
            };
            cmbCurrency.SelectedIndexChanged += (s, e) =>
            {
                if (!filling && tree.SelectedNode?.Tag is JourneyArea area) area.Currency = cmbCurrency.SelectedItem as string ?? "";
            };
            numEntryCost.ValueChanged += (s, e) =>
            {
                if (filling || !(tree.SelectedNode?.Tag is JourneyArea area)) return;
                area.EntryCost = (int)numEntryCost.Value;
                RefreshNode(tree.SelectedNode);
            };
            numWeight.ValueChanged += (s, e) =>
            {
                if (filling || !(tree.SelectedNode?.Tag is JourneyArea area)) return;
                area.UnreadableWeight = null;
                area.Weight = (double)numWeight.Value;
                RefreshNode(tree.SelectedNode);
            };
            areaPanel = WrapPanel("Area", fields);
        }

        private void BuildRoundPanel()
        {
            var fields = MakeFields();
            numRound = new NumericUpDown { Minimum = 0, Maximum = 99999, Width = 90 };
            chkBoss = new CheckBox { AutoSize = true, Text = "Boss round" };
            chkFeeding = new CheckBox { AutoSize = true, Text = "Feeding stop (no battle)" };
            cmbRoundMusic = EvolutionSongs.MakeCombo(context.Songs ?? new EvolutionSongs.Library(), "(the journey's music)", 300);
            cmbRoundBackground = JourneyData.MakeBackgroundCombo(context.Backgrounds, "(the area's, the journey's)", 300);
            lblRoundNote = new Label { AutoSize = true, MaximumSize = new Size(520, 0), ForeColor = Color.Firebrick };

            dgvPrizes = new DataGridView
            {
                Width = 520,
                Height = 200,
                AllowUserToAddRows = true,
                AllowUserToDeleteRows = true,
                RowHeadersWidth = 24,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                EditMode = DataGridViewEditMode.EditOnEnter
            };
            var colType = new DataGridViewComboBoxColumn { Name = "Type", HeaderText = "Type", FlatStyle = FlatStyle.Flat, FillWeight = 70 };
            colType.Items.AddRange(JourneyPrize.Types);
            var colName = new DataGridViewComboBoxColumn { Name = "PrizeName", HeaderText = "Name", FlatStyle = FlatStyle.Flat, FillWeight = 150 };
            var colAmount = new DataGridViewTextBoxColumn { Name = "Amount", HeaderText = "Amount", FillWeight = 50 };
            var colChance = new DataGridViewTextBoxColumn { Name = "Chance", HeaderText = "Chance %", FillWeight = 50 };
            dgvPrizes.Columns.AddRange(colType, colName, colAmount, colChance);
            // A name the lists do not hold is kept rather than raising a dialog.
            dgvPrizes.DataError += (s, e) => { e.ThrowException = false; };
            dgvPrizes.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (dgvPrizes.IsCurrentCellDirty && dgvPrizes.CurrentCell is DataGridViewComboBoxCell)
                    dgvPrizes.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            dgvPrizes.CellValueChanged += (s, e) =>
            {
                if (filling || e.RowIndex < 0) return;
                if (dgvPrizes.Columns[e.ColumnIndex].Name == "Type")
                    FillPrizeNames(dgvPrizes.Rows[e.RowIndex]);
                SyncPrizes();
            };
            dgvPrizes.UserDeletedRow += (s, e) => SyncPrizes();
            dgvPrizes.DefaultValuesNeeded += (s, e) =>
            {
                e.Row.Cells["Type"].Value = JourneyPrize.Item;
                e.Row.Cells["Amount"].Value = "1";
                e.Row.Cells["Chance"].Value = "100";
                FillPrizeNames(e.Row);
            };

            AddField(fields, "Number:", numRound,
                "The round's number in the area, unique there. Events and cards name rounds by number.");
            AddField(fields, "Boss:", chkBoss,
                "A boss round: the warning, boss sprites, one enemy for the whole party with HP x party size, the boss music; clearing it clears the area (adventure unlocks, area_clear events, coins).");
            AddField(fields, "Feeding:", chkFeeding,
                "A feeding stop between rounds (DMX, PENZ): no battle, the feeding phase. It has no pets.");
            AddField(fields, "Music:", cmbRoundMusic, "This round's song, over the journey's (and its boss music).");
            AddField(fields, "Background:", cmbRoundBackground, "This round's background, over the area's and the journey's (and its boss background): a picture of the module's backgrounds folder.");
            AddField(fields, "Prizes:", dgvPrizes,
                "What a win may give: items, currency, unlocks (any type of the module's; a name it does not declare is granted as an adventure unlock), card packs (by id). Every prize is rolled on its own, so several can drop. Amount: how many (currency: the amount). Chance: percent, 100 always.");
            fields.Controls.Add(lblRoundNote, 1, fields.RowCount);
            fields.RowCount++;

            numRound.ValueChanged += (s, e) =>
            {
                if (filling || !(tree.SelectedNode?.Tag is JourneyRound round)) return;
                var area = (JourneyArea)tree.SelectedNode.Parent.Tag;
                int value = (int)numRound.Value;
                if (area.Rounds.Any(r => !ReferenceEquals(r, round) && r.Round == value))
                {
                    Status("Round " + value + " is already in " + area.Label + ": the number stays " + round.Round + ".");
                    SetValue(numRound, round.Round);
                    return;
                }
                round.Round = value;
                RefreshNode(tree.SelectedNode);
            };
            chkBoss.CheckedChanged += (s, e) =>
            {
                if (filling || !(tree.SelectedNode?.Tag is JourneyRound round)) return;
                round.Boss = chkBoss.Checked;
                RefreshNode(tree.SelectedNode);
            };
            chkFeeding.CheckedChanged += (s, e) =>
            {
                if (filling || !(tree.SelectedNode?.Tag is JourneyRound round)) return;
                round.Feeding = chkFeeding.Checked;
                RefreshNode(tree.SelectedNode);
                UpdateRoundNote(round);
            };
            cmbRoundMusic.SelectedIndexChanged += (s, e) =>
            {
                if (filling || !(tree.SelectedNode?.Tag is JourneyRound round)) return;
                round.Music = EvolutionSongs.SelectedKey(cmbRoundMusic) ?? "";
                RefreshNode(tree.SelectedNode);
            };
            cmbRoundBackground.SelectedIndexChanged += (s, e) =>
            {
                if (filling || !(tree.SelectedNode?.Tag is JourneyRound round)) return;
                round.Background = JourneyData.SelectedKey(cmbRoundBackground);
                RefreshNode(tree.SelectedNode);
            };
            roundPanel = WrapPanel("Round", fields);
        }

        private void BuildPetPanel()
        {
            var fields = MakeFields();
            lblPetName = new Label { AutoSize = true, Font = new Font(Font.FontFamily, 11, FontStyle.Bold) };
            pbPet = new PictureBox { Width = 64, Height = 64, SizeMode = PictureBoxSizeMode.Zoom, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White };
            lblPetStats = new Label { AutoSize = true, MaximumSize = new Size(520, 0) };
            var header = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            header.Controls.Add(pbPet);
            var headerText = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
            headerText.Controls.Add(lblPetName);
            headerText.Controls.Add(lblPetStats);
            header.Controls.Add(headerText);
            fields.Controls.Add(header, 0, 0);
            fields.SetColumnSpan(header, 2);
            fields.RowCount = 1;

            cmbDevice = new ComboBox { Width = 300, DropDownStyle = ComboBoxStyle.DropDownList };
            NumericUpDown Number(int min, int max) => new NumericUpDown { Minimum = min, Maximum = max, Width = 90 };
            Control Override(CheckBox chk, NumericUpDown num, Control extra = null)
            {
                var flow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
                chk.AutoSize = true;
                chk.Margin = new Padding(0, 3, 4, 0);
                flow.Controls.Add(chk);
                flow.Controls.Add(num);
                if (extra != null) flow.Controls.Add(extra);
                return flow;
            }
            chkPower = new CheckBox { Text = "Override" };
            numPower = Number(0, 999999);
            chkHp = new CheckBox { Text = "Override" };
            numHp = Number(0, 999999);
            lblHpDefault = new Label { AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(6, 6, 0, 0) };
            chkHandicap = new CheckBox { Text = "Override" };
            numHandicap = Number(-999999, 999999);
            chkExperience = new CheckBox { Text = "Override" };
            numExperience = Number(0, 999999);
            txtPattern = new TextBox { Width = 200 };
            chkFriend = new CheckBox { AutoSize = true, Text = "Beating it registers it as a Friend" };
            chkFriendChance = new CheckBox { Text = "Override" };
            numFriendChance = Number(0, 100);
            txtFriends = new TextBox { Width = 300 };

            AddField(fields, "Device:", cmbDevice,
                "The device (devices.json device_version) whose pets meet this one: a pet of the journey's module, of a device that lists the journey, meets its device's match. (any device): a random pick for everyone without a match. A round with one pet is that pet for everyone.");
            AddField(fields, "Power:", Override(chkPower, numPower),
                "Overrides the pet's battle power in this round.");
            AddField(fields, "HP:", Override(chkHp, numHp, lblHpDefault),
                "Overrides its HP. Without it: the protocol's fixed HP (DMOG 5, PENOG 3, DMM 6, IC 16, DM20 10, PEN20 10, DMC 5, PENC 3, DMXW 3, TWIN 6), else the pet's own. Yellow: it differs from that default.");
            AddField(fields, "Handicap:", Override(chkHandicap, numHandicap),
                "Percentage points taken from the hit rate of whoever attacks it (the devices' Quest Mode handicap).");
            AddField(fields, "Experience:", Override(chkExperience, numExperience),
                "The experience beating it pays, as the device's own table gives it (DMX XA/XB): paid as it is, with no all-alive bonus. Without it: the game's formula from its stage, power, round and area.");
            AddField(fields, "Attack Pattern:", txtPattern,
                "A fixed pattern for its turns, comma-separated on the module's battle scale (\"1,0,1\"; on the Colour lines 1 is a normal shot and 2 a super one). Empty: the pattern its stage gives.");
            AddField(fields, "Friend:", chkFriend,
                "Beating it registers it as a Friend of the module (DMXW's Friends, Digimon World's recruits); a Friend Battle event offers the friend-marked pets a party pet still needs.");
            AddField(fields, "Friend Chance:", Override(chkFriendChance, numFriendChance),
                "The chance in 100 that a win makes Friends. Without it: always. 0: never, even for a monster of availability Friend (DMXW's MailBirdramon in its chain battle). DMXW: Sparrowmon 80, Deadly Axemon 80, Skull Knightmon 60.");
            AddField(fields, "Friends Made:", txtFriends,
                "The Friends a win makes instead of this pet, comma-separated monster names. Empty: the pet itself (when it is a Friend or friend-marked). DMXW's MetalGreymon (2010): Greymon (2010 Anime Version), MailBirdramon.");

            chkPower.CheckedChanged += (s, e) => { numPower.Enabled = chkPower.Checked; CommitPet(); };
            numPower.ValueChanged += (s, e) => CommitPet();
            chkHp.CheckedChanged += (s, e) => { numHp.Enabled = chkHp.Checked; CommitPet(); };
            numHp.ValueChanged += (s, e) => CommitPet();
            chkHandicap.CheckedChanged += (s, e) => { numHandicap.Enabled = chkHandicap.Checked; CommitPet(); };
            numHandicap.ValueChanged += (s, e) => CommitPet();
            chkExperience.CheckedChanged += (s, e) => { numExperience.Enabled = chkExperience.Checked; CommitPet(); };
            numExperience.ValueChanged += (s, e) => CommitPet();
            txtPattern.TextChanged += (s, e) => CommitPet();
            chkFriend.CheckedChanged += (s, e) => CommitPet();
            chkFriendChance.CheckedChanged += (s, e) => { numFriendChance.Enabled = chkFriendChance.Checked; CommitPet(); };
            numFriendChance.ValueChanged += (s, e) => CommitPet();
            txtFriends.TextChanged += (s, e) => CommitPet();
            cmbDevice.SelectedIndexChanged += (s, e) => CommitPet();
            petPanel = WrapPanel("Pet", fields);
        }

        #endregion

        #region Pet list

        private void FillPetList()
        {
            string query = txtSearch?.Text?.Trim() ?? "";
            lstPets.BeginUpdate();
            lstPets.Items.Clear();
            foreach (var pet in context.Pets ?? new List<Pet>())
            {
                if (pet == null || string.IsNullOrEmpty(pet.Name)) continue;
                if (query.Length > 0 && pet.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) continue;
                var item = new ListViewItem(new[]
                {
                    pet.Name, pet.Version.ToString(), Stages.Name(pet.Stage),
                    string.IsNullOrEmpty(pet.Availability) ? "Normal" : pet.Availability
                })
                {
                    Tag = pet,
                    ImageKey = PetKey(pet.Name, pet.Version)
                };
                if (pet.Availability == "Unobtainable") item.ForeColor = Color.DimGray;
                lstPets.Items.Add(item);
            }
            lstPets.EndUpdate();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            StartSpriteLoad();
        }

        /// <summary>The pets' sprites, one at a time in the background so the
        /// form opens at once.</summary>
        private void StartSpriteLoad()
        {
            spriteCts = new CancellationTokenSource();
            var cts = spriteCts;
            var pets = (context.Pets ?? new List<Pet>()).Where(p => p != null && !string.IsNullOrEmpty(p.Name)).ToList();
            string path = context.ModulePath;
            string primary = context.Module?.PrimarySpriteFormat ?? "Color";
            string secondary = context.Module?.SecondarySpriteFormat ?? "HD";
            string nameFormat = context.Module?.NameFormat ?? SpriteUtils.DefaultNameFormat;
            Task.Run(() =>
            {
                var done = new HashSet<string>();
                foreach (var pet in pets)
                {
                    if (cts.IsCancellationRequested) break;
                    string key = PetKey(pet.Name, pet.Version);
                    if (!done.Add(key)) continue;
                    Image thumb = null;
                    try
                    {
                        using (var sprite = SpriteUtils.LoadSingleSprite(pet.Name, path, nameFormat, primary, secondary))
                            if (sprite != null)
                                thumb = SpriteUtils.Thumbnail(sprite, 32);
                    }
                    catch { }
                    if (thumb == null) continue;
                    try
                    {
                        BeginInvoke(new Action(() =>
                        {
                            if (!cts.IsCancellationRequested && !IsDisposed)
                            {
                                thumbs.Add(thumb);
                                petImages.Images.Add(key, thumb);
                                // The list resolves a key when an item is
                                // added: the items already there are told again.
                                foreach (ListViewItem item in lstPets.Items)
                                    if (item.ImageKey == key)
                                        item.ImageKey = key;
                            }
                            else
                                thumb.Dispose();
                        }));
                    }
                    catch (InvalidOperationException) { thumb.Dispose(); break; }
                }
            });
        }

        private void AddSelectedPetsToSelection()
        {
            var picked = lstPets.SelectedItems.Cast<ListViewItem>().Select(i => i.Tag as Pet).Where(p => p != null).ToList();
            var node = tree.SelectedNode;
            if (node?.Tag is RoundPet) node = node.Parent;
            if (node?.Tag is JourneyRound)
                DropPets(node, picked);
            else if (node?.Tag is JourneyArea)
                DropPets(node, picked);
            else
                Status("Select a round (or an area) to add pets to.");
        }

        #endregion

        #region Tree

        private void BuildTree()
        {
            tree.BeginUpdate();
            tree.Nodes.Clear();
            var root = new TreeNode { Tag = Journey };
            RefreshNode(root);
            tree.Nodes.Add(root);
            foreach (var area in Journey.Areas)
            {
                var areaNode = AddAreaNode(root, area);
                foreach (var round in area.Rounds)
                {
                    var roundNode = AddRoundNode(areaNode, round);
                    foreach (var pet in round.Pets)
                        AddPetNode(roundNode, pet);
                }
            }
            root.Expand();
            tree.EndUpdate();
            tree.SelectedNode = root;
        }

        private TreeNode AddAreaNode(TreeNode root, JourneyArea area)
        {
            var node = new TreeNode { Tag = area };
            RefreshNode(node);
            root.Nodes.Add(node);
            return node;
        }

        private TreeNode AddRoundNode(TreeNode areaNode, JourneyRound round)
        {
            var node = new TreeNode { Tag = round };
            RefreshNode(node);
            areaNode.Nodes.Add(node);
            return node;
        }

        private TreeNode AddPetNode(TreeNode roundNode, RoundPet pet)
        {
            var node = new TreeNode { Tag = pet };
            RefreshNode(node);
            roundNode.Nodes.Add(node);
            return node;
        }

        private void RefreshNode(TreeNode node)
        {
            if (node == null) return;
            switch (node.Tag)
            {
                case Journey j:
                    node.Text = (string.IsNullOrEmpty(j.Name) ? j.Id : j.Name) + "  (" + j.Type + ")";
                    break;
                case JourneyArea a:
                    node.Text = a.Label
                        + (a.EntryCost != 0 ? "  [fee " + a.EntryCost + (string.IsNullOrEmpty(a.Currency) ? "" : " " + a.Currency) + "]" : "")
                        + (string.IsNullOrEmpty(a.Unlock) ? "" : "  [needs " + a.Unlock + "]")
                        + (string.IsNullOrEmpty(a.Background) ? "" : "  [background]")
                        + (a.UnreadableWeight.HasValue ? "  [weight " + a.UnreadableWeight.Value.GetRawText() + "?]"
                           : a.Weight != 1 ? "  [weight " + a.Weight.ToString(System.Globalization.CultureInfo.InvariantCulture) + "]" : "");
                    break;
                case JourneyRound r:
                    node.Text = r.Label
                        + (r.Prizes.Count > 0 ? "  [" + r.Prizes.Count + " prize" + (r.Prizes.Count == 1 ? "" : "s") + "]" : "")
                        + (string.IsNullOrEmpty(r.Music) ? "" : "  [music]")
                        + (string.IsNullOrEmpty(r.Background) ? "" : "  [background]");
                    node.ForeColor = r.Feeding && r.Pets.Count > 0 ? Color.Firebrick : r.Boss ? Color.DarkRed : SystemColors.WindowText;
                    break;
                case RoundPet p:
                    var pet = FindPet(p);
                    var extras = new List<string>();
                    if (p.Power.HasValue) extras.Add("power " + p.Power.Value);
                    if (p.Hp.HasValue) extras.Add("hp " + p.Hp.Value);
                    if (p.Handicap.HasValue) extras.Add("handicap " + p.Handicap.Value);
                    if (p.Experience.HasValue) extras.Add("exp " + p.Experience.Value);
                    if (p.Friend) extras.Add("friend");
                    if (p.FriendChance.HasValue) extras.Add("joins " + p.FriendChance.Value + "%");
                    if (p.Friends != null && p.Friends.Count > 0) extras.Add("makes " + string.Join(", ", p.Friends));
                    node.Text = p.Label + (pet == null ? "  (missing from monster.json)" : "")
                        + (extras.Count > 0 ? "  {" + string.Join(", ", extras) + "}" : "");
                    node.ForeColor = pet == null ? Color.Red : SystemColors.WindowText;
                    node.BackColor = HpDiffers(p, pet) ? Color.Khaki : Color.Empty;
                    node.ToolTipText = pet == null
                        ? "monster.json has no " + p.Name + " on version " + p.Version + ": add the pet (Unobtainable if it cannot be raised) or pick another."
                        : "";
                    break;
            }
        }

        /// <summary>The HP override differs from the default (the protocol's
        /// fixed HP, else the pet's own): shown in yellow.</summary>
        private bool HpDiffers(RoundPet rp, Pet pet)
        {
            if (rp?.Hp == null) return false;
            int? fallback = JourneyData.DefaultHp(protocol, pet);
            return !fallback.HasValue || fallback.Value != rp.Hp.Value;
        }

        private void ShowMenu(TreeNode node, Point location)
        {
            var menu = new ContextMenuStrip();
            switch (node?.Tag)
            {
                case null:
                case Journey _:
                    menu.Items.Add("Add Area", null, (s, e) => AddArea());
                    break;
                case JourneyArea area:
                    menu.Items.Add("Add Round", null, (s, e) => AddRound(area));
                    if (copiedRound != null)
                        menu.Items.Add("Paste Round", null, (s, e) => PasteRound(area));
                    menu.Items.Add(new ToolStripSeparator());
                    menu.Items.Add("Delete Area", null, (s, e) => DeleteNode(node));
                    break;
                case JourneyRound round:
                    menu.Items.Add("Copy Round", null, (s, e) => { copiedRound = JourneyJsonClone(round); Status("Round copied: paste it on an area."); });
                    menu.Items.Add(new ToolStripSeparator());
                    menu.Items.Add("Delete Round", null, (s, e) => DeleteNode(node));
                    break;
                case RoundPet _:
                    menu.Items.Add("Remove Pet", null, (s, e) => DeleteNode(node));
                    break;
            }
            menu.Closed += (s, e) => BeginInvoke(new Action(menu.Dispose));
            menu.Show(tree, location);
        }

        private static JourneyRound JourneyJsonClone(JourneyRound round) =>
            System.Text.Json.JsonSerializer.Deserialize<JourneyRound>(System.Text.Json.JsonSerializer.Serialize(round));

        private TreeNode FindNode(object tag)
        {
            TreeNode Search(TreeNodeCollection nodes)
            {
                foreach (TreeNode n in nodes)
                {
                    if (ReferenceEquals(n.Tag, tag)) return n;
                    var hit = Search(n.Nodes);
                    if (hit != null) return hit;
                }
                return null;
            }
            return Search(tree.Nodes);
        }

        #endregion

        #region Editing

        /// <summary>Appends an area numbered after the last.</summary>
        internal JourneyArea AddArea()
        {
            var area = new JourneyArea { Area = Journey.Areas.Count == 0 ? 1 : Journey.Areas.Max(a => a.Area) + 1 };
            Journey.Areas.Add(area);
            var node = AddAreaNode(tree.Nodes[0], area);
            tree.Nodes[0].Expand();
            tree.SelectedNode = node;
            RefreshNode(tree.Nodes[0]);
            Status(area.Label + " added.");
            return area;
        }

        /// <summary>Appends a round numbered after the area's last.</summary>
        internal JourneyRound AddRound(JourneyArea area)
        {
            var round = new JourneyRound { Round = area.Rounds.Count == 0 ? 1 : area.Rounds.Max(r => r.Round) + 1 };
            area.Rounds.Add(round);
            var areaNode = FindNode(area);
            var node = AddRoundNode(areaNode, round);
            areaNode.Expand();
            tree.SelectedNode = node;
            if (Journey.Type == Journey.Special && area.Rounds.Count > 1)
                Status(round.Label + " added. A special journey has one round per area: the report flags the others.");
            else
                Status(round.Label + " added to " + area.Label + ".");
            return round;
        }

        private void PasteRound(JourneyArea area)
        {
            if (copiedRound == null) return;
            var round = JourneyJsonClone(copiedRound);
            round.Round = area.Rounds.Count == 0 ? 1 : area.Rounds.Max(r => r.Round) + 1;
            area.Rounds.Add(round);
            var areaNode = FindNode(area);
            var node = AddRoundNode(areaNode, round);
            foreach (var pet in round.Pets)
                AddPetNode(node, pet);
            areaNode.Expand();
            node.Expand();
            tree.SelectedNode = node;
            Status(round.Label + " pasted into " + area.Label + ".");
        }

        /// <summary>Adds the pets to a round: identity only (name + version),
        /// no overrides.</summary>
        internal List<RoundPet> AddPets(JourneyRound round, IEnumerable<Pet> pets)
        {
            var added = new List<RoundPet>();
            var roundNode = FindNode(round);
            foreach (var pet in pets ?? Enumerable.Empty<Pet>())
            {
                if (pet == null) continue;
                var rp = new RoundPet { Name = pet.Name, Version = pet.Version };
                round.Pets.Add(rp);
                AddPetNode(roundNode, rp);
                added.Add(rp);
            }
            RefreshNode(roundNode);
            roundNode?.Expand();
            return added;
        }

        private void DropPets(TreeNode target, List<Pet> pets)
        {
            if (pets == null || pets.Count == 0) return;
            JourneyRound round;
            if (target == null || target.Tag is Journey)
                round = AddRound(AddArea());
            else if (target.Tag is JourneyArea area)
                round = AddRound(area);
            else if (target.Tag is RoundPet)
                round = (JourneyRound)target.Parent.Tag;
            else
                round = target.Tag as JourneyRound;
            if (round == null) return;
            if (round.Feeding)
            {
                Status("A feeding stop has no pets: untick Feeding first.");
                return;
            }
            AddPets(round, pets);
            var area2 = (JourneyArea)FindNode(round).Parent.Tag;
            Status(pets.Count + " pet(s) added to " + area2.Label + ", " + round.Label + ".");
        }

        internal void RemovePet(JourneyRound round, RoundPet pet)
        {
            var node = FindNode(pet);
            round.Pets.Remove(pet);
            var parent = node?.Parent;
            node?.Remove();
            RefreshNode(parent);
        }

        internal void DeleteRound(JourneyArea area, JourneyRound round)
        {
            area.Rounds.Remove(round);
            FindNode(round)?.Remove();
        }

        internal void DeleteArea(JourneyArea area)
        {
            Journey.Areas.Remove(area);
            FindNode(area)?.Remove();
            RefreshNode(tree.Nodes[0]);
        }

        private void DeleteNode(TreeNode node)
        {
            switch (node?.Tag)
            {
                case RoundPet pet:
                    RemovePet((JourneyRound)node.Parent.Tag, pet);
                    Status(pet.Label + " removed.");
                    break;
                case JourneyRound round:
                    if (round.Pets.Count > 0 && !Confirm("Delete " + round.Label + " and its " + round.Pets.Count + " pet(s)?"))
                        return;
                    DeleteRound((JourneyArea)node.Parent.Tag, round);
                    Status(round.Label + " deleted. The other rounds keep their numbers.");
                    break;
                case JourneyArea area:
                    if (area.Rounds.Count > 0 && !Confirm("Delete " + area.Label + " and its " + area.Rounds.Count + " round(s)?"))
                        return;
                    DeleteArea(area);
                    Status(area.Label + " deleted. The other areas keep their numbers.");
                    break;
            }
        }

        private bool Confirm(string question) =>
            MessageBox.Show(this, question, "Edit Journey", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;

        private void Status(string text)
        {
            if (lblStatus != null) lblStatus.Text = text;
        }

        private void Tree_DragOver(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(typeof(List<Pet>)))
            {
                e.Effect = DragDropEffects.None;
                return;
            }
            var node = tree.GetNodeAt(tree.PointToClient(new Point(e.X, e.Y)));
            // A pet stands for its round: the drop target is shown selected.
            if (node?.Tag is RoundPet) node = node.Parent;
            if (node?.Tag is JourneyRound r && r.Feeding)
            {
                e.Effect = DragDropEffects.None;
                return;
            }
            if (node != null && tree.SelectedNode != node)
                tree.SelectedNode = node;
            e.Effect = DragDropEffects.Copy;
        }

        private void Tree_DragDrop(object sender, DragEventArgs e)
        {
            var pets = e.Data.GetData(typeof(List<Pet>)) as List<Pet>;
            var node = tree.GetNodeAt(tree.PointToClient(new Point(e.X, e.Y)));
            DropPets(node, pets);
        }

        #endregion

        #region Property panels

        private static void SetValue(NumericUpDown num, decimal value)
        {
            num.Value = Math.Max(num.Minimum, Math.Min(num.Maximum, value));
        }

        private void ShowPanel(TreeNode node)
        {
            filling = true;
            foreach (Control panel in new Control[] { rootPanel, areaPanel, roundPanel, petPanel })
                panel.Visible = false;
            switch (node?.Tag)
            {
                case JourneyArea area: LoadArea(area); areaPanel.Visible = true; break;
                case JourneyRound round: LoadRound(round); roundPanel.Visible = true; break;
                case RoundPet pet: LoadPet(pet); petPanel.Visible = true; break;
                default: LoadRoot(); rootPanel.Visible = true; break;
            }
            filling = false;
        }

        private void LoadRoot()
        {
            var rounds = Journey.Areas.SelectMany(a => a.Rounds).ToList();
            int missing = rounds.SelectMany(r => r.Pets).Count(p => FindPet(p) == null);
            lblRoot.Text = (string.IsNullOrEmpty(Journey.Name) ? Journey.Id : Journey.Name) + " (" + Journey.Id + "), a " + Journey.Type + " journey.\n\n"
                + Journey.Areas.Count + " area(s), " + rounds.Count + " round(s), " + rounds.Sum(r => r.Pets.Count) + " pet(s)"
                + (missing > 0 ? ", " + missing + " of them missing from monster.json (red)" : "") + ".\n\n"
                + "Right-click the journey or empty space to add an area, an area to add a round. Drag pets from the list onto a round, or onto an area for a new round. "
                + "The journey's name, type, icon, music, style and minigame are on the Battle tab."
                + (Journey.Type == Journey.Special ? "\n\nA special journey has one round per area." : "")
                + (IsRandom ? RandomText() : "");
        }

        /// <summary>A Random adventure: the only style that reads the areas' weights.</summary>
        private bool IsRandom => Journey.Type == Journey.Adventure && Journey.Style == "Random";

        /// <summary>How a Random journey draws, with each area's chance when
        /// the weights are not all 1 (Journey.RandomChance).</summary>
        private string RandomText()
        {
            string text = "\n\nA Random journey fights one battle round, drawn by each area's Random Weight.";
            if (!Journey.HasRandomWeights())
                return text + " Every area weighs 1: each battle round is as likely.";
            var lines = Journey.Areas.Select(a => a.Label + ": "
                + (100 * Journey.RandomChance(a)).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%");
            return text + " Each area's chance: " + string.Join(", ", lines) + ".";
        }

        private void FillTextCombo(ComboBox cmb, IEnumerable<string> names, string current)
        {
            cmb.Items.Clear();
            cmb.Items.Add("");
            foreach (var name in names ?? Enumerable.Empty<string>())
                if (!string.IsNullOrEmpty(name) && !cmb.Items.Contains(name))
                    cmb.Items.Add(name);
            JourneyData.SelectText(cmb, current);
        }

        private void LoadArea(JourneyArea area)
        {
            SetValue(numArea, area.Area);
            txtAreaName.Text = area.Name;
            JourneyData.SelectText(cmbAreaIcon, area.Icon);
            FillTextCombo(cmbAreaUnlock, context.Unlocks, area.Unlock);
            JourneyData.SelectBackground(cmbAreaBackground, area.Background);
            FillTextCombo(cmbCurrency, context.Currencies, area.Currency);
            SetValue(numEntryCost, area.EntryCost);
            SetValue(numWeight, (decimal)Math.Max(0, Math.Min(100000, area.Weight)));
            numWeight.Enabled = IsRandom;
        }

        private void LoadRound(JourneyRound round)
        {
            SetValue(numRound, round.Round);
            chkBoss.Checked = round.Boss;
            chkFeeding.Checked = round.Feeding;
            EvolutionSongs.Select(cmbRoundMusic, round.Music);
            JourneyData.SelectBackground(cmbRoundBackground, round.Background);
            dgvPrizes.Rows.Clear();
            foreach (var prize in round.Prizes)
            {
                int index = dgvPrizes.Rows.Add();
                var row = dgvPrizes.Rows[index];
                var typeCell = (DataGridViewComboBoxCell)row.Cells["Type"];
                if (!typeCell.Items.Contains(prize.Type ?? "")) typeCell.Items.Add(prize.Type ?? "");
                typeCell.Value = prize.Type ?? "";
                FillPrizeNames(row, prize.Name);
                row.Cells["PrizeName"].Value = prize.Name ?? "";
                row.Cells["Amount"].Value = prize.Amount.ToString();
                row.Cells["Chance"].Value = prize.Chance.ToString();
            }
            UpdateRoundNote(round);
        }

        private void UpdateRoundNote(JourneyRound round)
        {
            lblRoundNote.Text = round.Feeding && round.Pets.Count > 0
                ? "A feeding stop has no battle: remove its pets or untick Feeding."
                : round.Feeding ? "" : round.Pets.Count == 0 ? "No pets yet: drag some from the list." : "";
        }

        /// <summary>The Name cell's choices for the row's prize type, keeping
        /// the name it holds.</summary>
        private void FillPrizeNames(DataGridViewRow row, string keep = null)
        {
            string type = row.Cells["Type"].Value as string ?? JourneyPrize.Item;
            IEnumerable<string> names;
            switch (type)
            {
                case JourneyPrize.Currency: names = context.Currencies; break;
                case JourneyPrize.Unlock: names = context.Unlocks; break;
                case JourneyPrize.CardPack: names = context.CardPacks; break;
                default: names = context.Items; break;
            }
            var cell = (DataGridViewComboBoxCell)row.Cells["PrizeName"];
            string current = keep ?? cell.Value as string ?? "";
            cell.Items.Clear();
            cell.Items.Add("");
            foreach (var name in names ?? Enumerable.Empty<string>())
                if (!string.IsNullOrEmpty(name) && !cell.Items.Contains(name))
                    cell.Items.Add(name);
            if (!cell.Items.Contains(current))
            {
                if (keep != null) cell.Items.Add(current);
                else current = "";
            }
            bool wasFilling = filling;
            filling = true;
            cell.Value = current;
            filling = wasFilling;
        }

        /// <summary>The prizes grid into the selected round. A row without a
        /// name is not a prize yet.</summary>
        private void SyncPrizes()
        {
            if (filling || !(tree.SelectedNode?.Tag is JourneyRound round)) return;
            var prizes = new List<JourneyPrize>();
            foreach (DataGridViewRow row in dgvPrizes.Rows)
            {
                if (row.IsNewRow) continue;
                string name = row.Cells["PrizeName"].Value as string ?? "";
                if (name == "") continue;
                int.TryParse(row.Cells["Amount"].Value?.ToString(), out int amount);
                if (!int.TryParse(row.Cells["Chance"].Value?.ToString(), out int chance)) chance = 100;
                prizes.Add(new JourneyPrize
                {
                    Type = row.Cells["Type"].Value as string ?? JourneyPrize.Item,
                    Name = name,
                    Amount = Math.Max(1, amount),
                    Chance = Math.Max(0, Math.Min(100, chance))
                });
            }
            round.Prizes = prizes;
            RefreshNode(tree.SelectedNode);
        }

        private void LoadPet(RoundPet rp)
        {
            var pet = FindPet(rp);
            lblPetName.Text = rp.Name + "  (version " + rp.Version + ")";
            if (pet == null)
            {
                lblPetStats.Text = "Not in monster.json: the game has no stats or sprites for it. Add it on the Pet tab (Availability Unobtainable if it cannot be raised), or remove it.";
                lblPetStats.ForeColor = Color.Red;
            }
            else
            {
                lblPetStats.Text = "Its own: " + Stages.Name(pet.Stage) + ", " + AttributeName(pet.Attribute)
                    + ", power " + pet.Power + ", hp " + pet.Hp
                    + ", attacks " + pet.AtkMain + "/" + pet.AtkAlt
                    + (string.IsNullOrEmpty(pet.Availability) ? "" : ", " + pet.Availability) + ".";
                lblPetStats.ForeColor = SystemColors.ControlText;
            }
            pbPet.Image?.Dispose();
            pbPet.Image = null;
            try { pbPet.Image = PetUtils.LoadSinglePetSprite(rp.Name, context.ModulePath, context.Module); }
            catch { }

            cmbDevice.Items.Clear();
            cmbDevice.Items.Add(new JourneyData.Choice { Key = "", Text = "(any device)" });
            foreach (var device in (context.Devices ?? new List<DeviceDefinition>()).OrderBy(d => d.DeviceVersion))
            {
                string key = device.DeviceVersion.ToString();
                if (cmbDevice.Items.Cast<JourneyData.Choice>().Any(c => c.Key == key)) continue;
                cmbDevice.Items.Add(new JourneyData.Choice { Key = key, Text = key + " - " + device.Name });
            }
            JourneyData.SelectKey(cmbDevice, rp.DeviceVersion?.ToString() ?? "", key => key + " (no device has it)");

            chkPower.Checked = rp.Power.HasValue;
            numPower.Enabled = rp.Power.HasValue;
            SetValue(numPower, rp.Power ?? pet?.Power ?? 0);
            int? defaultHp = JourneyData.DefaultHp(protocol, pet);
            lblHpDefault.Text = defaultHp.HasValue ? "default " + defaultHp.Value : "no default";
            chkHp.Checked = rp.Hp.HasValue;
            numHp.Enabled = rp.Hp.HasValue;
            SetValue(numHp, rp.Hp ?? defaultHp ?? 0);
            chkHandicap.Checked = rp.Handicap.HasValue;
            numHandicap.Enabled = rp.Handicap.HasValue;
            SetValue(numHandicap, rp.Handicap ?? 0);
            chkExperience.Checked = rp.Experience.HasValue;
            numExperience.Enabled = rp.Experience.HasValue;
            SetValue(numExperience, rp.Experience ?? 0);
            txtPattern.Text = string.Join(",", rp.AttackPattern);
            chkFriend.Checked = rp.Friend;
            chkFriendChance.Checked = rp.FriendChance.HasValue;
            numFriendChance.Enabled = rp.FriendChance.HasValue;
            SetValue(numFriendChance, rp.FriendChance ?? 100);
            txtFriends.Text = rp.Friends == null ? "" : string.Join(", ", rp.Friends);
            UpdateHpColour(rp, pet);
        }

        private static string AttributeName(string attribute)
        {
            switch (attribute)
            {
                case "Va": return "Vaccine";
                case "Da": return "Data";
                case "Vi": return "Virus";
                case "Fr": return "Free";
                case "":
                case null: return "no attribute";
                default: return attribute;
            }
        }

        private void UpdateHpColour(RoundPet rp, Pet pet)
        {
            numHp.BackColor = HpDiffers(rp, pet) ? Color.Yellow : SystemColors.Window;
        }

        /// <summary>The pet panel into the selected round pet.</summary>
        private void CommitPet()
        {
            if (filling || !(tree.SelectedNode?.Tag is RoundPet rp)) return;
            string device = JourneyData.SelectedKey(cmbDevice);
            rp.DeviceVersion = int.TryParse(device, out int dv) ? (int?)dv : null;
            rp.Power = chkPower.Checked ? (int?)numPower.Value : null;
            rp.Hp = chkHp.Checked ? (int?)numHp.Value : null;
            rp.Handicap = chkHandicap.Checked ? (int?)numHandicap.Value : null;
            rp.Experience = chkExperience.Checked ? (int?)numExperience.Value : null;
            var shots = new List<int>();
            foreach (var part in txtPattern.Text.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries))
                if (int.TryParse(part.Trim(), out int shot))
                    shots.Add(shot);
            rp.AttackPattern = shots;
            rp.Friend = chkFriend.Checked;
            rp.FriendChance = chkFriendChance.Checked ? (int?)numFriendChance.Value : null;
            var made = new List<string>();
            foreach (var part in txtFriends.Text.Split(','))
                if (part.Trim().Length > 0) made.Add(part.Trim());
            rp.Friends = made.Count > 0 ? made : null;
            UpdateHpColour(rp, FindPet(rp));
            RefreshNode(tree.SelectedNode);
        }

        #endregion

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                spriteCts?.Cancel();
                pbPet?.Image?.Dispose();
                tips.Dispose();
                petImages?.Dispose();
                foreach (var img in thumbs) img.Dispose();
                thumbs.Clear();
            }
            base.Dispose(disposing);
        }
    }
}
