using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Bonkipelago
{
    internal static class ItemNames
    {
        internal const string WeaponSlot = "Shop - Weapon Slot";
        internal const string TomeSlot = "Shop - Tome Slot";
        internal const string LegacyWeaponSlot = "Starting Slot - Weapon";
        internal const string LegacyTomeSlot = "Starting Slot - Tome";

        static readonly Dictionary<string, Dictionary<string, string>> Labels = new();
        static readonly Dictionary<string, Dictionary<string, string>> Ids = new();

        public static void Load(JObject json)
        {
            var names = (JObject)json["names"];
            LoadGroup(names, "characters", json["characters"].ToObject<List<string>>());
            LoadGroup(names, "weapons", json["weapons"].ToObject<List<string>>());
            var itemIds = new List<string>();
            foreach (var item in ((JObject)json["items"]).Properties())
                itemIds.Add(item.Name);
            LoadGroup(names, "items", itemIds);
            LoadGroup(names, "tomes", json["tomes"].ToObject<List<string>>());
            LoadGroup(names, "hats", json["hats"].ToObject<List<string>>());
            var shop = new List<string>();
            foreach (var prop in ((JObject)json["shop_items"]).Properties())
                shop.Add(prop.Name);
            LoadGroup(names, "shop", shop);
            var skins = new List<string>();
            var skinMap = (JObject)json["skins"];
            foreach (var character in json["characters"].ToObject<List<string>>())
            {
                var list = (JArray)skinMap[character];
                for (var i = 1; i < list.Count; i++)
                    skins.Add(list[i].Value<string>());
            }
            LoadGroup(names, "skins", skins);
        }

        static void LoadGroup(JObject names, string group, List<string> ids)
        {
            var source = (JObject)names[group];
            var labels = new Dictionary<string, string>();
            var reverse = new Dictionary<string, string>();
            foreach (var id in ids)
            {
                var label = source[id]?.Value<string>();
                if (string.IsNullOrEmpty(label))
                    throw new InvalidOperationException("No display name for " + group + " " + id);
                if (reverse.ContainsKey(label))
                    throw new InvalidOperationException("Duplicate " + group + " name " + label);
                labels[id] = label;
                reverse[label] = id;
            }
            Labels[group] = labels;
            Ids[group] = reverse;
        }

        public static string Character(string id)
        {
            return Join("Character", "characters", id);
        }

        public static string Skin(string id)
        {
            return Join("Skin", "skins", id);
        }

        public static string Weapon(string id)
        {
            return Join("Weapon", "weapons", id);
        }

        public static string Item(string id)
        {
            return Join("Item", "items", id);
        }

        public static string Tome(string id)
        {
            return Join("Tome", "tomes", id);
        }

        public static string Shop(string id)
        {
            return Join("Shop", "shop", id);
        }

        public static string Hat(string id)
        {
            return Join("Hat", "hats", id);
        }

        public static bool Has(string group, string id)
        {
            return Labels.TryGetValue(group, out var labels) && labels.ContainsKey(id);
        }

        public static IEnumerable<string> SkinNames()
        {
            foreach (var label in Labels["skins"].Values)
                yield return "Skin - " + label;
        }

        public static string Resolve(string group, string label)
        {
            if (Ids[group].TryGetValue(label, out var id))
                return id;
            if (Labels[group].ContainsKey(label))
                return label;
            return label;
        }

        static string Join(string prefix, string group, string id)
        {
            return prefix + " - " + Labels[group][id];
        }
    }
}