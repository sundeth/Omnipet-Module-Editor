using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace OmnipetModuleEditor.Utils
{
    /// <summary>
    /// Diet groups (owner, 2026-12-18; the game's utils/evolution_rules.py,
    /// DIET_GROUPS): eight numbered groups a meal can count in, with no
    /// names. An item names its group (item.json diet_group), the game's
    /// standard Food counts as the module's diet_food_group, and a route asks
    /// for each group's least share of the grouped meals, as [[group,
    /// percent], ...]: diet over this form's meals, total_diet over the pet's
    /// life. Every view shows a group as a colour chip with its number on it,
    /// one palette for every module. The number keeps red and green apart for
    /// colour-blind readers (red also carries a white number, green a black
    /// one).
    /// </summary>
    public static class DietGroups
    {
        /// <summary>The groups are 1 to Count; 0 is none.</summary>
        public const int Count = 8;

        public const int ChipWidth = 22;
        public const int ChipHeight = 14;

        // 1 red, 2 green, 3 yellow, 4 blue, 5 purple, 6 orange, 7 cyan, 8 pink.
        // The red is a shade darker than (220, 60, 60), so it takes a white
        // number while the green takes a black one.
        private static readonly Color[] Palette =
        {
            Color.FromArgb(210, 50, 50),
            Color.FromArgb(60, 170, 80),
            Color.FromArgb(230, 200, 40),
            Color.FromArgb(60, 110, 220),
            Color.FromArgb(140, 80, 200),
            Color.FromArgb(240, 140, 40),
            Color.FromArgb(40, 190, 210),
            Color.FromArgb(240, 120, 180),
        };

        public static bool IsGroup(int group) => group >= 1 && group <= Count;

        /// <summary>The group's chip colour; a value outside 1-8 is grey.</summary>
        public static Color ColorOf(int group) => IsGroup(group) ? Palette[group - 1] : Color.Gainsboro;

        /// <summary>Black or white, whichever stands out more on
        /// <paramref name="back"/> (WCAG relative luminance and contrast).</summary>
        public static Color NumberColorOn(Color back)
        {
            double l = 0.2126 * Linear(back.R) + 0.7152 * Linear(back.G) + 0.0722 * Linear(back.B);
            // Contrast with black (l + 0.05) / 0.05 against white 1.05 / (l + 0.05).
            return (l + 0.05) * (l + 0.05) > 1.05 * 0.05 ? Color.Black : Color.White;
        }

        private static double Linear(byte channel)
        {
            double c = channel / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        /// <summary>Draws the group's chip in <paramref name="bounds"/>: a
        /// rounded box of its colour with its number on it, in bold.</summary>
        public static void DrawChip(Graphics g, Rectangle bounds, int group, Font font)
        {
            Color back = ColorOf(group);
            Color edge = Color.FromArgb(back.R * 3 / 4, back.G * 3 / 4, back.B * 3 / 4);
            var oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = RoundedRect(new Rectangle(bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1), 3))
            using (var brush = new SolidBrush(back))
            using (var pen = new Pen(edge))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }
            g.SmoothingMode = oldMode;
            using (var bold = new Font(font, FontStyle.Bold))
                TextRenderer.DrawText(g, group.ToString(), bold, bounds, NumberColorOn(back),
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                    | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }

        private static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>A drop-down of the groups as chips, with
        /// <paramref name="noneText"/> first for 0 (none) unless it is null.
        /// Its items are ints: read it with <see cref="Selected"/>, set it
        /// with <see cref="Select"/>.</summary>
        public static ComboBox MakePicker(string noneText = "None", int width = 80)
        {
            var combo = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 17,
                Width = width
            };
            if (noneText != null)
                combo.Items.Add(0);
            for (int group = 1; group <= Count; group++)
                combo.Items.Add(group);
            combo.SelectedIndex = 0;
            combo.DrawItem += (s, e) => DrawPickerItem(combo, e, noneText);
            return combo;
        }

        private static void DrawPickerItem(ComboBox combo, DrawItemEventArgs e, string noneText)
        {
            e.DrawBackground();
            if (e.Index >= 0 && e.Index < combo.Items.Count && combo.Items[e.Index] is int group)
            {
                bool selected = (e.State & DrawItemState.Selected) != 0;
                Color text = !combo.Enabled ? SystemColors.GrayText
                           : selected ? SystemColors.HighlightText : combo.ForeColor;
                var flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter
                          | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
                if (group == 0 && noneText != null)
                {
                    TextRenderer.DrawText(e.Graphics, noneText, e.Font, e.Bounds, text, flags);
                }
                else
                {
                    var chip = new Rectangle(e.Bounds.Left + 3, e.Bounds.Top + (e.Bounds.Height - ChipHeight) / 2,
                                             ChipWidth, ChipHeight);
                    DrawChip(e.Graphics, chip, group, e.Font);
                    // A value from the file that is no group: kept, and said.
                    if (!IsGroup(group))
                        TextRenderer.DrawText(e.Graphics, "not 1-8", e.Font,
                            Rectangle.FromLTRB(chip.Right + 4, e.Bounds.Top, e.Bounds.Right, e.Bounds.Bottom), text, flags);
                }
            }
            e.DrawFocusRectangle();
        }

        /// <summary>Selects <paramref name="group"/>. A value the list lacks
        /// (a group outside 1-8 in the file) is added, so saving keeps it;
        /// the one added for an earlier value goes.</summary>
        public static void Select(ComboBox combo, int group)
        {
            if (combo == null) return;
            for (int i = combo.Items.Count - 1; i >= 0; i--)
                if (combo.Items[i] is int other && other != group && !IsGroup(other) && other != 0)
                    combo.Items.RemoveAt(i);
            if (!combo.Items.Contains(group))
                combo.Items.Add(group);
            combo.SelectedItem = group;
        }

        /// <summary>The selected group, 0 for none.</summary>
        public static int Selected(ComboBox combo) => combo?.SelectedItem is int group ? group : 0;

        /// <summary>Whether a route's diet or total_diet asks for anything.</summary>
        public static bool HasPairs(int[][] pairs) => pairs != null && pairs.Length > 0;

        /// <summary>"1 ≥75%, 2 ≥10%": a route's diet or total_diet as text.</summary>
        public static string Describe(int[][] pairs, string separator = ", ")
        {
            if (pairs == null) return "";
            return string.Join(separator, pairs.Where(p => p != null).Select(p =>
                p.Length >= 2 ? $"{p[0]} ≥{p[1]}%" : "[" + string.Join(", ", p) + "]"));
        }

        /// <summary>A deep copy; null stays null.</summary>
        public static int[][] Clone(int[][] pairs)
            => pairs?.Select(p => p == null ? null : (int[])p.Clone()).ToArray();
    }

    /// <summary>
    /// A route's diet or total_diet (<see cref="DietGroups"/>): a row per
    /// [group, percent], the group as a chip and the least share of the
    /// grouped meals it must have, a Remove button on each row and Add below
    /// them. <see cref="Value"/> is null with no rows, so the key stays out
    /// of the file.
    /// </summary>
    public class DietPairsEditor : FlowLayoutPanel
    {
        private class Row
        {
            public FlowLayoutPanel Panel;
            public ComboBox Group;
            public NumericUpDown Percent;
        }

        private readonly List<Row> rows = new List<Row>();
        private readonly Button btnAdd;
        private bool filling;
        private ToolTip tip;
        private string tipText;

        /// <summary>A row was added, removed or changed (not by setting
        /// <see cref="Value"/>).</summary>
        public event EventHandler ValueChanged;

        public DietPairsEditor()
        {
            FlowDirection = FlowDirection.TopDown;
            WrapContents = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(0);
            btnAdd = new Button { Text = "Add", Size = new Size(75, 23), Margin = new Padding(0, 0, 0, 2) };
            btnAdd.Click += (s, e) =>
            {
                AddRow(NextGroup(), 50);
                OnValueChanged();
            };
            Controls.Add(btnAdd);
        }

        /// <summary>Gives every row, now and later, the tip.</summary>
        public void ShowTip(ToolTip toolTip, string text)
        {
            tip = toolTip;
            tipText = text;
            ApplyTip(this);
        }

        private void ApplyTip(Control control)
        {
            if (tip == null || string.IsNullOrEmpty(tipText)) return;
            tip.SetToolTip(control, tipText);
            foreach (Control child in control.Controls)
                ApplyTip(child);
        }

        public bool HasRows => rows.Count > 0;

        /// <summary>The rows as [[group, percent], ...], null with none.</summary>
        public int[][] Value
        {
            get
            {
                if (rows.Count == 0) return null;
                return rows.Select(r => new[] { DietGroups.Selected(r.Group), (int)r.Percent.Value }).ToArray();
            }
            set
            {
                filling = true;
                SuspendLayout();
                try
                {
                    foreach (var r in rows)
                        Controls.Remove(r.Panel);
                    rows.Clear();
                    foreach (var pair in value ?? new int[0][])
                        if (pair != null)
                            AddRow(pair.Length > 0 ? pair[0] : 0, pair.Length > 1 ? pair[1] : 0);
                }
                finally
                {
                    ResumeLayout();
                    filling = false;
                }
            }
        }

        /// <summary>The first group no row names yet.</summary>
        private int NextGroup()
        {
            for (int group = 1; group <= DietGroups.Count; group++)
                if (!rows.Any(r => DietGroups.Selected(r.Group) == group))
                    return group;
            return 1;
        }

        private void AddRow(int group, int percent)
        {
            var row = new Row
            {
                Panel = new FlowLayoutPanel
                {
                    FlowDirection = FlowDirection.LeftToRight,
                    WrapContents = false,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    Margin = new Padding(0, 0, 0, 2)
                },
                Group = DietGroups.MakePicker(null, 52),
                Percent = new NumericUpDown { Minimum = 0, Maximum = 100, Width = 50 }
            };
            DietGroups.Select(row.Group, group);
            row.Percent.Value = Math.Max(0, Math.Min(100, percent));
            row.Group.Margin = new Padding(0, 0, 4, 0);
            row.Percent.Margin = new Padding(0, 0, 0, 0);
            var unit = new Label
            {
                Text = "% or more",
                AutoSize = true,
                Margin = new Padding(2, 4, 6, 0)
            };
            var remove = new Button { Text = "Remove", Size = new Size(64, 23), Margin = new Padding(0) };
            row.Group.SelectedIndexChanged += (s, e) => OnValueChanged();
            row.Percent.ValueChanged += (s, e) => OnValueChanged();
            remove.Click += (s, e) =>
            {
                rows.Remove(row);
                Controls.Remove(row.Panel);
                OnValueChanged();
            };
            row.Panel.Controls.Add(row.Group);
            row.Panel.Controls.Add(row.Percent);
            row.Panel.Controls.Add(unit);
            row.Panel.Controls.Add(remove);
            rows.Add(row);
            Controls.Add(row.Panel);
            // Add stays under the rows.
            Controls.SetChildIndex(btnAdd, Controls.Count - 1);
            ApplyTip(row.Panel);
        }

        private void OnValueChanged()
        {
            if (!filling)
                ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
