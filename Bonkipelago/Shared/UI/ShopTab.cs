#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts._Data.ShopItems;
#else
using Assets.Scripts._Data.ShopItems;
#endif
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal static class ShopTab
    {
        public static void RefreshOpen()
        {
            if (!MenuVisibility.IsShopVisible()) return;
            var windows = Cache.FindObjects<ShopWindow>();
            for (int i = 0; i < windows.Length; i++)
                if (windows[i].isActiveAndEnabled)
                    Refresh(windows[i]);
        }

        private static bool _refreshing;

        public static void Refresh(ShopWindow window, ShopContainer container = null)
        {
            if (_refreshing || window == null || !window.gameObject.activeInHierarchy)
                return;
            _refreshing = true;
            try { RefreshVisible(window, container); }
            finally { _refreshing = false; }
        }

        private static void RefreshVisible(ShopWindow window, ShopContainer container)
        {
            if (window == null || !window.gameObject.activeInHierarchy || window.shopContainers == null)
                return;

            ShopUnlocks.LockSlotShopItems();
            HintCache.EnsureHintsFetched();
            ShopOffers.Sync(window);
            ChestUpgrade.Sync(window);
            RefreshRows(window);

            var footer = window.shopFooter;
            HideFooterLevels(footer.shopContainer);
            footer.refund.SetActive(false);
            footer.requirementsContainer.gameObject.SetActive(false);

            if (container == null)
                container = window.currentContainer;
            if (container == null)
                return;
            if (ShopOffers.IsOffer(container))
            {
                ShopOffers.Show(window, container);
                return;
            }
            if (ChestUpgrade.IsUpgrade(container))
            {
                ChestUpgrade.Show(window, container);
                return;
            }
            var data = container.data;
            string itemName;
            bool finished;
            bool hinted;
            var description = data.GetDescription();
            if (ShopUnlocks.IsSlotShopItem(data))
            {
                SlotProgress(data, out itemName, out _, out _, out var pendingHints);
                for (int i = 0; i < pendingHints.Count; i++)
                    description += "\n" + pendingHints[i];
                finished = false;
                hinted = false;
            }
            else
            {
                itemName = ItemNames.Shop(data.GetInternalName());
                hinted = HintCache.HasHint(itemName);
                finished = data.GetLevel() >= data.maxLevel;
                if (hinted)
                    description += "\n" + HintCache.GetHintText(itemName);
            }

            Utils.SetTextAndDisableLocalization(footer.t_description.transform, description);

            footer.buy.SetActive(!finished);
            if (finished)
                return;

            var button = window.btnBuy;
            button.gameObject.SetActive(!hinted);
            window.t_buy.gameObject.SetActive(!hinted);
            if (hinted)
                return;

            button.SetInteractable(true);
            Utils.SetCustomButton(button.gameObject, "Hint", "Hint", new Color(1f, 0.2f, 1f, 0.8f), () =>
            {
                var currentPoints = Network.session?.RoomState.HintPoints ?? 0;
                var currentCost = Network.session?.RoomState.HintCost ?? 0;
                if (currentPoints < currentCost)
                {
                    Utils.ShowPopup("Not enough points", button.transform.position);
                    return;
                }
                Network.SendChat($"!hint {itemName}");
            });

            var points = Network.session?.RoomState.HintPoints ?? 0;
            var cost = Network.session?.RoomState.HintCost ?? 0;
            Utils.SetTextAndDisableLocalization(window.t_buy.transform, $"{points}/{cost} pts");
        }

        static void RefreshRows(ShopWindow window)
        {
            var rows = window.shopContainers;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                if (row == null || !row.gameObject.activeInHierarchy) continue;
                if (row.data != null)
                    row.Set(row.data);
                SyncHintIcon(row);
            }
            SyncHintIcon(window.shopFooter.shopContainer);
        }

        internal static void SyncHintIcon(ShopContainer row)
        {
            if (row == null || !row.gameObject.activeInHierarchy) return;
            if (ShopOffers.IsOffer(row) || ChestUpgrade.IsUpgrade(row))
                return;
            var data = row.data;
            if (data == null)
                return;

            SyncSlotSquares(row);
            SyncChargeSquares(row);

            var hintIcon = Cache.GetChildWithoutError(row.gameObject, "I_Hint");
            if (hintIcon == null)
            {
                var alert = row.alert;
                if (alert == null)
                    return;
                hintIcon = Cache.CacheGameObject(UnityEngine.Object.Instantiate(alert, row.transform));
                hintIcon.name = "I_Hint";
                UnityEngine.Object.Destroy(Cache.GetComponent<AlertIcon>(hintIcon));
                var animateUi = hintIcon.AddComponent<AnimateUi>();
                animateUi.enabled = true;
                var rawImage = Cache.GetComponent<RawImage>(hintIcon);
                rawImage.texture = Items.LogoSmallOutlineColorTexture;
                rawImage.color = new Color(1f, 1f, 1f, 1f);
                rawImage.rectTransform.sizeDelta = new Vector2(45, 45);
            }

            bool show;
            if (ShopUnlocks.IsSlotShopItem(data))
                show = HintCache.PendingHintTexts(data.eShopItem == EShopItem.Weapons ? "Starting Slot - Weapon" : "Starting Slot - Tome").Count > 0;
            else
                show = data.GetLevel() < data.maxLevel && HintCache.HasHint(ItemNames.Shop(data.GetInternalName()));

            hintIcon.transform.SetAsLastSibling();
            hintIcon.SetActive(show);
        }

        internal static void SyncSlotSquares(ShopContainer row)
        {
            if (row == null || !row.gameObject.activeInHierarchy) return;
            if (ShopOffers.IsOffer(row) || ChestUpgrade.IsUpgrade(row))
                return;
            var data = row.data;
            if (!ShopUnlocks.IsSlotShopItem(data) || row.levelsParent == null)
                return;

            var parent = row.levelsParent;
            if (row.GetComponentInParent<ShopFooter>() != null)
            {
                parent.gameObject.SetActive(false);
                return;
            }

            SlotCounts(data, out var filled, out var upgrades);
            if (parent.childCount == 0)
                return;

            parent.gameObject.SetActive(upgrades > 0);
            if (upgrades < 1)
                return;

            while (parent.childCount < upgrades)
                UnityEngine.Object.Instantiate(parent.GetChild(0).gameObject, parent);

            for (int i = 0; i < parent.childCount; i++)
            {
                var square = parent.GetChild(i);
                var show = i < upgrades;
                square.gameObject.SetActive(show);
                if (show && square.childCount > 0)
                    square.GetChild(0).gameObject.SetActive(i < filled);
            }
        }

        internal static void SyncChargeSquares(ShopContainer row)
        {
            if (row == null || !row.gameObject.activeInHierarchy) return;
            if (HideFooterLevels(row)) return;
            if (ShopOffers.IsOffer(row) || ChestUpgrade.IsUpgrade(row))
                return;
            var data = row.data;
            if (data == null || !ShopUnlocks.IsChargeShopItem(data.eShopItem) || row.levelsParent == null)
                return;

            var parent = row.levelsParent;
            if (parent.childCount == 0)
                return;

            var squares = data.maxLevel;
            var filled = data.GetLevel();
            if (filled < 0)
                filled = 0;
            if (filled > squares)
                filled = squares;
            parent.gameObject.SetActive(squares > 0);
            while (parent.childCount < squares)
                UnityEngine.Object.Instantiate(parent.GetChild(0).gameObject, parent);

            for (int i = 0; i < parent.childCount; i++)
            {
                var square = parent.GetChild(i);
                var show = i < squares;
                square.gameObject.SetActive(show);
                if (show && square.childCount > 0)
                    square.GetChild(0).gameObject.SetActive(i < filled);
            }
        }

        internal static bool HideFooterLevels(ShopContainer row)
        {
            if (row == null || row.GetComponentInParent<ShopFooter>() == null)
                return false;
            if (row.levelsParent != null)
                row.levelsParent.gameObject.SetActive(false);
            return true;
        }

        static void SlotCounts(ShopItemData data, out int filled, out int upgrades)
        {
            var weapons = data.eShopItem == EShopItem.Weapons;
            var start = weapons ? SlotUnlocks.WeaponStart : SlotUnlocks.TomeStart;
            var max = weapons ? SlotUnlocks.WeaponMax : SlotUnlocks.TomeMax;
            var received = weapons ? Save.WeaponSlotCount() : Save.TomeSlotCount();
            upgrades = max - start;
            if (upgrades < 0)
                upgrades = 0;
            filled = received;
            if (filled < 0)
                filled = 0;
            if (filled > upgrades)
                filled = upgrades;
        }

        static void SlotProgress(ShopItemData data, out string itemName, out int available, out int max, out List<string> pending)
        {
            var weapons = data.eShopItem == EShopItem.Weapons;
            itemName = weapons ? "Starting Slot - Weapon" : "Starting Slot - Tome";
            SlotCounts(data, out available, out max);
            pending = HintCache.PendingHintTexts(itemName);
        }
    }

    [HarmonyPatch(typeof(ShopWindow), "Start")]
    internal static class ShopWindowStartPatch
    {
        public static void Postfix(ShopWindow __instance)
        {
            Cache.InvalidateObjects<ShopWindow>();
            ShopScroll.Ensure(__instance);
            ShopTab.Refresh(__instance);
        }
    }

    [HarmonyPatch(typeof(ShopWindow), "Buy")]
    internal static class ShopWindowBuyPatch
    {
        public static bool Prefix()
        {
            return false;
        }
    }

    [HarmonyPatch(typeof(ShopWindow), "Refund")]
    internal static class ShopWindowRefundPatch
    {
        public static bool Prefix()
        {
            return false;
        }
    }

    [HarmonyPatch(typeof(ShopFooter), "Set")]
    internal static class ShopFooterSetPatch
    {
        public static void Postfix(ShopFooter __instance, ShopContainer shopContainerClicked)
        {
            ShopTab.Refresh(__instance.GetComponentInParent<ShopWindow>(), shopContainerClicked);
        }
    }

    [HarmonyPatch]
    internal static class ShopFooterAvailabilityPatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ShopFooter), "SetLocked");
            yield return AccessTools.Method(typeof(ShopFooter), "SetUnlocked");
        }

        public static void Postfix(ShopFooter __instance)
        {
            ShopTab.Refresh(__instance.GetComponentInParent<ShopWindow>());
        }
    }

    [HarmonyPatch]
    internal static class ShopWindowRefreshPatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ShopWindow), "RefreshPrices");
            yield return AccessTools.Method(typeof(ShopWindow), "OnShopSelect");
            yield return AccessTools.Method(typeof(ShopWindow), "OnShopClicked");
        }

        public static void Postfix(ShopWindow __instance)
        {
            ShopTab.Refresh(__instance);
        }
    }

    [HarmonyPatch(typeof(ShopContainer), "Set")]
    internal static class ShopContainerSetPatch
    {
        public static void Postfix(ShopContainer __instance)
        {
            ShopTab.SyncHintIcon(__instance);
            ShopTab.HideFooterLevels(__instance);
        }
    }

    [HarmonyPatch(typeof(ShopContainer), "RefreshLevel")]
    internal static class ShopContainerRefreshLevelPatch
    {
        public static void Postfix(ShopContainer __instance)
        {
            if (ShopTab.HideFooterLevels(__instance)) return;
            ShopTab.SyncSlotSquares(__instance);
            ShopTab.SyncChargeSquares(__instance);
        }
    }

    internal static class ShopScroll
    {
        public static void Ensure(ShopWindow window)
        {
            if (Cache.FindChild(window.transform, "ShopScrollCatcher") != null)
                return;

            var scroll = Cache.FindChild(window.transform, "WindowLayers/Content/ScrollRect").GetComponent<ScrollRect>();
            var cover = new GameObject("ShopScrollCatcher");
            cover.transform.SetParent(window.transform, false);
            cover.transform.SetAsFirstSibling();
            var rect = cover.AddComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var image = cover.AddComponent<Image>();
            var background = Cache.FindChild(window.transform, "Header/Header/Background")?.GetComponent<Image>();
            if (background != null)
                image.sprite = background.sprite;
            image.color = new Color(1f, 1f, 1f, 0.004f);
            image.raycastTarget = true;

            var trigger = window.gameObject.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry();
            entry.eventID = EventTriggerType.Scroll;
            entry.callback.AddListener((UnityAction<BaseEventData>)(data =>
            {
                var pointer = data.TryCast<PointerEventData>();
                if (pointer != null)
                    scroll.OnScroll(pointer);
            }));
            trigger.triggers.Add(entry);
        }
    }
}