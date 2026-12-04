using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Newtonsoft.Json.Linq;

namespace Bonkipelago
{
    internal class QuestLocation
    {
        public string Character;
        public string LocationName;
        public long LocationId;
    }

    internal static class QuestTiers
    {
        public const string StartingMap = "Forest";
        public static IReadOnlyList<string> Names { get; internal set; } = Array.Empty<string>();
        internal static readonly Dictionary<string, string[]> ByMap = new(StringComparer.Ordinal);

        public static bool Counts(IReadOnlyList<string> tiers, string tier)
        {
            if (tiers == null || tiers.Count == 0)
                return true;
            if (string.IsNullOrEmpty(tier))
                return tiers.Count == Names.Count;
            for (var i = 0; i < tiers.Count; i++)
            {
                if (tiers[i] == tier)
                    return true;
            }
            return false;
        }
    }

    internal class QuestDef
    {
        public string Id;
        public string Description;
        public string Reward;
        public bool Character;
        public string Enemy;
        public string Weapon;
        public string Tome;
        public List<string> Tomes;
        public List<string> Enemies;
        public List<string> Weapons;
        public string CountMode;
        public int Count;
        public int Amount;
        public string Kind;
        public bool All;
        public bool Live;
        public string Rule;
        public List<string> Tiers;
        public List<string> Rarities;
        public string LocationName;
        public long LocationId;
        public bool HasLocationId;
        public List<QuestLocation> Locations;

        public bool IsKill => string.IsNullOrEmpty(Kind) || Kind == "kill";

        public bool MatchesEnemy(string id, string enumName)
        {
            if (Enemies != null && Enemies.Count > 0)
                return Enemies.Contains(id) || Enemies.Contains(enumName);
            return string.IsNullOrEmpty(Enemy) || Enemy == "any" || Enemy == id || Enemy == enumName;
        }

        public bool MatchesWeapon(string id)
        {
            return Weapons != null && Weapons.Count > 0
                ? Weapons.Contains(id)
                : Weapon == "any" || Weapon == id;
        }

        public bool AssignedTo(string character)
        {
            if (!Character || string.IsNullOrEmpty(character))
                return false;
            if (Locations == null)
                return true;
            foreach (var loc in Locations)
            {
                if (loc.Character == character)
                    return true;
            }
            return false;
        }

        public string LocationNameFor(string character)
        {
            if (Locations != null)
            {
                foreach (var loc in Locations)
                {
                    if (loc.Character == character)
                        return loc.LocationName;
                }
                return "";
            }
            return LocationName ?? "";
        }

        public bool TryLocationId(string character, out long id)
        {
            if (Locations != null)
            {
                foreach (var loc in Locations)
                {
                    if (loc.Character == character)
                    {
                        id = loc.LocationId;
                        return true;
                    }
                }
                id = 0;
                return false;
            }
            id = LocationId;
            return HasLocationId;
        }

        public bool MatchesLocation(string locationName)
        {
            if (Locations != null)
            {
                foreach (var loc in Locations)
                {
                    if (SameLocation(locationName, loc.LocationName))
                        return true;
                }
                return false;
            }
            return SameLocation(locationName, LocationName);
        }

        private static bool SameLocation(string locationName, string questLocationName)
        {
            if (string.IsNullOrEmpty(locationName) || string.IsNullOrEmpty(questLocationName))
                return false;
            return locationName == questLocationName
                || locationName == "Check: " + questLocationName
                || locationName.EndsWith(questLocationName, StringComparison.Ordinal);
        }
    }

    internal class PowerupDef
    {
        public string Id;
        public string Name;
        public string Pickup;
    }

    internal static class GameData
    {
        public const string QuestIdPrefix = "bonkipelago_";

        public static long BaseId { get; private set; }
        public static IReadOnlyList<string> DefaultSkinInternalNames { get; private set; }
        public static IReadOnlyList<QuestDef> Quests { get; private set; }
        public static HashSet<string> ShadyColors { get; private set; }
        public static HashSet<string> MicrowaveTiers { get; private set; }
        public static HashSet<string> PotTypes { get; private set; }
        public static HashSet<string> ChestKinds { get; private set; }
        public static HashSet<string> DifficultyKinds { get; private set; }
        public static IReadOnlyList<PowerupDef> Powerups { get; private set; }

        private static Dictionary<string, long> _locationIds;
        public static IReadOnlyDictionary<string, long> LocationIds => _locationIds;

        public static string QuestInternalName(string questId)
        {
            return QuestIdPrefix + questId;
        }

        static List<PowerupDef> ReadPowerups(JObject json)
        {
            if (json["powerups"] is not JObject powerups)
                throw new InvalidOperationException("game_data.json is missing powerups");
            var list = new List<PowerupDef>();
            foreach (var entry in powerups.Properties())
            {
                var name = entry.Value["name"]?.Value<string>();
                var pickup = entry.Value["pickup"]?.Value<string>();
                if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(pickup))
                    throw new InvalidOperationException($"game_data.json powerup {entry.Name} needs name and pickup");
                list.Add(new PowerupDef { Id = entry.Name, Name = name, Pickup = pickup });
            }
            return list;
        }

