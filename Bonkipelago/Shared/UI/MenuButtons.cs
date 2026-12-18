#if MELONLOADER
using Il2Cpp;
#endif
using System;
using System.Reflection;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using HarmonyLib;

namespace Bonkipelago.UI
{
    internal static class MenuButtons
    {
        internal const string ConnectFirstMessage = "Connect to Archipelago server first!";
        private static Button _discordButton;

        internal static void ConfigureHint(GameObject button, Transform priceLabel, string itemName, GameObject card = null)
        {
            var online = Network.RoomConnected;
            var saved = OfflineQueue.Hints;
            var points = online ? Network.session.RoomState.HintPoints : saved.Points;
            var price = online ? RoomRules.HintCost : saved.Cost;
            var color = online ? new Color(1f, 0.2f, 1f, 0.8f) : new Color(0.38f, 0.38f, 0.38f, 0.8f);
            var label = points.HasValue ? $"{points}/{price} pts" : "Offline";
            Utils.SetTextAndDisableLocalization(priceLabel, online ? label : $"<color=#BDBDBD>{label}</color>");
            Utils.SetCustomButton(button, "Hint", "Hint", color, () =>
            {
                if (!online || !Network.RoomConnected)
                {
                    Utils.ShowPopup(ConnectFirstMessage, button.transform.position);
                    return;
                }
                var cost = RoomRules.HintCost;
                if (cost > 0 && Network.session.RoomState.HintPoints < cost)
                {
                    Utils.ShowPopup("Not enough points", button.transform.position);
                    return;
                }
                Network.SendChat($"!hint {itemName}");
                if (card != null && card.activeInHierarchy)
                    Utils.SelectElement(card);
            });
        }

        public static void Initialize()
        {
            if (!Cache.IsGameObjectActive("UI/Tabs/Menu")) return;
            ConfigureDiscordButton();
            var settingsButton = Cache.GetGameObject("UI/Tabs/Menu/Content/Main/ExtraButtons/B_Settings");

            var existing = Cache.GetChildWithoutError(settingsButton.transform.parent.gameObject, "B_Archipelago");
            var archipelagoButton = existing != null
                ? existing.gameObject
                : UnityEngine.Object.Instantiate(settingsButton, settingsButton.transform.parent);

            archipelagoButton.transform.SetAsFirstSibling();
            archipelagoButton.name = "B_Archipelago";

            var buttonIcon = Cache.GetChild(archipelagoButton, "Icon");
            if (buttonIcon != null)
            {
                var iconImage = Cache.GetComponent<RawImage>(buttonIcon);
                if (iconImage != null)
                {
                    MainMenuIntro.Hold();
                    Utils.LoadTextureFromAssetBundleAsync("assets/logo_small_outline.png", texture =>
                    {
                        try
                        {
                            if (iconImage != null && texture != null)
                                iconImage.texture = texture;
                        }
                        finally
                        {
                            MainMenuIntro.Release();
                        }
                    });
                }
            }

            var buttonText = Cache.GetChild(archipelagoButton, "T_Text");
            if (buttonText != null) Utils.SetTextAndDisableLocalization(buttonText.transform, "Archipelago");

            var button = Cache.GetComponent<Button>(archipelagoButton);
            if (button == null)
                return;

            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(new Action(() =>
            {
                Cache.GetComponent<MyButtonNormal>(archipelagoButton).PlaySfx();
                var archipelagoWindow = Cache.GetGameObject("AlwaysManagers/AlwaysUI/Canvas/W_Archipelago");
                if (archipelagoWindow == null) return;

                var contentTransform = Cache.GetChild(archipelagoWindow, "Window/WindowLayers/Content/ScrollRect/Content");
                if (contentTransform != null)
                    contentTransform.transform.localScale = Vector3.one;

                ArchipelagoWindow.SyncConnectButton();
                archipelagoWindow.SetActive(true);
            }));
        }

        private static void ConfigureDiscordButton()
        {
            var discord = Cache.GetGameObject("UI/Tabs/Menu/Content/Main/ExtraButtons/B_Discord");
            if (discord == null) return;
            var button = Cache.GetComponent<Button>(discord);
            var link = Cache.GetComponent<LinkButton>(discord);
            if (button == null || link == null || button == _discordButton) return;

            _discordButton = button;
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener((UnityAction)(() =>
            {
                var normal = Cache.GetComponent<MyButtonNormal>(discord);
                if (normal != null) normal.PlaySfx();
                Utils.ShowDynamicWindow("Discord", "Where would you like to go?",
                    "Megabonk server", new Color(0.34f, 0.40f, 0.95f), () => link.Discord(),
                    "Bonkipelago thread", new Color(0.29f, 0.73f, 0.48f), () => Application.OpenURL("https://discord.com/channels/731205301247803413/1422363238275743854"));
            }));
        }

        public static void CheckPlayButtonState()
        {
            SetPlayButtonState(Network.RoomConnected);
        }

