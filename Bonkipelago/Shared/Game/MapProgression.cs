#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts._Data.MapsAndStages;
#else
using Assets.Scripts._Data.MapsAndStages;
#endif
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using UnityEngine;

namespace Bonkipelago
{
    internal enum MapMode
    {
        Vanilla = 0,
        ProgressiveTiers = 1,
        MapUnlocks = 2
    }

    internal enum MapGate
    {
        None = 0,
        Items = 1,
        Progress = 2,
        Characters = 3,
        ItemsProgress = 4,
        ItemsCharacters = 5,
        ProgressCharacters = 6,
        All = 7
    }

    internal static class MapProgression
    {
        public static MapMode Mode { get; set; } = MapMode.Vanilla;
        public static MapGate Gate { get; set; } = MapGate.Items;
        public static bool StartingTierFree { get; set; }

        static bool _footerSet;

        public static bool IsMapOpen(EMap map)
        {
            if (map.ToString() == QuestTiers.StartingMap)
                return true;
            if (map != EMap.Desert && map != EMap.Graveyard)
                return IsItemOpen(map);
            return (!IsItemsRequired() || IsItemOpen(map))
                && (!IsProgressRequired() || IsProgressMet(map))
                && (!IsCharactersRequired() || SessionCache.Characters >= RequiredCharacters(map));
        }

        public static bool IsTierLimited(EMap map)
        {
            if (Mode != MapMode.ProgressiveTiers)
                return false;
            if (map.ToString() == QuestTiers.StartingMap)
                return true;
            if (map != EMap.Desert && map != EMap.Graveyard)
                return false;
            return IsItemsRequired();
        }

        public static int UnlockedTierCount(EMap map)
        {
            var name = map.ToString();
            var cap = QuestTiers.ByMap.TryGetValue(name, out var tiers) ? tiers.Length : 0;
            var count = Save.ProgressiveTierCount(name);
            if (StartingTierFree && name == QuestTiers.StartingMap)
                count++;
            return Mathf.Min(cap, count);
        }

        public static void Apply(long mode, long gate, bool hasGate)
        {
            // Older seeds stored progressive tiers as 0, and their gate order started at Items.
            if (mode != 0)
            {
                StartingTierFree = false;
                Mode = (MapMode)mode;
                Gate = hasGate
                    ? (MapGate)Mathf.Clamp((int)gate, (int)MapGate.None, (int)MapGate.All)
                    : MapGate.Items;
                return;
            }

            StartingTierFree = true;
            Mode = MapMode.ProgressiveTiers;
            if (!hasGate || gate == 0)
                Gate = MapGate.Items;
            else if (gate == 1)
                Gate = MapGate.Progress;
            else if (gate == 2)
                Gate = MapGate.ItemsProgress;
            else if (gate == 4)
                Gate = MapGate.None;
            else
                Gate = (MapGate)Mathf.Clamp((int)gate, (int)MapGate.None, (int)MapGate.All);
        }

        public static void RefreshOpenMapUi()
        {
            if (!IsControllingMaps() || !UI.MenuVisibility.IsMapsVisible())
                return;

            var entries = Cache.FindObjects<MapEntry>();
            Transform maps = null;
            for (var i = 0; i < entries.Length; i++)
            {
                var entry = entries[i];
                if (entry.mapData != null)
                    entry.Set(entry.mapData);
                if (maps != null)
                    continue;
                var walk = entry.transform;
                while (walk != null && walk.name != "W_Maps")
                    walk = walk.parent;
                maps = walk;
            }
            if (maps != null)
            {
                var footer = Cache.FindChild(maps, "WindowLayers/Footer");
                var label = footer != null ? Cache.FindChild(footer, "T_Test") : null;
                if (footer != null && !IsProgressRequired() && !IsCharactersRequired())
                {
                    if (_footerSet)
                    {
                        footer.gameObject.SetActive(false);
                        if (label != null)
                            Utils.SetTextAndDisableLocalization(label, "Footer");
                    }
                    _footerSet = false;
                }
                else if (footer != null)
                {
                    _footerSet = true;
                    footer.gameObject.SetActive(true);
                    if (label != null)
                    {
                        var text = (IsProgressRequired() ? "Progression unlocks received: " + Utils.SlotProgress() + "%" : "")
                            + (IsProgressRequired() && IsCharactersRequired() ? "\n" : "")
                            + (IsCharactersRequired() ? "Characters owned: " + SessionCache.Characters : "");
                        var session = Network.session;
                        if (session != null && IsProgressRequired())
                        {
                            var checkedLocations = session.Locations.AllLocationsChecked.Count;
                            var totalLocations = session.Locations.AllLocations.Count;
                            text += "\nChecks completed: " + FormatChecks(checkedLocations, totalLocations)
                                + " (" + checkedLocations + "/" + totalLocations + ")";
                        }
                        UI.MapSelection.StyleFooter(maps, footer, 1 + text.Count(c => c == '\n'));
                        Utils.SetTextAndDisableLocalization(label, text);
                    }
                }
            }

            var stats = Cache.FindObject<MapStatsWindow>();
            if (stats != null && stats.isActiveAndEnabled)
                stats.RefreshTiers();
        }

