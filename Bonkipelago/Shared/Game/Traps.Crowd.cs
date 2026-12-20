#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Actors.Player;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.GoldAndMoney;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Items;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Weapons;
using Il2CppAssets.Scripts.Managers;
#else
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Inventory__Items__Pickups.GoldAndMoney;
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

            void Add(string format, string amount, string id, Setting setting, string detail = null, string pollTitle = null)
            {
                choices.Add(CrowdTrap(format, amount, () => Apply(id, setting, crowd: true), detail, pollTitle));
            }

            if (inventory.goldInt > 0)
            {
                var loss = CrowdVotes.RollGoldPercent();
                var estimate = CrowdVotes.Estimate(CrowdVotes.PercentAmount(inventory.goldInt, loss));
                Add("{0} Gold {1}", $"-{loss}%", "lose_money", new Setting { Percent = loss }, estimate);
            }

            if (!IsJumpDisabled())
            {
                var jump = random.Next(5, 21);
                Add("Disable Jump {0}", CrowdFeedback.Duration(jump), "disable_jump", new Setting { Duration = jump });
            }
            var steps = random.Next(1, 4);
            Add("{0} Difficulty", $"+{steps * 5}%", "greed_shrine", new Setting { Steps = steps });

            var fast = random.Next(3, 9) * 5;
            var fastTime = random.Next(10, 26);
            Add("{0} Enemy Speed {1}", $"+{fast}%", "enemy_speedup",
                new Setting { Speed = 100 + fast, Duration = fastTime }, CrowdFeedback.Duration(fastTime));

            var vision = MapFog.CrowdVision();
            if (vision > 0f)
            {
                var fog = random.Next(10, 26);
                var fraction = Math.Min(40, Math.Floor(vision * 0.65f)) / vision;
                var loss = $"-{Math.Round((1 - fraction) * 100)}%";
                choices.Add(CrowdTrap("{0} Vision {1}", loss, () =>
                {
                    var current = MapFog.CrowdVision();
                    if (current <= 0f) return false;
                    MapFog.BeginTrap((int)Math.Round(current * fraction), fog);
                    ShowTrapScore(loss, $"Vision ({fog}s)", crowd: true);
                    return true;
                }, CrowdFeedback.Duration(fog)));
            }
            if (CanWarp(MyPlayer.Instance))
            {
                var distance = random.Next(10, 21) * 10;
                Add("Random Warp {0}", $"{distance}m", "random_warp", new Setting { Distance = distance });
            }

            var enemies = EnemyManager.Instance;
            if (CanStartCrowdSwarm(enemies))
            {
                var duration = random.Next(20, 61);
                Add("Enemy Swarm {0}", CrowdFeedback.Duration(duration), "swarm_spawn", new Setting { Duration = duration });
            }
            if (enemies != null && PlayerMovement.Instance != null && MinibossPool(enemies).Count > 0)
            {
                var count = random.Next(1, 3);
                Add(count == 1 ? "Spawn {0} Miniboss" : "Spawn {0} Minibosses", count.ToString(),
                    "miniboss_spawn", new Setting { Minibosses = count, Multiplier = 1 });
            }
            if (EffectManager.Instance != null)
            {
                var multiplier = random.Next(1, 11);
                Add("{0} Tornado Storm", $"{multiplier}x", "tornado_spawn", new Setting { Multiplier = multiplier });
            }

            Add("{0} Boss Curse", "+1", "boss_curse", new Setting { Curses = 1 });

            var purchased = MoneyUtility.chestsPurchased;
            int nextPrice;
            try
            {
                MoneyUtility.chestsPurchased = purchased + 1;
                nextPrice = MoneyUtility.GetChestPrice();
            }
            finally
            {
                MoneyUtility.chestsPurchased = purchased;
            }
            var target = $"(to {nextPrice})";
            var pollTitle = $"Chest Price {target}";
            if (pollTitle.Length > CrowdChoice.PollTitleLimit) pollTitle = $"Chest {target}";
            Add("{0} Chest Price Step {1}", "+1", "chest_price_increase", new Setting(), target, pollTitle);

            if (RemovableItems(inventory.itemInventory).Count > 0)
                Add("Lose {0} Random Item", "1", "remove_item", new Setting { Items = 1 });
            if (UpgradedWeapons(inventory.weaponInventory).Count > 0)
                Add("Random Weapon {0}", "-1 LVL", "weapon_level", new Setting());

            return choices;
        }

        internal static CrowdChoice CrowdTrap(string format, string amount, Func<bool> apply, string detail = null,
            string pollTitle = null)
        {
            var title = string.Format(format, amount, detail);
            var display = string.Format(format, CrowdFeedback.Penalty(amount), detail == null ? null : CrowdFeedback.Penalty(detail));
            return new CrowdChoice(title, () =>
            {
                if (!apply())
                    Apply("greed_shrine", new Setting { Steps = 1 }, crowd: true);
            }, display, pollTitle) { IsTrap = true };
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
            ShowTrapScore("-1", weapon.weaponData.GetName() + " LVL", crowd: true);
            return true;
        }
    }
}