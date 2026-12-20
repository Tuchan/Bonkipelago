#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts._Data;
using Il2CppAssets.Scripts.Actors.Player;
using Il2CppAssets.Scripts.Inventory__Items__Pickups;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Interactables;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Items;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Pickups;
using Il2CppAssets.Scripts.Managers;
using Il2CppAssets.Scripts.Saves___Serialization.Progression.Challenges;
using Il2CppAssets.Scripts.Utility;
using Il2CppInventory__Items__Pickups;
#else
using Assets.Scripts._Data;
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Inventory__Items__Pickups;
using Assets.Scripts.Inventory__Items__Pickups.Interactables;
using Assets.Scripts.Inventory__Items__Pickups.Items;
using Assets.Scripts.Inventory__Items__Pickups.Pickups;
using Assets.Scripts.Managers;
using Assets.Scripts.Saves___Serialization.Progression.Challenges;
using Assets.Scripts.Utility;
using Inventory__Items__Pickups;
#endif
using Bonkipelago.UI;
using Il2CppInterop.Runtime.InteropTypes;

namespace Bonkipelago
{
    internal sealed class CrowdChoice
    {
        internal const int PollTitleLimit = 25;

        internal string Title { get; }
        internal string PollTitle { get; }
        internal string DisplayTitle { get; }
        internal Action Apply { get; }
        internal string TwitchId { get; set; }

        internal bool IsTrap { get; init; }

        internal CrowdChoice(string title, Action apply, string displayTitle = null, string pollTitle = null)
        {
            Title = title;
            PollTitle = pollTitle ?? title;
            DisplayTitle = displayTitle ?? title;
            Apply = apply;
        }
    }

    internal static partial class CrowdVotes
    {
        static readonly Random Random = new();

