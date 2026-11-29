#if MELONLOADER
using Il2Cpp;
using Il2CppTMPro;
#else
using TMPro;
#endif
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Bonkipelago.UI
{
    internal static class ArchipelagoWindow
    {
        private sealed class ConnectionField
        {
            public TMP_InputField Input;
            public GameObject ToggleButton;
            public bool Revealed;
            public TMP_InputField.ContentType NormalContentType;
        }

        private static readonly List<ConnectionField> _connectionFields = new();
        private static TextMeshProUGUI _connectionStatusText;
        private static Transform _connectButtonText;

        public static void Initialize()
        {
            if (!Cache.IsGameObjectActive("UI/Tabs/Menu")) return;
            var canvas = Cache.GetGameObject("AlwaysManagers/AlwaysUI/Canvas");
            if (canvas == null) return;

            if (Cache.GetChildWithoutError(canvas, "W_Archipelago") != null) return; // already exists

            var prefabWindow = Cache.GetChild(canvas, "W_Languages");
            if (prefabWindow == null) return;

            Log.Msg("Archipelago window instantiate");
            var window = Cache.CacheGameObject(UnityEngine.Object.Instantiate(prefabWindow, canvas.transform));
            window.name = "W_Archipelago";
            Log.Msg("Archipelago window instantiated");
            var languageWindow = Cache.GetComponent<LanguageWindow>(window);
            if (languageWindow != null) UnityEngine.Object.Destroy(languageWindow);
            var backButton = Cache.GetChild(window, "Window/Header/Header/B_Back");
            if (backButton != null) Cache.GetComponent<Button>(backButton).onClick.AddListener((UnityAction)(() => Utils.SelectElement(Cache.GetGameObject("UI/Tabs/Menu/Content/Main/ExtraButtons/B_Archipelago"))));
            var headerText = Cache.GetChild(window, "Window/Header/Header/T_Title");
            if (headerText != null)
            {
                Utils.SetTextAndDisableLocalization(headerText.transform, "Archipelago");
                var headerTmp = Cache.GetComponent<TextMeshProUGUI>(headerText);
                if (headerTmp != null) headerTmp.fontSize = 36f;
            }
            var scrollRect = Cache.GetChild(window, "Window/WindowLayers/Content/ScrollRect");
            if (scrollRect != null)
            {
                var autoScrollRect = Cache.GetComponent<AutoScrollRect>(scrollRect);
                if (autoScrollRect != null) autoScrollRect.enabled = false;
                var scrollRectComponent = Cache.GetComponent<ScrollRect>(scrollRect);
                if (scrollRectComponent != null) scrollRectComponent.enabled = false;
                var scrollbar = Cache.GetChild(scrollRect, "Scrollbar");
                if (scrollbar != null) UnityEngine.Object.Destroy(scrollbar.gameObject);
                var oldContent = Cache.GetChild(scrollRect, "Content");

                var contentGo = new GameObject("Content");
                contentGo.transform.SetParent(scrollRect.transform);
                var contentRect = contentGo.AddComponent<RectTransform>();
                contentRect.anchorMin = new Vector2(0.5f, 1f);
                contentRect.anchorMax = new Vector2(0.5f, 1f);
                contentRect.pivot = new Vector2(0.5f, 1f);
                contentRect.anchoredPosition = Vector2.zero;
                contentRect.sizeDelta = new Vector2(400f, 100f);
                scrollRectComponent.content = contentRect;
                if (oldContent != null) UnityEngine.Object.Destroy(oldContent.gameObject);

                var vlg = Cache.GetOrAddComponent<VerticalLayoutGroup>(contentGo);
                vlg.childAlignment = TextAnchor.MiddleCenter;
                vlg.childControlWidth = true;
                vlg.childForceExpandWidth = false;
                vlg.childControlHeight = true;
                vlg.childForceExpandHeight = false;
                vlg.spacing = 26f;
                vlg.padding = new RectOffset { left = 30, right = 30, top = 30, bottom = 30 };

                var csf = Cache.GetOrAddComponent<ContentSizeFitter>(contentGo);
                csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

                const float fieldWidth = 380f;
                const float toggleButtonSize = 52f;
                var contentTransform = contentGo.transform;
                _connectionFields.Clear();

                foreach (var labelText in new[] { "Server Host", "Port", "Slot Name", "Password" })
                {
                    var row = new GameObject("Row_" + labelText.Replace(" ", ""));
                    row.transform.SetParent(contentTransform);
                    row.AddComponent<RectTransform>();
                    var rowVlg = Cache.GetOrAddComponent<VerticalLayoutGroup>(row);
                    rowVlg.childAlignment = TextAnchor.MiddleCenter;
                    rowVlg.childControlWidth = true;
                    rowVlg.childForceExpandWidth = false;
                    rowVlg.spacing = 12f;
                    var rowLe = Cache.GetOrAddComponent<LayoutElement>(row);
                    rowLe.preferredWidth = fieldWidth;
                    rowLe.flexibleWidth = 0;

                    var labelGo = new GameObject("Label");
                    labelGo.transform.SetParent(row.transform);
                    labelGo.AddComponent<RectTransform>();
                    var labelTmp = Cache.GetOrAddComponent<TextMeshProUGUI>(labelGo);
                    labelTmp.text = labelText;
                    labelTmp.fontSize = 28f;
                    var labelLe = Cache.GetOrAddComponent<LayoutElement>(labelGo);
                    labelLe.preferredWidth = fieldWidth;
                    labelLe.preferredHeight = 42f;

                    var inputRowGo = new GameObject("InputRow");
                    inputRowGo.transform.SetParent(row.transform);
                    inputRowGo.AddComponent<RectTransform>();
                    var inputRowHlg = Cache.GetOrAddComponent<HorizontalLayoutGroup>(inputRowGo);
                    inputRowHlg.childAlignment = TextAnchor.MiddleCenter;
                    inputRowHlg.childControlWidth = true;
                    inputRowHlg.childForceExpandWidth = false;
                    inputRowHlg.childControlHeight = true;
                    inputRowHlg.childForceExpandHeight = false;
                    inputRowHlg.spacing = 8f;
                    var inputRowLe = Cache.GetOrAddComponent<LayoutElement>(inputRowGo);
                    inputRowLe.preferredWidth = fieldWidth;
                    inputRowLe.preferredHeight = 60f;

                    var inputGo = new GameObject("Input");
                    inputGo.transform.SetParent(inputRowGo.transform);
                    inputGo.AddComponent<RectTransform>();
                    inputGo.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.3f);

                    var textAreaGo = new GameObject("Text Area");
                    textAreaGo.transform.SetParent(inputGo.transform);
                    var textAreaRect = Cache.GetOrAddComponent<RectTransform>(textAreaGo);
                    textAreaRect.anchorMin = Vector2.zero;
                    textAreaRect.anchorMax = Vector2.one;
                    textAreaRect.offsetMin = new Vector2(12f, 8f);
                    textAreaRect.offsetMax = new Vector2(-12f, -8f);
                    Cache.GetOrAddComponent<RectMask2D>(textAreaGo);

                    var textGo = new GameObject("Text");
                    textGo.transform.SetParent(textAreaGo.transform);
                    var textRect = Cache.GetOrAddComponent<RectTransform>(textGo);
                    textRect.anchorMin = Vector2.zero;
                    textRect.anchorMax = Vector2.one;
                    textRect.offsetMin = Vector2.zero;
                    textRect.offsetMax = Vector2.zero;
                    var textTmp = Cache.GetOrAddComponent<TextMeshProUGUI>(textGo);
                    textTmp.fontSize = 26f;
                    textTmp.color = Color.white;
                    textTmp.alignment = TextAlignmentOptions.Center;
                    textTmp.raycastTarget = false;

                    inputGo.SetActive(false);
                    var inputField = Cache.GetOrAddComponent<TMP_InputField>(inputGo);
                    inputField.textViewport = textAreaRect;
                    inputField.textComponent = textTmp;
                    inputField.fontAsset = textTmp.font;
                    inputField.pointSize = 26f;
                    var normalContentType = labelText == "Password"
                        ? TMP_InputField.ContentType.Password
                        : TMP_InputField.ContentType.Standard;
                    inputField.contentType = normalContentType;
                    inputField.text = ConnectionFieldDefault(labelText);
                    inputGo.SetActive(true);

                    var inputImage = inputGo.GetComponent<Image>();
                    if (inputImage != null) inputImage.raycastTarget = true;
                    var inputLe = Cache.GetOrAddComponent<LayoutElement>(inputGo);
                    inputLe.flexibleWidth = 1f;
                    inputLe.preferredHeight = 60f;

                    var toggleGo = new GameObject("B_ToggleVisibility");
                    toggleGo.transform.SetParent(inputRowGo.transform);
                    var toggleRect = toggleGo.AddComponent<RectTransform>();
                    toggleRect.sizeDelta = new Vector2(toggleButtonSize, toggleButtonSize);
                    var toggleRawImage = toggleGo.AddComponent<RawImage>();
                    toggleRawImage.color = Color.white;
                    var toggleLe = Cache.GetOrAddComponent<LayoutElement>(toggleGo);
                    toggleLe.preferredWidth = toggleButtonSize;
                    toggleLe.preferredHeight = toggleButtonSize;
                    toggleLe.flexibleWidth = 0f;
                    var toggleBtn = toggleGo.AddComponent<Button>();
                    toggleBtn.targetGraphic = toggleRawImage;

                    var fieldEntry = new ConnectionField
                    {
                        Input = inputField,
                        ToggleButton = toggleGo,
                        Revealed = false,
                        NormalContentType = normalContentType
                    };
                    toggleBtn.onClick.AddListener(new Action(() => ToggleFieldVisibility(fieldEntry)));
                    _connectionFields.Add(fieldEntry);
                    inputField.onEndEdit.AddListener(new Action<string>(_ => SaveConnectionFields()));

                    Utils.LoadTextureFromAssetBundleAsync("assets/eye.png", texture =>
                    {
                        if (texture != null && toggleRawImage != null)
                            toggleRawImage.texture = texture;
                    });
                }

                RefreshStreamerFieldPrivacy();

                GameObject connectButton;
                var settingsButton = Cache.GetGameObject("UI/Tabs/Menu/Content/Main/ExtraButtons/B_Exit");
                if (settingsButton != null)
                {
                    connectButton = UnityEngine.Object.Instantiate(settingsButton, contentTransform);
                    connectButton.name = "B_Connect";
                    var connectBtn = Cache.GetComponent<Button>(connectButton);
                    if (connectBtn != null)
                    {
                        connectBtn.onClick = new Button.ButtonClickedEvent();
                        connectBtn.onClick.AddListener(new Action(() =>
                        {
                            Cache.GetComponent<MyButtonNormal>(connectButton).PlaySfx();
                            var connectLabel = _connectButtonText == null ? null : Cache.GetComponent<TextMeshProUGUI>(_connectButtonText);
                            if (Network.IsConnectionActive() || (connectLabel != null && connectLabel.text == "Disconnect"))
                            {
                                Network.Disconnect();
                                SetConnectButtonText("Connect");
                                if (!Network.IsConnectionActive())
                                    SetConnectionStatus("Disconnected", Color.red);
                                return;
                            }

                            var window = Cache.GetGameObject("AlwaysManagers/AlwaysUI/Canvas/W_Archipelago");
                            if (window == null) return;

                            var content = Cache.GetChild(window, "Window/WindowLayers/Content/ScrollRect/Content");
                            if (content == null || content.transform.childCount < 4) return;

                            string GetInput(int rowIndex)
                            {
                                var row = content.transform.GetChild(rowIndex).gameObject;
                                var input = Cache.GetComponent<TMP_InputField>(Cache.GetChild(row, "InputRow/Input"));
                                return input?.text ?? "";
                            }

                            var host = GetInput(0).Trim();
                            var portStr = GetInput(1).Trim();
                            var username = GetInput(2).Trim();
                            var password = GetInput(3).Trim();
                            BonkipelagoSettings.SetConnection(host, portStr, username, password);

                            if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(username))
                            {
                                SetConnectionStatus("Enter host and slot name", Color.yellow);
                                return;
                            }

                            if (!int.TryParse(portStr, out var port) || port <= 0 || port > 65535)
                            {
                                SetConnectionStatus("Invalid port", Color.yellow);
                                return;
                            }

                            SetConnectionStatus("Connecting...", Color.yellow);
                            SetConnectButtonText("Disconnect");
                            Network.connectToServer(host, port, username, password);
                        }));
                    }
                    var textT = Cache.GetChild(connectButton, "T_Text");
                    if (textT != null)
                    {
                        _connectButtonText = textT.transform;
                        Utils.SetTextAndDisableLocalization(textT.transform, "Connect");
                        var btnTmp = Cache.GetComponent<TextMeshProUGUI>(textT);
                        if (btnTmp != null) btnTmp.fontSize = 30f;
                    }
                }
                else
                {
                    connectButton = new GameObject("B_Connect");
                    connectButton.transform.SetParent(contentTransform);
                    connectButton.AddComponent<RectTransform>();
                    connectButton.AddComponent<Image>().color = new Color(0.2f, 0.5f, 0.2f, 1f);
                    connectButton.AddComponent<Button>();
                    var textGo = new GameObject("T_Text");
                    textGo.transform.SetParent(connectButton.transform);
                    var textRect = Cache.GetOrAddComponent<RectTransform>(textGo);
                    textRect.anchorMin = Vector2.zero;
                    textRect.anchorMax = Vector2.one;
                    textRect.offsetMin = Vector2.zero;
                    textRect.offsetMax = Vector2.zero;
                    _connectButtonText = textGo.transform;
                    var tmp = Cache.GetOrAddComponent<TextMeshProUGUI>(textGo);
                    tmp.text = "Connect";
                    tmp.fontSize = 30f;
                    tmp.alignment = TextAlignmentOptions.Center;
                }
                var connectLe = Cache.GetOrAddComponent<LayoutElement>(connectButton);
                connectLe.preferredWidth = fieldWidth;
                connectLe.preferredHeight = 64f;

                var statusGo = new GameObject("T_ConnectionStatus");
                statusGo.transform.SetParent(contentTransform);
                statusGo.AddComponent<RectTransform>();
                _connectionStatusText = Cache.GetOrAddComponent<TextMeshProUGUI>(statusGo);
                _connectionStatusText.text = "Not connected";
                _connectionStatusText.fontSize = 26f;
                _connectionStatusText.color = Color.red;
                _connectionStatusText.alignment = TextAlignmentOptions.Center;
                var statusLe = Cache.GetOrAddComponent<LayoutElement>(statusGo);
                statusLe.preferredWidth = fieldWidth;
                statusLe.preferredHeight = 40f;
            }
        }

        static string ConnectionFieldDefault(string labelText)
        {
            switch (labelText)
            {
                case "Server Host": return BonkipelagoSettings.ServerHost;
                case "Port": return BonkipelagoSettings.ServerPort;
                case "Slot Name": return BonkipelagoSettings.SlotName;
                case "Password": return BonkipelagoSettings.ServerPassword;
            }
            return "";
        }

        static void SaveConnectionFields()
        {
            if (_connectionFields.Count < 4) return;
            BonkipelagoSettings.SetConnection(
                _connectionFields[0].Input.text?.Trim() ?? "",
                _connectionFields[1].Input.text?.Trim() ?? "",
                _connectionFields[2].Input.text?.Trim() ?? "",
                _connectionFields[3].Input.text?.Trim() ?? "");
        }

        public static void RefreshStreamerFieldPrivacy()
        {
            var streamerMode = BonkipelagoSettings.StreamerModeEnabled;
            foreach (var field in _connectionFields)
            {
                if (field.ToggleButton != null)
                    field.ToggleButton.SetActive(streamerMode);

                if (!streamerMode)
                    field.Revealed = true;
                else
                    field.Revealed = false;

                ApplyFieldContentType(field);
            }
        }

        private static void ToggleFieldVisibility(ConnectionField field)
        {
            if (!BonkipelagoSettings.StreamerModeEnabled) return;

            field.Revealed = !field.Revealed;
            ApplyFieldContentType(field);
        }

        private static void ApplyFieldContentType(ConnectionField field)
        {
            if (!BonkipelagoSettings.StreamerModeEnabled)
                field.Input.contentType = field.NormalContentType;
            else
                field.Input.contentType = field.Revealed
                    ? TMP_InputField.ContentType.Standard
                    : TMP_InputField.ContentType.Password;

            field.Input.ForceLabelUpdate();
        }

        public static void SetConnectionStatus(string text, Color color)
        {
            if (_connectionStatusText != null)
            {
                _connectionStatusText.text = text;
                _connectionStatusText.color = color;
            }
        }

        public static void SetConnectButtonText(string text)
        {
            if (_connectButtonText != null)
            {
                var tmp = Cache.GetComponent<TextMeshProUGUI>(_connectButtonText);
                if (tmp != null) tmp.text = text;
            }
        }

        public static void SyncConnectButton()
        {
            SetConnectButtonText(Network.IsConnectionActive() ? "Disconnect" : "Connect");
        }

    }
}