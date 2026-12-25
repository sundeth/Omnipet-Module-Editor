using System;
using System.Drawing;
using System.Windows.Forms;

namespace OmnipetModuleEditor.Utils
{
    /// <summary>
    /// Keeps windows usable on small screens. The editor is DPI-unaware, so
    /// Windows gives it the screen divided by the scaling: 1366x768 at 125%
    /// is 1093x614, 1920x1080 at 150% is 1280x720, less the taskbar. A window
    /// fitted here can be resized and maximized, opens no larger than the
    /// working area and never has a minimum size larger than it; what no
    /// longer fits scrolls (<see cref="LayoutStandards"/>).
    /// </summary>
    public static class FormFit
    {
        /// <summary>A working area to fit to instead of the screen's. The
        /// layout crawler (utilities/claude/editor_layout) emulates small
        /// screens with it.</summary>
        public static Rectangle? WorkingAreaOverride { get; set; }

        /// <summary>The working area of the screen the window opens on.</summary>
        public static Rectangle WorkingArea(Form form)
        {
            return WorkingAreaOverride ?? Screen.FromControl(form).WorkingArea;
        }

        /// <summary>Makes the window resizable down to <paramref name="minimum"/>
        /// and fits it to the working area when it opens.</summary>
        public static void Sizable(Form form, Size minimum)
        {
            form.FormBorderStyle = FormBorderStyle.Sizable;
            form.MaximizeBox = true;
            form.SizeGripStyle = SizeGripStyle.Auto;
            form.MinimumSize = minimum;
            form.Load += (s, e) => Fit(form);
        }

        /// <summary>Fits an already resizable window to the working area when it opens.</summary>
        public static void FitOnLoad(Form form)
        {
            form.Load += (s, e) => Fit(form);
        }

        /// <summary>Shrinks the window, and its minimum size, to the working
        /// area and keeps it on the screen. The start position was worked out
        /// for the old size, so a shrunk window is centred again.</summary>
        public static void Fit(Form form)
        {
            var area = WorkingArea(form);
            form.MinimumSize = new Size(Math.Min(form.MinimumSize.Width, area.Width),
                                        Math.Min(form.MinimumSize.Height, area.Height));
            bool shrunk = form.Width > area.Width || form.Height > area.Height;
            if (shrunk)
            {
                form.Size = new Size(Math.Min(form.Width, area.Width), Math.Min(form.Height, area.Height));
                if (form.StartPosition != FormStartPosition.Manual)
                    form.Location = new Point(area.X + (area.Width - form.Width) / 2,
                                              area.Y + (area.Height - form.Height) / 2);
            }
            form.Location = new Point(
                Math.Max(area.X, Math.Min(form.Left, area.Right - form.Width)),
                Math.Max(area.Y, Math.Min(form.Top, area.Bottom - form.Height)));
        }
    }
}
