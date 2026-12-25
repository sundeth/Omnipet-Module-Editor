using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

namespace OmnipetModuleEditor.Utils
{
    /// <summary>
    /// The `_vb` and `_vbegg` sprite sets: a Vital Bracelet card's own frames
    /// (owner, 2026-12-22). No module names them: name_format stays "$_dmc",
    /// and where the HD library (monsters_hidef, the module's or the shared
    /// one) has a `_vb` set beside a `_dmc` one, the `_vb` one is drawn. The
    /// Pets tab's sprite panel shows a set's own frames (<see cref="Own"/>);
    /// every other view the `_dmc` frames they stand for. The game's src/utils/vb_format.py is the
    /// authority: this mirrors its tables.
    /// </summary>
    public sealed class VbFormat
    {
        /// <summary>The end of the set's name.</summary>
        public string Suffix { get; private set; }
        /// <summary>How many frames a set has, its splash included.</summary>
        public int FrameCount { get; private set; }
        /// <summary>`_dmc` frame -> the set's frame shown for it.</summary>
        private Dictionary<int, int> dmc;
        /// <summary>A frame -> the one shown when the set lacks it.</summary>
        private Dictionary<int, int> standIns;

        /// <summary>The set's own frames by pose, for the sprite panel (12,
        /// the splash, is its portrait box).</summary>
        public OwnFormat Own { get; private set; }

        /// <summary>A Digimon: 0-11 the card's poses, 12 its splash.</summary>
        public static readonly VbFormat Pet = new VbFormat
        {
            Suffix = "_vb",
            FrameCount = 13,
            dmc = new Dictionary<int, int>
            {
                { 0, 0 }, { 1, 1 }, { 2, 8 }, { 3, 10 }, { 4, 0 }, { 5, 10 }, { 6, 0 }, { 7, 10 },
                { 8, 0 }, { 9, 8 }, { 10, 11 }, { 11, 9 }, { 12, 9 }, { 13, 9 }, { 14, 11 }, { 15, 12 },
            },
            standIns = new Dictionary<int, int>
            {
                { 0, 1 }, { 1, 0 }, { 2, 0 }, { 3, 0 }, { 4, 0 }, { 5, 1 }, { 6, 0 }, { 7, 1 },
                { 8, 1 }, { 9, 0 }, { 10, 1 }, { 11, 9 },
            },
            Own = View("_vb", 12, new[]
            {
                ("idle", new[] { 0, 1 }),
                ("walk", new[] { 2, 3 }),
                ("run", new[] { 4, 5 }),
                ("train", new[] { 6, 7 }),
                ("win", new[] { 8 }),
                ("down", new[] { 9 }),
                ("attack", new[] { 10 }),
                ("dodge", new[] { 11 }),
            },
            new Dictionary<string, int[]>
            {
                { "idle", new[] { 0, 1 } },
                { "walk", new[] { 2, 3 } },
                { "run", new[] { 4, 5 } },
                { "train", new[] { 6, 7 } },
                { "win", new[] { 8, 0 } },
                { "down", new[] { 9 } },
                { "attack", new[] { 10, 0 } },
                { "dodge", new[] { 11 } },
            },
            "Play each frame's pose as the game does (one frame every 0.5 s): idle, walk, run and train alternate " +
            "their two drawings, win and attack alternate with idle.\n" +
            "Eating is idle and win; refusing and losing the dodge; sleep and sickness down. The training " +
            "drawings show only in the Punch minigame.\nA missing frame shows empty."),
        };

