using System;
using System.Collections.Generic;
using System.Linq;

namespace OmnipetModuleEditor.Utils
{
    /// <summary>
    /// A device's own sprite format, beside the Digimon's `_dmc`: which frames
    /// each pose has, the order it plays them in and what the game shows when
    /// a set has none of them. The sprite panel, the name-format picker and
    /// the report read every format through this class, so a new one is a
    /// table of its own (KunFormat, ChiFormat) and a line in
    /// <see cref="All"/>. The game's src/utils/pet_formats.py is the
    /// authority: this mirrors its tables for the editor.
    /// </summary>
    public sealed class OwnFormat
    {
        /// <summary>Every own format, in the picker's order. Read each time:
        /// the tables are objects of this class, so a static field here could
        /// be filled before they are.</summary>
        public static OwnFormat[] All => new[] { KunFormat.Format, ChiFormat.Format };

        /// <summary>The format a module's name_format names, or null for the
        /// Digimon's `_dmc` (and none).</summary>
        public static OwnFormat Of(string nameFormat)
        {
            if (string.IsNullOrEmpty(nameFormat))
                return null;
            return All.FirstOrDefault(f => nameFormat.EndsWith(f.Suffix, StringComparison.Ordinal));
        }

        /// <summary>The set's suffix, e.g. "_kun".</summary>
        public string Suffix { get; set; }

        /// <summary>The module's name_format, e.g. "$_kun".</summary>
        public string NameFormat => "$" + Suffix;

        /// <summary>Whose format it is, for the texts: "the DinoKun's".</summary>
        public string Owner { get; set; }

        public int FrameCount { get; set; }
        public int MaxWidth { get; set; }
        public int MaxHeight { get; set; }

        /// <summary>Pose -> its own frames, in slot order.</summary>
        public (string Pose, int[] Frames)[] Slots { get; set; }

        /// <summary>Pose -> the frames it plays, in order, one every 0.5 s.
        /// Every order is 1, 2, 4 or 8 frames long.</summary>
        public Dictionary<string, int[]> Poses { get; set; }

        /// <summary>Pose -> what the game shows when a set has none of its
        /// frames, as text.</summary>
        public Dictionary<string, string> Fallback { get; set; }

        /// <summary>The poses a set may leave out without a remark.</summary>
        public string[] Optional { get; set; }

        /// <summary>Frames every character must have: idle and sleep.</summary>
        public int[] Required { get; set; }

        /// <summary>An egg (stage 0) is a form of its own that never sleeps:
        /// it needs its idle (wobble) frames only.</summary>
        public int[] RequiredEgg { get; set; }

        /// <summary>The first attack frame, the `_dmc` SPECIAL (15) when the
        /// set has one.</summary>
        public int SpecialFrame { get; set; }

        /// <summary>A frame the idle plays that a set may lack, frame 1 then
        /// taking its place; -1 for none.</summary>
        public int StandInFrame { get; set; } = -1;

        /// <summary>A frame -> the one the game shows when the set lacks it,
        /// for a format that stands in frame by frame (a Vital Bracelet
        /// card's, VbFormat); null for one that does it by pose (Fallback).</summary>
        public Dictionary<int, int> StandIns { get; set; }

        /// <summary>Whether the set also has a portrait, in a box of its own
        /// (a card's splash, past the last frame).</summary>
        public bool HasPortrait { get; set; }

        /// <summary>What Animate does with this format's frames.</summary>
        public string AnimateTip { get; set; }

        /// <summary>The frames every character must have, as text: "idle 0-1
        /// and sleep 9-10".</summary>
        public string RequiredText =>
            $"idle {Required[0]}-{Required[1]} and sleep {Required[2]}-{Required[3]}";

        /// <summary>The pose a frame belongs to, or null past the last.</summary>
        public string PoseOf(int frame)
        {
            foreach (var slot in Slots)
                if (slot.Frames.Contains(frame))
                    return slot.Pose;
            return null;
        }

        /// <summary>The frame's caption, e.g. "13 drink".</summary>
        public string Label(int frame)
        {
            return frame + " " + (PoseOf(frame) ?? "?");
        }

        /// <summary>The order <paramref name="frame"/> plays in: its pose's,
        /// or the first that holds it when its pose has none; null for none.</summary>
        public int[] OrderOf(int frame)
        {
            string pose = PoseOf(frame);
            if (pose == null)
                return null;
            if (Poses.TryGetValue(pose, out var order))
                return order;
            return Poses.Values.FirstOrDefault(o => o.Contains(frame));
        }

        /// <summary>The frames a box showing <paramref name="frame"/> plays
        /// when animated: its pose's order, from the frame's first place in
        /// it. One phase counter turning every 0.5 s mod 8 drives them all.</summary>
        public int[] PlayFrom(int frame)
        {
            int[] order = OrderOf(frame);
            if (order == null)
                return new[] { frame };
            int start = Array.IndexOf(order, frame);
            if (start < 0)
                return new[] { frame };
            return order.Skip(start).Concat(order.Take(start)).ToArray();
        }
    }
}