        internal static List<CrowdChoice> CreateChoices()
        {
            Data.Initialize();
            var traps = Traps.CrowdChoices(Random);
            var trapCount = Random.Next(6) switch { < 3 => 1, < 5 => 2, _ => 3 };
            var benefits = new List<CrowdChoice>();
            AddStatChoices(benefits, traps, trapCount < 3);
            var ballot = new List<CrowdChoice>(3);
            while (ballot.Count < trapCount)
                ballot.Add(Draw(traps));
            if (ballot.Count == 3)
                return ballot;

            var inventory = GameManager.Instance.GetPlayerInventory();
            if (inventory.goldInt < int.MaxValue)
            {
                var percent = RollGoldPercent();
                benefits.Add(PercentageReward("Gold", percent, CurrencyGain(inventory.goldInt, percent), () =>
                {
                    GiveGold(percent);
                    return true;
                }));
            }

            var progression = SaveManager.Instance.progression;
            if (progression != null && progression.silver < int.MaxValue)
            {
                var balance = Math.Max(0, progression.silver);
                var rate = Math.Max(0.25, 100d / (100d + balance));

                int SilverGain(int silver)
                {
                    silver = Math.Max(0, silver);
                    var amount = Math.Max(10, (int)Math.Ceiling(silver * rate));
                    return Math.Min(int.MaxValue - silver, amount);
                }

                benefits.Add(PercentageReward("Silver", (int)Math.Round(rate * 100), SilverGain(balance), () =>
                {
                    var save = SaveManager.Instance.progression;
                    if (save == null || save.silver == int.MaxValue) return false;
                    var before = save.silver;
                    GameManager.Instance.GetPlayerInventory().AddSilver(SilverGain(before));
                    CrowdFeedback.ShowScore("+" + (save.silver - before), "Silver");
                    return true;
                }));
            }

            if (CanGainXp(inventory))
            {
                var cost = XpUtility.XpToNextLevelTotal(inventory.playerXp.GetXpInt());
                var percent = Random.Next(20, 41);
                var amount = PercentAmount(cost, percent);
                benefits.Add(PercentageReward("Level XP", percent, amount, () =>
                {
                    var current = GameManager.Instance.GetPlayerInventory();
                    if (!CanGainXp(current)) return false;
                    var before = current.pendingXp;
                    current.AddXp(amount);
                    if (current.pendingXp <= before) return false;
                    CrowdFeedback.ShowScore("+" + amount, "Base XP");
                    return true;
                }));
            }

            var charges = new List<CrowdChoice>();
            AddCharge("Refresh", inv => inv.refreshes, inv => inv.refreshesUsed, inv => inv.refreshes++);
            AddCharge("Skip", inv => inv.skips, inv => inv.skipsUsed, inv => inv.skips++);
            AddCharge("Banish", inv => inv.banishes, inv => inv.banishesUsed, inv => inv.banishes++);
            AddOne(benefits, charges);

            void AddCharge(string tool, Func<PlayerInventory, int> remaining, Func<PlayerInventory, int> used, Action<PlayerInventory> restore)
            {
                bool CanRestore(PlayerInventory inv)
                {
                    var count = remaining(inv);
                    return used(inv) > 0 && count >= 0 && count < Save.GetShopItemLevel(tool);
                }

                if (!CanRestore(inventory)) return;
                var label = tool + " (This Run)";
                charges.Add(OneReward(label, () =>
                {
                    var current = GameManager.Instance.GetPlayerInventory();
                    if (!CanRestore(current)) return false;
                    restore(current);
                    CrowdFeedback.ShowScore("+1", tool);
                    return true;
                }));
            }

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
                var pollTitle = title.Length > CrowdChoice.PollTitleLimit ? $"Bonus {chosen.rarity} Item" : title;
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
                }, CrowdFeedback.Benefit("+1") + " " + CrowdFeedback.Tint(name, rarityColor), pollTitle));
            }

            if (ArchipelagoChests.HasRollableItem())
            {
                if (RunInteractables.AllowsChest(EChest.Free))
                    benefits.Add(OneReward("Free Chest Encounter", () => RunInteractables.AllowsChest(EChest.Free) && Rewards.OpenCrowdReward("Chest")));
                if (RunInteractables.AllowsMoai())
                    benefits.Add(OneReward("Free Moai Encounter", () => RunInteractables.AllowsMoai() && Rewards.OpenCrowdReward("Moai")));
            }

            var health = inventory.playerHealth;
            CrowdChoice heal = null;
            if (CanHeal(health))
            {
                var percent = Random.Next(25, 51);
                heal = HealReward(health, percent, () =>
                {
                    var current = GameManager.Instance.GetPlayerInventory().playerHealth;
                    if (!CanHeal(current)) return false;
                    var restored = current.Heal(PercentAmount(current.maxHp, percent), false);
                    if (restored <= 0) return false;
                    CrowdFeedback.ShowScore("+" + restored, "HP");
                    return true;
                });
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
                bool Spawn()
                {
                    if (!CanReceivePowerup(pickup)) return false;
                    var player = MyPlayer.Instance.transform;
                    var drop = PickupManager.Instance.SpawnPickup(pickup, player.position, 1, false, 0f);
                    if (drop == null) return false;
                    drop.StartFollowingPlayer(player);
                    return true;
                }
                var choice = OneReward(entry.Name + " Spawn", Spawn);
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
            if (priority != null)
                ballot.Insert(Random.Next(ballot.Count + 1), priority);
            while (ballot.Count < 3)
                ballot.Insert(Random.Next(ballot.Count + 1), Draw(benefits.Count > 0 ? benefits : traps));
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

        static CrowdChoice Reward(string title, Func<bool> grant, string displayTitle = null, string pollTitle = null)
        {
            return new CrowdChoice(title, () =>
            {
                if (!grant()) GiveGold(RollGoldPercent());
            }, displayTitle, pollTitle);
        }

        internal static int RollGoldPercent() => Random.Next(10, 41);

        static CrowdChoice OneReward(string label, Func<bool> grant) =>
            Reward("+1 " + label, grant, CrowdFeedback.Benefit("+1") + " " + label);

        internal static int PercentAmount(int total, int percent) =>
            Math.Max(1, UnityEngine.Mathf.RoundToInt(total * (percent / 100f)));

        static int CurrencyGain(int balance, int percent)
        {
            balance = Math.Max(0, balance);
            return Math.Min(int.MaxValue - balance, PercentAmount(balance, percent));
        }

        internal static string Estimate(int amount)
        {
            if (amount < 10000) return $"(~{amount})";
            if (amount < 1000000) return FormattableString.Invariant($"(~{amount / 1000d:0.#}K)");
            return FormattableString.Invariant($"(~{amount / 1000000d:0.#}M)");
        }

        static CrowdChoice PercentageReward(string name, int percent, int amount, Func<bool> grant)
        {
            var value = $"+{percent}%";
            var estimate = Estimate(amount);
            return Reward($"{value} {name} {estimate}", grant, CrowdFeedback.BenefitLabel(value, name, estimate));
        }

        static CrowdChoice HealReward(PlayerHealth health, int percent, Func<bool> grant)
        {
            var amount = Math.Min(health.maxHp - health.hp, PercentAmount(health.maxHp, percent));
            var estimate = Estimate(amount);
            var value = percent + "%";
            var title = $"Heal {value} Max HP {estimate}";
            var pollTitle = title.Length <= CrowdChoice.PollTitleLimit ? title : $"Heal {value} HP {estimate}";
            return Reward(title, grant, "Heal " + CrowdFeedback.BenefitLabel(value, "Max HP", estimate), pollTitle);
        }

        static void GiveGold(int percent)
        {
            var inventory = GameManager.Instance.GetPlayerInventory();
            var remaining = CurrencyGain(inventory.goldInt, percent);
            if (remaining == 0) return;
            var added = 0;
            void PayGold()
            {
                if (GameManager.Instance.GetPlayerInventory().Pointer != inventory.Pointer)
                    return;
                var before = inventory.goldInt;
                remaining = Math.Min(remaining, int.MaxValue - Math.Max(0, before));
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

        static bool CanGainXp(PlayerInventory inventory)
        {
            return inventory.playerXp != null && inventory.playerXp.level < XpUtility.maxLevel
                && !ChallengesTracker.HasChallengeModifier(ChallengesTracker.MODIFIER_NO_XP);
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
            var pollTitle = title;
            if (title.Length > CrowdChoice.PollTitleLimit)
            {
                var shortName = name == "Projectile Speed Tome" ? "Shot Speed Tome" : name;
                pollTitle = $"{amount} {shortName} {(count == 1 ? "Level" : "Levels")}";
                if (pollTitle.Length > CrowdChoice.PollTitleLimit) pollTitle = $"{amount} {shortName} Lv";
                if (pollTitle.Length > CrowdChoice.PollTitleLimit) pollTitle = amount + " " + UpgradeLabel(kind, count);
            }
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
            }, CrowdFeedback.Benefit(amount) + " " + label, pollTitle));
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
    }
}