        public static void HideTierAlerts(MapStatsWindow window)
        {
            if (!IsTierLimited(window.mapSelectionUi.runConfig.mapData.eMap))
                return;

            var buttons = window.tierButtons;
            for (var i = 0; i < buttons.Length; i++)
            {
                if (buttons[i].alert == null)
                    continue;
                buttons[i].alert.SetActive(false);
            }
        }

        internal static int RequiredCharacters(EMap map)
        {
            return map == EMap.Graveyard ? 6 : 3;
        }

        internal static bool IsItemOpen(EMap map)
        {
            if (Mode == MapMode.MapUnlocks)
                return Save.IsMapUnlocked(map.ToString());
            return UnlockedTierCount(map) > 0;
        }

        internal static bool IsProgressMet(EMap map)
        {
            var need = RequiredPercent(map);
            if (need <= 0)
                return true;
            return Utils.SlotProgress() >= need;
        }

        internal static int RequiredPercent(EMap map)
        {
            if (map == EMap.Graveyard)
                return 40;
            if (map == EMap.Desert)
                return 20;
            return 0;
        }

        public static bool IsItemsRequired()
        {
            return Gate == MapGate.Items || Gate == MapGate.ItemsProgress || Gate == MapGate.ItemsCharacters || Gate == MapGate.All;
        }

        public static bool IsProgressRequired()
        {
            return Gate == MapGate.Progress || Gate == MapGate.ItemsProgress || Gate == MapGate.ProgressCharacters || Gate == MapGate.All;
        }

        public static bool IsCharactersRequired()
        {
            return Gate == MapGate.Characters || Gate == MapGate.ItemsCharacters || Gate == MapGate.ProgressCharacters || Gate == MapGate.All;
        }

        public static bool IsControllingMaps()
        {
            return Mode == MapMode.ProgressiveTiers || Mode == MapMode.MapUnlocks;
        }

        static string FormatChecks(int checkedLocations, int totalLocations)
        {
            var percent = totalLocations > 0 ? checkedLocations * 100.0 / totalLocations : 100.0;
            return percent.ToString("F2", CultureInfo.InvariantCulture) + "%";
        }
    }

    [HarmonyPatch(typeof(MapStatsWindow), "RefreshTiers")]
    internal static class MapStatsWindowRefreshTiersPatch
    {
        public static void Postfix(MapStatsWindow __instance)
        {
            var map = __instance.mapSelectionUi.runConfig.mapData.eMap;
            if (!MapProgression.IsTierLimited(map))
                return;

            var allowed = MapProgression.UnlockedTierCount(map);
            var buttons = __instance.tierButtons;
            for (var i = 0; i < buttons.Length; i++)
                buttons[i].CanSelect(i < allowed);
            MapProgression.HideTierAlerts(__instance);
        }
    }

    [HarmonyPatch(typeof(MapStatsWindow), "Refresh")]
    internal static class MapStatsWindowRefreshAlertsPatch
    {
        public static void Postfix(MapStatsWindow __instance)
        {
            MapProgression.HideTierAlerts(__instance);
        }
    }

    [HarmonyPatch(typeof(SelectionGroupToggleSingleButtonTier), "SetCompleted")]
    internal static class TierSetCompletedPatch
    {
        public static void Postfix(SelectionGroupToggleSingleButtonTier __instance)
        {
            var window = __instance.GetComponentInParent<MapStatsWindow>();
            if (window == null)
                return;
            MapProgression.HideTierAlerts(window);
        }
    }

    [HarmonyPatch(typeof(MapEntry), "Set")]
    internal static class MapEntrySetPatch
    {
        public static void Postfix(MapEntry __instance)
        {
            if (!MapProgression.IsControllingMaps())
                return;

            var map = __instance.mapData.eMap;
            if (map != EMap.Forest && map != EMap.Desert && map != EMap.Graveyard)
                return;

            var open = MapProgression.IsMapOpen(map);
            __instance.locked.SetActive(!open);
            __instance.buttonScript.CanSelect(open);
            if (open)
                return;

            var requirements = new List<string>();
            if (MapProgression.IsItemsRequired() && !MapProgression.IsItemOpen(map))
            {
                var name = map.ToString();
                var itemName = MapProgression.Mode == MapMode.MapUnlocks ? $"Map - {name}" : $"Progressive Tier - {name}";
                HintCache.EnsureHintsFetched();
                var requirement = $"Find <color={Utils.TextColors.ItemColor}>{itemName}</color>.";
                if (HintCache.HasHint(itemName))
                    requirement += $"\nHint: {HintCache.GetHintText(itemName)}";
                requirements.Add(requirement);
            }
            if (MapProgression.IsProgressRequired() && !MapProgression.IsProgressMet(map))
                requirements.Add(MapProgression.RequiredPercent(map) + "% progression unlocks required (currently " + Utils.SlotProgress() + "% recorded).");
            if (MapProgression.IsCharactersRequired() && SessionCache.Characters < MapProgression.RequiredCharacters(map))
                requirements.Add("Own " + MapProgression.RequiredCharacters(map) + " characters (currently " + SessionCache.Characters + ").");
            var body = string.Join("\n", requirements);
            if (body.Length == 0)
                return;

            var text = Cache.FindChild(__instance.transform, "Text (TMP)");
            if (text != null)
                Utils.SetTextAndDisableLocalization(text, "Unlock requirement:<size=85%>\n" + body);
        }
    }
}