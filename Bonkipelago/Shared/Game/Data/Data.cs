#if MELONLOADER
using Il2Cpp;
using Il2CppActors.Enemies;
using Il2CppAssets.Scripts._Data.Tomes;
using Il2CppAssets.Scripts._Data.ShopItems;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Items;
using Il2CppAssets.Scripts.Saves___Serialization.Progression.Achievements;
#else
using Actors.Enemies;
using Assets.Scripts._Data.Tomes;
using Assets.Scripts._Data.ShopItems;
using Assets.Scripts.Inventory__Items__Pickups.Items;
using Assets.Scripts.Saves___Serialization.Progression.Achievements;
#endif
using System.Collections.Generic;

namespace Bonkipelago
{
    //from bonkerslib
    internal static class Data
    {
        public static DataManager CurrentDataManager { get; private set; }
        public static Dictionary<EItem, ItemData> ItemData { get; private set; }
        public static Dictionary<EWeapon, WeaponData> WeaponData { get; private set; }
        public static Dictionary<ETome, TomeData> TomeData { get; private set; }
        public static Dictionary<ECharacter, CharacterData> CharacterData { get; private set; }
        public static Dictionary<EEnemy, EnemyData> EnemyData { get; private set; }
        public static Dictionary<EShopItem, ShopItemData> ShopItemData { get; private set; }
        public static Dictionary<string, MyAchievement> AchievementData { get; private set; }

        public static void Initialize()
        {
            if (ItemData != null && WeaponData != null && TomeData != null && CharacterData != null && EnemyData != null && ShopItemData != null && AchievementData != null) return;

            CurrentDataManager = AlwaysManager.Instance.dataManager;
            
            ItemData = Utils.CopyDictionary(CurrentDataManager?.itemData);
            WeaponData = Utils.CopyDictionary(CurrentDataManager?.weapons);
            TomeData = Utils.CopyDictionary(CurrentDataManager?.tomeData);
            CharacterData = Utils.CopyDictionary(CurrentDataManager?.characterData);
            AchievementData = Utils.CopyDictionary(CurrentDataManager?.achievementsData);
            EnemyData = Utils.CopyDictionary(CurrentDataManager?.enemyData);
            ShopItemData = Utils.CopyDictionary(CurrentDataManager?.shopItems);
        }
    }
}