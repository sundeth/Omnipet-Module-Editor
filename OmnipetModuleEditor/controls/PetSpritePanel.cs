using OmnipetModuleEditor.Models;
using OmnipetModuleEditor.Utils;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Windows.Forms;

namespace OmnipetModuleEditor.Controls
{
    /// <summary>
    /// Panel that displays pet sprites and action buttons (Download, Import, Refresh).
    /// Handles sprite display and related actions for a pet.
    /// </summary>
    public class PetSpritePanel : UserControl
    {
        // Sprite display boxes
        private readonly List<PictureBox> spriteBoxes = new List<PictureBox>();
        private PictureBox portraitBox;

        // Action buttons
        private readonly Button btnDownload;
        private readonly Button btnImport;
        private readonly Button btnRefresh;

        // Animate toggle: each box plays the animation its frame belongs to
        private readonly CheckBox chkAnimate;
        private readonly System.Windows.Forms.Timer animationTimer;
        private readonly ToolTip toolTip = new ToolTip();
        private List<Image> currentSprites;
        private Image mirroredNope;
        private int animationPhase;

        /// <summary>
        /// The frames each box plays when animated, as the game's Animation table
        /// (models/animation.py) draws them: IDLE, TRAIN, ATK, EAT and NAP alternate
        /// their pair, HAPPY and ANGRY alternate with IDLE1, SICK and LOSE with ANGRY.
        /// Each box starts on its own frame. NOPE keeps its frame and turns around
        /// every second, as the game's pet does.
        /// </summary>
        private static readonly int[][] AnimationFrames =
        {
            new[] { 0, 1 }, new[] { 1, 0 }, new[] { 2, 0 }, new[] { 3, 0 },
            new[] { 4, 5 }, new[] { 5, 4 }, new[] { 6, 7 }, new[] { 7, 6 },
            new[] { 8, 9 }, new[] { 9, 8 }, new[] { 10 }, new[] { 11, 12 },
            new[] { 12, 11 }, new[] { 13, 3 }, new[] { 14, 3 }
        };
        private const int NopeFrame = 10;
        // Pairs change every phase, NOPE turns every two; 8 for the `_kun` idle, 10 for a card egg's hatching
        private const int AnimationPhases = 40;
        private const int AnimationIntervalMs = 500; // the game shows a frame for about half a second

        private const string DmcAnimateTip =
            "Play each frame's animation as the game does: IDLE, TRAIN, ATK, EAT and NAP alternate their pair, " +
            "HAPPY and ANGRY alternate with IDLE1, SICK and LOSE with ANGRY, NOPE turns around.\n" +
            "A missing frame shows empty.";

        // The Digimon (`_dmc`) view: frames 0-14 and the special (15).
        private readonly TableLayoutPanel dmcLayout;

        // The view of a device's own format (OwnFormat: the DinoKun's `_kun`,
        // the Tamagotchis' `_chi`) or of a Vital Bracelet card's set, which no
        // module names (VbFormat.Own): each frame drawn at its own size, whole
        // pixels (never squeezed into a square), captioned with its pose.
        // Built the first time such a module's pet is shown; Import, Refresh
        // and Animate move into it.
        private const int OwnCaptionHeight = 14;
        private TableLayoutPanel ownLayout;
        private TableLayoutPanel ownButtons;
        private FlowLayoutPanel ownFrames;
        private Font ownCaptionFont;
        private readonly List<PictureBox> ownBoxes = new List<PictureBox>();
        private readonly List<Label> ownCaptions = new List<Label>();
        private OwnFormat ownBuilt;     // the format the boxes were made for
        private int[][] ownPlay;        // each box's frames when animated
        private OwnFormat own;          // the format shown; null: the Digimon view
        private PictureBox ownPortrait; // a card's splash, in a column of its own
        private const int OwnPortraitWidth = 76;

        /// <summary>
        /// The current pet whose sprites are being displayed.
        /// </summary>
        public Pet CurrentPet { get; set; }

        /// <summary>
        /// The current module context.
        /// </summary>
        public Module CurrentModule { get; set; }

