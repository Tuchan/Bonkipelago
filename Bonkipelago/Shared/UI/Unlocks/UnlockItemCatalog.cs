using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;

namespace Bonkipelago.UI
{
    internal static class UnlockItemCatalog
    {
        private static readonly string[] Rarities = { "Common", "Rare", "Epic", "Legendary" };

        internal sealed record Section(string Title, List<KeyValuePair<string, int>> Items);

        internal static List<Section> Read(IDictionary<string, object> slot, bool legacyNames, bool showSkins)
        {
            var items = ReadCounts(slot, legacyNames);
            var sections = new List<Section>();

            void AddSection(string title, IEnumerable<string> names)
            {
                var entries = new List<KeyValuePair<string, int>>();
                foreach (var name in names)
                    if (items.Remove(name, out var count))
                        entries.Add(new(name, count));
                if (entries.Count > 0)
                    sections.Add(new Section(title, entries));
            }

            AddSection("Maps & Tiers", QuestTiers.ByMap.Keys
                .SelectMany(map => new[] { "Progressive Tier - " + map, "Map - " + map })
                .Concat(new[] { "Progressive - Fog", "Unlock - Fog" }));
            AddSection("Starting Items", Rarities.SelectMany(rarity =>
                new[] { "Starting Item - " + rarity, "Starting Slot - " + rarity }));
            AddSection("Shop Items / Upgrades", new[]
            {
                ItemNames.Shop("Silver"), ItemNames.Shop("Refresh"), ItemNames.Shop("Skip"), ItemNames.Shop("Banish"),
                ItemNames.WeaponSlot, ItemNames.LegacyWeaponSlot, ItemNames.TomeSlot, ItemNames.LegacyTomeSlot,
                ItemNames.Shop("Boombox"), ItemNames.Shop("Toggler"), ArchipelagoChests.UpgradeItem
            });
            AddSection("Interactables", new[] { "Unlock - Microwaves" }
                .Concat(Rarities.Select(rarity => "Microwave - " + rarity))
                .Concat(new[]
                {
                    "Unlock - Shady Guy", "Shady Guy - Black", "Shady Guy - Blue", "Shady Guy - Pink", "Shady Guy - Gold",
                    "Unlock - Crypt", "Unlock - Chests", "Chest - Normal", "Chest - Free", "Chest - Crypt", "Chest - Ghost",
                    "Unlock - Pots", "Pot - Normal", "Pot - Silver"
                }));
            AddSection("Shrines", new[]
            {
                "Unlock - Shrines", "Unlock - Moai", "Unlock - Balance Shrine", "Unlock - Shrine of Succ",
                "Unlock - Greed Shrine", "Unlock - Boss Curse Shrine", "Unlock - Challenge Shrine"
            });
            AddSection("Shrine Upgrades", Shrines.StatNames.Select(stat => "Shrine Upgrade - " + stat));
            AddSection("Powerups", GameData.Powerups.Select(powerup => "Powerup - " + powerup.Name));
            AddSection("Traps", items.Keys.Where(name => name.StartsWith("Trap - ", StringComparison.Ordinal)).ToArray());
            AddSection("Fillers", new[] { "Filler - Chest", "Filler - Moai", "Filler - Shrine" });
            if (showSkins)
                AddSection("Skins", ItemNames.SkinNames());
            AddSection("Miscellaneous", items.Keys.Where(name => showSkins || !name.StartsWith("Skin - ", StringComparison.Ordinal)).ToArray());
            return sections;
        }

