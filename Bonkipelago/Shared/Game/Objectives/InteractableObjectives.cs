#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Actors.Player;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Chests;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Interactables;
using Il2CppAssets.Scripts.Utility;
#else
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Inventory__Items__Pickups.Chests;
using Assets.Scripts.Inventory__Items__Pickups.Interactables;
using Assets.Scripts.Utility;
#endif
using System.Collections.Generic;
using HarmonyLib;

namespace Bonkipelago
{
    internal static class InteractableObjectives
    {
        private static readonly HashSet<int> _normalChests = new();
        private static readonly HashSet<int> _openedChests = new();
        private static int _armedChest;

        internal static void ResetStage()
        {
            _normalChests.Clear();
            _openedChests.Clear();
            _armedChest = 0;
        }

        internal static void Counts(string kind, out int used, out int total)
        {
            used = 0;
            total = 0;
            var status = InteractablesStatus.interactablesByName;
            if (status == null)
                return;

            string[] names = kind switch
            {
                "break_pot" => new[]
                {
                    InteractablePot.debugName, InteractablePot.debugNameSilver,
                    InteractablePot.debugNameCrypt, InteractablePot.debugGraveyardName,
                    "Pots", "Silver Pots", "Crypt Pots", "Pumpkin",
                },
                "open_chest" => new[] { InteractableChest.debugName, "Chests" },
                "charge_shrine" => new[] { ChargeShrine.debugName, "Charge Shrines" },
                _ => Array.Empty<string>(),
            };

            var counted = new HashSet<string>();
            foreach (var name in names)
            {
                if (string.IsNullOrEmpty(name) || !counted.Add(name) || !status.ContainsKey(name))
                    continue;
                var container = status[name];
                total += container.numTotal;
                used += container.numUsed;
            }
        }

        internal static void OnUsed(string kind)
        {
            if (MyPlayer.Instance == null)
                return;
            var character = Data.CharacterData[MyPlayer.Instance.character].GetInternalName();
            var tier = Goals.CurrentTier();
            foreach (var def in GameData.Quests)
            {
                if (def.Kind != kind || def.All || string.IsNullOrEmpty(def.Id) || !QuestTiers.Counts(def.Tiers, tier))
                    continue;
                if (def.Character && !def.AssignedTo(character))
                    continue;
                if (Save.IncrementQuestCount(def.Character ? character : null, def.Id) >= def.Count)
                    Quests.Complete(def, character);
            }

            CheckStageClear(character, kind);
            Utils.RunNextFrame(() => CheckStageClear(character, kind));
        }

        internal static void RememberNormalChest(InteractableChest chest)
        {
            if (!IsNormalChest(chest))
                return;
            _normalChests.Add(chest.GetInstanceID());
        }

        internal static void ArmNormalChest(InteractableChest chest)
        {
            _armedChest = IsNormalChest(chest) ? chest.GetInstanceID() : 0;
        }

        internal static void MarkArmedChest()
        {
            if (_armedChest == 0)
                return;
            _openedChests.Add(_armedChest);
            _normalChests.Add(_armedChest);
            _armedChest = 0;
        }

        internal static void ForgetUnopenedChest(InteractableChest chest)
        {
            if (chest == null)
                return;
            int id = chest.GetInstanceID();
            if (_openedChests.Contains(id))
                return;
            _normalChests.Remove(id);
            if (_armedChest == id)
                _armedChest = 0;
        }

        static void CheckStageClear(string character, string kind)
        {
            if (kind == "open_chest")
            {
                if (_normalChests.Count == 0 || !_normalChests.IsSubsetOf(_openedChests))
                    return;
            }
            else
            {
                Counts(kind, out int used, out int total);
                if (total <= 0 || used < total)
                    return;
                if (kind == "break_pot")
                {
                    foreach (var crypt in Cache.FindObjects<InteractableCrypt>(true))
                    {
                        if (!crypt.isDone)
                            return;
                    }
                }
            }

            var tier = Goals.CurrentTier();
            foreach (var def in GameData.Quests)
            {
                if (def.Kind != kind || !def.All || string.IsNullOrEmpty(def.Id) || !QuestTiers.Counts(def.Tiers, tier))
                    continue;
                if (def.Character && !def.AssignedTo(character))
                    continue;
                Quests.Complete(def, character);
            }
        }

        static bool IsNormalChest(InteractableChest chest)
        {
            return chest != null && chest.chestType == EChest.Normal && !ArchipelagoChests.Is(chest);
        }
    }

    [HarmonyPatch(typeof(ChargeShrine), "Complete")]
    internal static class ShrineChargedPatch
    {
        public static void Postfix(ChargeShrine __instance)
        {
            if (__instance == null)
                return;
            InteractableObjectives.OnUsed("charge_shrine");
        }
    }

    [HarmonyPatch(typeof(InteractablePot), "Interact")]
    internal static class PotBrokenPatch
    {
        public static void Prefix(InteractablePot __instance, out bool __state)
        {
            __state = __instance.broken;
        }

        public static void Postfix(InteractablePot __instance, bool __state)
        {
            if (__state || !__instance.broken)
                return;
            InteractableObjectives.OnUsed("break_pot");
        }
    }

    [HarmonyPatch(typeof(InteractableChest), "Start")]
    internal static class NormalChestSpawnPatch
    {
        public static void Postfix(InteractableChest __instance)
        {
            InteractableObjectives.RememberNormalChest(__instance);
        }
    }

    [HarmonyPatch(typeof(InteractableChest), "Interact")]
    internal static class NormalChestInteractPatch
    {
        public static void Postfix(InteractableChest __instance, bool __result)
        {
            if (__result)
                InteractableObjectives.ArmNormalChest(__instance);
        }
    }

    [HarmonyPatch(typeof(InteractableChest), "OnDisable")]
    internal static class NormalChestDisablePatch
    {
        public static void Postfix(InteractableChest __instance)
        {
            InteractableObjectives.ForgetUnopenedChest(__instance);
        }
    }

    [HarmonyPatch(typeof(InteractablesStatus), "PreMapGeneration")]
    internal static class InteractablesNewStagePatch
    {
        public static void Postfix()
        {
            GreedShrineObjectives.CloseStage();
            InteractableObjectives.ResetStage();
        }
    }
}