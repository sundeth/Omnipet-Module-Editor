using OmnipetModuleEditor.Models;
using OmnipetModuleEditor.Utils;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;

namespace OmnipetModuleEditor.docgenerators
{
    /// <summary>
    /// The journeys page (enemies.html, its old name kept so links hold):
    /// each journey with its settings, its areas (name, icon, entry fee,
    /// unlock) and their rounds (boss, feeding, prizes) with the pets met
    /// there, their sprites and their stats after the round's overrides.
    /// </summary>
    internal class EnemyGenerator
    {
        public static void GenerateJourneysPage(string docPath, List<Journey> journeys, List<Pet> pets, Module module, string modulePath)
        {
            string template = GeneratorUtils.GetTemplateContent("enemies.html");
            var sb = new StringBuilder();
            journeys = journeys ?? new List<Journey>();
            pets = pets ?? new List<Pet>();

            var assetsPath = Path.Combine(docPath, "assets");
            Directory.CreateDirectory(assetsPath);
            var roundPets = journeys.SelectMany(j => j.Areas).SelectMany(a => a.Rounds).SelectMany(r => r.Pets).ToList();
            CopyEnemySprites(roundPets.Select(p => p.Name), modulePath, assetsPath, module);
            var icons = CopyIcons(journeys, modulePath, assetsPath);

            var songs = EvolutionSongs.Load(modulePath);
            string Song(string key) => string.IsNullOrEmpty(key) ? null : (songs.Title(key) ?? key);
            var devices = JourneyData.LoadDevices(modulePath);
            string protocol = module?.BattleProtocol;

            if (journeys.Count == 0)
                sb.AppendLine("<p>This module has no journeys: no adventure and no special encounters.</p>");

            foreach (var journey in journeys)
            {
                string icon = string.IsNullOrEmpty(journey.Icon) ? "BattleIcon" : journey.Icon;
                sb.AppendLine("<div class=\"journey-section\">");
                sb.AppendLine("  <h2 class=\"journey-title\">"
                    + (icons.Contains(icon) ? $"<img class=\"journey-icon\" src=\"assets/icon_{Safe(icon)}.png\" alt=\"\"> " : "")
                    + H(string.IsNullOrEmpty(journey.Name) ? journey.Id : journey.Name)
                    + $" <span class=\"journey-type\">{H(journey.Type)}</span></h2>");
                var meta = new List<string> { "Id: " + H(journey.Id) };
                if (journey.Type == Journey.Adventure) meta.Add("Style: " + H(journey.Style));
                meta.Add(journey.SequentialRounds ? "Rounds fought in a row" : "Rounds picked in the menu");
                meta.Add("Minigame: " + H(string.IsNullOrEmpty(journey.Minigame) ? "the module's (" + (module?.BattleMinigame ?? "None") + ")" : journey.Minigame));
                if (Song(journey.Music) != null) meta.Add("Music: " + H(Song(journey.Music)));
                if (Song(journey.BossMusic) != null) meta.Add("Boss music: " + H(Song(journey.BossMusic)));
                if (!string.IsNullOrEmpty(journey.Background)) meta.Add("Background: " + H(journey.Background));
                if (!string.IsNullOrEmpty(journey.BossBackground)) meta.Add("Boss background: " + H(journey.BossBackground));
                if (!string.IsNullOrEmpty(journey.Unlock)) meta.Add("Needs: " + H(journey.Unlock));
                var listing = devices.Where(d => d.Journeys != null && d.Journeys.Contains(journey.Id)).Select(d => d.Name).ToList();
                if (listing.Count > 0) meta.Add("Devices: " + H(string.Join(", ", listing)));
                sb.AppendLine("  <p class=\"journey-meta\">" + string.Join(" | ", meta) + "</p>");

                foreach (var area in journey.Areas)
                {
                    sb.AppendLine("  <div class=\"area-section\">");
                    sb.AppendLine("    <h2>"
                        + (!string.IsNullOrEmpty(area.Icon) && icons.Contains(area.Icon) ? $"<img class=\"area-icon\" src=\"assets/icon_{Safe(area.Icon)}.png\" alt=\"\"> " : "")
                        + H(area.Label) + "</h2>");
                    var areaMeta = new List<string>();
                    if (area.EntryCost != 0) areaMeta.Add($"Entry: {area.EntryCost} {H(area.Currency)}");
                    if (journey.Type == Journey.Adventure && journey.Style == "Random" && journey.HasRandomWeights())
                        areaMeta.Add("Odds: " + (100 * journey.RandomChance(area)).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "%");
                    if (!string.IsNullOrEmpty(area.Unlock)) areaMeta.Add("Needs: " + H(area.Unlock));
                    if (!string.IsNullOrEmpty(area.Background)) areaMeta.Add("Background: " + H(area.Background));
                    if (areaMeta.Count > 0)
                        sb.AppendLine("    <p class=\"area-meta\">" + string.Join(" | ", areaMeta) + "</p>");

                    foreach (var round in area.Rounds)
                    {
                        string roundClass = round.Boss ? "round-section boss-round" : round.Feeding ? "round-section feeding-round" : "round-section";
                        string title = "Round " + round.Round + (round.Boss ? " - Boss Round" : "") + (round.Feeding ? " - Feeding" : "");
                        sb.AppendLine($"    <div class=\"{roundClass}\">");
                        sb.AppendLine($"      <h3>{title}</h3>");
                        if (Song(round.Music) != null)
                            sb.AppendLine($"      <div class=\"enemy-prize\">Music: {H(Song(round.Music))}</div>");
                        if (!string.IsNullOrEmpty(round.Background))
                            sb.AppendLine($"      <div class=\"enemy-prize\">Background: {H(round.Background)}</div>");
                        if (round.Prizes.Count > 0)
                            sb.AppendLine("      <div class=\"enemy-prize\">Prizes: " + string.Join(", ", round.Prizes.Select(PrizeText)) + "</div>");
                        if (round.Pets.Count == 0)
                        {
                            sb.AppendLine("    </div>");
                            continue;
                        }
                        sb.AppendLine("      <div class=\"enemies-grid\">");
                        foreach (var rp in round.Pets)
                        {
                            var pet = JourneyData.FindPet(pets, rp.Name, rp.Version);
                            string attributeColor = GeneratorUtils.GetAttributeBackgroundColor(pet?.Attribute ?? "");
                            string cardClass = round.Boss ? "enemy-card boss-enemy" : "enemy-card";
                            sb.AppendLine($"        <div class=\"{cardClass}\">");
                            sb.AppendLine("          <div class=\"enemy-sprite-container\">");
                            sb.AppendLine($"            <div class=\"enemy-sprite\" style=\"background-color:{attributeColor}\">");
                            sb.AppendLine($"              <img src=\"assets/{GetSafeFileName(rp.Name)}.png\" alt=\"{H(rp.Name)}\" onerror=\"this.src='assets/missing.png'\">");
                            sb.AppendLine("            </div>");
                            sb.AppendLine("          </div>");
                            sb.AppendLine($"          <div class=\"enemy-name\">{H(rp.Name)}</div>");
                            sb.AppendLine($"          <div class=\"enemy-version\">Version {rp.Version}"
                                + (pet != null ? " | " + H(Stages.Name(pet.Stage)) : "") + "</div>");
                            if (rp.DeviceVersion.HasValue)
                            {
                                var device = devices.FirstOrDefault(d => d.DeviceVersion == rp.DeviceVersion.Value);
                                sb.AppendLine($"          <div class=\"enemy-stats\">Met by: {H(device?.Name ?? "device " + rp.DeviceVersion.Value)}</div>");
                            }
                            if (pet == null)
                                sb.AppendLine("          <div class=\"enemy-unlock missing-pet\">Not in monster.json</div>");
                            int? power = rp.Power ?? pet?.Power;
                            int? hp = rp.Hp ?? JourneyData.DefaultHp(protocol, pet);
                            sb.AppendLine($"          <div class=\"enemy-stats\">Power: {(power.HasValue ? power.Value.ToString() : "?")} | HP: {(hp.HasValue ? hp.Value.ToString() : "?")}</div>");
                            if ((rp.Handicap ?? 0) != 0)
                                sb.AppendLine($"          <div class=\"enemy-stats\">Handicap: {rp.Handicap}</div>");
                            if (rp.Experience.HasValue)
                                sb.AppendLine($"          <div class=\"enemy-stats\">Experience: {rp.Experience.Value}</div>");
                            if (rp.AttackPattern.Count > 0)
                                sb.AppendLine($"          <div class=\"enemy-stats\">Attack pattern: {string.Join(",", rp.AttackPattern)}</div>");
                            string joins = rp.FriendChance.HasValue && rp.FriendChance.Value < 100
                                ? $" ({rp.FriendChance.Value}%)" : "";
                            if (rp.Friends != null && rp.Friends.Count > 0)
                                sb.AppendLine($"          <div class=\"enemy-unlock\">Friends on a win{joins}: {H(string.Join(", ", rp.Friends))}</div>");
                            else if (rp.FriendChance == 0)
                                sb.AppendLine("          <div class=\"enemy-unlock\">Never joins as a Friend</div>");
                            else if (rp.Friend)
                                sb.AppendLine($"          <div class=\"enemy-unlock\">Friend on a win{joins}</div>");
                            sb.AppendLine("        </div>");
                        }
                        sb.AppendLine("      </div>");
                        sb.AppendLine("    </div>");
                    }
                    sb.AppendLine("  </div>");
                }
                sb.AppendLine("</div>");
            }

            string content = template.Replace("#ENEMIESDATA", sb.ToString());
            File.WriteAllText(Path.Combine(docPath, "enemies.html"), content);
        }