        static HashSet<string> Names(JObject json, string key)
        {
            if (json["interactables"]?[key] is not JArray names)
                throw new InvalidOperationException("game_data.json is missing interactables." + key);
            var set = new HashSet<string>();
            foreach (var name in names)
            {
                var text = name.Value<string>();
                if (!string.IsNullOrEmpty(text))
                    set.Add(text);
            }
            return set;
        }

        public static string QuestLocationName(QuestDef def, string character)
        {
            if (def == null)
                return "";
            return def.LocationNameFor(character);
        }

        static GameData()
        {
            var assembly = Assembly.GetExecutingAssembly();
            using var stream = assembly.GetManifestResourceStream("game_data.json");
            if (stream == null)
                throw new InvalidOperationException("game_data.json is not embedded");
            using var reader = new StreamReader(stream);
            var json = JObject.Parse(reader.ReadToEnd());
            ItemNames.Load(json);
            ShadyColors = Names(json, "shady_colors");
            MicrowaveTiers = Names(json, "microwave_tiers");
            PotTypes = Names(json, "pot_types");
            ChestKinds = Names(json, "chest_kinds");
            DifficultyKinds = Names(json, "difficulty_kinds");
            Powerups = ReadPowerups(json);
            QuestTiers.ByMap.Clear();
            var tierNames = new List<string>();
            if (json["progressive_tiers"] is JObject progressive)
            {
                foreach (var tier in progressive.Properties())
                {
                    var count = tier.Value.Value<int>();
                    string[] built;
                    if (count <= 1)
                        built = new[] { tier.Name };
                    else
                    {
                        built = new string[count];
                        for (var i = 0; i < count; i++)
                            built[i] = tier.Name + " " + (i + 1);
                    }
                    QuestTiers.ByMap[tier.Name] = built;
                    tierNames.AddRange(built);
                }
            }
            QuestTiers.Names = tierNames;

            BaseId = json["base_id"].Value<long>();
            var characters = json["characters"].ToObject<List<string>>();
            var skins = (JObject)json["skins"];
            var defaultSkins = new List<string>();
            foreach (var c in characters)
            {
                if (skins[c] is JArray skinArr && skinArr.Count > 0)
                    defaultSkins.Add(skinArr[0].Value<string>());
            }
            DefaultSkinInternalNames = defaultSkins;

            var questDefs = new List<QuestDef>();
            if (json["quests"] is JArray questArr)
            {
                foreach (var q in questArr)
                    questDefs.Add(ReadQuest(q));
            }

            _locationIds = new Dictionary<string, long>();
            var perCharacter = ChestsPerCharacterLimit;
            for (var c = 0; c < characters.Count; c++)
            {
                for (var n = 0; n < perCharacter; n++)
                {
                    var index = c * perCharacter + n;
                    _locationIds[$"AP Chest {n + 1} - {characters[c]}"] = BaseId + index;
                }
            }
            SetQuests(questDefs);
        }

        public static void SetQuests(List<QuestDef> quests)
        {
            Quests = quests;
            var stale = new List<string>();
            foreach (var key in _locationIds.Keys)
            {
                if (key.StartsWith("Quest - "))
                    stale.Add(key);
            }
            foreach (var key in stale)
                _locationIds.Remove(key);
            foreach (var quest in quests)
            {
                if (quest.Locations != null)
                {
                    foreach (var loc in quest.Locations)
                    {
                        if (string.IsNullOrEmpty(loc.LocationName))
                            continue;
                        _locationIds[loc.LocationName] = loc.LocationId;
                    }
                    continue;
                }
                if (quest.HasLocationId && !string.IsNullOrEmpty(quest.LocationName))
                    _locationIds[quest.LocationName] = quest.LocationId;
            }
        }

        public static List<QuestDef> ParseQuests(object raw)
        {
            var token = raw as JToken ?? JToken.FromObject(raw);
            var quests = new List<QuestDef>();
            foreach (var entry in token)
            {
                var characterToken = entry["character"];
                bool character;
                if (characterToken == null || characterToken.Type == JTokenType.Null)
                    character = entry["scope"]?.Value<string>() == "character";
                else if (characterToken.Type == JTokenType.Boolean)
                    character = characterToken.Value<bool>();
                else
                    character = characterToken.Value<long>() != 0;

                quests.Add(ReadQuest(entry, character));
            }
            return quests;
        }