        /// <summary>An egg: 0-1 the wobble, 2-6 the cracks, 7 the burst it hatches on.</summary>
        public static readonly VbFormat Egg = new VbFormat
        {
            Suffix = "_vbegg",
            FrameCount = 8,
            dmc = new Dictionary<int, int> { { 0, 0 }, { 1, 1 }, { 2, 7 } },
            standIns = new Dictionary<int, int>
            {
                { 0, 1 }, { 1, 0 }, { 2, 1 }, { 3, 2 }, { 4, 3 }, { 5, 4 }, { 6, 5 }, { 7, 6 },
            },
            Own = View("_vbegg", 8, new[]
            {
                ("idle", new[] { 0, 1 }),
                ("hatch", new[] { 2, 3, 4, 5, 6, 7 }),
            },
            new Dictionary<string, int[]>
            {
                { "idle", new[] { 0, 1 } },
                { "hatch", new[] { 2, 3, 2, 3, 4, 5, 4, 5, 6, 7 } },
            },
            "Play the egg as the game does (one frame every 0.5 s): it waits on 0 and 1, then hatches on " +
            "2, 3, 2, 3, 4, 5, 4, 5, 6, 7.\nA missing frame shows empty."),
        };

        /// <summary>The panel's table of a card's set; its stand-ins are this
        /// format's, given in the static constructor.</summary>
        private static OwnFormat View(string suffix, int frames, (string, int[])[] slots,
            Dictionary<string, int[]> poses, string tip)
        {
            return new OwnFormat
            {
                Suffix = suffix,
                Owner = "the Vital Bracelets'",
                FrameCount = frames,
                MaxWidth = 64,
                MaxHeight = 56,
                Slots = slots,
                Poses = poses,
                Fallback = new Dictionary<string, string>(),
                Optional = new string[0],
                Required = new[] { 0, 1 },
                RequiredEgg = new[] { 0, 1 },
                SpecialFrame = -1,
                AnimateTip = tip,
            };
        }

        static VbFormat()
        {
            foreach (var format in All)
                format.Own.StandIns = format.standIns;
            Pet.Own.HasPortrait = true;
        }

        public static readonly VbFormat[] All = { Pet, Egg };

        /// <summary>The set names looked for at each place, in order: in the
        /// HD library a `_dmc` name's `_vb` and `_vbegg` sets go first. The
        /// format is null for the set named as asked.</summary>
        public static IEnumerable<(string Name, VbFormat Format)> SetNames(string spriteName, string folder)
        {
            const string dmcTail = "_dmc";
            if (folder == "monsters_hidef" && spriteName.EndsWith(dmcTail, StringComparison.Ordinal))
            {
                string stem = spriteName.Substring(0, spriteName.Length - dmcTail.Length);
                foreach (var format in All)
                    yield return (stem + format.Suffix, format);
            }
            yield return (spriteName, null);
        }

        /// <summary>The format of the set at <paramref name="location"/> (a
        /// folder or a zip), or null for another one.</summary>
        public static VbFormat Of(string location)
        {
            string name = Path.GetFileName(location ?? "");
            if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - 4);
            return All.FirstOrDefault(f => name.EndsWith(f.Suffix, StringComparison.Ordinal));
        }

        /// <summary>The file a set keeps its portrait in: a card's splash, or
        /// the `_dmc` frame 15.</summary>
        public static string PortraitFile(string location) => Of(location) == Pet ? "12.png" : "15.png";

        /// <summary>The set's `_dmc` view: each of the first
        /// <paramref name="maxFrames"/> frames it has a drawing for.</summary>
        public Dictionary<string, Image> ToDmc(Dictionary<string, Image> own, int maxFrames)
        {
            var view = new Dictionary<string, Image>();
            if (!own.ContainsKey("0") && !own.ContainsKey("1")) return view;
            foreach (var pair in dmc.Where(p => p.Key < maxFrames))
            {
                int frame = pair.Value;
                // The splash has no stand-in: a set without it has no portrait.
                while (!own.ContainsKey(frame.ToString()) && standIns.ContainsKey(frame))
                    frame = standIns[frame];
                if (own.TryGetValue(frame.ToString(), out var image))
                    view[pair.Key.ToString()] = image;
            }
            return view;
        }
    }
}
