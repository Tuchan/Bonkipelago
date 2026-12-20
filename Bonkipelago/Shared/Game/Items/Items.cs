#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Inventory__Items__Pickups;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Items;
#else
using Assets.Scripts.Inventory__Items__Pickups;
using Assets.Scripts.Inventory__Items__Pickups.Items;
#endif
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Bonkipelago
{
    internal static partial class Items
    {
        public static readonly EItemRarity ArchipelagoRarity = (EItemRarity)4738; //4738 = arch?
        public static readonly EItem ArchipelagoMainItem = (EItem)4738;
        public static readonly EItem ArchipelagoPinkItem = (EItem)4739;
        public static readonly EItem ArchipelagoBlueItem = (EItem)4740;
        public static readonly EItem ArchipelagoGreenItem = (EItem)4741;
        public static readonly EItem ArchipelagoYellowItem = (EItem)4742;

        internal static bool RewardLabeled;
        internal static EItem RewardCard;
        internal static string RewardTitle;
        internal static string RewardDescription;

        public static Texture2D LogoSmallOutlineColorTexture { get; private set; }

        public static Dictionary<EItem, ItemData> CustomItems = new();
        internal static bool IsRegistered { get; private set; }
        static Action _onRegistered;
        static bool _registerCoroutineStarted;

        public static bool TryGetCustomItem(EItem eItem, out ItemData itemData)
        {
            return CustomItems.TryGetValue(eItem, out itemData);
        }

        public static void RegisterCustomItems()
        {
            if (IsRegistered || _registerCoroutineStarted) return;
            _registerCoroutineStarted = true;
            Log.Msg("Registering custom items");
            Loader.StartCoroutine(RegisterCustomItemsCoroutine());
        }

        static IEnumerator RegisterCustomItemsCoroutine()
        {
            Texture2D texture = null;
            var loadDone = false;
            Utils.LoadTextureFromAssetBundleAsync("assets/logo_small_outline_color.png", t =>
            {
                texture = t;
                loadDone = true;
            });
            while (!loadDone)
                yield return null;

            LogoSmallOutlineColorTexture = texture;

            CreateNewItem(
                internalName: "Archipelago Item",
                rarity: ArchipelagoRarity,
                eItem: ArchipelagoMainItem,
                showInUnlocks: false);

            CreateNewItem(
                internalName: "Archipelago Useful Progression Item",
                rarity: EItemRarity.Legendary,
                eItem: ArchipelagoYellowItem,
                showInUnlocks: false);

            CreateNewItem(
                internalName: "Archipelago Progression Item",
                rarity: EItemRarity.Epic,
                eItem: ArchipelagoPinkItem,
                showInUnlocks: false);

            CreateNewItem(
                internalName: "Archipelago Special Item",
                rarity: EItemRarity.Rare,
                eItem: ArchipelagoBlueItem,
                showInUnlocks: false);

            CreateNewItem(
                internalName: "Archipelago Filler Item",
                rarity: EItemRarity.Common,
                eItem: ArchipelagoGreenItem,
                showInUnlocks: false);

            IsRegistered = true;
            Log.Msg("Custom Archipelago items created successfully");
            var onRegistered = _onRegistered;
            _onRegistered = null;
            onRegistered?.Invoke();
        }

        public static ItemData CreateNewItem(
            string internalName,
            EItemRarity rarity,
            EItem eItem,
            bool showInUnlocks)
        {
            var itemData = ScriptableObject.CreateInstance<ItemData>();

            itemData.name = internalName;
            itemData.icon = LogoSmallOutlineColorTexture;
            itemData.rarity = rarity;
            itemData.eItem = eItem;
            itemData.inItemPool = false;
            itemData.itemTickPriority = 0;
            itemData.maxAmount = 0;
            itemData.maxAmountPerRun = 0;
            itemData.unlockRequirement = null;
            itemData.dummyItem = null;

            itemData.author = "";
            itemData.canAlwaysToggle = false;
            itemData.isEnabled = true;
            itemData.price = 0;
            itemData.showInUnlocks = showInUnlocks;
            itemData.sortingPriority = 0;

            // var locName = Utils.CreateLocalizedString("Bonkipelago", "Bonkipelago_Item_Name_" + internalName, internalName);
            // var locDesc = Utils.CreateLocalizedString(
            //     "Bonkipelago",
            //     "Bonkipelago_Item_Desc_" + internalName,
            //     "Take this item to send a Archipelago item!");
            // if (locName != null)
            //     itemData.localizedName = locName;
            // if (locDesc != null)
            //     itemData.localizedDescription = locDesc;

            CustomItems[eItem] = itemData;
            DataManager.Instance.itemData.Add(eItem, itemData);
            DataManager.Instance.unsortedItems.Add(itemData);

            return itemData;
        }

        internal static void WhenRegistered(Action action)
        {
            if (IsRegistered)
            {
                action();
                return;
            }
            _onRegistered += action;
        }
    }
}