        private static string H(string text) => WebUtility.HtmlEncode(text ?? "");

        private static string PrizeText(JourneyPrize prize)
        {
            string kind;
            switch (prize.Type)
            {
                case JourneyPrize.Currency: kind = ""; break;
                case JourneyPrize.Unlock: kind = "unlock "; break;
                case JourneyPrize.CardPack: kind = "card pack "; break;
                default: kind = ""; break;
            }
            string amount = prize.Type == JourneyPrize.Currency ? prize.Amount + " " : prize.Amount != 1 ? prize.Amount + " x " : "";
            return H(amount + kind + prize.Name) + (prize.Chance != 100 ? $" ({prize.Chance}%)" : "");
        }

        private static string Safe(string name) => GetSafeFileName(name);

        /// <summary>Copies the icons the journeys and areas name (and the
        /// module's BattleIcon.png, a journey's default) as assets/icon_*.png;
        /// returns the names copied.</summary>
        private static HashSet<string> CopyIcons(List<Journey> journeys, string modulePath, string assetsPath)
        {
            var copied = new HashSet<string>();
            var names = journeys.Select(j => j.Icon).Concat(journeys.SelectMany(j => j.Areas).Select(a => a.Icon))
                .Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList();
            foreach (var name in names)
            {
                string source = Path.Combine(modulePath, "icons", name + ".png");
                if (!File.Exists(source)) continue;
                try
                {
                    File.Copy(source, Path.Combine(assetsPath, "icon_" + Safe(name) + ".png"), true);
                    copied.Add(name);
                }
                catch (System.Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[EnemyGenerator] Icon {name}: {ex.Message}");
                }
            }
            string battleIcon = Path.Combine(modulePath, "BattleIcon.png");
            if (File.Exists(battleIcon) && journeys.Any(j => string.IsNullOrEmpty(j.Icon)))
            {
                try
                {
                    File.Copy(battleIcon, Path.Combine(assetsPath, "icon_BattleIcon.png"), true);
                    copied.Add("BattleIcon");
                }
                catch (System.Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[EnemyGenerator] BattleIcon: {ex.Message}");
                }
            }
            return copied;
        }

