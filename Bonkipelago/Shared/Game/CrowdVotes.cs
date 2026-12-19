#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts._Data;
using Il2CppAssets.Scripts.Actors.Player;
using Il2CppAssets.Scripts.Inventory__Items__Pickups;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Interactables;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Items;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Pickups;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Stats;
using Il2CppAssets.Scripts.Managers;
using Il2CppAssets.Scripts.Menu.Shop;
using Il2CppAssets.Scripts.Utility;
#else
using Assets.Scripts._Data;
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Inventory__Items__Pickups;
using Assets.Scripts.Inventory__Items__Pickups.Interactables;
using Assets.Scripts.Inventory__Items__Pickups.Items;
using Assets.Scripts.Inventory__Items__Pickups.Pickups;
using Assets.Scripts.Inventory__Items__Pickups.Stats;
using Assets.Scripts.Managers;
using Assets.Scripts.Menu.Shop;
using Assets.Scripts.Utility;
#endif
using Bonkipelago.UI;
using Il2CppInterop.Runtime.InteropTypes;

namespace Bonkipelago
{
    internal sealed class CrowdChoice
    {
        internal string Title { get; }
        internal string DisplayTitle { get; }
        internal Action Apply { get; }
        internal string TwitchId { get; set; }

        internal bool IsTrap { get; init; }

        internal CrowdChoice(string title, Action apply, string displayTitle = null)
        {
            Title = title;
            DisplayTitle = displayTitle ?? title;
            Apply = apply;
        }
    }

    internal static class CrowdVotes
    {
        static readonly Random Random = new();

