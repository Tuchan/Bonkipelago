#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Chests;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Interactables;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Items;
#else
using Assets.Scripts.Inventory__Items__Pickups.Chests;
using Assets.Scripts.Inventory__Items__Pickups.Interactables;
using Assets.Scripts.Inventory__Items__Pickups.Items;
#endif
using System.Collections.Generic;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Bonkipelago
{
    internal enum InteractableMode
    {
        Off,
        Unlock,
        Split,
    }

    internal static class RunInteractables
    {
        public static InteractableMode ShadyMode { get; private set; }
        public static InteractableMode MicrowaveMode { get; private set; }
        public static InteractableMode PotMode { get; private set; }
        public static InteractableMode ChestMode { get; private set; }
        public static InteractableMode DifficultyMode { get; private set; }
        public static bool MoaiOn { get; private set; }
        public static bool BalanceOn { get; private set; }
        public static bool SuccOn { get; private set; }
        public static bool CryptOn { get; private set; }
        static bool _tumbleweedsOn;

        public static void Reset()
        {
            DifficultyMode = InteractableMode.Off;
            _tumbleweedsOn = false;
        }

        public static void Configure(object slotData)
        {
            MoaiOn = false;
            BalanceOn = false;
            SuccOn = false;
            CryptOn = false;
            _tumbleweedsOn = false;
            ShadyMode = InteractableMode.Off;
            MicrowaveMode = InteractableMode.Off;
            PotMode = InteractableMode.Off;
            ChestMode = InteractableMode.Off;
            DifficultyMode = InteractableMode.Off;
            JToken token = slotData as JToken;
            if (token == null && slotData != null)
                token = JToken.FromObject(slotData);
            if (token is JObject slot)
            {
                MoaiOn = Utils.IsOn(slot["moai_unlock"]);
                BalanceOn = Utils.IsOn(slot["balance_shrine"]);
                SuccOn = Utils.IsOn(slot["succ_shrine"]);
                ShadyMode = ReadChoice(slot["shady_guys"], "unlock", "rarities");
                MicrowaveMode = ReadChoice(slot["microwave"], "unlock", "tiers");
                PotMode = ReadChoice(slot["pots"], "unlock", "types");
                _tumbleweedsOn = Utils.IsOn(slot["tumbleweed_unlock"]);
                ChestMode = ReadChoice(slot["chests"], "unlock", "types");
                DifficultyMode = ReadChoice(slot["difficulty_shrines"], "unlock", "types");
                CryptOn = Utils.IsOn(slot["crypt_unlock"]);
                if (DifficultyMode == InteractableMode.Unlock && Save.HasDifficultyKind("Greed"))
                    UnlockDifficultyShrines();
                Log.Msg("Interactables moai " + MoaiOn + ", balance " + BalanceOn + ", succ " + SuccOn + ", crypt " + CryptOn + ", shady " + ShadyMode + ", microwave " + MicrowaveMode + ", pots " + PotMode + ", chests " + ChestMode + ", difficulty " + DifficultyMode);
            }
            LockedTint.Refresh();
        }

        public static bool AllowsMoai()
        {
            return !MoaiOn || Save.HasMoai();
        }

        public static bool AllowsSucc()
        {
            return !SuccOn || Save.HasSuccShrine();
        }

        public static bool AllowsBalance()
        {
            return !BalanceOn || Save.HasBalanceShrine();
        }

        public static bool AllowsCrypt()
        {
            return !CryptOn || Save.HasCrypt();
        }

        public static bool AllowsShady(EItemRarity rarity)
        {
            var color = ShadyColor(rarity);
            return Permitted(ShadyMode, Save.HasShadyGuy(), color != null && Save.HasShadyColor(color));
        }

        public static bool AllowsPot(bool silver)
        {
            return Permitted(PotMode, Save.HasPots(), Save.HasPotType(silver ? "Silver" : "Pot"));
        }

        public static bool AllowsTumbleweeds()
        {
            return !_tumbleweedsOn || Save.HasTumbleweeds();
        }

        public static bool AllowsChest(InteractableChest chest)
        {
            if (chest == null || ChestMode == InteractableMode.Off || ArchipelagoChests.Is(chest))
                return true;
            return AllowsChest(chest.chestType);
        }

        internal static bool AllowsChest(EChest type)
        {
            var kind = ChestKind(type);
            if (kind == null)
                return true;
            return Permitted(ChestMode, Save.HasChests(), Save.HasChestKind(kind));
        }

        public static bool AllowsDifficulty(string kind)
        {
            return Permitted(DifficultyMode, Save.HasDifficultyShrines(), kind != null && Save.HasDifficultyKind(kind));
        }

        public static bool AllowsMicrowave(EItemRarity rarity)
        {
            var tier = MicrowaveTier(rarity);
            return Permitted(MicrowaveMode, Save.HasMicrowave(), tier != null && Save.HasMicrowaveTier(tier));
        }

        public static void FaceLocked()
        {
            LockedLookAwayPatch.Tick();
            LockedTint.Tick();
        }

        public static bool UnlockMoai()
        {
            return Refresh(Save.UnlockMoai());
        }

        public static bool UnlockSucc()
        {
            return Refresh(Save.UnlockSuccShrine());
        }

        public static bool UnlockBalance()
        {
            return Refresh(Save.UnlockBalanceShrine());
        }

        public static bool UnlockShady()
        {
            return Refresh(Save.UnlockShadyGuy());
        }

        public static bool UnlockShadyColor(string color)
        {
            return GameData.ShadyColors.Contains(color) && Refresh(Save.UnlockShadyColor(color));
        }

        public static bool UnlockMicrowave()
        {
            return Refresh(Save.UnlockMicrowave());
        }

        public static bool UnlockTumbleweeds()
        {
            return Refresh(Save.UnlockTumbleweeds());
        }

        public static bool UnlockPots()
        {
            return Refresh(Save.UnlockPots());
        }

        public static bool UnlockPotType(string type)
        {
            return GameData.PotTypes.Contains(type) && Refresh(Save.UnlockPotType(type));
        }

        public static bool UnlockCrypt()
        {
            return Refresh(Save.UnlockCrypt());
        }

        public static bool UnlockChests()
        {
            return Refresh(Save.UnlockChests());
        }

        public static bool UnlockChestKind(string kind)
        {
            return GameData.ChestKinds.Contains(kind) && Refresh(Save.UnlockChestKind(kind));
        }

        public static bool UnlockDifficultyShrines()
        {
            return Refresh(Save.UnlockDifficultyShrines());
        }

        public static bool UnlockGreedShrine()
        {
            if (DifficultyMode == InteractableMode.Unlock)
                return UnlockDifficultyShrines();
            return UnlockDifficultyKind("Greed");
        }

        public static bool UnlockDifficultyKind(string kind)
        {
            return GameData.DifficultyKinds.Contains(kind) && Refresh(Save.UnlockDifficultyKind(kind));
        }

        public static bool UnlockMicrowaveTier(string tier)
        {
            return GameData.MicrowaveTiers.Contains(tier) && Refresh(Save.UnlockMicrowaveTier(tier));
        }

        static bool Permitted(InteractableMode mode, bool unlocked, bool each)
        {
            if (mode == InteractableMode.Off)
                return true;
            if (mode == InteractableMode.Unlock)
                return unlocked;
            return each;
        }

        static bool Refresh(bool added)
        {
            if (added)
                LockedTint.Refresh();
            return added;
        }

        public static string LockedMessage(Component current)
        {
            if (current == null)
                return null;
            var shrine = current.GetComponent<ChargeShrine>();
            if (shrine != null && Shrines.IsChargeLocked() && !Save.HasShrineCharge())
                return "Shrine locked";
            if (current.GetComponent<InteractableShrineMoai>() != null)
                return AllowsMoai() ? null : "Moai locked";
            if (current.GetComponent<InteractableShrineBalance>() != null)
                return AllowsBalance() ? null : "Balance locked";
            if (current.GetComponent<InteractableShrineMagnet>() != null)
                return AllowsSucc() ? null : "Succ locked";
            var shady = current.GetComponent<InteractableShadyGuy>();
            if (shady != null)
                return ShadyMessage(shady.rarity);
            var microwave = current.GetComponent<InteractableMicrowave>();
            if (microwave != null)
                return MicrowaveMessage(microwave.rarity);
            if (current.GetComponent<InteractableTumbleWeed>() != null)
                return TumbleweedMessage();
            var pot = current.GetComponent<InteractablePot>();
            if (pot != null)
                return PotMessage(pot.isSilver);
            var chest = current.GetComponent<InteractableChest>();
            if (chest != null)
                return ChestMessage(chest);
            if (current.GetComponent<InteractableCrypt>() != null)
                return AllowsCrypt() ? null : "Crypt locked";
            if (current.GetComponent<InteractableShrineGreed>() != null)
                return DifficultyMessage("Greed");
            if (current.GetComponent<InteractableShrineCursed>() != null)
                return DifficultyMessage("Boss Curse");
            if (current.GetComponent<InteractableShrineChallenge>() != null)
                return DifficultyMessage("Challenge");
            return null;
        }

        public static string TumbleweedMessage()
        {
            return AllowsTumbleweeds() ? null : "Tumbleweeds locked";
        }

        public static string PotMessage(bool silver)
        {
            return LockText(AllowsPot(silver), PotMode, "Pots locked", silver ? "Silver pot locked" : "Pot locked");
        }

        public static string ChestMessage(InteractableChest chest)
        {
            if (AllowsChest(chest))
                return null;
            if (ChestMode == InteractableMode.Unlock)
                return "Chests locked";
            var kind = ChestKind(chest.chestType);
            return kind == null ? "Chests locked" : "Chest " + kind + " locked";
        }

        static string DifficultyMessage(string kind)
        {
            var each = kind == "Greed" ? "Greed Shrine Locked" : "Difficulty " + kind + " locked";
            return LockText(AllowsDifficulty(kind), DifficultyMode, "Difficulty locked", each);
        }

        static string ShadyMessage(EItemRarity rarity)
        {
            var color = ShadyColor(rarity);
            var each = color == null ? "Shady locked" : "Shady " + color + " locked";
            return LockText(AllowsShady(rarity), ShadyMode, "Shady locked", each);
        }

        static string MicrowaveMessage(EItemRarity rarity)
        {
            var tier = MicrowaveTier(rarity);
            var each = tier == null ? "Microwave locked" : "Microwave " + tier + " locked";
            return LockText(AllowsMicrowave(rarity), MicrowaveMode, "Microwave locked", each);
        }

        static string LockText(bool open, InteractableMode mode, string unlockText, string eachText)
        {
            if (open)
                return null;
            return mode == InteractableMode.Unlock ? unlockText : eachText;
        }

        static string ChestKind(EChest type)
        {
            if (type == EChest.Normal)
                return Known(GameData.ChestKinds, "Normal");
            if (type == EChest.Free)
                return Known(GameData.ChestKinds, "Free");
            if (type == EChest.FreeCrypt)
                return Known(GameData.ChestKinds, "Crypt");
            if (type == EChest.Ghost)
                return Known(GameData.ChestKinds, "Ghost");
            return null;
        }

        static string ShadyColor(EItemRarity rarity)
        {
            if (rarity == EItemRarity.Common)
                return Known(GameData.ShadyColors, "Black");
            if (rarity == EItemRarity.Rare)
                return Known(GameData.ShadyColors, "Blue");
            if (rarity == EItemRarity.Epic)
                return Known(GameData.ShadyColors, "Pink");
            if (rarity == EItemRarity.Legendary)
                return Known(GameData.ShadyColors, "Gold");
            return null;
        }

        internal static string MicrowaveTier(EItemRarity rarity)
        {
            if (rarity == EItemRarity.Common)
                return Known(GameData.MicrowaveTiers, "Common");
            if (rarity == EItemRarity.Rare)
                return Known(GameData.MicrowaveTiers, "Rare");
            if (rarity == EItemRarity.Epic)
                return Known(GameData.MicrowaveTiers, "Epic");
            if (rarity == EItemRarity.Legendary)
                return Known(GameData.MicrowaveTiers, "Legendary");
            return null;
        }

        static string Known(HashSet<string> kinds, string name)
        {
            return kinds.Contains(name) ? name : null;
        }

        static InteractableMode ReadChoice(JToken value, string unlock, string split)
        {
            if (value == null || value.Type == JTokenType.Null)
                return InteractableMode.Off;
            if (value.Type == JTokenType.Integer)
            {
                var mode = (InteractableMode)(int)value.Value<long>();
                if (mode == InteractableMode.Unlock || mode == InteractableMode.Split)
                    return mode;
                return InteractableMode.Off;
            }
            var text = value.ToString().Trim().ToLowerInvariant();
            if (text == unlock || text == "1")
                return InteractableMode.Unlock;
            if (text == split || text == "2")
                return InteractableMode.Split;
            return InteractableMode.Off;
        }
    }

    [HarmonyPatch(typeof(DetectInteractables), "TryInteract")]
    internal static class RunInteractableTryPatch
    {
        public static bool Prefix(DetectInteractables __instance)
        {
            if (__instance == null)
                return true;
            var message = RunInteractables.LockedMessage(__instance.currentInteractable);
            if (message == null)
                return true;
            Utils.ShowPopup(message);
            return false;
        }
    }

    [HarmonyPatch(typeof(InteractableShrineMagnet), "Interact")]
    internal static class SuccInteractPatch
    {
        public static bool Prefix(InteractableShrineMagnet __instance, ref bool __result)
        {
            if (__instance == null || RunInteractables.AllowsSucc())
                return true;
            __result = false;
            Utils.ShowPopup("Succ locked");
            Log.Msg("Succ locked on " + __instance.name);
            return false;
        }
    }

    [HarmonyPatch(typeof(InteractableTumbleWeed), "Interact")]
    internal static class TumbleweedInteractPatch
    {
        public static bool Prefix(ref bool __result)
        {
            var message = RunInteractables.TumbleweedMessage();
            if (message == null)
                return true;
            __result = false;
            Utils.ShowPopup(message);
            return false;
        }
    }

    [HarmonyPatch(typeof(InteractablePot), "Interact")]
    internal static class PotInteractPatch
    {
        public static bool Prefix(InteractablePot __instance, ref bool __result)
        {
            if (__instance == null)
                return true;
            var message = RunInteractables.PotMessage(__instance.isSilver);
            if (message == null)
                return true;
            __result = false;
            Utils.ShowPopup(message);
            return false;
        }
    }

    internal static class LockedLookAwayPatch
    {
        const float CloseDistance = 40f;
        static readonly HashSet<int> Logged = new();
        static InteractableShrineMoai[] Moais = System.Array.Empty<InteractableShrineMoai>();
        static InteractableShadyGuy[] Shadys = System.Array.Empty<InteractableShadyGuy>();
        static float NextScan;

        internal static void Tick()
        {
            if (Time.time >= NextScan)
            {
                NextScan = Time.time + 1f;
                Moais = Cache.FindObjects<InteractableShrineMoai>(true);
                Shadys = Cache.FindObjects<InteractableShadyGuy>(true);
            }
            var player = PlayerMovement.Instance;
            if (player == null)
                return;
            FaceMoai(player.transform.position);
            FaceShady(player.transform.position);
        }

        static void FaceMoai(Vector3 player)
        {
            if (RunInteractables.AllowsMoai())
                return;
            foreach (var moai in Moais)
            {
                if (moai == null)
                    continue;
                var toward = player - moai.transform.position;
                toward.y = 0f;
                if (toward.sqrMagnitude > CloseDistance * CloseDistance || toward.sqrMagnitude < 0.0001f)
                    continue;
                var yaw = Quaternion.LookRotation(toward).eulerAngles.y + 180f;
                KeepMapIcon(moai.transform, Quaternion.Euler(270f, yaw, 0f));
            }
        }

        static void FaceShady(Vector3 player)
        {
            foreach (var shady in Shadys)
            {
                if (shady == null)
                    continue;
                var root = shady.transform.parent != null ? shady.transform.parent : shady.transform;
                var away = root.position - player;
                away.y = 0f;
                var close = !RunInteractables.AllowsShady(shady.rarity)
                    && away.sqrMagnitude <= CloseDistance * CloseDistance
                    && away.sqrMagnitude >= 0.0001f;
                var looks = Cache.ChildComponents<LookTowardsPlayer>(root);
                for (var i = 0; i < looks.Length; i++)
                    if (looks[i] != null && looks[i].enabled != !close) looks[i].enabled = !close;
                if (!close)
                    continue;
                KeepMapIcon(root, Quaternion.LookRotation(away));
            }
        }

        static readonly List<Transform> MapIcons = new();
        static readonly List<Quaternion> MapIconRotations = new();

        static void KeepMapIcon(Transform root, Quaternion rotation)
        {
            MapIcons.Clear();
            MapIconRotations.Clear();
            var icons = Cache.MinimapIcons(root);
            for (var i = 0; i < icons.Length; i++)
            {
                if (icons[i] == null) continue;
                MapIcons.Add(icons[i]);
                MapIconRotations.Add(icons[i].rotation);
            }
            root.rotation = rotation;
            for (var i = 0; i < MapIcons.Count; i++)
                MapIcons[i].rotation = MapIconRotations[i];
        }
    }
}