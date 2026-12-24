using OmnipetModuleEditor.Models;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace OmnipetModuleEditor.Utils
{
    /// <summary>A journey as the tabs that point at one list it.</summary>
    public class JourneyRef
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Type { get; set; }
        public string Label => string.IsNullOrEmpty(Name) || Name == Id ? Id : Name + " (" + Id + ")";
        public override string ToString() => Label;
    }

    /// <summary>battle.json as it was read: a format-2 file, or a 1.0 one
    /// converted in memory.</summary>
    public class JourneyLoad
    {
        public BattleFile File { get; set; } = new BattleFile();
        /// <summary>battle.json is on disk.</summary>
        public bool Exists { get; set; }
        /// <summary>A 1.0 file ({"enemies": [...]}) was converted: saving
        /// writes format 2.</summary>
        public bool Converted { get; set; }
        /// <summary>The pets the conversion added: the 1.0 enemies
        /// monster.json lacked, now Unobtainable pets (they are not in the
        /// pet list given to <see cref="JourneyData.Load"/>; the Pet tab
        /// takes them, so saving writes them with the journeys).</summary>
        public List<Pet> AddedPets { get; set; } = new List<Pet>();
        /// <summary>The file could not be read (kept as it is on save).</summary>
        public string Error { get; set; }
        /// <summary>The file as this editor would write it, right after
        /// loading: Save leaves an unedited file as it is on disk.</summary>
        public string LoadedJson { get; set; }
    }

    /// <summary>
    /// Reading, converting and writing battle.json's journeys, and the
    /// lists other tabs offer for them. The rules are Omnipet's
    /// utilities/claude/docs/journeys.md; the 1.0 conversion mirrors the
    /// game's models/journey.convert_legacy so a converted module plays as
    /// it did.
    /// </summary>
    public static class JourneyData
    {
        public const string LegacyAdventureId = "adventure";
        public const string LegacySpecialId = "special";

        private static readonly Regex IdPattern = new Regex("^[a-z0-9_]+$");

        /// <summary>A valid journey id: lower case, digits, underscores.</summary>
        public static bool IsValidId(string id) => !string.IsNullOrEmpty(id) && IdPattern.IsMatch(id);

        // ------------------------------------------------------------- HP

        /// <summary>The battle HP each protocol fixes (protocol_constants'
        /// FIXED_HP). The other protocols, and modules without one, use the
        /// pet's own HP.</summary>
        private static readonly Dictionary<string, int> FixedHpTable =
            new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            {
                { "DMOG", 5 }, { "PENOG", 3 }, { "DMM", 6 }, { "XWM", 6 }, { "IC", 16 }, { "DM20", 10 },
                { "PEN20", 10 }, { "DMC", 5 }, { "PENC", 3 }, { "DMXW", 3 }, { "TWIN", 6 }
            };

        /// <summary>The DMX per-stage HP (core.pet_stats.HP_LEVEL), for a pet
        /// whose own HP is 0.</summary>
        public static readonly int[] HpLevel = { 0, 0, 10, 10, 12, 15, 18, 20, 20 };

        /// <summary>The protocol's current name: DM is DMOG, PENX is DMM
        /// (ModuleTab reads them the same way).</summary>
        public static string CanonicalProtocol(string protocol)
        {
            if (string.Equals(protocol, "DM", StringComparison.OrdinalIgnoreCase)) return "DMOG";
            if (string.Equals(protocol, "PENX", StringComparison.OrdinalIgnoreCase)) return "DMM";
            return protocol ?? "";
        }

        public static int? FixedHp(string protocol)
        {
            return FixedHpTable.TryGetValue(CanonicalProtocol(protocol), out int hp) ? (int?)hp : null;
        }

        /// <summary>A round pet's HP without an override: the protocol's
        /// fixed HP, else the pet's own, else the per-stage table. Null for a
        /// pet monster.json does not have, on a protocol without fixed HP.</summary>
        public static int? DefaultHp(string protocol, Pet pet)
        {
            int? fixedHp = FixedHp(protocol);
            if (fixedHp.HasValue) return fixedHp;
            if (pet == null) return null;
            if (pet.Hp > 0) return pet.Hp;
            return HpLevel[Math.Max(0, Math.Min(HpLevel.Length - 1, pet.Stage))];
        }

        // ------------------------------------------------------------- pets

        /// <summary>The monster.json pet a round pet names (name + version), or null.</summary>
        public static Pet FindPet(IEnumerable<Pet> pets, string name, int version)
        {
            return (pets ?? Enumerable.Empty<Pet>()).FirstOrDefault(p => p.Name == name && p.Version == version);
        }

        public static List<DeviceDefinition> LoadDevices(string modulePath)
        {
            string path = Path.Combine(modulePath ?? "", "devices.json");
            if (!System.IO.File.Exists(path)) return new List<DeviceDefinition>();
            try
            {
                using (var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path)))
                {
                    if (doc.RootElement.TryGetProperty("devices", out var items))
                        return JsonSerializer.Deserialize<List<DeviceDefinition>>(items.GetRawText())
                               ?? new List<DeviceDefinition>();
                }
            }
            catch { }
            return new List<DeviceDefinition>();
        }

        // ------------------------------------------------------- battle.json

        public static string Serialize(BattleFile file)
        {
            return JsonSerializer.Serialize(file, new JsonSerializerOptions { WriteIndented = true });
        }

        /// <summary>Reads the module's battle.json. A 1.0 file is converted
        /// with module.json's old battle fields (on <paramref name="module"/>),
        /// monster.json's pets and devices.json's devices, each read from
        /// disk when not given.</summary>
        public static JourneyLoad Load(string modulePath, Module module,
            List<Pet> pets = null, List<DeviceDefinition> devices = null)
        {
            var result = new JourneyLoad();
            string path = Path.Combine(modulePath ?? "", "battle.json");
            if (string.IsNullOrEmpty(modulePath) || !System.IO.File.Exists(path))
            {
                result.LoadedJson = Serialize(result.File);
                return result;
            }
            result.Exists = true;
            try
            {
                using (var doc = JsonDocument.Parse(System.IO.File.ReadAllText(path)))
                {
                    var root = doc.RootElement;
                    if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("format", out var format)
                        && format.ValueKind == JsonValueKind.Number && format.GetInt32() == BattleFile.CurrentFormat)
                    {
                        result.File = JsonSerializer.Deserialize<BattleFile>(root.GetRawText()) ?? new BattleFile();
                        if (result.File.Journeys == null) result.File.Journeys = new List<Journey>();
                        result.File.Journeys.RemoveAll(j => j == null);
                        foreach (var j in result.File.Journeys) j.Normalize();
                    }
                    else if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("enemies", out var rows)
                             && rows.ValueKind == JsonValueKind.Array)
                    {
                        var enemies = JsonSerializer.Deserialize<List<BattleEnemy>>(rows.GetRawText()) ?? new List<BattleEnemy>();
                        var allPets = new List<Pet>(pets ?? PetUtils.LoadPetsFromJson(modulePath) ?? new List<Pet>());
                        result.AddedPets = AddMissingPets(enemies, allPets);
                        result.File = new BattleFile
                        {
                            Journeys = ConvertLegacy(enemies, module, allPets, devices ?? LoadDevices(modulePath))
                        };
                        result.Converted = true;
                    }
                    else
                    {
                        result.Error = "battle.json has neither format 2 journeys nor 1.0 enemies";
                    }
                }
            }
            catch (Exception ex)
            {
                result.Error = ex.Message;
                result.File = new BattleFile();
            }
            result.LoadedJson = Serialize(result.File);
            return result;
        }

        /// <summary>The journeys of the module on disk, for the tabs that
        /// point at them when the Battle tab is not there to ask.</summary>
        public static List<JourneyRef> LoadRefs(string modulePath, Module module)
        {
            return Refs(Load(modulePath, module).File.Journeys);
        }

        public static List<JourneyRef> Refs(IEnumerable<Journey> journeys)
        {
            return (journeys ?? Enumerable.Empty<Journey>())
                .Where(j => j != null && !string.IsNullOrEmpty(j.Id))
                .Select(j => new JourneyRef { Id = j.Id, Name = j.Name, Type = j.Type })
                .ToList();
        }

        // ------------------------------------------------- 1.0 conversion

        /// <summary>The device_version of the one device whose eggs hatch
        /// <paramref name="version"/>, or null (none, or several).</summary>
        public static int? DeviceForVersion(IEnumerable<DeviceDefinition> devices, int version)
        {
            var found = (devices ?? Enumerable.Empty<DeviceDefinition>())
                .Where(d => d != null && (d.Eggs ?? new List<DeviceEgg>()).Any(e => e != null && e.Version == version))
                .Select(d => d.DeviceVersion).Distinct().ToList();
            return found.Count == 1 ? (int?)found[0] : null;
        }

        /// <summary>After which round of an area of <paramref name="roundCount"/>
        /// battles the 1.0 game fed the party, or null.</summary>
        public static int? FeedingAfter(int roundCount)
        {
            if (roundCount == 5) return 3;
            if (roundCount >= 6) return 4;
            return null;
        }

        /// <summary>
        /// Every enemy is a pet: each Digimon of 1.0 rows that
        /// <paramref name="pets"/> lacks becomes one, "Unobtainable", copied
        /// from a pet of its stage (not a Friend) and given the stats most of
        /// its rows have. Its version: in a module of one version a new one
        /// after it (it is no egg's), in any other the lowest that met it;
        /// its index the end of that version's pool. The new pets are added
        /// to <paramref name="pets"/> and returned. The repository's modules
        /// were migrated the same way (journeys_migration_20261027.py).
        /// </summary>
        public static List<Pet> AddMissingPets(List<BattleEnemy> rows, List<Pet> pets)
        {
            var added = new List<Pet>();
            var names = new HashSet<string>(pets.Where(p => p?.Name != null).Select(p => p.Name));
            var versions = new HashSet<int>(pets.Where(p => p != null).Select(p => p.Version));
            var nextIndex = new Dictionary<int, int>();
            foreach (var pet in pets.Where(p => p != null))
                nextIndex[pet.Version] = Math.Max(nextIndex.TryGetValue(pet.Version, out int n) ? n : 0, (pet.Index ?? 0) + 1);
            var missing = (rows ?? new List<BattleEnemy>())
                .Where(r => r != null && !string.IsNullOrEmpty(r.Name) && !names.Contains(r.Name))
                .GroupBy(r => r.Name);
            foreach (var enemy in missing)
            {
                var stats = enemy
                    .GroupBy(r => (r.Stage, Attribute: r.Attribute ?? "", r.Power, r.Hp, r.AtkMain, r.AtkAlt, r.AtkAlt2))
                    .OrderByDescending(g => g.Count()).First().Key;
                int version = versions.Count > 0 && versions.Count(v => v != 0) <= 1
                    ? versions.Max() + 1
                    : enemy.Min(r => r.Version);
                var template = pets.FirstOrDefault(p => p != null && p.Stage == stats.Stage && p.Availability != "Friend")
                               ?? pets.FirstOrDefault(p => p != null);
                var pet = template != null
                    ? JsonSerializer.Deserialize<Pet>(JsonSerializer.Serialize(template))
                    : new Pet();
                pet.Name = enemy.Key;
                pet.Stage = stats.Stage;
                pet.Index = nextIndex.TryGetValue(version, out int index) ? index : 0;
                pet.Version = version;
                pet.Attribute = stats.Attribute;
                pet.Power = stats.Power;
                pet.Hp = stats.Hp;
                pet.AtkMain = stats.AtkMain;
                pet.AtkAlt = stats.AtkAlt;
                pet.AtkAlt2 = stats.AtkAlt2;
                pet.Special = false;
                pet.SpecialKey = "";
                pet.JogressAvailable = false;
                pet.Evolve = new List<Evolution>();
                pet.TempEvolve = null;
                pet.Availability = "Unobtainable";
                nextIndex[version] = (pet.Index ?? 0) + 1;
                pets.Add(pet);
                added.Add(pet);
            }
            return added;
        }

        /// <summary>
        /// Journeys for 1.0 enemy rows, playing as they did: one adventure
        /// journey (unless module.json turned Adventure Mode off) and one
        /// special journey, each only when it has rows. Rounds are numbered
        /// 1.. in order, a feeding stop taking its own number; the last
        /// battle of each area is its boss (Next and Reset: the last area's
        /// only); prizes come from the rows; the area's fee from its first
        /// round. A round whose rows are one Digimon for every device is one
        /// pet without a device. A row whose Digimon <paramref name="pets"/>
        /// lacks keeps its name and version (the editor marks it missing):
        /// <see cref="Load"/> adds such Digimon as pets first.
        /// </summary>
        public static List<Journey> ConvertLegacy(List<BattleEnemy> rows, Module meta, List<Pet> pets,
            List<DeviceDefinition> devices)
        {
            var byKey = new Dictionary<string, Pet>();
            var byName = new Dictionary<string, Pet>();
            foreach (var pet in pets ?? new List<Pet>())
            {
                if (pet?.Name == null) continue;
                string key = pet.Name + "\u0001" + pet.Version;
                if (!byKey.ContainsKey(key)) byKey[key] = pet;
                if (!byName.ContainsKey(pet.Name)) byName[pet.Name] = pet;
            }
            int globalHp = meta?.BattleGlobalHitPoints ?? 0;
            string protocol = meta?.BattleProtocol;
            string style = string.IsNullOrEmpty(meta?.AdventureStyle) ? Journey.DefaultStyle : meta.AdventureStyle;
            bool sequential = meta?.BattleSequentialRounds ?? false;

            bool fixedHp = FixedHp(protocol).HasValue;
            bool hasDevices = devices != null && devices.Count > 0;
            // The stats a row whose Digimon monster.json lacks would play with
            // (the game keeps them as the round pet's legacy): two such rows
            // are one enemy only when they agree.
            var legacyStats = new Dictionary<RoundPet, string>();

            RoundPet MakePet(BattleEnemy row)
            {
                string name = row.Name ?? "";
                Pet record;
                if (!byKey.TryGetValue(name + "\u0001" + row.Version, out record))
                    byName.TryGetValue(name, out record);
                var rp = new RoundPet
                {
                    Name = name,
                    Version = record != null ? record.Version : row.Version,
                    // A module without devices.json: pets are their gameplay version's.
                    DeviceVersion = hasDevices ? DeviceForVersion(devices, row.Version) : row.Version,
                    Friend = row.Friend
                };
                if (row.AttackPattern != null && row.AttackPattern.Length > 0)
                    rp.AttackPattern = row.AttackPattern.ToList();
                if (record == null)
                {
                    legacyStats[rp] = string.Join("\u0001", row.Stage, row.Attribute, row.Power,
                        globalHp != 0 ? globalHp : row.Hp, row.AtkMain, row.AtkAlt, row.AtkAlt2, row.Handicap, row.Version);
                    return rp;
                }
                if (row.Power != record.Power)
                    rp.Power = row.Power;
                // Each Digimon's own HP on both sides (no global HP, no fixed
                // protocol HP): an enemy whose HP differs from its pet's keeps
                // it. Where both sides shared one number, the protocol's stands.
                if (globalHp == 0 && !fixedHp && row.Hp != 0 && row.Hp != DefaultHp(null, record))
                    rp.Hp = row.Hp;
                if (row.Handicap != 0)
                    rp.Handicap = row.Handicap;
                return rp;
            }

            // What makes two round pets the same enemy, but their device.
            string SameKey(RoundPet rp)
            {
                legacyStats.TryGetValue(rp, out string legacy);
                return string.Join("\u0002", rp.Name, rp.Version, rp.Power, rp.Hp, rp.Handicap, rp.Experience,
                    string.Join(",", rp.AttackPattern), rp.Friend, legacy);
            }

            List<JourneyPrize> Prizes(List<BattleEnemy> roundRows)
            {
                var prizes = new List<JourneyPrize>();
                var seen = new HashSet<string>();
                foreach (var row in roundRows)
                {
                    int chance = row.PrizeChance ?? 100;
                    foreach (var (kind, name) in new[] { (JourneyPrize.Item, row.Prize), (JourneyPrize.CardPack, row.PrizeCardPack) })
                        if (!string.IsNullOrEmpty(name) && seen.Add(kind + "\u0001" + name + "\u0001" + chance))
                            prizes.Add(new JourneyPrize { Type = kind, Name = name, Chance = chance });
                    if (!string.IsNullOrEmpty(row.Unlock) && seen.Add(JourneyPrize.Unlock + "\u0001" + row.Unlock))
                        prizes.Add(new JourneyPrize { Type = JourneyPrize.Unlock, Name = row.Unlock });
                }
                // The 1.0 game paid the round's biggest reward.
                var order = new List<string>();
                var best = new Dictionary<string, int>();
                foreach (var row in roundRows)
                {
                    if (row.CurrencyReward <= 0 || string.IsNullOrEmpty(row.Currency)) continue;
                    if (!best.ContainsKey(row.Currency)) { order.Add(row.Currency); best[row.Currency] = 0; }
                    best[row.Currency] = Math.Max(best[row.Currency], row.CurrencyReward);
                }
                foreach (var currency in order)
                    prizes.Add(new JourneyPrize { Type = JourneyPrize.Currency, Name = currency, Amount = best[currency] });
                return prizes;
            }

            List<JourneyArea> BuildAreas(SortedDictionary<int, List<BattleEnemy>> rowsByArea, bool adventure)
            {
                var areas = new List<JourneyArea>();
                bool feeding = adventure && (meta?.BattleEnableFeeding ?? false) && sequential;
                int lastArea = rowsByArea.Keys.LastOrDefault();
                foreach (var pair in rowsByArea)
                {
                    var byRound = new SortedDictionary<int, List<BattleEnemy>>();
                    foreach (var row in pair.Value)
                    {
                        if (!byRound.TryGetValue(row.Round, out var list))
                            byRound[row.Round] = list = new List<BattleEnemy>();
                        list.Add(row);
                    }
                    var area = new JourneyArea { Area = pair.Key };
                    // The fee is round 1's: its biggest cost.
                    BattleEnemy top = null;
                    if (byRound.Count > 0)
                        foreach (var row in byRound.First().Value)
                            if (row.CurrencyCost > 0 && (top == null || row.CurrencyCost > top.CurrencyCost))
                                top = row;
                    if (top != null)
                    {
                        area.Currency = top.Currency ?? "";
                        area.EntryCost = top.CurrencyCost;
                    }
                    int? feedAfter = feeding ? FeedingAfter(byRound.Count) : null;
                    int number = 0, index = 0;
                    foreach (var round in byRound)
                    {
                        number++;
                        index++;
                        var roundPets = round.Value.Select(MakePet).ToList();
                        // One Digimon met by every device is one pet: the
                        // device versions only told the copies apart.
                        if (roundPets.Count > 1 && roundPets.Select(SameKey).Distinct().Count() == 1)
                        {
                            roundPets = new List<RoundPet> { roundPets[0] };
                            roundPets[0].DeviceVersion = null;
                        }
                        area.Rounds.Add(new JourneyRound
                        {
                            Round = number,
                            Prizes = Prizes(round.Value),
                            Pets = roundPets
                        });
                        if (feedAfter.HasValue && index == feedAfter.Value)
                        {
                            number++;
                            area.Rounds.Add(new JourneyRound { Round = number, Feeding = true });
                        }
                    }
                    if (adventure && area.Rounds.Count > 0)
                    {
                        var lastBattle = area.Rounds.Last(r => !r.Feeding);
                        lastBattle.Boss = style != "Next and Reset" || pair.Key == lastArea;
                    }
                    areas.Add(area);
                }
                return areas;
            }

            var adventureRows = new SortedDictionary<int, List<BattleEnemy>>();
            var specialRows = new SortedDictionary<int, List<BattleEnemy>>();
            foreach (var row in rows ?? new List<BattleEnemy>())
            {
                if (row == null || row.Area < 0 || row.Round < 0) continue;
                var target = row.SpecialEncounter ? specialRows : adventureRows;
                if (!target.TryGetValue(row.Area, out var list))
                    target[row.Area] = list = new List<BattleEnemy>();
                list.Add(row);
            }

            var journeys = new List<Journey>();
            if (adventureRows.Count > 0 && meta?.AdventureMode != false)
            {
                journeys.Add(new Journey
                {
                    Id = LegacyAdventureId,
                    Name = "Adventure",
                    Type = Journey.Adventure,
                    Style = Journey.Styles.Contains(style) ? style : Journey.DefaultStyle,
                    SequentialRounds = sequential,
                    Areas = BuildAreas(adventureRows, true)
                });
            }
            if (specialRows.Count > 0)
            {
                journeys.Add(new Journey
                {
                    Id = LegacySpecialId,
                    Name = "Special Encounters",
                    Type = Journey.Special,
                    Areas = BuildAreas(specialRows, false)
                });
            }
            return journeys;
        }

        // ------------------------------------------------------- UI helpers

        /// <summary>A choice of a drop-down: the value saved, the text shown.</summary>
        public class Choice
        {
            public string Key { get; set; }
            public string Text { get; set; }
            public override string ToString() => Text;
        }

        /// <summary>Fills <paramref name="cmb"/> with <paramref name="noneText"/>
        /// (saved as nothing) and the journeys <paramref name="filter"/> lets
        /// through, keeping <paramref name="current"/> listed when it names
        /// none of them.</summary>
        public static void FillJourneyCombo(ComboBox cmb, IEnumerable<JourneyRef> journeys, string noneText,
            Func<JourneyRef, bool> filter, string current)
        {
            cmb.Items.Clear();
            cmb.Items.Add(new Choice { Key = "", Text = noneText });
            foreach (var j in journeys ?? Enumerable.Empty<JourneyRef>())
                if (filter == null || filter(j))
                    cmb.Items.Add(new Choice { Key = j.Id, Text = j.Label });
            SelectJourney(cmb, current);
        }

        public static void SelectJourney(ComboBox cmb, string id)
        {
            SelectKey(cmb, id, key => key + " (not a journey of this module)");
        }

        /// <summary>Selects the choice keyed <paramref name="key"/>, adding
        /// it when the list lacks it so saving keeps it.</summary>
        public static void SelectKey(ComboBox cmb, string key, Func<string, string> unknownText)
        {
            key = key ?? "";
            foreach (var item in cmb.Items)
            {
                if (item is Choice c && c.Key == key)
                {
                    cmb.SelectedItem = item;
                    return;
                }
            }
            var added = new Choice { Key = key, Text = unknownText(key) };
            cmb.Items.Add(added);
            cmb.SelectedItem = added;
        }

        /// <summary>The selected choice's key; "" for none.</summary>
        public static string SelectedKey(ComboBox cmb)
        {
            return (cmb.SelectedItem as Choice)?.Key ?? "";
        }

        /// <summary>The PNGs of the module's icons/ folder, as 32-pixel thumbnails.</summary>
        public static Dictionary<string, Image> LoadIconThumbs(string modulePath, int size = 32)
        {
            var thumbs = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
            string dir = Path.Combine(modulePath ?? "", "icons");
            if (string.IsNullOrEmpty(modulePath) || !Directory.Exists(dir))
                return thumbs;
            foreach (var file in Directory.GetFiles(dir, "*.png").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                thumbs[Path.GetFileNameWithoutExtension(file)] = MakeThumb(file, size);
            return thumbs;
        }

        public static Image MakeThumb(string path, int size)
        {
            try
            {
                using (var ms = new MemoryStream(System.IO.File.ReadAllBytes(path)))
                using (var full = Image.FromStream(ms))
                {
                    var thumb = new Bitmap(size, size);
                    using (var g = Graphics.FromImage(thumb))
                    {
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                        float scale = Math.Min((float)size / full.Width, (float)size / full.Height);
                        int w = Math.Max(1, (int)(full.Width * scale));
                        int h = Math.Max(1, (int)(full.Height * scale));
                        g.DrawImage(full, (size - w) / 2, (size - h) / 2, w, h);
                    }
                    return thumb;
                }
            }
            catch
            {
                return null;
            }
        }

        /// <summary>An owner-drawn drop-down of the module's icons with their
        /// thumbnails; the first item, "", is <paramref name="noneText"/>.</summary>
        public static ComboBox MakeIconCombo(Dictionary<string, Image> thumbs, string noneText, int width = 220)
        {
            var cmb = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Width = width,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 36
            };
            cmb.Items.Add("");
            foreach (var name in thumbs.Keys)
                cmb.Items.Add(name);
            cmb.DrawItem += (s, e) =>
            {
                e.DrawBackground();
                if (e.Index >= 0)
                {
                    string name = cmb.Items[e.Index].ToString();
                    int x = e.Bounds.Left + 2;
                    if (!string.IsNullOrEmpty(name) && thumbs.TryGetValue(name, out var img) && img != null)
                        e.Graphics.DrawImage(img, new Rectangle(x, e.Bounds.Top + 2, 32, 32));
                    string display = string.IsNullOrEmpty(name) ? noneText
                        : thumbs.ContainsKey(name) ? name : name + " (missing)";
                    using (var brush = new SolidBrush(e.ForeColor))
                        e.Graphics.DrawString(display, e.Font, brush,
                            x + 38, e.Bounds.Top + (e.Bounds.Height - e.Font.Height) / 2);
                }
                e.DrawFocusRectangle();
            };
            cmb.SelectedIndex = 0;
            return cmb;
        }

        /// <summary>The backgrounds of the module's backgrounds/ folder, by
        /// the name battle.json and module.json use: bg_&lt;name&gt;.png, or
        /// its _day, _dusk and _night pictures (and their _high ones).</summary>
        public static List<string> LoadBackgroundNames(string modulePath)
        {
            var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            string dir = Path.Combine(modulePath ?? "", "backgrounds");
            if (string.IsNullOrEmpty(modulePath) || !Directory.Exists(dir))
                return names.ToList();
            foreach (var file in Directory.GetFiles(dir, "bg_*.png"))
            {
                string name = Path.GetFileNameWithoutExtension(file).Substring(3);
                if (name.EndsWith("_high", StringComparison.OrdinalIgnoreCase))
                    name = name.Substring(0, name.Length - 5);
                foreach (var time in new[] { "_day", "_dusk", "_night" })
                {
                    if (name.EndsWith(time, StringComparison.OrdinalIgnoreCase))
                    {
                        name = name.Substring(0, name.Length - time.Length);
                        break;
                    }
                }
                if (name.Length > 0) names.Add(name);
            }
            return names.ToList();
        }

        /// <summary>A drop-down of the module's backgrounds; the first
        /// choice, "", is <paramref name="noneText"/>.</summary>
        public static ComboBox MakeBackgroundCombo(IEnumerable<string> names, string noneText, int width = 220)
        {
            var cmb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = width };
            cmb.Items.Add(new Choice { Key = "", Text = noneText });
            foreach (var name in names ?? Enumerable.Empty<string>())
                cmb.Items.Add(new Choice { Key = name, Text = name });
            cmb.SelectedIndex = 0;
            return cmb;
        }

        public static void SelectBackground(ComboBox cmb, string name)
        {
            SelectKey(cmb, name, key => key + " (not in the backgrounds folder)");
        }

        /// <summary>Selects <paramref name="value"/> in a drop-down of
        /// strings, adding it when the list lacks it so saving keeps it.</summary>
        public static void SelectText(ComboBox cmb, string value)
        {
            value = value ?? "";
            if (!cmb.Items.Contains(value))
                cmb.Items.Add(value);
            cmb.SelectedItem = value;
        }
    }
}