        internal static List<CrowdChoice> CreateChoices()
        {
            Data.Initialize();
            var goldPercent = RollGoldPercent();
            var gold = $"+{goldPercent}%";
            var benefits = new List<CrowdChoice>
            {
                new(gold + " gold", () => GiveGold(goldPercent), CrowdFeedback.Benefit(gold) + " gold"),
                new("+10 silver", () =>
                {
                    GameManager.Instance.GetPlayerInventory().AddSilver(10);
                    CrowdFeedback.ShowScore("+10", "Silver");
                }, CrowdFeedback.Benefit("+10") + " silver")
            };

            var weapons = new List<CrowdChoice>();
            foreach (var weapon in Data.WeaponData.Values)
                if (weapon != null)
                    AddUpgrade(weapons, weapon, "Weapon", () => LevelupOffers.Owns(weapon) && Items.IsTurnedOn(weapon));
            AddOne(benefits, weapons);

            var tomes = new List<CrowdChoice>();
            foreach (var tome in Data.TomeData.Values)
                if (tome != null)
                    AddUpgrade(tomes, tome, "Tome", () => LevelupOffers.Owns(tome) && Items.IsTurnedOn(tome));
            AddOne(benefits, tomes);

            var pool = RunUnlockables.availableItems;
            var candidates = new List<ItemData>();
            if (pool != null)
            {
                foreach (var rarity in new[] { EItemRarity.Common, EItemRarity.Rare, EItemRarity.Epic })
                {
                    if (!pool.TryGetValue(rarity, out var items) || items == null) continue;
                    foreach (var item in items)
                        if (CanReceive(item)) candidates.Add(item);
                }
            }
            if (candidates.Count > 0)
            {
                var chosen = Draw(candidates);
                var name = chosen.GetName();
                var title = "+1 " + name;
                if (title.Length > 25) title = "Bonus " + chosen.rarity + " item";
                var rarityColor = "#FFFFFF";
                if (chosen.rarity != EItemRarity.Common)
                {
                    var color = MyColorUtility.GetItemRarityColor(chosen.rarity);
                    rarityColor = $"#{ColorChannel(color.r):X2}{ColorChannel(color.g):X2}{ColorChannel(color.b):X2}";
                }
                benefits.Add(Reward(title, () =>
                {
                    var available = RunUnlockables.availableItems;
                    if (!CanReceive(chosen) || available == null || !available.TryGetValue(chosen.rarity, out var list)
                        || list == null || !list.Contains(chosen)) return false;
                    GameManager.Instance.GetPlayerInventory().itemInventory.AddItem(chosen.eItem, 1);
                    CrowdFeedback.ShowScore("+1", CrowdFeedback.Tint(name, rarityColor));
                    return true;
                }, CrowdFeedback.Benefit("+1") + " " + CrowdFeedback.Tint(name, rarityColor)));
            }

            if (ArchipelagoChests.HasRollableItem())
            {
                if (RunInteractables.AllowsChest(EChest.Free))
                    benefits.Add(Reward("Free chest", () => RunInteractables.AllowsChest(EChest.Free) && Rewards.OpenCrowdReward("Chest")));
                if (RunInteractables.AllowsMoai())
                    benefits.Add(Reward("Free Moai", () => RunInteractables.AllowsMoai() && Rewards.OpenCrowdReward("Moai")));
            }

            (EStat Stat, string Name, int Percent, int Seconds)[] boosts =
            {
                (EStat.DamageMultiplier, "Damage", 8, 0),
                (EStat.MoveSpeedMultiplier, "Speed", 5, 0),
                (EStat.XpIncreaseMultiplier, "XP gain", 10, 0),
                (EStat.GoldIncreaseMultiplier, "Gold gain", 10, 0),
                (EStat.SizeMultiplier, "Size", 150, 30),
                (EStat.PickupRange, "Pickup range", 200, 30),
                (EStat.AttackSpeed, "Attack speed", 60, 20),
                (EStat.ProjectileSpeedMultiplier, "Shot speed", 75, 30)
            };
            var eligible = boosts.Where(boost => CanBoost(boost.Stat)).ToList();
            if (eligible.Count > 0)
            {
                var boost = Draw(eligible);
                var permanent = boost.Seconds == 0;
                var amount = $"+{boost.Percent}%";
                var duration = permanent ? " (run)" : $" {boost.Seconds}s";
                var title = boost.Name + " " + amount + duration;
                benefits.Add(Reward(title, () =>
                {
                    if (!CanBoost(boost.Stat)) return false;
                    var modifier = new StatModifier
                    {
                        stat = boost.Stat,
                        modifyType = EStatModifyType.Multiplication,
                        modification = 1f + boost.Percent / 100f
                    };
                    GameManager.Instance.GetPlayerInventory().statInventory.ChangeStat(modifier, permanent, boost.Seconds, permanent);
                    var ui = UiManager.Instance;
                    if (ui != null && ui.scoreUi != null)
                    {
                        var scoreModifier = new StatModifier
                        {
                            stat = boost.Stat,
                            modifyType = EStatModifyType.Multiplication,
                            modification = boost.Percent / 100f
                        };
                        ui.scoreUi.AddScore(scoreModifier, true);
                    }
                    return true;
                }, boost.Name + " " + CrowdFeedback.Benefit(permanent ? amount : amount + duration) + (permanent ? duration : "")));
            }

            var health = GameManager.Instance.GetPlayerInventory().playerHealth;
            CrowdChoice heal = null;
            if (CanHeal(health))
            {
                heal = Reward("Heal 25% max HP", () =>
                {
                    var current = GameManager.Instance.GetPlayerInventory().playerHealth;
                    if (!CanHeal(current)) return false;
                    var restored = current.Heal(Math.Max(1, current.maxHp / 4), false);
                    if (restored <= 0) return false;
                    CrowdFeedback.ShowScore("+" + restored, "HP");
                    return true;
                }, "Heal " + CrowdFeedback.Benefit("25%") + " max HP");
            }
            var urgent = heal != null && health.hp <= health.maxHp * 0.35f;

            CrowdChoice nuke = null;
            var enemies = EnemyManager.Instance;
            var crowded = enemies != null && enemies.GetNumEnemies() >= 80;
            var powerups = new List<CrowdChoice>();
            foreach (var entry in GameData.Powerups)
            {
                var pickup = Enum.Parse<EPickup>(entry.Pickup);
                if (!CanReceivePowerup(pickup)) continue;
                var choice = Reward(entry.Name + " powerup", () =>
                {
                    if (!CanReceivePowerup(pickup)) return false;
                    var player = MyPlayer.Instance.transform;
                    var drop = PickupManager.Instance.SpawnPickup(pickup, player.position, 1, false, 0f);
                    if (drop == null) return false;
                    drop.StartFollowingPlayer(player);
                    return true;
                });
                if (pickup == EPickup.Nuke && crowded && !urgent)
                {
                    nuke = choice;
                    break;
                }
                if (pickup == EPickup.Health)
                {
                    if (!urgent && Random.Next(2) == 0) heal = choice;
                }
                else
                    powerups.Add(choice);
            }

            if (nuke == null)
            {
                if (heal != null && !urgent) benefits.Add(heal);
                AddOne(benefits, powerups);
            }

            var priority = urgent ? heal : nuke;
            var ballot = new List<CrowdChoice> { priority ?? Draw(benefits), Draw(benefits) };
            var position = Random.Next(3);
            var loss = RollGoldPercent();
            var durationSeconds = Random.Next(5, 21);
            var steps = Random.Next(1, 4);
            ballot.Insert(position, Random.Next(3) switch
            {
                0 => TrapChoice("Lose gold", $"{loss}%", "lose_money", loss),
                1 => TrapChoice("Disable jump", $"{durationSeconds}s", "disable_jump", durationSeconds),
                _ => TrapChoice("Difficulty", $"+{steps * 5}%", "greed_shrine", steps)
            });
            return ballot;
        }

