using OmnipetModuleEditor.Models;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;

namespace OmnipetModuleEditor.Utils
{
    /// <summary>
    /// Utility methods for Pet operations and data loading.
    /// </summary>
    public static class PetUtils
    {
        /// <summary>
        /// The Digimon modules' name format, the default (SpriteUtils.DefaultNameFormat).
        /// A module's own may also be "$_kun" or "$_chi" (OwnFormat): load sprites with
        /// NameFormatOf(module), not with this.
        /// </summary>
        public const string FixedNameFormat = SpriteUtils.DefaultNameFormat;

        /// <summary>The name format the module's sprite sets use: its own
        /// name_format, "$_dmc" when it has none.</summary>
        public static string NameFormatOf(Module module)
        {
            return SpriteUtils.NameFormatOrDefault(module?.NameFormat);
        }

        /// <summary>
        /// Loads pets from the monster.json file.
        /// </summary>
        public static List<Pet> LoadPetsFromJson(string modulePath)
        {
            var pets = new List<Pet>();
            if (string.IsNullOrEmpty(modulePath))
                return pets;

            string monsterPath = Path.Combine(modulePath, "monster.json");
            if (File.Exists(monsterPath))
            {
                try
                {
                    string json = File.ReadAllText(monsterPath);
                    using (var doc = JsonDocument.Parse(json))
                    {
                        var root = doc.RootElement;
                        if (root.TryGetProperty("monster", out var monstersElement))
                        {
                            pets = JsonSerializer.Deserialize<List<Pet>>(monstersElement.GetRawText());
                            // Bring routes written in the old jogress format
                            // up to the current one, so everything downstream
                            // (and the next save) sees a single shape.
                            foreach (var p in pets ?? new List<Pet>())
                                foreach (var e in p.Evolve ?? new List<Evolution>())
                                {
                                    e.NormalizeJogress();
                                    e.NormalizeItem();
                                }
                        }
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        string.Format(Properties.Resources.ErrorLoadingMonster, ex.Message),
                        Properties.Resources.Error,
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
            }
            return pets;
        }

        public static void SortPets(this List<Pet> pets)
        {
            if (pets == null) return;
            
            // Check if any pet in the list has an Index value set (excluding stage 0 pets)
            bool useIndex = pets.Any(p => p.Stage != 0 && p.Index.HasValue && p.Index.Value >= 0);
            
            pets.Sort((a, b) =>
            {
                // First sort by version - version 0 should be at the top
                // Handle version 0 specially: version 0 should always be first
                if (a.Version == 0 && b.Version != 0) return -1;  // a comes before b
                if (b.Version == 0 && a.Version != 0) return 1;   // b comes before a
                
                // Both are version 0 or neither is version 0 - compare normally
                int cmp = a.Version.CompareTo(b.Version);
                if (cmp != 0) return cmp;
                
                // If using index, sort by index (stage 0 pets always have index -1)
                if (useIndex)
                {
                    int indexA = (a.Stage == 0) ? -1 : (a.Index ?? int.MaxValue);
                    int indexB = (b.Stage == 0) ? -1 : (b.Index ?? int.MaxValue);
                    cmp = indexA.CompareTo(indexB);
                    if (cmp != 0) return cmp;
                }
                
                // Fall back to stage then name
                cmp = a.Stage.CompareTo(b.Stage);
                if (cmp != 0) return cmp;
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
        }

        /// <summary>A deep copy of every field the model saves (personality,
        /// tags, rpm, availability, encounter fields, temporary evolutions...),
        /// through the model's own JSON, so a pasted pet shares no route with
        /// the one it was copied from. The old field-by-field copy missed
        /// those and shared the evolve routes.</summary>
        public static Pet ClonePet(Pet pet)
        {
            if (pet == null) return null;
            return JsonSerializer.Deserialize<Pet>(JsonSerializer.Serialize(pet));
        }

        /// <summary>
        /// Loads all pet sprites for a given pet using the new sprite loading system.
        /// </summary>
        public static List<Image> LoadPetSprites(string modulePath, Module module, Pet pet, int spriteCount = 15)
        {
            if (pet == null || string.IsNullOrEmpty(modulePath))
                return new List<Image>();

            string primary = module?.PrimarySpriteFormat ?? "Color";
            string secondary = module?.SecondarySpriteFormat ?? "HD";
            var spritesDict = SpriteUtils.LoadPetSprites(pet.Name, modulePath, NameFormatOf(module), spriteCount, primary, secondary);
            return SpriteUtils.ConvertSpritesToList(spritesDict, spriteCount);
        }

        /// <summary>
        /// Loads a single pet sprite (frame 0) for display purposes.
        /// </summary>
        public static Image LoadSinglePetSprite(string petName, string modulePath, Module module = null)
        {
            if (string.IsNullOrEmpty(petName) || string.IsNullOrEmpty(modulePath))
                return null;

            string primary = module?.PrimarySpriteFormat ?? "Color";
            string secondary = module?.SecondarySpriteFormat ?? "HD";
            var sprites = SpriteUtils.LoadPetSprites(petName, modulePath, NameFormatOf(module), 1, primary, secondary);
            return sprites.ContainsKey("0") ? sprites["0"] : null;
        }

        public static Dictionary<int, Image> LoadAtkSprites(string modulePath, string primaryFormat = null)
        {
            Dictionary<int, Image> atkSprites = new Dictionary<int, Image>();
            string modulesDir = Path.GetDirectoryName(modulePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            string rootDir = Path.GetDirectoryName(modulesDir);
            string resourcesAtk = Path.Combine(rootDir, "assets", "atk");

            string moduleAtk = Path.Combine(modulePath, "atk");
            bool moduleAtkExists = Directory.Exists(moduleAtk);

            bool isDot = string.Equals(primaryFormat, "Dot", StringComparison.OrdinalIgnoreCase);

            int i = 1;
            bool foundSprites = true;
            while (foundSprites)
            {
                string path = null;

                // Try module-local folder first
                if (moduleAtkExists)
                {
                    if (isDot)
                    {
                        string dotPath = Path.Combine(moduleAtk, $"{i}_Dot.png");
                        if (File.Exists(dotPath)) path = dotPath;
                    }
                    if (path == null)
                    {
                        string customPath = Path.Combine(moduleAtk, $"{i}.png");
                        if (File.Exists(customPath)) path = customPath;
                    }
                }

                // Fall back to assets folder
                if (path == null)
                {
                    if (isDot)
                    {
                        string dotPath = Path.Combine(resourcesAtk, $"{i}_Dot.png");
                        if (File.Exists(dotPath)) path = dotPath;
                    }
                    if (path == null)
                    {
                        string fallbackPath = Path.Combine(resourcesAtk, $"{i}.png");
                        if (File.Exists(fallbackPath)) path = fallbackPath;
                    }
                }

                if (path != null)
                {
                    try { atkSprites[i] = Image.FromFile(path); }
                    catch { atkSprites[i] = null; }
                    i++;
                }
                else
                {
                    foundSprites = false;
                }
            }
            return atkSprites;
        }

        /// <summary>
        /// Loads critical attack sprites from atk_crit folder with the same fallback logic as LoadAtkSprites.
        /// </summary>
        public static Dictionary<int, Image> LoadAtkCritSprites(string modulePath, string primaryFormat = null)
        {
            Dictionary<int, Image> atkCritSprites = new Dictionary<int, Image>();
            string modulesDir = Path.GetDirectoryName(modulePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            string rootDir = Path.GetDirectoryName(modulesDir);
            string resourcesAtkCrit = Path.Combine(rootDir, "assets", "atk_crit");

            string moduleAtkCrit = Path.Combine(modulePath, "atk_crit");
            bool moduleAtkCritExists = Directory.Exists(moduleAtkCrit);

            bool isDot = string.Equals(primaryFormat, "Dot", StringComparison.OrdinalIgnoreCase);

            int i = 1;
            bool foundSprites = true;
            while (foundSprites)
            {
                string path = null;

                if (moduleAtkCritExists)
                {
                    if (isDot)
                    {
                        string dotPath = Path.Combine(moduleAtkCrit, $"{i}_Dot.png");
                        if (File.Exists(dotPath)) path = dotPath;
                    }
                    if (path == null)
                    {
                        string customPath = Path.Combine(moduleAtkCrit, $"{i}.png");
                        if (File.Exists(customPath)) path = customPath;
                    }
                }

                if (path == null)
                {
                    if (isDot)
                    {
                        string dotPath = Path.Combine(resourcesAtkCrit, $"{i}_Dot.png");
                        if (File.Exists(dotPath)) path = dotPath;
                    }
                    if (path == null)
                    {
                        string fallbackPath = Path.Combine(resourcesAtkCrit, $"{i}.png");
                        if (File.Exists(fallbackPath)) path = fallbackPath;
                    }
                }

                if (path != null)
                {
                    try { atkCritSprites[i] = Image.FromFile(path); }
                    catch { atkCritSprites[i] = null; }
                    i++;
                }
                else
                {
                    foundSprites = false;
                }
            }
            return atkCritSprites;
        }

        /// <summary>
        /// Gets the color for a given attribute.
        /// </summary>
        public static Color GetAttributeColor(string attr)
        {
            switch (attr)
            {
                case "Da": return Color.FromArgb(66, 165, 245);      // Data
                case "Va": return Color.FromArgb(102, 187, 106);     // Vaccine
                case "Vi": return Color.FromArgb(237, 83, 80);       // Virus
                case "": return Color.FromArgb(171, 71, 188);        // Free
                default: return Color.FromArgb(171, 71, 188);        // Free (fallback)
            }
        }

        /// <summary>
        /// Converts attribute enum to JSON string.
        /// </summary>
        public static string AttributeEnumToJson(AttributeEnum attr)
        {
            switch (attr)
            {
                case AttributeEnum.DATA: return "Da";
                case AttributeEnum.VACCINE: return "Va";
                case AttributeEnum.VIRUS: return "Vi";
                case AttributeEnum.FREE:
                default: return "";
            }
        }

        /// <summary>
        /// Converts JSON string to attribute enum.
        /// </summary>
        public static AttributeEnum JsonToAttributeEnum(string attr)
        {
            switch (attr)
            {
                case "Da": return AttributeEnum.DATA;
                case "Va": return AttributeEnum.VACCINE;
                case "Vi": return AttributeEnum.VIRUS;
                case "":

                default: return AttributeEnum.FREE;
            }
        }
    }
}
