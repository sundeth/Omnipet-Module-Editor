using System;
using System.Drawing;
using System.Windows.Forms;

namespace OmnipetModuleEditor.Utils
{
    /// <summary>
    /// Shared layout rules, so lists, their buttons and long field pages look
    /// and behave alike in every tab and dialog. The layout crawler
    /// (utilities/claude/editor_layout/run_layout.ps1) checks them.
    /// </summary>
    public static class LayoutStandards
    {
        /// <summary>Between a list and the row of buttons under it.</summary>
        public const int ListButtonGap = 6;
        /// <summary>Between two buttons of a row.</summary>
        public const int ButtonSpacing = 6;
        /// <summary>A command button: 75x23, wider when its text needs it.</summary>
        public const int ButtonHeight = 23;
        public const int ButtonMinWidth = 75;

        /// <summary>
        /// The row of buttons under a list (Add, Remove, Move Up...): flush
        /// with the list's left edge, <see cref="ListButtonGap"/> below it,
        /// standard buttons <see cref="ButtonSpacing"/> apart. The row sizes
        /// itself and wraps when its column is narrower than the buttons.
        /// Put it in the cell (TableLayoutPanel, AutoSize row) or flow right
        /// under <paramref name="list"/>: its margins complete the list's.
        /// </summary>
        public static FlowLayoutPanel ListButtonRow(Control list, params Button[] buttons)
        {
            var row = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Margin = new Padding(list.Margin.Left, Math.Max(0, ListButtonGap - list.Margin.Bottom), list.Margin.Right, 0),
                Padding = Padding.Empty
            };
            foreach (var b in buttons)
            {
                StyleButton(b);
                row.Controls.Add(b);
            }
            // A list box keeps a whole number of lines by default and ends
            // short of its cell, which moved the row down by up to a line.
            if (list is ListBox box)
                box.IntegralHeight = false;
            // The row ends at its last button, so it fits where the buttons do.
            if (buttons.Length > 0)
                buttons[buttons.Length - 1].Margin = new Padding(0, 0, 0, ButtonSpacing);
            return row;
        }

        /// <summary>
        /// A list with its button row under it, as one control that fills
        /// its parent (for a list that was docked): the list takes the height
        /// the row leaves.
        /// </summary>
        public static TableLayoutPanel ListWithButtons(Control list, params Button[] buttons)
        {
            var panel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            list.Dock = DockStyle.Fill;
            list.Margin = Padding.Empty;
            panel.Controls.Add(list, 0, 0);
            panel.Controls.Add(ListButtonRow(list, buttons), 0, 1);
            return panel;
        }

        /// <summary>Gives a button the standard size and row margins.</summary>
        public static void StyleButton(Button b)
        {
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowOnly;
            b.MinimumSize = new Size(ButtonMinWidth, ButtonHeight);
            b.Size = new Size(ButtonMinWidth, ButtonHeight);
            b.Margin = new Padding(0, 0, ButtonSpacing, ButtonSpacing);
        }

        /// <summary>
        /// Puts content that can be taller than its page (a table of fields)
        /// in a scrolling panel, at least <paramref name="minWidth"/> wide.
        /// A TableLayoutPanel must not scroll itself: with AutoScroll, once
        /// scrolled to its end and hidden (another tab selected) it laid its
        /// rows out again from the scrolled position and its last rows fell
        /// outside the scroll range. A table is kept at least as wide as its
        /// columns' widest controls (<see cref="MinimumWidth"/>): narrower,
        /// the host scrolls sideways instead of cutting the last column.
        /// </summary>
        public static Panel ScrollHost(Control content, int minWidth = -1)
        {
            content.Dock = DockStyle.Top;
            content.AutoSize = true;
            var table = content as TableLayoutPanel;
            if (table != null)
            {
                table.AutoScroll = false;
                table.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            }
            var host = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                AutoScrollMinSize = new Size(Math.Max(0, minWidth), 0)
            };
            host.Controls.Add(content);
            if (minWidth < 0 && table != null)
            {
                host.Layout += (s, e) =>
                {
                    int width = MinimumWidth(table);
                    if (host.AutoScrollMinSize.Width != width)
                        host.AutoScrollMinSize = new Size(width, 0);
                };
            }
            return host;
        }

        /// <summary>
        /// The width a table needs to show each column's widest control
        /// (controls spanning columns aside): an absolute column's own width,
        /// otherwise the widest preferred width plus margins.
        /// </summary>
        public static int MinimumWidth(TableLayoutPanel table)
        {
            var widths = new int[table.ColumnCount];
            foreach (Control c in table.Controls)
            {
                var pos = table.GetPositionFromControl(c);
                if (pos.Column < 0 || pos.Column >= widths.Length || table.GetColumnSpan(c) > 1)
                    continue;
                int width = (c.AutoSize || c.Dock == DockStyle.Fill ? c.GetPreferredSize(Size.Empty).Width : c.Width)
                            + c.Margin.Horizontal;
                widths[pos.Column] = Math.Max(widths[pos.Column], width);
            }
            for (int i = 0; i < widths.Length && i < table.ColumnStyles.Count; i++)
                if (table.ColumnStyles[i].SizeType == SizeType.Absolute)
                    widths[i] = (int)table.ColumnStyles[i].Width;
            int total = table.Padding.Horizontal;
            foreach (int w in widths) total += w;
            return total;
        }

        /// <summary>
        /// Puts content that fills its space (a table whose grid stretches)
        /// in a panel that scrolls when the space is smaller than
        /// <paramref name="minimum"/>: the content keeps that size instead of
        /// squeezing its rows over each other.
        /// </summary>
        public static Panel ScrollFill(Control content, Size minimum)
        {
            content.Dock = DockStyle.Fill;
            var host = new Panel { Dock = DockStyle.Fill, AutoScroll = true, AutoScrollMinSize = minimum };
            host.Controls.Add(content);
            return host;
        }

        /// <summary>
        /// Lets a page scroll when it is smaller than the size its layout
        /// needs (<paramref name="minimum"/>): below that size the content
        /// keeps its layout and the page shows scroll bars.
        /// </summary>
        public static void ScrollBelow(ScrollableControl page, Size minimum)
        {
            page.AutoScroll = true;
            page.AutoScrollMinSize = minimum;
        }
    }
}
