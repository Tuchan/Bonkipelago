#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts._Data.Tomes;
#else
using Assets.Scripts._Data.Tomes;
#endif
using System.Collections.Generic;
using UnityEngine;

namespace Bonkipelago.UI
{
    internal static class QuestIcons
    {
        static readonly Dictionary<string, Texture> _icons = new();

        public static Texture KillQuestIcon()
        {
            return ObjectiveIcon("kill");
        }

        public static Texture ObjectiveIcon(string kind)
        {
            var name = kind switch
            {
                "open_chest" => "psd_Chest",
                "break_pot" => "ItemPot",
                "charge_shrine" => "ZapIcon",
                "greed_shrines" => "Gold",
                "blow_microwave" => "HatMicrowave",
                "complete_tier" => "Challenges1",
                "survive_swarm" => "survive2",
                "character_level" => "Star",
                "run_level" => "XpTome",
                "weapon_level" => "Weapons",
                "tome_level" => "Tomes2",
                "weapon_kill" => "Axe",
                "kill" or "" or null => "Axe",
                _ => "allQuests",
            };
            return CachedIcon(name);
        }

        public static Texture QuestIcon(QuestDef def)
        {
            var tomeId = def.Tomes != null && def.Tomes.Count > 0
                ? (def.Tomes.Count == 1 ? def.Tomes[0] : null)
                : def.Tome;
            if (!string.IsNullOrEmpty(tomeId)
                && System.Enum.TryParse(tomeId, out ETome tome)
                && Data.TomeData != null && Data.TomeData.TryGetValue(tome, out var tomeData)
                && tomeData.icon != null)
                return tomeData.icon;
            var weaponId = def.Weapons != null && def.Weapons.Count > 0
                ? (def.Weapons.Count == 1 ? def.Weapons[0] : null)
                : def.Weapon;
            if (!string.IsNullOrEmpty(weaponId)
                && System.Enum.TryParse(weaponId, out EWeapon weapon)
                && Data.WeaponData.TryGetValue(weapon, out var data)
                && data.icon != null)
                return data.icon;
            return ObjectiveIcon(def.Kind);
        }

        internal static Texture CachedIcon(string name)
        {
            if (_icons.TryGetValue(name, out var cached) && cached != null)
                return cached;
            cached = FindTexture(name);
            if (cached != null)
                _icons[name] = cached;
            return cached != null ? cached : Items.LogoSmallOutlineColorTexture;
        }

        static Texture FindTexture(string name)
        {
            var textures = Cache.FindAllObjects<Texture>();
            for (int i = 0; i < textures.Length; i++)
            {
                var texture = textures[i];
                if (texture != null && texture.name == name)
                    return texture;
            }
            return null;
        }
    }
}