        /// <summary>
        /// The path to the module directory.
        /// </summary>
        public string ModulePath { get; set; }

        /// <summary>
        /// Initializes a new instance of the <see cref="PetSpritePanel"/> class.
        /// </summary>
        public PetSpritePanel()
        {
            var layout = dmcLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 10,
                RowCount = 4,
                AutoSize = true
            };

            // Set up columns (8 sprite columns + 2 for double-width special + 1 button column)
            for (int i = 0; i < 10; i++)
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 52F));

            // Set up rows (alternating sprite rows at 48px and label rows at 20px)
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F)); // Row 0: First sprite row
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 20F)); // Row 1: First label row
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F)); // Row 2: Second sprite row
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 20F)); // Row 3: Second label row

            string[] spriteLabels = new[]
            {
                "IDLE1", "IDLE2", "HAPPY", "ANGRY",
                "TRAIN1", "TRAIN2", "ATK1", "ATK2",
                "EAT1", "EAT2", "NOPE", "NAP1",
                "NAP2", "SICK", "LOSE"
            };

            // First row: 8 sprites (IDLE1 through ATK2)
            for (int i = 0; i < 8; i++)
            {
                var pb = CreateSpriteBox();
                layout.Controls.Add(pb, i, 0);
                spriteBoxes.Add(pb);

                var lbl = CreateSpriteLabel(spriteLabels[i]);
                layout.Controls.Add(lbl, i, 1);
            }

            // Add Download button after ATK2 (column 8, row 0)
            btnDownload = new Button
            {
                Text = Properties.Resources.Button_Download ?? "Download",
                Width = 48,
                Height = 48,
                Margin = new Padding(2),
                Font = new Font(FontFamily.GenericSansSerif, 6.5f, FontStyle.Regular)
            };
            layout.Controls.Add(btnDownload, 8, 0);

            // Add Import button after Download (column 9, row 0)
            btnImport = new Button
            {
                Text = Properties.Resources.Button_Import ?? "Import",
                Width = 48,
                Height = 48,
                Margin = new Padding(2),
                Font = new Font(FontFamily.GenericSansSerif, 6.5f, FontStyle.Regular)
            };
            layout.Controls.Add(btnImport, 9, 0);

            // Animate toggle under Download and Import (row 1, columns 8-9)
            chkAnimate = new CheckBox
            {
                Text = "Animate",
                AutoSize = false,
                Dock = DockStyle.Fill,
                Margin = new Padding(4, 0, 0, 0),
                Font = new Font(FontFamily.GenericSansSerif, 7, FontStyle.Regular)
            };
            layout.Controls.Add(chkAnimate, 8, 1);
            layout.SetColumnSpan(chkAnimate, 2);
            toolTip.SetToolTip(chkAnimate, DmcAnimateTip);

            animationTimer = new System.Windows.Forms.Timer { Interval = AnimationIntervalMs };
            animationTimer.Tick += AnimationTimer_Tick;
            chkAnimate.CheckedChanged += ChkAnimate_CheckedChanged;

            // Second row: 7 sprites (EAT1 through LOSE)
            for (int i = 0; i < 7; i++)
            {
                var pb = CreateSpriteBox();
                layout.Controls.Add(pb, i, 2);
                spriteBoxes.Add(pb);

                var lbl = CreateSpriteLabel(spriteLabels[8 + i]);
                layout.Controls.Add(lbl, i, 3);
            }

            // Add PORTRAIT/SPECIAL box (double width, spanning columns 7-8)
            portraitBox = new PictureBox
            {
                Width = 104, // Double width (48*2 + margin)
                Height = 48,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                SizeMode = PictureBoxSizeMode.Zoom,
                Margin = new Padding(2),
                Cursor = Cursors.Hand
            };
            portraitBox.Click += PortraitBox_Click;
            layout.Controls.Add(portraitBox, 7, 2);
            layout.SetColumnSpan(portraitBox, 2);

            var portraitLabel = new Label
            {
                Text = "SPECIAL",
                TextAlign = ContentAlignment.TopCenter,
                Dock = DockStyle.Fill,
                AutoSize = false,
                Width = 104,
                Height = 16,
                Font = new Font(FontFamily.GenericSansSerif, 7, FontStyle.Regular)
            };
            layout.Controls.Add(portraitLabel, 7, 3);
            layout.SetColumnSpan(portraitLabel, 2);

            // Add Refresh button after SPECIAL (column 9, row 2)
            btnRefresh = new Button
            {
                Text = Properties.Resources.Button_Refresh ?? "Refresh",
                Width = 48,
                Height = 48,
                Margin = new Padding(2),
                Font = new Font(FontFamily.GenericSansSerif, 6.5f, FontStyle.Regular)
            };
            layout.Controls.Add(btnRefresh, 9, 2);

            this.Controls.Add(layout);

            // Button event handlers
            btnDownload.Click += BtnDownload_Click;
            btnImport.Click += BtnImport_Click;
            btnRefresh.Click += BtnRefresh_Click;
        }

        #region Sprite Display

        /// <summary>
        /// Sets the images for the sprite boxes.
        /// </summary>
        /// <param name="sprites">List of images to display.</param>
        public void SetSprites(List<Image> sprites)
        {
            currentSprites = sprites;
            animationPhase = 0;
            ShowFrames();
            mirroredNope?.Dispose(); // ShowFrames no longer shows it
            mirroredNope = null;

            // Set portrait image (frame 15); a set of a device's own format has none (its 15 is another pose)
            if (own == null && sprites != null && sprites.Count > 15)
            {
                portraitBox.Image = sprites[15];
            }
            else if (own != null && own.HasPortrait)
            {
                portraitBox.Image = null;
                ownPortrait.Image = FrameAt(own.FrameCount);
            }
            else
            {
                portraitBox.Image = null;
            }

            if (own != null)
                UpdateOwnCaptions();
        }

        /// <summary>
        /// Loads and displays the sprites for the current pet: the Digimon
        /// frames, or those of the module's own format (OwnFormat), or of the
        /// Vital Bracelet card's set the game would draw (VbFormat).
        /// </summary>
        public void RefreshSprites()
        {
            var card = CardSet();
            if (card != null)
            {
                SetOwnFormat(card.CardFormat.Own);
                SetSprites(SpriteUtils.ConvertSpritesToList(card.CardFrames, card.CardFormat.FrameCount));
                return;
            }
            SetOwnFormat(OwnFormat.Of(CurrentModule?.NameFormat));
            if (CurrentPet != null && CurrentModule != null && !string.IsNullOrEmpty(ModulePath))
            {
                int frames = own != null ? own.FrameCount : 16; // 16 includes the portrait
                var sprites = PetUtils.LoadPetSprites(ModulePath, CurrentModule, CurrentPet, frames);
                SetSprites(sprites);
            }
            else
            {
                SetSprites(null);
            }
        }

        /// <summary>The set the pet is drawn from when it is a Vital Bracelet
        /// card's (`_vb`, `_vbegg`), else null.</summary>
        private SpriteUtils.SpriteLoadResult CardSet()
        {
            if (CurrentPet == null || CurrentModule == null || string.IsNullOrEmpty(ModulePath))
                return null;
            string nameFormat = PetUtils.NameFormatOf(CurrentModule);
            string primary = SpriteUtils.NormalizeFormat(CurrentModule.PrimarySpriteFormat);
            string secondary = SpriteUtils.NormalizeFormat(CurrentModule.SecondarySpriteFormat);
            // Where the set is, first: most modules' are no cards, and are read once
            var found = SpriteUtils.FindSpriteLocation(CurrentPet.Name, ModulePath, nameFormat, primary, secondary);
            if (VbFormat.Of(found.LoadedPath) == null)
                return null;
            var loaded = SpriteUtils.LoadSprites(CurrentPet.Name, ModulePath, nameFormat, 16, primary, secondary);
            return loaded.CardFormat != null ? loaded : null;
        }

        /// <summary>
        /// Shows the view of a device's own format (<paramref name="format"/>)
        /// or, for null, the Digimon one, moving Import, Refresh and Animate
        /// along. The Download button (the Digimon sprite database) stays with
        /// the Digimon view.
        /// </summary>
        private void SetOwnFormat(OwnFormat format)
        {
            if (format != null)
                EnsureOwnView(format);
            if (ReferenceEquals(format, own))
                return;
            own = format;
            bool isOwn = own != null;

            SuspendLayout();
            if (isOwn)
            {
                ownButtons.Controls.Add(btnImport, 0, 0);
                ownButtons.Controls.Add(btnRefresh, 0, 1);
                ownButtons.Controls.Add(chkAnimate, 0, 2);
                ownButtons.SetColumnSpan(chkAnimate, 1);
            }
            else
            {
                dmcLayout.Controls.Add(btnImport, 9, 0);
                dmcLayout.Controls.Add(chkAnimate, 8, 1);
                dmcLayout.SetColumnSpan(chkAnimate, 2);
                dmcLayout.Controls.Add(btnRefresh, 9, 2);
            }
            // The hidden view lets go of the last pet's frames.
            foreach (var box in isOwn ? spriteBoxes : ownBoxes)
                box.Image = null;
            if (isOwn)
                portraitBox.Image = null;
            if (ownLayout != null)
            {
                bool portrait = isOwn && own.HasPortrait;
                ownPortrait.Image = null;
                ownPortrait.Visible = portrait;
                ownLayout.ColumnStyles[1].Width = portrait ? OwnPortraitWidth : 0F;
            }
            dmcLayout.Visible = !isOwn;
            if (ownLayout != null)
                ownLayout.Visible = isOwn;
            toolTip.SetToolTip(chkAnimate, isOwn ? own.AnimateTip : DmcAnimateTip);
            ResumeLayout(true);
            // Boxes just made are first laid out in the hidden view's size: again, or a
            // scroll bar they no longer need stays
            if (isOwn)
            {
                ownFrames.AutoScroll = false;
                ownFrames.AutoScroll = true;
            }
        }

        /// <summary>
        /// Builds the view of a device's own format: a box a frame, in rows
        /// that wrap to the panel's width (scrolling when they do not fit),
        /// and a column for the buttons. Another format gets boxes of its own.
        /// </summary>
        private void EnsureOwnView(OwnFormat format)
        {
            if (ownLayout == null)
                BuildOwnLayout();
            if (!ReferenceEquals(ownBuilt, format))
                BuildOwnBoxes(format);
        }

        private void BuildOwnLayout()
        {
            ownLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 3,
                RowCount = 1,
                Visible = false
            };
            ownLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            ownLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 0F)); // the portrait's, when there is one
            ownLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 64F));
            ownLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            // Rows wrap short of the vertical scroll bar's width, so a narrow
            // panel scrolls down only, never sideways too.
            ownFrames = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                WrapContents = true,
                Margin = new Padding(0),
                Padding = new Padding(0, 0, SystemInformation.VerticalScrollBarWidth, 0)
            };
            ownCaptionFont = new Font(FontFamily.GenericSansSerif, 7, FontStyle.Regular);

            ownButtons = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Margin = new Padding(0)
            };
            ownButtons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            ownButtons.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));
            ownButtons.RowStyles.Add(new RowStyle(SizeType.Absolute, 52F));
            ownButtons.RowStyles.Add(new RowStyle(SizeType.Absolute, 20F));

            ownLayout.Controls.Add(ownFrames, 0, 0);
            ownPortrait = new PictureBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                SizeMode = PictureBoxSizeMode.Zoom,
                Margin = new Padding(1, 0, 1, 2),
                Cursor = Cursors.Hand,
                Visible = false
            };
            ownPortrait.Click += PortraitBox_Click;
            toolTip.SetToolTip(ownPortrait, "12 splash: the card's portrait (80 x 160), shown in a battle's special attack.\nClick to replace it.");

            ownLayout.Controls.Add(ownPortrait, 1, 0);
            ownLayout.Controls.Add(ownButtons, 2, 0);
            Controls.Add(ownLayout);
        }

        /// <summary>A captioned box for each of <paramref name="format"/>'s
        /// frames, in place of the last format's.</summary>
        private void BuildOwnBoxes(OwnFormat format)
        {
            int boxWidth = format.MaxWidth + 2;     // the border around the frame
            int boxHeight = format.MaxHeight + 2;
            int cellWidth = boxWidth + 2;

            ownFrames.SuspendLayout();
            while (ownFrames.Controls.Count > 0)
                ownFrames.Controls[0].Dispose();    // leaves the panel as it goes
            ownBoxes.Clear();
            ownCaptions.Clear();
            for (int i = 0; i < format.FrameCount; i++)
            {
                var cell = new Panel
                {
                    Width = cellWidth,
                    Height = boxHeight + OwnCaptionHeight,
                    Margin = new Padding(1, 0, 1, 2)
                };
                var pb = new PictureBox
                {
                    Width = boxWidth,
                    Height = boxHeight,
                    Location = new Point((cellWidth - boxWidth) / 2, 0),
                    BackColor = Color.White,
                    BorderStyle = BorderStyle.FixedSingle,
                    SizeMode = PictureBoxSizeMode.CenterImage // drawn 1:1 at its own width, never scaled
                };
                var caption = new Label
                {
                    Text = format.Label(i),
                    TextAlign = ContentAlignment.TopCenter,
                    AutoSize = false,
                    Location = new Point(0, boxHeight),
                    Size = new Size(cellWidth, OwnCaptionHeight),
                    Font = ownCaptionFont
                };
                cell.Controls.Add(pb);
                cell.Controls.Add(caption);
                ownFrames.Controls.Add(cell);
                ownBoxes.Add(pb);
                ownCaptions.Add(caption);
            }
            ownPlay = Enumerable.Range(0, format.FrameCount).Select(format.PlayFrom).ToArray();
            ownBuilt = format;
            ownFrames.ResumeLayout(true);
        }

        /// <summary>
        /// Greys the captions of the frames the set lacks and says what each
        /// box shows: the frames its pose plays, or what the game shows in a
        /// missing one's place (OwnFormat, the game's PetFormat.complete).
        /// </summary>
        private void UpdateOwnCaptions()
        {
            bool loaded = currentSprites != null;
            int[] required = CurrentPet != null && CurrentPet.Stage == 0 ? own.RequiredEgg : own.Required;
            for (int i = 0; i < ownCaptions.Count; i++)
            {
                string pose = own.PoseOf(i);
                string tip;
                bool has = FrameAt(i) != null;
                if (!loaded || has)
                    tip = $"{own.Label(i)}: plays {string.Join(", ", own.OrderOf(i))}";
                else if (required.Contains(i))
                    tip = $"{own.Label(i)}: missing, a required frame";
                else if (own.StandIns != null)
                    tip = $"{own.Label(i)}: missing, the game shows {own.Label(StandIn(i))}";
                else if (own.Slots.First(s => s.Pose == pose).Frames.Any(f => FrameAt(f) != null))
                    tip = $"{own.Label(i)}: missing, the game repeats the frames of the pose the set has";
                else
                    tip = $"{own.Label(i)}: missing, the game shows {own.Fallback[pose]}"
                        + (own.Optional.Contains(pose) ? " (an optional pose)" : "");
                ownCaptions[i].ForeColor = !loaded || has ? SystemColors.ControlText
                    : required.Contains(i) ? Color.Firebrick : Color.Gray;
                toolTip.SetToolTip(ownCaptions[i], tip);
                toolTip.SetToolTip(ownBoxes[i], tip);
            }
        }

        /// <summary>The frame shown for <paramref name="index"/>: itself, or
        /// what stands in for it in a card's set that lacks it.</summary>
        private int StandIn(int index)
        {
            for (int steps = 0; steps < own.FrameCount && FrameAt(index) == null
                 && own.StandIns.TryGetValue(index, out int next); steps++)
                index = next;
            return index;
        }

        private Image FrameAt(int index)
        {
            return (currentSprites != null && index < currentSprites.Count) ? currentSprites[index] : null;
        }

        /// <summary>
        /// Shows each box's own frame, or with Animate on the frame its animation
        /// is at in the current phase.
        /// </summary>
        private void ShowFrames()
        {
            bool animate = chkAnimate.Checked;
            if (own != null)
            {
                // Each box plays its pose's order from its own frame; the phase
                // (AnimationPhases) is a whole number of every order's rounds.
                for (int i = 0; i < ownBoxes.Count; i++)
                {
                    int[] frames = ownPlay[i];
                    int shown = animate ? frames[animationPhase % frames.Length] : i;
                    Image frame = FrameAt(shown);
                    if (frame == null && animate && shown == own.StandInFrame)
                        frame = FrameAt(1); // the `_kun` idle without its wobble frame
                    if (frame == null && animate && own.StandIns != null && FrameAt(i) != null)
                        frame = FrameAt(StandIn(shown)); // the pose's other frame, as the game has it
                    if (!ReferenceEquals(ownBoxes[i].Image, frame))
                        ownBoxes[i].Image = frame;
                }
                return;
            }
            for (int i = 0; i < spriteBoxes.Count; i++)
            {
                Image image;
                if (!animate)
                    image = FrameAt(i);
                else if (i == NopeFrame)
                    image = (animationPhase / 2) % 2 == 1 ? MirroredNope() : FrameAt(i);
                else
                {
                    int[] frames = AnimationFrames[i];
                    image = FrameAt(frames[animationPhase % frames.Length]);
                }
                if (!ReferenceEquals(spriteBoxes[i].Image, image))
                    spriteBoxes[i].Image = image;
            }
        }

        /// <summary>
        /// NOPE drawn facing the other way, made once per pet.
        /// </summary>
        private Image MirroredNope()
        {
            if (mirroredNope == null)
            {
                var source = FrameAt(NopeFrame);
                if (source == null)
                    return null;
                var copy = new Bitmap(source);
                copy.RotateFlip(RotateFlipType.RotateNoneFlipX);
                mirroredNope = copy;
            }
            return mirroredNope;
        }

        private void ChkAnimate_CheckedChanged(object sender, EventArgs e)
        {
            animationPhase = 0;
            animationTimer.Enabled = chkAnimate.Checked;
            ShowFrames();
        }

        private void AnimationTimer_Tick(object sender, EventArgs e)
        {
            if (!Visible)
                return; // another tab is in front
            animationPhase = (animationPhase + 1) % AnimationPhases;
            ShowFrames();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                animationTimer.Dispose();
                toolTip.Dispose();
                if (spriteBoxes.Count > NopeFrame && ReferenceEquals(spriteBoxes[NopeFrame].Image, mirroredNope))
                    spriteBoxes[NopeFrame].Image = null;
                mirroredNope?.Dispose();
                mirroredNope = null;
            }
            base.Dispose(disposing);
        }

        #endregion

        #region Button Event Handlers

        private void BtnDownload_Click(object sender, EventArgs e)
        {
            if (CurrentPet != null && !string.IsNullOrWhiteSpace(CurrentPet.Name))
            {
                try
                {
                    Clipboard.SetText(CurrentPet.Name);
                }
                catch
                {
                    MessageBox.Show(Properties.Resources.CouldNotCopyName ?? "Could not copy the name to the clipboard.",
                        Properties.Resources.Error ?? "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "https://dmc-sprite-database.vercel.app/",
                    UseShellExecute = true
                });
            }
            catch
            {
                MessageBox.Show(Properties.Resources.CouldNotOpenBrowser ?? "Could not open the browser.",
                    Properties.Resources.Error ?? "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnImport_Click(object sender, EventArgs e)
        {
            if (CurrentPet == null || CurrentModule == null || string.IsNullOrWhiteSpace(CurrentPet.Name) || string.IsNullOrWhiteSpace(ModulePath))
            {
                MessageBox.Show(Properties.Resources.ImportSpritesSelectPet ?? "Select a valid pet to import sprites.",
                    Properties.Resources.Warning ?? "Warning", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // The module's own name format ("$_dmc", or a device's own: OwnFormat)
            string setName = SpriteUtils.GetSpriteName(CurrentPet.Name, PetUtils.NameFormatOf(CurrentModule));
            string zipName = setName + ".zip";

            string downloads = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string downloadsFolder = Path.Combine(downloads, "Downloads");
            string zipPath = Path.Combine(downloadsFolder, zipName);

            // A Vital Bracelet card's set (`_vb`, `_vbegg`) goes before a `_dmc`
            // one, as in the HD library: only where the module draws HD
            bool drawsHd = new[] { CurrentModule.PrimarySpriteFormat, CurrentModule.SecondarySpriteFormat }
                .Any(f => SpriteUtils.NormalizeFormat(f) == "HD");
            var cardSet = VbFormat.SetNames(setName, SpriteUtils.GetFolderForFormat("HD"))
                .FirstOrDefault(s => drawsHd && s.Format != null && File.Exists(Path.Combine(downloadsFolder, s.Name + ".zip")));
            if (cardSet.Format != null)
            {
                zipName = cardSet.Name + ".zip";
                zipPath = Path.Combine(downloadsFolder, zipName);
            }

            if (!File.Exists(zipPath))
            {
                MessageBox.Show(
                    string.Format(Properties.Resources.ImportSpritesFileNotFound ?? "File not found: {0}", zipPath),
                    Properties.Resources.ImportSpritesTitle ?? "Import sprites",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var result = MessageBox.Show(
                string.Format(Properties.Resources.ImportSpritesConfirm ?? "Import sprites from \"{0}\" for this pet?\n\nThe zip file will be copied to the monsters folder.", zipName),
                Properties.Resources.ImportSpritesTitle ?? "Import sprites",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (result != DialogResult.Yes)
                return;

            // Determine which monsters folder to use based on primary sprite format
            string primaryFormat = cardSet.Format != null ? "HD" : SpriteUtils.NormalizeFormat(CurrentModule?.PrimarySpriteFormat);
            string monstersFolder = SpriteUtils.GetFolderForFormat(primaryFormat);
            string targetFolder = Path.Combine(ModulePath, monstersFolder);
            
            if (!Directory.Exists(targetFolder))
                Directory.CreateDirectory(targetFolder);

            // Copy the zip file to the appropriate monsters folder
            string destinationZipPath = Path.Combine(targetFolder, zipName);

            try
            {
                File.Copy(zipPath, destinationZipPath, true);

                MessageBox.Show(Properties.Resources.ImportSpritesSuccess ?? "Sprites imported successfully!",
                    Properties.Resources.ImportSpritesTitle ?? "Import sprites", MessageBoxButtons.OK, MessageBoxIcon.Information);

                RefreshSprites();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    string.Format(Properties.Resources.ImportSpritesError ?? "Error importing sprites: {0}", ex.Message),
                    Properties.Resources.Error ?? "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnRefresh_Click(object sender, EventArgs e)
        {
            RefreshSprites();
        }

        private void PortraitBox_Click(object sender, EventArgs e)
        {
            if (CurrentPet == null || CurrentModule == null || string.IsNullOrWhiteSpace(CurrentPet.Name) || string.IsNullOrWhiteSpace(ModulePath))
            {
                MessageBox.Show("Please select a valid pet before adding a portrait.",
                    "No Pet Selected", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using (var openFileDialog = new OpenFileDialog())
            {
                openFileDialog.Filter = "PNG Images|*.png";
                openFileDialog.Title = "Select Portrait Image";

                if (openFileDialog.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        // Load the selected image
                        Image portraitImage = Image.FromFile(openFileDialog.FileName);

                        // Find where the sprites are actually stored using the format-aware fallback logic
                        string primaryFormat = SpriteUtils.NormalizeFormat(CurrentModule?.PrimarySpriteFormat);
                        string secondaryFormat = SpriteUtils.NormalizeFormat(CurrentModule?.SecondarySpriteFormat);
                        string nameFormat = PetUtils.NameFormatOf(CurrentModule);
                        string spriteName = SpriteUtils.GetSpriteName(CurrentPet.Name, nameFormat);

                        var locationResult = SpriteUtils.FindSpriteLocation(CurrentPet.Name, ModulePath, nameFormat, primaryFormat, secondaryFormat);
                        string spriteLocation = locationResult.LoadedPath;

                        if (spriteLocation == null)
                        {
                            MessageBox.Show("Could not find existing sprites for this pet. Please import sprites first using the Import button.",
                                "Sprites Not Found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }

                        if (VbFormat.Of(spriteLocation) != null && portraitImage.Size != new Size(80, 160))
                        {
                            MessageBox.Show("A Vital Bracelet card's portrait must be 80 x 160 pixels.",
                                "Portrait size", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }

                        // Add portrait to the found location
                        bool success = AddPortraitToLocation(spriteLocation, openFileDialog.FileName);

                        if (success)
                        {
                            // Update the portrait box
                            if (own != null)
                                ownPortrait.Image = portraitImage;
                            else
                                portraitBox.Image = portraitImage;

                            MessageBox.Show("Portrait added successfully!",
                                "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        }
                        else
                        {
                            MessageBox.Show("Failed to add portrait to sprite location.",
                                "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Error adding portrait: {ex.Message}",
                            "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }
        }

        /// <summary>
        /// Adds a portrait (15.png) to the specified location (either a directory or zip file).
        /// </summary>
        private bool AddPortraitToLocation(string location, string portraitSourcePath)
        {
            try
            {
                if (Directory.Exists(location))
                {
                    // It's a directory - just copy the file
                    string destPath = Path.Combine(location, VbFormat.PortraitFile(location));
                    File.Copy(portraitSourcePath, destPath, true);
                    return true;
                }
                else if (File.Exists(location) && location.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    // It's a zip file - add/update the portrait inside
                    AddPortraitToZip(location, portraitSourcePath);
                    return true;
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        private void AddPortraitToZip(string zipPath, string portraitPath)
        {
            // Create a temporary file to store the modified zip
            string tempZipPath = Path.GetTempFileName();

            try
            {
                // Copy existing zip to temp location
                File.Copy(zipPath, tempZipPath, true);

                using (var zip = ZipFile.Open(tempZipPath, ZipArchiveMode.Update))
                {
                    // Remove existing 15.png if it exists
                    string portraitFile = VbFormat.PortraitFile(zipPath);
                    var existingEntry = zip.GetEntry(portraitFile);
                    if (existingEntry != null)
                    {
                        existingEntry.Delete();
                    }

                    // Add new portrait
                    zip.CreateEntryFromFile(portraitPath, portraitFile);
                }

                // Replace original zip with modified version
                File.Copy(tempZipPath, zipPath, true);
            }
            finally
            {
                // Clean up temp file
                if (File.Exists(tempZipPath))
                {
                    File.Delete(tempZipPath);
                }
            }
        }

        #endregion

        #region Helpers

        /// <summary>
        /// Creates a PictureBox for displaying a sprite.
        /// </summary>
        private static PictureBox CreateSpriteBox()
        {
            return new PictureBox
            {
                Width = 48,
                Height = 48,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle,
                SizeMode = PictureBoxSizeMode.Zoom,
                Margin = new Padding(2)
            };
        }

        /// <summary>
        /// Creates a label for a sprite box.
        /// </summary>
        private static Label CreateSpriteLabel(string text)
        {
            return new Label
            {
                Text = text,
                TextAlign = ContentAlignment.TopCenter,
                Dock = DockStyle.Fill,
                AutoSize = false,
                Width = 48,
                Height = 16,
                Font = new Font(FontFamily.GenericSansSerif, 7, FontStyle.Regular)
            };
        }

        #endregion
    }
}