using UnityEngine.SceneManagement;

namespace Bonkipelago.UI
{
    internal static class MenuVisibility
    {
        private static int _previous;

        public static void Tick()
        {
            var visible = (IsCharacterVisible() ? 1 : 0) | (IsUnlocksVisible() ? 2 : 0)
                | (IsShopVisible() ? 4 : 0) | (IsMapsVisible() ? 8 : 0)
                | (IsHomeVisible() ? 16 : 0);
            if ((visible & ~_previous) != 0)
                Network.MenuRefreshPending = true;
            _previous = visible;
        }

        private static bool IsInMainMenu()
        {
            return SceneManager.GetActiveScene().name == "MainMenu";
        }

        public static bool IsHomeVisible()
        {
            return IsInMainMenu() && Cache.IsGameObjectActive("UI/Tabs/Menu");
        }

        public static bool IsCharacterVisible()
        {
            return IsInMainMenu() && Cache.IsGameObjectActive("UI/Tabs/Character");
        }

        public static bool IsUnlocksVisible()
        {
            if (IsInMainMenu())
                return Cache.IsGameObjectActive("UI/Tabs/W_Unlocks");
            return PauseMenuWindows.IsUnlocksVisible();
        }

        public static bool IsShopVisible()
        {
            if (IsInMainMenu())
                return Cache.IsGameObjectActive("UI/Tabs/W_Shop");
            return PauseMenuWindows.IsShopVisible();
        }

        public static bool IsMapsVisible()
        {
            return IsInMainMenu() && Cache.IsGameObjectActive("UI/Tabs/MapNew2");
        }

        public static bool IsQuestsVisible()
        {
            if (IsInMainMenu())
                return Cache.IsGameObjectActive("UI/Tabs/W_Quests2NEW");
            return PauseMenuWindows.IsQuestsVisible();
        }
    }
}