        private static SortedDictionary<string, int> ReadCounts(IDictionary<string, object> slot, bool legacyNames)
        {
            JToken Option(string key)
            {
                if (!slot.TryGetValue(key, out var value) || value == null) return null;
                return value switch
                {
                    JToken token => token,
                    bool or int or long or double or string => new JValue(value),
                    _ => JToken.FromObject(value)
                };
            }

            var items = new SortedDictionary<string, int>(StringComparer.Ordinal);
            if (Option("unlock_item_counts") is JObject counts)
            {
                foreach (var item in counts.Properties())
                    Add(items, item.Name, item.Value.Value<int>());
                return items;
            }

            foreach (var skin in ItemNames.SkinNames())
                Add(items, skin);

            if (Option("map_progress_items") is JArray progression)
            {
                foreach (var item in progression.Values<string>())
                {
                    if (item.StartsWith("Progressive Tier - ", StringComparison.Ordinal))
                    {
                        var map = item.Substring("Progressive Tier - ".Length);
                        Add(items, item, QuestTiers.ByMap.TryGetValue(map, out var tiers) ? tiers.Length : 1);
                    }
                    else if (item.StartsWith("Map - ", StringComparison.Ordinal) || item.StartsWith("Unlock - ", StringComparison.Ordinal)
                        || item.StartsWith("Microwave - ", StringComparison.Ordinal) || item.StartsWith("Pot - ", StringComparison.Ordinal)
                        || item.StartsWith("Chest - ", StringComparison.Ordinal))
                    {
                        Add(items, item);
                    }
                }
            }

            var powerups = Option("powerups") as JObject;
            foreach (var powerup in GameData.Powerups)
                if (powerups == null || Utils.IsOn(powerups[powerup.Id]))
                    Add(items, "Powerup - " + powerup.Name);

            if (Shrines.Mode != ShrineMode.Off)
                Add(items, "Unlock - Shrines");
            if (Shrines.Mode == ShrineMode.Stats)
                AddGroup(items, "Shrine Upgrade", Shrines.StatNames);
            if (RunInteractables.ShadyMode == InteractableMode.Split)
                AddGroup(items, "Shady Guy", GameData.ShadyColors);

            if (MapFog.Mode == FogMode.Progressive)
                Add(items, "Progressive - Fog", MapFog.Steps);
            if (MapFog.Mode == FogMode.Unlock)
                Add(items, "Unlock - Fog");

            var startingPrefix = legacyNames ? "Starting Slot - " : "Starting Item - ";
            var extraStartingItems = Utils.IsOn(Option("run_start_items"));
            foreach (var rarity in Rarities)
            {
                var extra = extraStartingItems ? Option("run_start_" + rarity.ToLowerInvariant())?.Value<int>() ?? 0 : 0;
                Add(items, startingPrefix + rarity, 1 + extra);
            }

            Add(items, legacyNames ? ItemNames.LegacyWeaponSlot : ItemNames.WeaponSlot, SlotUnlocks.WeaponMax - SlotUnlocks.WeaponStart);
            Add(items, legacyNames ? ItemNames.LegacyTomeSlot : ItemNames.TomeSlot, SlotUnlocks.TomeMax - SlotUnlocks.TomeStart);
            Add(items, ArchipelagoChests.UpgradeItem, Option("chest_upgrade_steps")?.Value<int>() ?? 0);

            var chargeLimit = Option("shop_charge_max")?.Value<int?>() ?? 6;
            foreach (var shop in new[] { "Refresh", "Skip", "Banish" })
                Add(items, ItemNames.Shop(shop), Option("shop_" + shop.ToLowerInvariant() + "_max")?.Value<int?>()
                    ?? chargeLimit);
            Add(items, ItemNames.Shop("Silver"), 20);
            Add(items, ItemNames.Shop("Boombox"));
            Add(items, ItemNames.Shop("Toggler"));

            if (Utils.IsOn(Option("traps_enabled")) && Option("traps") is JObject traps)
                foreach (var trap in traps.Properties())
                    if (Utils.IsOn(trap.Value["enabled"]))
                        Add(items, "Trap - " + CultureInfo.InvariantCulture.TextInfo.ToTitleCase(trap.Name.Replace('_', ' ')),
                            trap.Value.Value<int>("count"));

            foreach (var reward in new[] { "Chest", "Moai", "Shrine" })
            {
                var count = Option("reward_" + reward.ToLowerInvariant())?.Value<int?>();
                items["Filler - " + reward] = count.HasValue ? 1 + count.Value : 0;
            }

            return items;
        }

        private static void AddGroup(IDictionary<string, int> items, string prefix, IEnumerable<string> names)
        {
            foreach (var name in names)
                Add(items, prefix + " - " + name);
        }

        private static void Add(IDictionary<string, int> items, string name, int count = 1)
        {
            if (count <= 0 || name.StartsWith("Character - ", StringComparison.Ordinal) || name.StartsWith("Weapon - ", StringComparison.Ordinal)
                || name.StartsWith("Tome - ", StringComparison.Ordinal) || name.StartsWith("Item - ", StringComparison.Ordinal)
                || name.StartsWith("Hat - ", StringComparison.Ordinal))
                return;
            items[name] = count;
        }
    }
}