        /// <summary>
        /// Copies the round pets' sprites to the documentation assets folder.
        /// </summary>
        private static void CopyEnemySprites(IEnumerable<string> names, string modulePath, string assetsPath, Module module)
        {
            // Create a missing.png placeholder
            CreateMissingSpritePlaceholder(assetsPath);

            var uniqueEnemyNames = names.Where(n => !string.IsNullOrEmpty(n)).Distinct();
            var nameFormat = module?.NameFormat ?? SpriteUtils.DefaultNameFormat;

            foreach (var enemyName in uniqueEnemyNames)
            {
                try
                {
                    // Use new sprite loading system with format support
                    string primary = module?.PrimarySpriteFormat ?? "Color";
                    string secondary = module?.SecondarySpriteFormat ?? "HD";
                    var sprite = SpriteUtils.LoadSingleSprite(enemyName, modulePath, nameFormat, primary, secondary);
                    if (sprite != null)
                    {
                        string safeFileName = GetSafeFileName(enemyName) + ".png";
                        string outputPath = Path.Combine(assetsPath, safeFileName);

                        // Save the sprite to the assets folder
                        sprite.Save(outputPath, ImageFormat.Png);
                        System.Diagnostics.Debug.WriteLine($"[EnemyGenerator] Copied sprite for {enemyName} to {outputPath}");
                    }
                    else
                    {
                        System.Diagnostics.Debug.WriteLine($"[EnemyGenerator] No sprite found for enemy {enemyName}");
                    }
                }
                catch (System.Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[EnemyGenerator] Error copying sprite for {enemyName}: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Creates a simple missing sprite placeholder.
        /// </summary>
        private static void CreateMissingSpritePlaceholder(string assetsPath)
        {
            try
            {
                string missingPath = Path.Combine(assetsPath, "missing.png");
                if (!File.Exists(missingPath))
                {
                    // Create a simple 48x48 gray square with "?" text
                    using (var bitmap = new Bitmap(48, 48))
                    using (var graphics = Graphics.FromImage(bitmap))
                    {
                        graphics.FillRectangle(Brushes.LightGray, 0, 0, 48, 48);
                        graphics.DrawRectangle(Pens.Gray, 0, 0, 47, 47);

                        using (var font = new Font("Arial", 20, FontStyle.Bold))
                        {
                            var textSize = graphics.MeasureString("?", font);
                            var x = (48 - textSize.Width) / 2;
                            var y = (48 - textSize.Height) / 2;
                            graphics.DrawString("?", font, Brushes.DarkGray, x, y);
                        }

                        bitmap.Save(missingPath, ImageFormat.Png);
                    }
                }
            }
            catch (System.Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[EnemyGenerator] Error creating missing.png: {ex.Message}");
            }
        }

        /// <summary>
        /// Converts a pet name to a safe filename.
        /// </summary>
        private static string GetSafeFileName(string petName)
        {
            return petName.Replace(" ", "_")
                         .Replace("(", "")
                         .Replace(")", "")
                         .Replace(":", "_")
                         .Replace("/", "_")
                         .Replace("\\", "_")
                         .Replace("?", "_")
                         .Replace("*", "_")
                         .Replace("\"", "_")
                         .Replace("<", "_")
                         .Replace(">", "_")
                         .Replace("|", "_");
        }
    }
}