        public static void OnDisconnect()
        {
            if (SceneManager.GetActiveScene().name != "MainMenu") return;

            var menu = Cache.FindObject<MainMenu>(true);
            var tab = menu?.currentTab;
            if (tab != null && (tab == menu.tabCharacters || tab == menu.tabMaps
                || tab == menu.tabUnlocks || tab == menu.tabShop || tab == menu.quests))
            {
                Utils.DismissChoiceWindow();
                menu.GoToMenu();
                Utils.ShowDynamicWindow("Disconnected", "You were disconnected from Archipelago. Try connecting again.");
                return;
            }

            SetPlayButtonState(false);
        }

        public static void SetPlayButtonState(bool enable)
        {
            if (!Cache.IsGameObjectActive("UI/Tabs/Menu")) return;
            var playButton = Cache.GetGameObject("UI/Tabs/Menu/Content/Main/Buttons/B_Play");
            if (playButton == null) return;

            var disabledOverlay = Cache.GetChild(playButton, "DisabledOverlay")?.gameObject;
            if (disabledOverlay == null) return;

            Cache.GetOrAddComponent<PlayButtonOverlayChecker>(disabledOverlay);

            disabledOverlay.SetActive(!enable);
            Cache.GetComponent<Button>(playButton).enabled = enable;

            foreach (var tooltip in playButton.GetComponents<ToolTipObject>())
                UnityEngine.Object.DestroyImmediate(tooltip);

            var buttonsParent = playButton.transform.parent;
            for (var i = 0; i < buttonsParent.childCount; i++)
            {
                var childButton = buttonsParent.transform.GetChild(i).gameObject;
                if (childButton.name == "B_Play") continue;
                childButton.SetActive(enable);
            }

            if (!enable)
            {
                var tooltipObject = Cache.GetOrAddComponent<ToolTipObject>(playButton);
                if (tooltipObject != null) tooltipObject.text = ConnectFirstMessage;
                Utils.RunNextFrame(() =>
                {
                    var arrows = SelectionArrow.Instance;
                    if (playButton != null && playButton.activeInHierarchy && arrows != null && arrows.selectedRect == playButton.transform)
                        arrows.Refresh();
                });
            }
        }

        public static void HideAlerts(MenuAlerts alerts)
        {
            if (alerts == null || alerts.alertUnlocks == null) return;
            var buttons = alerts.alertUnlocks.transform.parent.parent;
            for (var i = 0; i < buttons.childCount; i++)
            {
                var button = buttons.GetChild(i);
                for (var c = 0; c < button.childCount; c++)
                {
                    var child = button.GetChild(c);
                    if (child.name.StartsWith("Alert"))
                        child.gameObject.SetActive(false);
                }
            }
        }
    }

    [HarmonyPatch(typeof(MenuAlerts), "Refresh")]
    internal static class MenuAlertsRefreshPatch
    {
        public static void Postfix(MenuAlerts __instance)
        {
            MenuButtons.HideAlerts(__instance);
            Utils.RunNextFrame(() => MenuButtons.HideAlerts(__instance));
        }
    }

    [HarmonyPatch]
    internal static class MainMenuConnectionPatch
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(MainMenu), nameof(MainMenu.GoToCharacterSelection));
            yield return AccessTools.Method(typeof(MainMenu), nameof(MainMenu.GoToMapSelection));
            yield return AccessTools.Method(typeof(MainMenu), nameof(MainMenu.GoToUnlocks));
            yield return AccessTools.Method(typeof(MainMenu), nameof(MainMenu.GoToShop));
            yield return AccessTools.Method(typeof(MainMenu), nameof(MainMenu.GoToQuests));
        }

        public static bool Prefix()
        {
            return Network.RoomConnected;
        }
    }

    [HarmonyPatch(typeof(MainMenu), "GoToMenu")]
    internal static class MainMenuGoToMenuPatch
    {
        public static void Postfix()
        {
            MenuButtons.CheckPlayButtonState();
            MainMenuOther.Initialize();
        }
    }

    [HarmonyPatch(typeof(PauseUi), "GoToMain")]
    internal static class PauseUiGoToMenuPatch
    {
        public static void Postfix()
        {
            MenuButtons.CheckPlayButtonState();
        }
    }

    internal class PlayButtonOverlayChecker : MonoBehaviour
    {
        public PlayButtonOverlayChecker(IntPtr ptr) : base(ptr) { }

        public PlayButtonOverlayChecker() : base(ClassInjector.DerivedConstructorPointer<PlayButtonOverlayChecker>())
        {
            ClassInjector.DerivedConstructorBody(this);
        }

        private void LateUpdate()
        {
            var events = EventSystem.current;
            var selected = events?.currentSelectedGameObject;
            if (selected == null || selected.activeInHierarchy) return;

            var play = transform.parent;
            if (selected.transform.parent == play.parent)
                events.SetSelectedGameObject(play.gameObject);
        }

        private void OnDisable()
        {
            Utils.RunLater(() => MenuButtons.CheckPlayButtonState());
        }
    }
}