using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace OmnipetModuleEditor.Utils
{
    /// <summary>
    /// Sprite loading utilities for pets and enemies with multi-format fallback support.
    /// Supports Color, Dot, and HD sprite formats with configurable priority order.
    /// </summary>
    public static class SpriteUtils
    {
        /// <summary>Every Digimon module's sprite name format, and the one a
        /// module without name_format uses.</summary>
        public const string DefaultNameFormat = "$_dmc";

        /// <summary>The name formats the Module tab offers: the Digimon frame
        /// set (frames 0-15) and the devices' own formats (OwnFormat: the
        /// DinoKun's 32 frames, the Tamagotchis' 22).</summary>
        public static readonly string[] NameFormats =
            new[] { DefaultNameFormat }.Concat(OwnFormat.All.Select(f => f.NameFormat)).ToArray();

        /// <summary>The module's name format, or the default when it has none.</summary>
        public static string NameFormatOrDefault(string nameFormat)
        {
            return string.IsNullOrEmpty(nameFormat) ? DefaultNameFormat : nameFormat;
        }

        /// <summary>Whether a module's sets are `_dmc` ones, the only sheets
        /// the Digimon Database holds (the game's sprite sync skips the others:
        /// sprite_sync_service._module_formats).</summary>
        public static bool IsDmcFormat(string nameFormat)
        {
            return NameFormatOrDefault(nameFormat).EndsWith("_dmc", StringComparison.Ordinal);
        }

        /// <summary>
        /// Maps a sprite format name to its folder name.
        /// </summary>
        private static readonly Dictionary<string, string> FormatFolders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Color", "monsters" },
            { "Dot", "monsters_dot" },
            { "HD", "monsters_hidef" }
        };

        /// <summary>
        /// All available sprite format names.
        /// </summary>
        public static readonly string[] AllFormats = { "Color", "Dot", "HD" };

        /// <summary>
        /// Result of a sprite load operation, including which format was found.
        /// </summary>
        public class SpriteLoadResult
        {
            public Dictionary<string, Image> Sprites { get; set; } = new Dictionary<string, Image>();
            /// <summary>The format that was successfully loaded (e.g. "Color", "Dot", "HD"), or null if nothing found.</summary>
            public string LoadedFormat { get; set; }
            /// <summary>The full path (directory or zip) from which sprites were loaded, or null.</summary>
            public string LoadedPath { get; set; }
            /// <summary>The Vital Bracelet card format of the set found (Sprites is
            /// then its `_dmc` view), or null.</summary>
            public VbFormat CardFormat { get; set; }
            /// <summary>The frames as a card's set numbers them, or null.</summary>
            public Dictionary<string, Image> CardFrames { get; set; }

            public bool HasSprites => Sprites.Count > 0;
        }

        /// <summary>
        /// Generate standardized sprite folder/zip name using module name_format.
        /// </summary>
        public static string GetSpriteName(string petName, string nameFormat = DefaultNameFormat)
        {
            if (string.IsNullOrEmpty(petName)) return "";
            if (string.IsNullOrEmpty(nameFormat)) nameFormat = DefaultNameFormat;
            return nameFormat.Replace("$", petName).Replace(":", "_");
        }

        /// <summary>
        /// Builds the ordered list of sprite formats to try: primary, secondary, then the remaining one.
        /// </summary>
        public static string[] GetFormatOrder(string primary, string secondary)
        {
            primary = NormalizeFormat(primary);
            secondary = NormalizeFormat(secondary);
            if (primary == secondary) secondary = null;

            var order = new List<string>(3);
            order.Add(primary);
            if (secondary != null) order.Add(secondary);
            foreach (var f in AllFormats)
                if (!order.Contains(f)) order.Add(f);
            return order.ToArray();
        }

        /// <summary>
        /// Normalizes a format string. Accepts display names like "Color (Default)" and maps to "Color".
        /// </summary>
        public static string NormalizeFormat(string format)
        {
            if (string.IsNullOrWhiteSpace(format)) return "Color";
            if (format.StartsWith("Color", StringComparison.OrdinalIgnoreCase)) return "Color";
            if (format.Equals("Dot", StringComparison.OrdinalIgnoreCase)) return "Dot";
            if (format.Equals("HD", StringComparison.OrdinalIgnoreCase)) return "HD";
            return "Color";
        }

        /// <summary>
        /// Returns the monsters folder name for a given format.
        /// </summary>
        public static string GetFolderForFormat(string format)
        {
            format = NormalizeFormat(format);
            return FormatFolders.TryGetValue(format, out var folder) ? folder : "monsters";
        }

        /// <summary>
        /// Loads sprites for a pet/enemy trying formats in priority order.
        /// For each format, tries: module dir ? module zip ? assets dir ? assets zip.
        /// </summary>
        public static SpriteLoadResult LoadSprites(string petName, string modulePath, string nameFormat,
            int maxFrames, string primaryFormat, string secondaryFormat)
        {
            if (string.IsNullOrEmpty(petName) || string.IsNullOrEmpty(modulePath))
                return new SpriteLoadResult();

            var spriteName = GetSpriteName(petName, nameFormat);
            var formatOrder = GetFormatOrder(primaryFormat, secondaryFormat);
            var gameRoot = Directory.GetParent(modulePath)?.Parent?.FullName;

            foreach (var format in formatOrder)
            {
                var folder = GetFolderForFormat(format);
                var result = TryLoadFromFolder(spriteName, modulePath, gameRoot, folder, maxFrames);
                if (result.HasSprites)
                {
                    result.LoadedFormat = format;
                    return result;
                }
            }

            return new SpriteLoadResult();
        }

        /// <summary>
        /// Loads sprites trying module dir, module zip, assets dir, assets zip for a specific folder.
        /// </summary>
        private static SpriteLoadResult TryLoadFromFolder(string spriteName, string modulePath, string gameRoot, string folder, int maxFrames)
        {
            foreach (var (path, format) in SetPlaces(spriteName, modulePath, gameRoot, folder))
            {
                // A `_vb` set is read whole (or its first frame), then shown as `_dmc` frames
                int frames = format == null || maxFrames <= 1 ? maxFrames : format.FrameCount;
                var sprites = path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
                    ? LoadSpritesFromZip(path, frames)
                    : LoadSpritesFromDirectory(path, frames);
                var cardFrames = format != null ? sprites : null;
                if (format != null)
                    sprites = format.ToDmc(sprites, maxFrames);
                if (sprites.Count > 0)
                    return new SpriteLoadResult { Sprites = sprites, LoadedPath = path, CardFormat = format, CardFrames = cardFrames };
            }
            return new SpriteLoadResult();
        }

        /// <summary>
        /// Where a set may be, in the game's order: the module's folder, then
        /// the shared one; in each the names VbFormat.SetNames gives, as a
        /// directory, then as a zip.
        /// </summary>
        private static IEnumerable<(string Path, VbFormat Format)> SetPlaces(string spriteName, string modulePath, string gameRoot, string folder)
        {
            var roots = new List<string> { Path.Combine(modulePath, folder) };
            if (!string.IsNullOrEmpty(gameRoot))
                roots.Add(Path.Combine(gameRoot, "assets", folder));
            foreach (var root in roots)
                foreach (var (name, format) in VbFormat.SetNames(spriteName, folder))
                {
                    yield return (Path.Combine(root, name), format);
                    yield return (Path.Combine(root, name + ".zip"), format);
                }
        }

        /// <summary>
        /// Finds the path (dir or zip) where sprites exist for a given pet, using the format priority order.
        /// Returns null if not found. Used to determine where to write new sprites (e.g. portrait upload).
        /// </summary>
        public static SpriteLoadResult FindSpriteLocation(string petName, string modulePath, string nameFormat,
            string primaryFormat, string secondaryFormat)
        {
            if (string.IsNullOrEmpty(petName) || string.IsNullOrEmpty(modulePath))
                return new SpriteLoadResult();

            var spriteName = GetSpriteName(petName, nameFormat);
            var formatOrder = GetFormatOrder(primaryFormat, secondaryFormat);
            var gameRoot = Directory.GetParent(modulePath)?.Parent?.FullName;

            foreach (var format in formatOrder)
            {
                var folder = GetFolderForFormat(format);
                var path = FindFirstExistingPath(spriteName, modulePath, gameRoot, folder);
                if (path != null)
                    return new SpriteLoadResult { LoadedFormat = format, LoadedPath = path };
            }

            return new SpriteLoadResult();
        }

        /// <summary>
        /// Every format's set for a pet: for each of Color, Dot and HD, where
        /// the loader would read that format's set (module dir, module zip,
        /// assets dir, assets zip), when there is one.
        /// </summary>
        public static List<(string Format, string Path)> FindSpriteSets(string petName, string modulePath, string nameFormat)
        {
            var sets = new List<(string, string)>();
            if (string.IsNullOrEmpty(petName) || string.IsNullOrEmpty(modulePath))
                return sets;

            var spriteName = GetSpriteName(petName, nameFormat);
            var gameRoot = Directory.GetParent(modulePath)?.Parent?.FullName;
            foreach (var format in AllFormats)
            {
                var path = FindFirstExistingPath(spriteName, modulePath, gameRoot, GetFolderForFormat(format));
                if (path != null)
                    sets.Add((format, path));
            }
            return sets;
        }

        /// <summary>
        /// The PNG frames of a set (a directory or a zip), by file name without
        /// extension ("0", "13", "0R"...), with each frame's size read from its
        /// PNG header (0 x 0 when unreadable). Nothing is decoded.
        /// </summary>
        public static List<(string Name, int Width, int Height)> ListSetFrames(string location)
        {
            var frames = new List<(string, int, int)>();
            try
            {
                if (Directory.Exists(location))
                {
                    foreach (var file in Directory.GetFiles(location, "*.png"))
                    {
                        using (var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                        {
                            var size = ReadPngSize(fs);
                            frames.Add((Path.GetFileNameWithoutExtension(file), size.Width, size.Height));
                        }
                    }
                }
                else if (File.Exists(location))
                {
                    using (var zip = new ZipArchive(File.OpenRead(location), ZipArchiveMode.Read))
                    {
                        foreach (var entry in zip.Entries)
                        {
                            if (!entry.Name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                            using (var s = entry.Open())
                            {
                                var size = ReadPngSize(s);
                                frames.Add((Path.GetFileNameWithoutExtension(entry.Name), size.Width, size.Height));
                            }
                        }
                    }
                }
            }
            catch { }
            return frames;
        }

        /// <summary>A PNG's width and height from its IHDR chunk (bytes 16-23).</summary>
        private static Size ReadPngSize(Stream stream)
        {
            var header = new byte[24];
            int read = 0;
            while (read < header.Length)
            {
                int n = stream.Read(header, read, header.Length - read);
                if (n <= 0) break;
                read += n;
            }
            if (read < header.Length || header[1] != (byte)'P' || header[2] != (byte)'N' || header[3] != (byte)'G')
                return Size.Empty;
            int w = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
            int h = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
            return new Size(w, h);
        }

        private static string FindFirstExistingPath(string spriteName, string modulePath, string gameRoot, string folder)
        {
            foreach (var (path, _) in SetPlaces(spriteName, modulePath, gameRoot, folder))
            {
                if (path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
                    ? File.Exists(path)
                    : Directory.Exists(path) && Directory.GetFiles(path, "*.png").Length > 0)
                    return path;
            }
            return null;
        }

        // --- Convenience methods used by existing code ---

        public static Dictionary<string, Image> LoadPetSprites(string petName, string modulePath,
            string nameFormat = DefaultNameFormat, int maxFrames = 20,
            string primaryFormat = "Color", string secondaryFormat = "HD")
        {
            return LoadSprites(petName, modulePath, nameFormat, maxFrames, primaryFormat, secondaryFormat).Sprites;
        }

        public static Image LoadSingleSprite(string petName, string modulePath,
            string nameFormat = DefaultNameFormat,
            string primaryFormat = "Color", string secondaryFormat = "HD")
        {
            var sprites = LoadSprites(petName, modulePath, nameFormat, 1, primaryFormat, secondaryFormat).Sprites;
            return sprites.ContainsKey("0") ? sprites["0"] : null;
        }

        /// <summary>
        /// The sprite as a size x size thumbnail. A square frame is scaled to
        /// fill it; a wider one (a `_kun` frame up to 57 x 48) keeps its
        /// proportions, centred, never squeezed into the square.
        /// </summary>
        public static Bitmap Thumbnail(Image sprite, int size)
        {
            if (sprite.Width == sprite.Height)
                return new Bitmap(sprite, size, size);
            var thumb = new Bitmap(size, size);
            float scale = Math.Min((float)size / sprite.Width, (float)size / sprite.Height);
            int w = Math.Max(1, (int)Math.Round(sprite.Width * scale));
            int h = Math.Max(1, (int)Math.Round(sprite.Height * scale));
            using (var g = Graphics.FromImage(thumb))
                g.DrawImage(sprite, (size - w) / 2, (size - h) / 2, w, h);
            return thumb;
        }

        /// <summary>
        /// Convert sprite dictionary to ordered list for compatibility with existing code.
        /// </summary>
        public static List<Image> ConvertSpritesToList(Dictionary<string, Image> spritesDict, int maxFrames = 20)
        {
            var spriteList = new List<Image>();
            for (int i = 0; i < maxFrames; i++)
            {
                spriteList.Add(spritesDict.ContainsKey(i.ToString()) ? spritesDict[i.ToString()] : null);
            }
            return spriteList;
        }

        // --- Low-level loaders ---

        private static Dictionary<string, Image> LoadSpritesFromDirectory(string spritePath, int maxFrames)
        {
            var sprites = new Dictionary<string, Image>();
            if (!Directory.Exists(spritePath)) return sprites;

            try
            {
                foreach (var filePath in Directory.GetFiles(spritePath, "*.png"))
                {
                    var name = Path.GetFileNameWithoutExtension(filePath);
                    if (int.TryParse(name, out var frameNum) && frameNum < maxFrames)
                    {
                        try
                        {
                            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                            {
                                sprites[name] = new Bitmap(Image.FromStream(fs));
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }

            return sprites;
        }

        private static Dictionary<string, Image> LoadSpritesFromZip(string zipPath, int maxFrames)
        {
            var sprites = new Dictionary<string, Image>();
            if (!File.Exists(zipPath)) return sprites;

            try
            {
                using (var zipFile = new ZipArchive(File.OpenRead(zipPath), ZipArchiveMode.Read))
                {
                    foreach (var entry in zipFile.Entries)
                    {
                        if (!entry.Name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                        var name = Path.GetFileNameWithoutExtension(entry.Name);
                        if (!int.TryParse(name, out var frameNum) || frameNum >= maxFrames) continue;

                        try
                        {
                            using (var entryStream = entry.Open())
                            using (var ms = new MemoryStream())
                            {
                                entryStream.CopyTo(ms);
                                ms.Position = 0;
                                sprites[name] = new Bitmap(Image.FromStream(ms));
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }

            return sprites;
        }
    }
}