        static T Draw<T>(List<T> pool)
        {
            var index = Random.Next(pool.Count);
            var choice = pool[index];
            pool.RemoveAt(index);
            return choice;
        }

        static void AddOne(List<CrowdChoice> options, List<CrowdChoice> candidates)
        {
            if (candidates.Count > 0) options.Add(Draw(candidates));
        }

        static CrowdChoice Reward(string title, Func<bool> grant, string displayTitle = null)
        {
            return new CrowdChoice(title, () =>
            {
                if (!grant()) GiveGold(RollGoldPercent());
            }, displayTitle);
        }

        static int RollGoldPercent() => Random.Next(10, 41);

        static void GiveGold(int percent)
        {
            var inventory = GameManager.Instance.GetPlayerInventory();
            var gold = Math.Max(0, inventory.goldInt);
            var remaining = Math.Max(1, UnityEngine.Mathf.RoundToInt(gold * (percent / 100f)));
            var added = 0;
            void PayGold()
            {
                if (GameManager.Instance.GetPlayerInventory().Pointer != inventory.Pointer)
                    return;
                var before = inventory.goldInt;
                var available = PlayerInventory.maxGoldPerFrame - PlayerInventory.goldThisFrame;
                var amount = Math.Min(remaining, available);
                if (amount > 0)
                {
                    inventory.ChangeGold(amount);
                    added += inventory.goldInt - before;
                    remaining -= amount;
                }
                if (remaining > 0)
                    TwitchPolls.ScheduleReward(PayGold);
                else
                    CrowdFeedback.ShowScore("+" + added, "Gold");
            }
            PayGold();
        }

        static bool CanHeal(PlayerHealth health)
        {
            return health != null && health.hp < health.maxHp && health.CanHeal();
        }

        static void AddUpgrade(List<CrowdChoice> options, Il2CppObjectBase gear, string kind, Func<bool> equipped)
        {
            if (!equipped()) return;
            var target = gear.TryCast<IUpgradable>();
            var available = RemainingUpgrades(target);
            if (available <= 0) return;
            var count = Random.Next(1, Math.Min(3, available) + 1);
            var name = target.GetName();
            var label = UpgradeLabel(name, count);
            var amount = "+" + count;
            var title = amount + " " + label;
            if (title.Length > 25) title = $"Upgrade {name}×{count}";
            if (title.Length > 25) title = amount + " " + UpgradeLabel(kind, count);
            options.Add(Reward(title, () =>
            {
                var applied = 0;
                while (applied < count && equipped() && RemainingUpgrades(target) > 0)
                {
                    var level = target.GetLevel();
                    var offer = target.GetUpgradeOffer(ERarity.Common);
                    if (offer == null || offer.Count == 0) break;
                    GameManager.Instance.GetPlayerInventory().AddUpgrade(target, offer, ERarity.Common);
                    if (target.GetLevel() <= level) break;
                    applied++;
                }
                if (applied == 0) return false;
                CrowdFeedback.ShowScore("+" + applied, UpgradeLabel(name, applied));
                return true;
            }, CrowdFeedback.Benefit(amount) + " " + label));
        }

        static string UpgradeLabel(string name, int count) => name + (count == 1 ? " Upgrade" : " Upgrades");

        static int RemainingUpgrades(IUpgradable target)
        {
            if (target == null) return 0;
            var level = target.GetLevel();
            return level > 0 ? target.GetMaxLevel() - level : 0;
        }

        static int ColorChannel(float value) => (int)Math.Round(Math.Clamp(value, 0f, 1f) * 255f);

        static bool CanReceive(ItemData item)
        {
            var banished = RunUnlockables.banishedItems;
            return item != null && item.inItemPool && Items.InCatalog(item)
                && Save.IsPassiveUnlocked(item.eItem.ToString()) && ArchipelagoChests.CanReceive(item)
                && (banished == null || !banished.Contains(item));
        }

        static bool CanReceivePowerup(EPickup pickup)
        {
            return PickupManager.Instance != null && Powerups.IsTracked(pickup)
                && (!Powerups.IsRandomized(pickup) || Powerups.IsUnlocked(pickup))
                && (pickup != EPickup.Health || CanHeal(GameManager.Instance.GetPlayerInventory().playerHealth));
        }

        static bool CanBoost(EStat stat)
        {
            return Shrines.CanCharge() && (!Shrines.IsFilteringOffers() || Save.IsShrineStatUnlocked(stat.ToString()));
        }

        static CrowdChoice TrapChoice(string name, string amount, string id, int value) =>
            new(name + " " + amount, () => Traps.ApplyCrowdTrap(id, value), name + " " + CrowdFeedback.Tint(amount, "#FF7777")) { IsTrap = true };
    }
}