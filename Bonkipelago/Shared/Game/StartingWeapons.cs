#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Stats;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Weapons;
#else
using Assets.Scripts.Inventory__Items__Pickups.Stats;
using Assets.Scripts.Inventory__Items__Pickups.Weapons;
#endif
using System.Collections.Generic;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Bonkipelago
{
    internal static class StartingWeapons
    {
        static Dictionary<ECharacter, WeaponData> _vanilla;

        public static void Apply(object slotData)
        {
            JToken token = slotData as JToken;
            if (token == null && slotData != null)
                token = JToken.FromObject(slotData);
            if (token is not JObject slot || slot["starting_weapons"] is not JObject weapons)
                return;

            Data.Initialize();
            RememberVanilla();
            RestoreVanilla();

            foreach (var pair in weapons.Properties())
            {
                if (!System.Enum.TryParse(pair.Name, out ECharacter character))
                    continue;
                if (pair.Value.Type != JTokenType.String)
                    continue;
                if (!System.Enum.TryParse(pair.Value.ToString(), out EWeapon weapon))
                    continue;
                if (!Data.CharacterData.TryGetValue(character, out var characterData))
                    continue;
                if (!Data.WeaponData.TryGetValue(weapon, out var weaponData))
                    continue;
                characterData.weapon = weaponData;
            }

            UI.CharacterSelection.RefreshStarterWeapon();
        }

        public static void Restore()
        {
            if (_vanilla == null)
                return;
            RestoreVanilla();
            UI.CharacterSelection.RefreshStarterWeapon();
        }

        public static void Show(MyButtonCharacter btn)
        {
            var weapon = btn.characterData.weapon;
            if (weapon == null)
                return;

            var ui = btn.GetComponentInParent<CharacterInfoUI>();
            if (ui == null)
                ui = Cache.FindObject<CharacterInfoUI>();
            if (ui == null)
                return;

            if (ui.i_weapon != null)
                ui.i_weapon.texture = weapon.GetIcon();
            if (ui.t_weaponName != null)
                Utils.SetTextAndDisableLocalization(ui.t_weaponName.transform, weapon.GetName());
            if (ui.t_weaponDesc != null)
                Utils.SetTextAndDisableLocalization(ui.t_weaponDesc.transform, weapon.GetDescription());
        }

        public static void EnsureStarter()
        {
            var inventory = GameManager.Instance != null ? GameManager.Instance.GetPlayerInventory() : null;
            var weapon = inventory != null && inventory.characterData != null ? inventory.characterData.weapon : null;
            var held = inventory != null && inventory.weaponInventory != null ? inventory.weaponInventory.weapons : null;
            if (weapon == null || held == null || held.ContainsKey(weapon.eWeapon))
                return;

            inventory.weaponInventory.AddWeapon(weapon, new Il2CppSystem.Collections.Generic.List<StatModifier>());
        }

        static void RememberVanilla()
        {
            if (_vanilla != null)
                return;
            _vanilla = new Dictionary<ECharacter, WeaponData>();
            foreach (var pair in Data.CharacterData)
                _vanilla[pair.Key] = pair.Value.weapon;
        }

        static void RestoreVanilla()
        {
            foreach (var pair in _vanilla)
            {
                if (Data.CharacterData.TryGetValue(pair.Key, out var characterData))
                    characterData.weapon = pair.Value;
            }
        }
    }

    [HarmonyPatch(typeof(GameManager), "StartPlaying")]
    internal static class StartingWeaponRunPatch
    {
        public static void Postfix()
        {
            StartingWeapons.EnsureStarter();
        }
    }
}