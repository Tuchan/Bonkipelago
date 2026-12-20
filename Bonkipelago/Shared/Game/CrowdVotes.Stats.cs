#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Inventory__Items__Pickups;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Stats;
using Il2CppAssets.Scripts.Managers;
using Il2CppAssets.Scripts.Menu.Shop;
#else
using Assets.Scripts.Inventory__Items__Pickups;
using Assets.Scripts.Inventory__Items__Pickups.Stats;
using Assets.Scripts.Managers;
using Assets.Scripts.Menu.Shop;
#endif
using Bonkipelago.UI;

namespace Bonkipelago
{
    internal static partial class CrowdVotes
    {
        enum StatUnit { Multiplier, PercentagePoints, Count }

        readonly record struct StatAmounts(int Run, int Timed = 0, int Strong = 0)
        {
            public (int Amount, int Seconds) Roll()
            {
                if (Timed == 0) return (Run, 0);
                if (Strong == 0) return Random.Next(2) == 0 ? (Run, 0) : (Timed, 30);
                return Random.Next(6) switch
                {
                    0 or 1 => (Run, 0),
                    2 => (Strong, 20),
                    3 => (Strong, 30),
                    4 => (Timed, 30),
                    _ => (Timed, 45)
                };
            }
        }

        readonly record struct StatOption(EStat Stat, string Name, StatAmounts Boost,
            StatAmounts Penalty = default, StatUnit Unit = StatUnit.Multiplier);

        static readonly StatOption[] StatOptions =
        {
            new(EStat.SizeMultiplier, "Size", new(15, 50, 150), new(-10, -35, -60)),
            new(EStat.AttackSpeed, "Attack Speed", new(8, 35, 60), new(-6, -25, -45)),
            new(EStat.DamageMultiplier, "Damage", new(8, 40, 90), new(-6, -25, -50)),
            new(EStat.DurationMultiplier, "Duration", new(12, 50, 100), new(-8, -30, -55)),
            new(EStat.ProjectileSpeedMultiplier, "Shot Speed", new(15, 75, 150), new(-10, -35, -65)),
            new(EStat.KnockbackMultiplier, "Knockback", new(20, 75, 200), new(-10, -40, -75)),
            new(EStat.EliteDamageMultiplier, "Elite Damage", new(15, 60, 120), new(-10, -30, -55)),
            new(EStat.CritDamage, "Crit Damage", new(10, 50, 100), new(-8, -25, -50)),
            new(EStat.MoveSpeedMultiplier, "Move Speed", new(5, 20, 45), new(-5, -15, -35)),
            new(EStat.JumpHeight, "Jump Height", new(8, 30, 75), new(-5, -20, -40)),
            new(EStat.PickupRange, "Pickup Range", new(20, 100, 200), new(-10, -40, -75)),
            new(EStat.XpIncreaseMultiplier, "XP Gain", new(10, 40, 80), new(-7, -25, -50)),
            new(EStat.GoldIncreaseMultiplier, "Gold Gain", new(10, 50, 100), new(-8, -30, -60)),
            new(EStat.PowerupChance, "Powerup Drops", new(15, 400), new(-15)),
            new(EStat.PowerupBoostMultiplier, "Powerup Boost", new(15, 100), new(-10)),
            new(EStat.MaxHealth, "Max HP", new(10)),
            new(EStat.Shield, "Max Shield", new(15), Unit: StatUnit.Count),
            new(EStat.Armor, "Armor", new(8), new(-5), StatUnit.PercentagePoints),
            new(EStat.Evasion, "Evasion", new(6), Unit: StatUnit.PercentagePoints),
            new(EStat.HealthRegen, "HP Regen", new(10), new(-8)),
            new(EStat.HealingMultiplier, "Healing", new(10), new(-10)),
            new(EStat.Thorns, "Thorns", new(5), Unit: StatUnit.Count),
            new(EStat.Lifesteal, "Lifesteal", new(2, 15), Unit: StatUnit.PercentagePoints),
            new(EStat.Luck, "Luck", new(5, 20, 50), new(-4, -15, -30), StatUnit.PercentagePoints),
            new(EStat.CritChance, "Crit Chance", new(4, 20, 40), Unit: StatUnit.PercentagePoints),
            new(EStat.Projectiles, "Projectiles", new(1, 2, 4), Unit: StatUnit.Count),
            new(EStat.ProjectileBounces, "Shot Bounces", new(1, 4), Unit: StatUnit.Count),
            new(EStat.ExtraJumps, "Extra Jumps", new(1, 2, 4), Unit: StatUnit.Count)
        };

