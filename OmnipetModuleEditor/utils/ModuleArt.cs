using System;
using System.Drawing;
using System.IO;

namespace OmnipetModuleEditor.Utils
{
    /// <summary>
    /// The module's own pictures at the top of its folder, from Omnipet's UI
    /// rework 3.0 (utilities/claude/docs/module-art.md, installed 2026-11-24):
    /// the logo, the battle icon and the device icon, each at the one size the
    /// game draws. The game never resizes them, so a file of another size is
    /// drawn wrong; the Module tab, the report and Publish check it here.
    ///
    /// Flag.png is retired (2026-12-15): the game no longer reads it. The
    /// device cut out of its top right is now device_icon.png.
    /// </summary>
    public sealed class ModuleArt
    {
        /// <summary>The file name in the module folder.</summary>
        public string FileName { get; }

        /// <summary>The name the Module tab shows.</summary>
        public string Label { get; }

        /// <summary>The size the game draws the file at, in pixels.</summary>
        public Size Expected { get; }

        /// <summary>Where the game shows it, for tooltips and messages.</summary>
        public string Use { get; }

        public static readonly ModuleArt Logo = new ModuleArt("logo.png", "Logo", 384, 192,
            "The module's name as a title on a transparent canvas: the egg selection, the shop and the Omninet module list.");

        public static readonly ModuleArt BattleIcon = new ModuleArt("BattleIcon.png", "BattleIcon", 48, 48,
            "Square and opaque: the module's door in the egg selection, Adventure, the Digidex and the shop, and the button of a journey without an icon of its own.");

        public static readonly ModuleArt DeviceIcon = new ModuleArt("device_icon.png", "Device", 18, 18,
            "The device alone, transparent and centred, no text: the link, D-Com and Arena screens. Without it they draw a plain device.");

        /// <summary>The three, in the order the Module tab shows them.</summary>
        public static readonly ModuleArt[] All = { Logo, BattleIcon, DeviceIcon };

        /// <summary>The module flag the game no longer reads (2026-12-15).</summary>
        public const string RetiredFlag = "Flag.png";

        private ModuleArt(string fileName, string label, int width, int height, string use)
        {
            FileName = fileName;
            Label = label;
            Expected = new Size(width, height);
            Use = use;
        }

        public string PathIn(string modulePath)
        {
            return Path.Combine(modulePath ?? "", FileName);
        }

        public string ExpectedText
        {
            get { return Expected.Width + "x" + Expected.Height; }
        }

        /// <summary>A picture's size without keeping the file open: a PNG's
        /// header, any other image through GDI+. Null when it cannot be read.</summary>
        public static Size? ReadSize(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return null;
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    var head = new byte[24];
                    int read = stream.Read(head, 0, head.Length);
                    if (read == 24 && head[0] == 0x89 && head[1] == 0x50 && head[2] == 0x4E && head[3] == 0x47
                        && head[12] == 0x49 && head[13] == 0x48 && head[14] == 0x44 && head[15] == 0x52)
                    {
                        int width = (head[16] << 24) | (head[17] << 16) | (head[18] << 8) | head[19];
                        int height = (head[20] << 24) | (head[21] << 16) | (head[22] << 8) | head[23];
                        return new Size(width, height);
                    }
                    stream.Position = 0;
                    using (var image = Image.FromStream(stream, false, false))
                        return image.Size;
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>Null when the picture at <paramref name="path"/> is missing or
        /// the right size; otherwise what is wrong, e.g. "logo.png is 480x240;
        /// the game draws it at 384x192".</summary>
        public string SizeProblem(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return null;
            var size = ReadSize(path);
            if (size == null)
                return FileName + " cannot be read as a picture";
            if (size.Value == Expected)
                return null;
            return FileName + " is " + size.Value.Width + "x" + size.Value.Height
                + "; the game draws it at " + ExpectedText + " and never resizes it";
        }

        /// <summary>The module folder's own file's problem (see SizeProblem).</summary>
        public string ProblemIn(string modulePath)
        {
            return string.IsNullOrEmpty(modulePath) ? null : SizeProblem(PathIn(modulePath));
        }
    }
}
