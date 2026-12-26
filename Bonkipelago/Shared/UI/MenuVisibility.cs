using UnityEngine.SceneManagement;

namespace Bonkipelago.UI
{
    internal static class MenuVisibility
    {
        private readonly record struct VisibleMenus(bool Home, bool Character, bool Unlocks, bool Shop, bool Maps);
        private static VisibleMenus _previous;

        public static void Tick()
        {
            var current = new VisibleMenus(
                Home: IsHomeVisible(),
                Character: IsCharacterVisible(),
                Unlocks: IsUnlocksVisible(),
                Shop: IsShopVisible(),
                Maps: IsMapsVisible());

            if ((current.Home && !_previous.Home)
                || (current.Character && !_previous.Character)
                || (current.Unlocks && !_previous.Unlocks)
                || (current.Shop && !_previous.Shop)
                || (current.Maps && !_previous.Maps))
                Network.MenuRefreshPending = true;

            if (current.Unlocks != _previous.Unlocks)
                NotificationWindow.Place();

            _previous = current;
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