        static void AddStatChoices(List<CrowdChoice> benefits, List<CrowdChoice> traps, bool allowBoosts)
        {
            var inventory = GameManager.Instance.GetPlayerInventory();
            var buffs = new List<StatOption>();
            var penalties = new List<StatOption>();
            foreach (var option in StatOptions)
            {
                if (!CanChangeStat(inventory, option)) continue;
                if (option.Penalty != default) penalties.Add(option);
                if (allowBoosts && Shrines.CanBoost(option.Stat))
                    buffs.Add(option);
            }

            for (int i = 0; i < 3 && buffs.Count > 0; i++)
            {
                var option = Draw(buffs);
                penalties.Remove(option);
                benefits.Add(StatChoice(option, false));
            }
            for (int i = 0; i < 4 && penalties.Count > 0; i++)
                traps.Add(StatChoice(Draw(penalties), true));
        }

        static bool HasBounceWeapon(PlayerInventory inventory)
        {
            var weapons = inventory.weaponInventory?.weapons;
            if (weapons == null) return false;
            foreach (var weapon in weapons.Values)
                if (weapon != null && weapon.enabled && weapon.weaponData != null && weapon.weaponData.canBounce)
                    return true;
            return false;
        }

        static bool CanChangeStat(PlayerInventory inventory, StatOption option)
        {
            if (inventory?.statInventory == null || inventory.playerStats?.stats == null
                || !inventory.playerStats.stats.TryGetValue(option.Stat, out var value)) return false;
            if (option.Stat == EStat.XpIncreaseMultiplier && !CanGainXp(inventory)) return false;
            if (option.Unit == StatUnit.Multiplier && value <= 0f) return false;
            if (option.Stat == EStat.ProjectileBounces && !HasBounceWeapon(inventory)) return false;
            if (option.Stat == EStat.PowerupChance && !Powerups.HasAllowed()) return false;
            if (option.Stat == EStat.PowerupBoostMultiplier && !Powerups.HasAllowed(requireBoost: true)) return false;
            if (option.Stat is EStat.MaxHealth or EStat.Shield && value >= PlayerHealth.maxMaxHp) return false;
            var active = inventory.statInventory.temporaryChanges;
            return active == null || !active.TryGetValue(option.Stat, out var effects) || effects == null || effects.Count == 0;
        }

        static CrowdChoice StatChoice(StatOption option, bool trap)
        {
            var (amount, seconds) = (trap ? option.Penalty : option.Boost).Roll();
            var permanent = seconds == 0;
            var value = (amount > 0 ? "+" : "") + amount + (option.Unit == StatUnit.Count ? "" : "%");
            var duration = permanent ? null : CrowdFeedback.Duration(seconds);
            var label = permanent ? option.Name : $"{option.Name} {duration}";

            bool Grant()
            {
                var inventory = GameManager.Instance.GetPlayerInventory();
                if (!CanChangeStat(inventory, option)) return false;
                if (!trap && !Shrines.CanBoost(option.Stat)) return false;
                var modifier = new StatModifier
                {
                    stat = option.Stat,
                    modifyType = option.Unit == StatUnit.Multiplier ? EStatModifyType.Multiplication : EStatModifyType.Flat,
                    modification = option.Unit switch
                    {
                        StatUnit.Multiplier => 1f + amount / 100f,
                        StatUnit.PercentagePoints => amount / 100f,
                        _ => amount
                    }
                };
                inventory.statInventory.ChangeStat(modifier, permanent, seconds, permanent);
                CrowdFeedback.ShowScore(value, label, trap);
                return true;
            }

            if (trap)
                return Traps.CrowdTrap("{0} " + option.Name + (permanent ? "" : " {1}"), value, Grant, duration);
            return Reward(value + " " + label, Grant, CrowdFeedback.BenefitLabel(value, option.Name, duration));
        }
    }
}