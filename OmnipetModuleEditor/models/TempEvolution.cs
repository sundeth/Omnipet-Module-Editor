using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace OmnipetModuleEditor.Models
{
    /// <summary>
    /// A temporary (battle-only) evolution: the pet transforms when the
    /// conditions are met during battle and reverts afterwards.  Stored on
    /// the pet as the "temporary-evolution" list, separate from the standard
    /// "evolve" list.
    /// </summary>
    public class TempEvolution
    {
        /// <summary>A form chosen in the pre-battle chooser.</summary>
        public const string TYPE_MODE_CHANGE = "Mode Change";
        /// <summary>A DigiXros (Xros Wars), chosen in the pre-battle chooser.</summary>
        public const string TYPE_XROS = "Xros";
        /// <summary>A Burst Evolution, given by the Digivice Burst's Air Signal
        /// minigame (played before the battle's charge) and never offered in
        /// the pre-battle chooser. The Air Signal's result picks the form, by
        /// each entry's <see cref="AirSignal"/> range.</summary>
        public const string TYPE_BURST = "Burst";
        /// <summary>Every type the editor offers, in its list's order.</summary>
        public static readonly string[] TYPES =
        {
            TYPE_MODE_CHANGE, TYPE_XROS, TYPE_BURST
        };

        /// <summary>The Burst classes an earlier editor wrote (V-Jump, March
        /// 2007: Burst 1, Burst 2, Full Burst, and the Ultimates' Burst Mode);
        /// the Air Signal range now tells them apart, so all read as Burst.</summary>
        private static readonly string[] LEGACY_BURST_TYPES =
        {
            "Burst 1", "Burst 2", "Full Burst", "Burst Mode"
        };

        /// <summary>The type as the editor offers it: a legacy Burst class
        /// becomes Burst; anything else is returned unchanged.</summary>
        public static string NormalizeType(string type)
            => Array.IndexOf(LEGACY_BURST_TYPES, type) >= 0 ? TYPE_BURST : type;

        [JsonPropertyName("to")]
        public string To { get; set; }

        /// <summary>"Mode Change", "Xros" or "Burst". Mode Change and Xros
        /// are offered in the pre-battle chooser; Burst only by the Digivice
        /// Burst's Air Signal.</summary>
        [JsonPropertyName("type")]
        public string Type { get; set; } = TYPE_MODE_CHANGE;

        /// <summary>[min, max] strength range; null = disabled; 999999 = no upper limit.</summary>
        [JsonPropertyName("strength")]
        public int[] Strength { get; set; }

        [JsonPropertyName("megahit")]
        public bool? Megahit { get; set; }

        /// <summary>Name of a module unlock that must be obtained.</summary>
        [JsonPropertyName("unlock")]
        public string Unlock { get; set; }

        /// <summary>Friend pets that must be registered in the player's digidex.</summary>
        [JsonPropertyName("friend")]
        public List<string> Friend { get; set; }

        /// <summary>[min, max] Friends on the module's Friend list; null =
        /// disabled; 999999 = no upper limit (DMXW's Shoutmon X7: Superior
        /// Mode, "13 or more Digimon in the Friend list").</summary>
        [JsonPropertyName("friend_count")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int[] FriendCount { get; set; }

        /// <summary>[min, max] area the battle is fought in: an adventure area
        /// of the pet's own module, 0 for any other battle (events, Versus,
        /// DCom); null = anywhere; 999999 = no upper limit. DMXW's
        /// Arresterdramon: Superior Mode 0-19 ("not available during World
        /// 20"), its Brave Snatcher 20-20 ("only available during World 20").</summary>
        [JsonPropertyName("battle_area")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int[] BattleArea { get; set; }

        /// <summary>DP the form costs: offered only to a pet holding that
        /// much, spent when taken; null or 0 = free (DMXW's DigiXros, humulos
        /// "Required DP", 1 for Shoutmon X2 to 7 for Shoutmon X7).</summary>
        [JsonPropertyName("xros_cost")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? XrosCost { get; set; }

        /// <summary>Burst only: [min, max] Air Signal result that gives this
        /// form; null = the Air Signal never gives it. The result (its
        /// blocks) runs 0-15: 0-3 nothing, 4-8 Aura, 9-11 Burst Evolution 1,
        /// 12-14 Burst Evolution 2, 15 the F-Burst (the Full Burst form and an
        /// Aura) (read off the owner's Burst, 2026-12-02: his recordings show
        /// MegaSeadramon -> Leviamon on a 9, Wikimon's "Level 1", and ->
        /// Boltmon on a 12, its "Level 2"). The first entry whose range holds
        /// the result wins.</summary>
        [JsonPropertyName("air_signal")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int[] AirSignal { get; set; }

        /// <summary>Xros only: background file name (no extension) from the
        /// module's backgrounds folder, shown during the xros animation.</summary>
        [JsonPropertyName("background")]
        public string Background { get; set; }

        /// <summary>Xros only: animation name (files "name_1".."name_5" in the
        /// module's animations folder) played during the xros animation.</summary>
        [JsonPropertyName("animation")]
        public string Animation { get; set; }

        /// <summary>Song played over the transformation instead of the device
        /// sounds: a song name, the module's own music/ first, then the
        /// game's assets/music/ (DMXW's DigiXros, "xros_heart"); null keeps
        /// the device sounds.</summary>
        [JsonPropertyName("music")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string Music { get; set; }

        public TempEvolution Clone()
        {
            return new TempEvolution
            {
                To = To,
                Type = Type,
                Strength = Strength != null ? (int[])Strength.Clone() : null,
                Megahit = Megahit,
                Unlock = Unlock,
                Friend = Friend != null ? new List<string>(Friend) : null,
                FriendCount = FriendCount != null ? (int[])FriendCount.Clone() : null,
                BattleArea = BattleArea != null ? (int[])BattleArea.Clone() : null,
                XrosCost = XrosCost,
                AirSignal = AirSignal != null ? (int[])AirSignal.Clone() : null,
                Background = Background,
                Animation = Animation,
                Music = Music,
            };
        }
    }
}
