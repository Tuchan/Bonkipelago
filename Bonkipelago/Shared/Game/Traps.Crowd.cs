#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Actors.Player;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Items;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Weapons;
using Il2CppAssets.Scripts.Managers;
#else
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Inventory__Items__Pickups.Items;
using Assets.Scripts.Inventory__Items__Pickups.Weapons;
using Assets.Scripts.Managers;
#endif
using Bonkipelago.UI;

namespace Bonkipelago
{
    internal static partial class Traps
    {
        internal static List<CrowdChoice> CrowdChoices(Random random)
        {
            var inventory = GameManager.Instance.GetPlayerInventory();
            var choices = new List<CrowdChoice>();

            void Add(string name, string amount, string id, Setting setting)
            {
                choices.Add(CrowdTrap(name, amount, () => Apply(id, setting, crowd: true)));
            }

            if (inventory.goldInt > 0)
            {
                var loss = CrowdVotes.RollGoldPercent();
                Add("Lose gold", $"{loss}%", "lose_money", new Setting { Percent = loss });
            }

            if (!IsJumpDisabled())
            {
                var jump = random.Next(5, 21);
                Add("Disable jump", $"{jump}s", "disable_jump", new Setting { Duration = jump });
            }
            var steps = random.Next(1, 4);
            Add("Difficulty", $"+{steps * 5}%", "greed_shrine", new Setting { Steps = steps });

            var fast = random.Next(3, 9) * 5;
            var fastTime = random.Next(10, 26);
            Add("Enemy speed", $"+{fast}% {fastTime}s", "enemy_speedup", new Setting { Speed = 100 + fast, Duration = fastTime });

            var vision = MapFog.CrowdTrapVision();
            if (vision > 0)
            {
                var fog = random.Next(10, 26);
                Add("Map fog", $"{fog}s", "map_fog", new Setting { Vision = vision, Duration = fog });
            }
            if (CanWarp(MyPlayer.Instance))
            {
                var distance = random.Next(3, 9) * 10;
                Add("Random warp", $"{distance}m", "random_warp", new Setting { Distance = distance });
            }

            var enemies = EnemyManager.Instance;
            if (CanStartCrowdSwarm(enemies))
            {
                var duration = random.Next(8, 21);
                Add("Enemy swarm", $"{duration}s", "swarm_spawn", new Setting { Duration = duration });
            }
            if (enemies != null && PlayerMovement.Instance != null && MinibossPool(enemies).Count > 0)
            {
                var count = random.Next(1, 3);
                Add("Spawn miniboss", $"×{count}", "miniboss_spawn", new Setting { Minibosses = count, Multiplier = 1 });
            }
            if (EffectManager.Instance != null)
            {
                var count = random.Next(3, 9);
                Add("Spawn tornadoes", $"×{count}", "tornado_spawn", new Setting { Tornadoes = count });
            }

            Add("Boss curse", "+1", "boss_curse", new Setting { Curses = 1 });
            Add("Chest price", "+1 step", "chest_price_increase", new Setting());
            if (RemovableItems(inventory.itemInventory).Count > 0)
                Add("Random item", "-1", "remove_item", new Setting { Items = 1 });
            if (UpgradedWeapons(inventory.weaponInventory).Count > 0)
                Add("Random weapon", "-1 level", "weapon_level", new Setting());

            return choices;
        }

        internal static CrowdChoice CrowdTrap(string name, string amount, Func<bool> apply)
        {
            var display = name + " " + CrowdFeedback.Tint(amount, "#FF7777");
            return new CrowdChoice(name + " " + amount, () =>
            {
                if (!apply())
                    Apply("greed_shrine", new Setting { Steps = 1 }, crowd: true);
            }, display) { IsTrap = true };
        }

        static bool CanStartCrowdSwarm(EnemyManager enemies)
        {
            var controller = enemies != null ? enemies.summonerController : null;
            return controller?.stageSummoner != null && controller.swarmSummoner == null
                && (controller.stageSummoner.currentEnemies?.Count > 0 || controller.timeline?.startEnemies?.Count > 0);
        }

        static List<EItem> RemovableItems(ItemInventory inventory)
        {
            var candidates = new List<EItem>();
            if (inventory?.itemsSorted == null) return candidates;
            foreach (var id in inventory.itemsSorted)
            {
                if (!Items.CustomItems.ContainsKey(id) && Data.ItemData.TryGetValue(id, out var item)
                    && item != null && item.rarity != EItemRarity.Quest && inventory.GetAmount(id) > 0)
                    candidates.Add(id);
            }
            return candidates;
        }

        static List<WeaponBase> UpgradedWeapons(WeaponInventory inventory)
        {
            var candidates = new List<WeaponBase>();
            if (inventory?.weapons == null) return candidates;
            foreach (var weapon in inventory.weapons.Values)
            {
                if (weapon == null || weapon.level <= 1 || weapon.weaponData == null) continue;
                var upgrades = weapon.upgrades;
                if (upgrades != null && upgrades.Count > 0 && upgrades[upgrades.Count - 1]?.Count > 0)
                    candidates.Add(weapon);
            }
            return candidates;
        }

        static bool LoseWeaponLevel(WeaponInventory inventory)
        {
            var candidates = UpgradedWeapons(inventory);
            if (candidates.Count == 0) return false;
            var weapon = candidates[UnityEngine.Random.Range(0, candidates.Count)];
            var upgrades = weapon.upgrades;
            var last = upgrades[upgrades.Count - 1];
            upgrades.RemoveAt(upgrades.Count - 1);
            weapon.level--;
            foreach (var modifier in last)
                weapon.WeaponPassiveChanged(modifier.stat);
            inventory.CheckMaxed();
            SlotUnlocks.RefreshHud();
            ShowTrapScore("-1", weapon.weaponData.GetName() + " level", crowd: true);
            return true;
        }
    }
}
