using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OmnipetModuleEditor.Models
{
    // battle.json format 2: journeys > areas > rounds > pets. The rules are
    // in Omnipet's utilities/claude/docs/journeys.md; the game reads them in
    // models/journey.py. Writers leave out empty strings, false, 0 costs,
    // empty lists and null overrides, except id, name, type, area, round and
    // each pet's name and version. In memory a string is never null and a
    // list never null: the JSON-only properties below turn the defaults into
    // absent keys. Keys this editor does not know are kept (Extra).

    /// <summary>battle.json in format 2.</summary>
    public class BattleFile
    {
        public const int CurrentFormat = 2;

        [JsonPropertyName("format")]
        public int Format { get; set; } = CurrentFormat;

        [JsonPropertyName("journeys")]
        public List<Journey> Journeys { get; set; } = new List<Journey>();

        [JsonExtensionData]
        public Dictionary<string, JsonElement> Extra { get; set; }
    }

    /// <summary>A journey: an adventure (Battle > Adventure), an event one
    /// (started by the module's events) or a special one (events, items,
    /// cards, codes; one round per area, a win sets the special encounter
    /// flag).</summary>
    public class Journey
    {
        public const string Adventure = "adventure";
        public const string EventType = "event";
        public const string Special = "special";
        public static readonly string[] Types = { Adventure, EventType, Special };
        public const string DefaultStyle = "Area Selection";
        public static readonly string[] Styles = { "Area Selection", "Next and Reset", "Random" };

        [JsonPropertyName("id")]
        public string Id { get; set; } = "";

        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("type")]
        public string Type { get; set; } = Adventure;

        [JsonIgnore] public string Icon { get; set; } = "";
        [JsonIgnore] public string Unlock { get; set; } = "";
        [JsonIgnore] public string Music { get; set; } = "";
        [JsonIgnore] public string BossMusic { get; set; } = "";
        [JsonIgnore] public string Background { get; set; } = "";
        [JsonIgnore] public string BossBackground { get; set; } = "";
        [JsonIgnore] public string Style { get; set; } = DefaultStyle;
        [JsonIgnore] public string Minigame { get; set; } = "";

        [JsonPropertyName("icon")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string IconJson { get => JourneyJson.Out(Icon); set => Icon = value ?? ""; }

        [JsonPropertyName("unlock")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string UnlockJson { get => JourneyJson.Out(Unlock); set => Unlock = value ?? ""; }

        [JsonPropertyName("music")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string MusicJson { get => JourneyJson.Out(Music); set => Music = value ?? ""; }

        [JsonPropertyName("boss_music")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string BossMusicJson { get => JourneyJson.Out(BossMusic); set => BossMusic = value ?? ""; }

        /// <summary>The background of its battles: a name of the module's
        /// backgrounds folder (bg_&lt;name&gt;.png); empty is the player's own.
        /// An area's and a round's own are shown over it.</summary>
        [JsonPropertyName("background")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string BackgroundJson { get => JourneyJson.Out(Background); set => Background = value ?? ""; }

        /// <summary>The background of its boss rounds, over an area's.</summary>
        [JsonPropertyName("boss_background")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string BossBackgroundJson { get => JourneyJson.Out(BossBackground); set => BossBackground = value ?? ""; }

        /// <summary>Written for an adventure journey only, and only when it is
        /// not Area Selection (models/journey.py writes it the same way).</summary>
        [JsonPropertyName("style")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string StyleJson
        {
            get => Type == Adventure && !string.IsNullOrEmpty(Style) && Style != DefaultStyle ? Style : null;
            set => Style = string.IsNullOrEmpty(value) ? DefaultStyle : value;
        }

        /// <summary>The battle minigame; empty is the module's battle_minigame.</summary>
        [JsonPropertyName("minigame")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string MinigameJson { get => JourneyJson.Out(Minigame); set => Minigame = value ?? ""; }

        [JsonPropertyName("sequential_rounds")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool SequentialRounds { get; set; }

        [JsonPropertyName("areas")]
        public List<JourneyArea> Areas { get; set; } = new List<JourneyArea>();

        [JsonExtensionData]
        public Dictionary<string, JsonElement> Extra { get; set; }

        [JsonIgnore]
        public int RoundCount => Areas.Sum(a => a.Rounds.Count);

        [JsonIgnore]
        public string Label => string.IsNullOrEmpty(Name) ? Id : Name + " (" + Id + ")";

        public Journey Clone() => JourneyJson.Clone(this);

        /// <summary>A Random journey's chance (0 to 1) of starting on one of the
        /// area's battle rounds, as the game's Journey.random_spot draws: the
        /// area's weight (a negative one counts as 0) times its battle rounds
        /// (feeding stops left out), over the same for every area. 0 when
        /// nothing can be drawn.</summary>
        public double RandomChance(JourneyArea area)
        {
            double Share(JourneyArea a) => Math.Max(0, a.Weight) * a.Rounds.Count(r => !r.Feeding);
            double total = Areas.Sum(Share);
            return total > 0 && area != null ? Share(area) / total : 0;
        }

        /// <summary>Whether any area has a Random weight other than 1.</summary>
        public bool HasRandomWeights() => Areas.Any(a => a.Weight != 1 || a.UnreadableWeight.HasValue);

        /// <summary>Fills the lists a file left out or set to null.</summary>
        public void Normalize()
        {
            if (Areas == null) Areas = new List<JourneyArea>();
            Areas.RemoveAll(a => a == null);
            foreach (var area in Areas)
            {
                if (area.Rounds == null) area.Rounds = new List<JourneyRound>();
                area.Rounds.RemoveAll(r => r == null);
                foreach (var round in area.Rounds)
                {
                    round.Pets.RemoveAll(p => p == null);
                    round.Prizes.RemoveAll(p => p == null);
                }
            }
        }
    }

    public class JourneyArea
    {
        /// <summary>Its number, unique in the journey: evolution routes and
        /// module unlocks compare area numbers.</summary>
        [JsonPropertyName("area")]
        public int Area { get; set; }

        [JsonIgnore] public string Name { get; set; } = "";
        [JsonIgnore] public string Icon { get; set; } = "";
        [JsonIgnore] public string Unlock { get; set; } = "";
        [JsonIgnore] public string Background { get; set; } = "";
        [JsonIgnore] public string Currency { get; set; } = "";

        [JsonPropertyName("name")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string NameJson { get => JourneyJson.Out(Name); set => Name = value ?? ""; }

        [JsonPropertyName("icon")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string IconJson { get => JourneyJson.Out(Icon); set => Icon = value ?? ""; }

        [JsonPropertyName("unlock")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string UnlockJson { get => JourneyJson.Out(Unlock); set => Unlock = value ?? ""; }

        /// <summary>The background of its battles, over the journey's.</summary>
        [JsonPropertyName("background")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string BackgroundJson { get => JourneyJson.Out(Background); set => Background = value ?? ""; }

        /// <summary>The entry fee's currency: written with a fee only.</summary>
        [JsonPropertyName("currency")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string CurrencyJson { get => EntryCost != 0 ? JourneyJson.Out(Currency) : null; set => Currency = value ?? ""; }

        /// <summary>What entering round 1 costs, in Currency; 0 is free.</summary>
        [JsonPropertyName("entry_cost")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public int EntryCost { get; set; }

        /// <summary>A Random journey's odds: each battle round of the area is
        /// drawn with this weight against the other areas' rounds (1: all
        /// equal; 0: never drawn). Other styles ignore it. Written only when
        /// not 1, after entry_cost as the game writes it (models/journey.py
        /// Area.weight, 2026-12-15). A negative one is kept as read: the game
        /// reads it as 0 and the report flags it.</summary>
        [JsonIgnore] public double Weight { get; set; } = 1;

        /// <summary>A weight that is not a number, kept as read and written
        /// back unchanged (the game reads it as 1; the report flags it).
        /// Setting Weight in the editor clears it.</summary>
        [JsonIgnore] public JsonElement? UnreadableWeight { get; set; }

        [JsonPropertyName("weight")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public JsonElement? WeightJson
        {
            get
            {
                if (UnreadableWeight.HasValue) return UnreadableWeight;
                if (Weight == 1) return null;
                using (var doc = JsonDocument.Parse(Weight.ToString("R", CultureInfo.InvariantCulture)))
                    return doc.RootElement.Clone();
            }
            set
            {
                Weight = 1;
                UnreadableWeight = null;
                if (value == null || value.Value.ValueKind == JsonValueKind.Null) return;
                if (value.Value.ValueKind == JsonValueKind.Number && value.Value.TryGetDouble(out double weight))
                    Weight = weight;
                else
                    UnreadableWeight = value.Value.Clone();
            }
        }

        [JsonPropertyName("rounds")]
        public List<JourneyRound> Rounds { get; set; } = new List<JourneyRound>();

        [JsonExtensionData]
        public Dictionary<string, JsonElement> Extra { get; set; }

        [JsonIgnore]
        public string Label => string.IsNullOrEmpty(Name) ? "Area " + Area : "Area " + Area + ": " + Name;
    }

    public class JourneyRound
    {
        [JsonPropertyName("round")]
        public int Round { get; set; }

        /// <summary>The warning, boss sprites, one enemy for the whole party,
        /// the boss music; clearing it clears the area.</summary>
        [JsonPropertyName("boss")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool Boss { get; set; }

        /// <summary>A feeding stop between rounds: no battle, no pets.</summary>
        [JsonPropertyName("feeding")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool Feeding { get; set; }

        [JsonIgnore] public string Music { get; set; } = "";
        [JsonIgnore] public string Background { get; set; } = "";
        [JsonIgnore] public List<JourneyPrize> Prizes { get; set; } = new List<JourneyPrize>();
        [JsonIgnore] public List<RoundPet> Pets { get; set; } = new List<RoundPet>();

        [JsonPropertyName("music")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string MusicJson { get => JourneyJson.Out(Music); set => Music = value ?? ""; }

        /// <summary>This round's background, over the area's, the journey's
        /// and its boss background.</summary>
        [JsonPropertyName("background")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string BackgroundJson { get => JourneyJson.Out(Background); set => Background = value ?? ""; }

        [JsonPropertyName("prizes")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<JourneyPrize> PrizesJson
        {
            get => Prizes.Count > 0 ? Prizes : null;
            set => Prizes = value ?? new List<JourneyPrize>();
        }

        [JsonPropertyName("pets")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<RoundPet> PetsJson
        {
            get => Pets.Count > 0 ? Pets : null;
            set => Pets = value ?? new List<RoundPet>();
        }

        [JsonExtensionData]
        public Dictionary<string, JsonElement> Extra { get; set; }

        [JsonIgnore]
        public string Label => "Round " + Round + (Boss ? " [Boss]" : "") + (Feeding ? " [Feeding]" : "");
    }

    /// <summary>What a win may give; every prize is rolled on its own.</summary>
    public class JourneyPrize
    {
        public const string Item = "item";
        public const string Currency = "currency";
        public const string Unlock = "unlock";
        public const string CardPack = "card_pack";
        public static readonly string[] Types = { Item, Currency, Unlock, CardPack };

        [JsonPropertyName("type")]
        public string Type { get; set; } = Item;

        /// <summary>The item's, currency's or unlock's name, or the card
        /// pack's id.</summary>
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonIgnore] public int Amount { get; set; } = 1;
        [JsonIgnore] public int Chance { get; set; } = 100;

        [JsonPropertyName("amount")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? AmountJson { get => Amount == 1 ? (int?)null : Amount; set => Amount = value ?? 1; }

        /// <summary>Percent, 1-100.</summary>
        [JsonPropertyName("chance")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? ChanceJson { get => Chance == 100 ? (int?)null : Chance; set => Chance = value ?? 100; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement> Extra { get; set; }
    }

    /// <summary>An enemy of a round: a pet of the module's monster.json by
    /// name and version, with optional overrides. Everything else (stage,
    /// attribute, attack sprites, sprites) is the pet's.</summary>
    public class RoundPet
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("version")]
        public int Version { get; set; }

        /// <summary>The device (devices.json device_version) whose pets meet
        /// it; null for anyone (a random pick).</summary>
        [JsonPropertyName("device_version")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? DeviceVersion { get; set; }

        [JsonPropertyName("power")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Power { get; set; }

        [JsonPropertyName("hp")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Hp { get; set; }

        [JsonPropertyName("handicap")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Handicap { get; set; }

        /// <summary>The experience beating it pays, the device's own table
        /// (DMX XA/XB); null for the game's formula.</summary>
        [JsonPropertyName("experience")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? Experience { get; set; }

        [JsonIgnore] public List<int> AttackPattern { get; set; } = new List<int>();

        [JsonPropertyName("attack_pattern")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<int> AttackPatternJson
        {
            get => AttackPattern.Count > 0 ? AttackPattern : null;
            set => AttackPattern = value ?? new List<int>();
        }

        /// <summary>Beating it registers it as a Friend (DMXW's Friends,
        /// Digimon World's recruits).</summary>
        [JsonPropertyName("friend")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool Friend { get; set; }

        /// <summary>The chance in 100 a win makes Friends; null for always.
        /// 0 never, even for a monster of availability Friend (DMXW's chain
        /// MailBirdramon); Sparrowmon 80.</summary>
        [JsonPropertyName("friend_chance")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public int? FriendChance { get; set; }

        /// <summary>The Friends a win makes instead of this pet; null for
        /// the pet itself. DMXW's MetalGreymon (2010): Greymon (2010) and
        /// MailBirdramon.</summary>
        [JsonPropertyName("friends")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public List<string> Friends { get; set; }

        [JsonExtensionData]
        public Dictionary<string, JsonElement> Extra { get; set; }

        [JsonIgnore]
        public string Label => Name + " v" + Version + (DeviceVersion.HasValue ? " [dv " + DeviceVersion.Value + "]" : "");

        public RoundPet Clone() => JourneyJson.Clone(this);
    }

    internal static class JourneyJson
    {
        public static string Out(string value) => string.IsNullOrEmpty(value) ? null : value;

        public static T Clone<T>(T source) =>
            source == null ? default(T) : JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(source));
    }
}