        private static QuestDef ReadQuest(JToken entry, bool? character = null)
        {
            if (character == null)
                character = entry["character"]?.Value<bool>() ?? false;

            var kind = entry["kind"]?.Value<string>();
            if (string.IsNullOrEmpty(kind))
                kind = "kill";

            var all = false;
            var allToken = entry["all"];
            if (allToken != null && allToken.Type == JTokenType.Boolean)
                all = allToken.Value<bool>();

            var count = 1;
            var amount = 1;
            var countToken = entry["count"];
            if (countToken != null && countToken.Type != JTokenType.Null)
            {
                if (countToken.Type == JTokenType.String)
                {
                    if (string.Equals(countToken.Value<string>(), "all", StringComparison.OrdinalIgnoreCase))
                        all = true;
                }
                else if (!all)
                {
                    count = countToken.Value<int>();
                }
            }

            var rule = entry["rule"]?.Value<string>();
            if (string.IsNullOrEmpty(rule))
                rule = "any";

            List<string> tiers = null;
            if (entry["tiers"] is JArray tierArr)
            {
                tiers = new List<string>();
                foreach (var tier in tierArr)
                {
                    var name = tier.Value<string>();
                    if (!string.IsNullOrEmpty(name) && !tiers.Contains(name))
                        tiers.Add(name);
                }
            }

            if ((tiers == null || tiers.Count == 0) && entry["maps"] is JArray mapArr)
            {
                tiers = new List<string>();
                foreach (var map in mapArr)
                {
                    var name = map.Value<string>();
                    if (string.IsNullOrEmpty(name) || !QuestTiers.ByMap.TryGetValue(name, out var mapTiers))
                        continue;
                    foreach (var tierName in mapTiers)
                    {
                        if (!tiers.Contains(tierName))
                            tiers.Add(tierName);
                    }
                }
            }
            else if ((tiers == null || tiers.Count == 0) && kind != "character_level")
                tiers = new List<string>(QuestTiers.Names);

            if (kind == "complete_tier")
            {
                all = rule != "every";
                if (!all)
                    count = tiers != null && tiers.Count > 0 ? tiers.Count : 1;
            }
            else if (kind == "survive_swarm")
            {
                all = false;
                var secondsToken = entry["seconds"];
                if (secondsToken != null && secondsToken.Type != JTokenType.Null)
                    count = secondsToken.Value<int>();
                else
                {
                    var minutesToken = entry["minutes"];
                    if (minutesToken != null && minutesToken.Type != JTokenType.Null)
                        count = minutesToken.Value<int>() * 60;
                }
                if (count < 1)
                    count = 1;
            }
            else if (kind == "weapon_level" || kind == "tome_level" || kind == "character_level" || kind == "run_level")
            {
                all = false;
                var levelToken = entry["level"];
                if (levelToken != null && levelToken.Type != JTokenType.Null)
                    count = levelToken.Value<int>();
                if (count < 1)
                    count = 1;
                if (kind == "character_level")
                {
                    var amountToken = entry["amount"];
                    if (amountToken != null && amountToken.Type != JTokenType.Null)
                        amount = amountToken.Value<int>();
                    if (amount < 1)
                        amount = 1;
                }
            }
            else if (kind == "weapon_kill" || kind == "blow_microwave")
            {
                all = false;
            }
            else if (kind == "greed_shrines")
            {
                all = true;
                count = 1;
            }

            var live = Utils.IsOn(entry["live"]);

            List<string> rarities = null;
            if (kind == "blow_microwave" && entry["rarities"] is JArray rarityNames)
                rarities = rarityNames.ToObject<List<string>>();

            var locationIdToken = entry["location_id"];
            var hasLocationId = locationIdToken != null && locationIdToken.Type != JTokenType.Null;
            List<QuestLocation> locations = null;
            if (entry["locations"] is JArray locArr)
            {
                locations = new List<QuestLocation>();
                foreach (var loc in locArr)
                {
                    locations.Add(new QuestLocation
                    {
                        Character = loc["character"]?.Value<string>() ?? "",
                        LocationName = loc["location_name"]?.Value<string>() ?? "",
                        LocationId = loc["location_id"]?.Value<long>() ?? 0,
                    });
                }
            }

            return new QuestDef
            {
                Id = entry["id"]?.Value<string>(),
                Description = entry["description"]?.Value<string>() ?? "",
                Reward = entry["reward"]?.Value<string>() ?? "",
                Character = character.Value,
                Enemy = entry["enemy"]?.Value<string>() ?? "",
                Weapon = entry["weapon"]?.Value<string>() ?? "",
                Tome = entry["tome"]?.Value<string>() ?? "",
                Tomes = (entry["tomes"] as JArray)?.ToObject<List<string>>(),
                Enemies = (entry["enemies"] as JArray)?.ToObject<List<string>>(),
                Weapons = (entry["weapons"] as JArray)?.ToObject<List<string>>(),
                CountMode = entry["count_mode"]?.Value<string>() ?? "combined",
                Count = count < 1 ? 1 : count,
                Amount = amount < 1 ? 1 : amount,
                Kind = kind,
                All = all,
                Live = live,
                Rule = rule,
                Tiers = tiers,
                Rarities = rarities,
                LocationName = entry["location_name"]?.Value<string>() ?? "",
                LocationId = hasLocationId ? locationIdToken.Value<long>() : 0,
                HasLocationId = hasLocationId,
                Locations = locations,
            };
        }

        const int ChestsPerCharacterLimit = 100;
    }
}