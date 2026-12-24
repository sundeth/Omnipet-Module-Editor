using System.Collections.Generic;

namespace OmnipetModuleEditor.Utils
{
    /// <summary>
    /// The `_chi` sprite format (owner, 2026-12-17: the Tamagotchis have one of
    /// their own): 22 frames a character, 0.png-21.png, Dot and Color, 16 x 16
    /// dots (48 x 48 px at 3x). The poses are the nine animations the first
    /// Tamagotchi plays, two drawings each, and an optional attack the device
    /// never had. A module uses it with "name_format": "$_chi". The game's
    /// src/utils/chi_format.py is the authority: this mirrors its tables.
    /// </summary>
    public static class ChiFormat
    {
        public static readonly OwnFormat Format = new OwnFormat
        {
            Suffix = "_chi",
            Owner = "the Tamagotchis'",
            FrameCount = 22,
            MaxWidth = 48,
            MaxHeight = 48,
            Slots = new[]
            {
                ("idle", new[] { 0, 1 }),
                ("eat", new[] { 2, 3 }),
                ("happy", new[] { 4, 5 }),
                ("angry", new[] { 6, 7 }),
                ("refuse", new[] { 8, 9 }),
                ("sleep", new[] { 10, 11 }),
                ("sick", new[] { 12, 13 }),
                ("wait", new[] { 14, 15 }),
                ("look", new[] { 16, 17 }),
                ("poop", new[] { 18, 19 }),
                ("attack", new[] { 20, 21 }),
            },
            Poses = new Dictionary<string, int[]>
            {
                { "idle", new[] { 0, 1 } },
                { "eat", new[] { 2, 3 } },
                { "happy", new[] { 4, 5 } },
                { "angry", new[] { 6, 7 } },
                { "refuse", new[] { 8, 9 } },
                { "sleep", new[] { 10, 11 } },
                { "sick", new[] { 12, 13 } },
                { "wait", new[] { 14, 15 } },
                { "look", new[] { 16, 17 } },
                { "poop", new[] { 18, 19 } },
                { "attack", new[] { 20, 21 } },
            },
            Fallback = new Dictionary<string, string>
            {
                { "eat", "idle" },
                { "happy", "idle" },
                { "angry", "idle" },
                { "refuse", "idle" },
                { "sleep", "idle" },
                { "sick", "angry" },
                { "wait", "idle" },
                { "look", "refuse" },
                { "poop", "idle" },
                { "attack", "eat and angry (frames 2 and 7)" },
            },
            Optional = new[] { "attack" },
            Required = new[] { 0, 1, 10, 11 },
            RequiredEgg = new[] { 0, 1 },
            SpecialFrame = 20,
            AnimateTip =
                "Play each frame's pose as the game does (one frame every 0.5 s): every pose alternates its two " +
                "drawings. Look is the guessing game's left (16) and right (17); an egg hatches on 5.\n" +
                "A missing frame shows empty.",
        };
    }
}
