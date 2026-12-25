using System.Collections.Generic;

namespace OmnipetModuleEditor.Utils
{
    /// <summary>
    /// The `_kun` sprite format (owner, 2026-12-17): the RakuRaku DinoKun's
    /// 32 frames a character, 0.png-31.png, Dot and Color, up to 19 x 16 dots
    /// (57 x 48 px at 3x). Frame 31 (2026-12-19) is the idle's optional third
    /// drawing, the egg's wide wobble: the idle plays 0 1 0 1 0 31 0 31 as the
    /// device's egg does, and a set without 31 shows 1 there. A module uses it
    /// with "name_format": "$_kun". The
    /// game's src/utils/kun_format.py is the authority: this mirrors its slot
    /// table (SLOTS), play orders (POSES) and fallbacks (FALLBACK) for the
    /// sprite panel and the report. Each set holds its own frames, a lent
    /// drawing copied in (D1c); the format fixes only the play orders and what
    /// a missing pose shows in the game.
    /// </summary>
    public static class KunFormat
    {
        public static readonly OwnFormat Format = new OwnFormat
        {
            Suffix = "_kun",
            Owner = "the DinoKun's",
            FrameCount = 32,
            MaxWidth = 57,
            MaxHeight = 48,
            // kun_format.SLOTS
            Slots = new[]
            {
                ("idle", new[] { 0, 1 }),
                ("eat", new[] { 2, 3 }),
                ("happy", new[] { 4 }),
                ("sad", new[] { 5, 6 }),
                ("refuse", new[] { 7, 8 }),
                ("sleep", new[] { 9, 10 }),
                ("sick", new[] { 11, 12 }),
                ("drink", new[] { 13, 14 }),
                ("train", new[] { 15, 16 }),
                ("cold", new[] { 17, 18 }),
                ("angry", new[] { 19 }),
                ("petted", new[] { 20, 21 }),
                ("injection", new[] { 22, 23, 24, 25 }),
                ("bath", new[] { 26, 27, 28 }),
                ("attack", new[] { 29, 30 }),
                ("wobble", new[] { 31 }),
            },
            // kun_format.POSES: the idle is the egg's wobble as the device
            // plays it (normal, narrow twice, then normal, wide twice; the
            // wobble frame plays inside it); happy, sad and angry alternate
            // with eat's neutral face (3); the bath plays a dark frame, the
            // other dark one, the first again, then the clean one.
            Poses = new Dictionary<string, int[]>
            {
                { "idle", new[] { 0, 1, 0, 1, 0, 31, 0, 31 } },
                { "eat", new[] { 3, 2 } },
                { "happy", new[] { 3, 4 } },
                { "sad", new[] { 3, 5, 3, 6 } },
                { "refuse", new[] { 7, 8 } },
                { "sleep", new[] { 9, 10 } },
                { "sick", new[] { 11, 12 } },
                { "drink", new[] { 13, 14 } },
                { "train", new[] { 15, 16 } },
                { "cold", new[] { 17, 18 } },
                { "angry", new[] { 19, 3 } },
                { "petted", new[] { 20, 21 } },
                { "injection", new[] { 22, 23, 24, 25 } },
                { "bath", new[] { 26, 27, 26, 28 } },
                { "attack", new[] { 29, 30 } },
            },
            // kun_format.FALLBACK
            Fallback = new Dictionary<string, string>
            {
                { "eat", "idle" },
                { "happy", "idle" },
                { "sad", "idle" },
                { "refuse", "idle" },
                { "sleep", "idle" },
                { "sick", "sad" },
                { "drink", "eat" },
                { "train", "idle and happy (frames 0 and 4)" },
                { "cold", "sick" },
                { "angry", "sad" },
                { "petted", "happy" },
                { "injection", "refuse" },
                { "bath", "idle" },
                { "attack", "eat" },
                { "wobble", "idle frame 1 (the idle plays 0 and 1)" },
            },
            Optional = new[] { "train", "attack", "wobble" },
            Required = new[] { 0, 1, 9, 10 },
            RequiredEgg = new[] { 0, 1 },
            SpecialFrame = 29,
            StandInFrame = 31,
            AnimateTip =
                "Play each frame's pose as the game does (one frame every 0.5 s): happy, sad and angry alternate with " +
                "eat's closed mouth (3), the bath plays its dark frames, the first again, then the clean one; " +
                "the idle plays 0, 1 twice, then 0, 31 twice (an egg's wobble; without 31, 1 again).\n" +
                "A missing frame shows empty.",
        };
    }
}
