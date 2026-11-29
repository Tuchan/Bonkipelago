#if MELONLOADER
using Il2Cpp;
#endif
using System;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using HarmonyLib;

namespace Bonkipelago.UI
{
    internal static class MenuButtons
    {
        private static Button _discordButton;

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
            SetPlayButtonState(Network.currentLogin != null);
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
                if (tooltipObject != null) tooltipObject.text = "Connect to Archipelago server first!";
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

        private void OnDisable()
        {
            Utils.RunLater(() => MenuButtons.CheckPlayButtonState());
        }
    }
}