#if MELONLOADER
using Il2CppTMPro;
#else
using TMPro;
#endif
using Archipelago.MultiClient.Net.Enums;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Bonkipelago.UI.SettingsDialog;

namespace Bonkipelago.UI
{
    internal static class LogColorWindow
    {
        static readonly Color Inactive = new(0.08f, 0.11f, 0.10f);
        static readonly Color Active = new(0.21f, 0.42f, 0.67f);
        static readonly LogLine[] Samples =
        {
            LogLine.Send("Other slot", LogColorRole.Other, "Character - Fox", ItemFlags.Advancement, "You", LogColorRole.Self, "Shop 3"),
            LogLine.Send("You", LogColorRole.Self, "Powerup - Health", ItemFlags.NeverExclude, "Other slot", LogColorRole.Other, "AP Chest 2 - Ninja"),
            LogLine.Send("Other slot", LogColorRole.Other, "Filler - Gold", ItemFlags.None, "You", LogColorRole.Self, "AP Chest 1 - Ogre"),
            LogLine.Send("You", LogColorRole.Self, "Trap - Chest Price Increase", ItemFlags.Trap, "Other slot", LogColorRole.Other, "Shop 7")
        };

        static readonly Dictionary<LogColorPreset, Button> Presets = new();
        static readonly Dictionary<LogColorRole, (Button Button, Image Swatch)> Roles = new();
        static readonly Slider[] Sliders = new Slider[3];
        static readonly TMP_InputField[] Inputs = new TMP_InputField[3];
        static GameObject _settings;
        static GameObject _window;
        static GameObject _launcher;
        static TextMeshProUGUI _preview;
        static TMP_InputField _hex;
        static Image _sample;
        static Image _background;
        static LogColorPreset _preset;
        static LogColorRole _role;
        static LogPalette _custom;
        static bool _customChanged;
        static LogPalette Palette => LogPalette.Select(_preset, _custom);

        internal static void Open(GameObject settings)
        {
            if (_window != null && _settings != settings)
            {
                UnityEngine.Object.Destroy(_window);
                _window = null;
            }
            _settings = settings;
            if (_window == null && !Create()) return;
            _launcher = EventSystem.current?.currentSelectedGameObject;
            _custom = BonkipelagoSettings.CustomLogColors;
            _customChanged = false;
            _preset = BonkipelagoSettings.LogPreset;
            _role = LogColorRole.Progression;
            _background.color = new Color(0, 0, 0, BonkipelagoSettings.LogOpacity);
            Show(_window);
            Refresh();
            Utils.SelectElement(Presets[_preset].gameObject);
        }

        internal static void Close()
        {
            if (_window != null && _window.activeSelf)
                _window.SetActive(false);
        }

        internal static void OnDisabled(GameObject source)
        {
            if (_custom == null) return;
            if (source == _settings)
            {
                Close();
                return;
            }
            if (source != _window) return;
            if (_customChanged || _preset != BonkipelagoSettings.LogPreset)
            {
                BonkipelagoSettings.SetLogColors(_preset, _custom);
                LogWindow.RefreshColors();
            }
            _custom = null;
            if (_launcher != null && _launcher.activeInHierarchy)
                Utils.SelectElement(_launcher);
            _launcher = null;
        }

        static bool Create()
        {
            var body = CreateFrame("LogColors", "Log Colors", new Vector2(920, 592), Close, out _window);
            if (body == null) return false;
            _window.AddComponent<LogColorWindowWatcher>();
            Cache.GetOrAddComponent<LogColorWindowWatcher>(_settings);

            var log = Place(body, "SampleLog", 0.04f, 0.96f, 16, 124);
            _background = log.gameObject.AddComponent<Image>();
            _preview = Label(log, "Messages", "", 0.02f, 0.98f, 0, 124, 20, Color.white);
            _preview.richText = true;
            _preview.alignment = TextAlignmentOptions.Left;

            Label(body, "Preset", "Preset", 0.04f, 0.21f, 154, 48, 24, Color.white);
            foreach (var preset in Enum.GetValues<LogColorPreset>())
            {
                var left = 0.19f + (int)preset * 0.26f;
                Presets[preset] = ActionButton(body, "B_" + preset, preset.ToString(), left, left + 0.25f, 154, Inactive, () =>
                {
                    _preset = preset;
                    Refresh();
                });
            }

            foreach (var role in Enum.GetValues<LogColorRole>())
            {
                var left = 0.04f + (int)role % 4 * 0.2325f;
                var top = 218 + (int)role / 4 * 56;
                var title = role switch
                {
                    LogColorRole.Self => "Your slot",
                    LogColorRole.Other => "Other slots",
                    _ => role.ToString()
                };
                var button = ActionButton(body, "B_" + role, title, left, left + 0.2225f, top, Inactive, () =>
                {
                    _role = role;
                    Refresh();
                });
                var label = button.transform.Find("Text").GetComponent<TextMeshProUGUI>();
                label.rectTransform.anchorMin = new Vector2(0.25f, 1);
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.fontSize = 21;
                var swatch = Place(button.transform, "Color", 0.06f, 0.20f, 11, 26).gameObject.AddComponent<Image>();
                swatch.raycastTarget = false;
                Roles[role] = (button, swatch);
            }

            var channels = new[] { "Red", "Green", "Blue" };
            for (var i = 0; i < channels.Length; i++)
            {
                var channel = i;
                var host = Place(body, channels[i], 0.04f, 0.7275f, 338 + i * 54, 50);
                void Change(float value) => SetChannel(channel, (int)value);
                var row = SettingsTab.CreateFloatSliderWithInput(_settings, host, channels[i], null,
                    0, 255, true, 0, 0, Change, Change, (slider, input) =>
                    {
                        Sliders[channel] = slider;
                        Inputs[channel] = input;
                    });
                FitRow(row);
            }

            _sample = Place(body, "Sample", 0.7375f, 0.96f, 338, 104).gameObject.AddComponent<Image>();
            var field = Place(body, "Hex", 0.7375f, 0.96f, 446, 50);
            _hex = UnityEngine.Object.Instantiate(Inputs[0], field, false);
            FitRow(_hex.gameObject);
            var outline = _hex.transform.Find("Outline");
            if (outline != null) FitRow(outline.gameObject);
            _hex.contentType = TMP_InputField.ContentType.Standard;
            _hex.characterLimit = 7;
            _hex.onValueChanged = new TMP_InputField.OnChangeEvent();
            _hex.onValueChanged.AddListener(new Action<string>(value =>
            {
                if (LogPalette.Normalize(value) is string hex) Edit(hex);
            }));
            _hex.onEndEdit = new TMP_InputField.SubmitEvent();
            _hex.onEndEdit.AddListener(new Action<string>(value =>
            {
                if (LogPalette.Normalize(value) is string hex) Edit(hex);
                _hex.SetTextWithoutNotify(Palette[_role]);
            }));

            return true;
        }

        static void SetChannel(int channel, int value)
        {
            var start = 1 + channel * 2;
            Edit(Palette[_role].Remove(start, 2).Insert(start, value.ToString("X2")));
        }

        static void Edit(string hex)
        {
            if (hex == Palette[_role]) return;
            var colors = Palette.Copy();
            colors[_role] = hex;
            _custom = LogPalette.Custom(colors);
            _customChanged = true;
            _preset = LogColorPreset.Custom;
            Refresh();
        }

        static Color32 Parse(string hex)
        {
            var rgb = Convert.ToInt32(hex.Substring(1), 16);
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }

        static void Refresh()
        {
            var palette = Palette;
            foreach (var (preset, button) in Presets)
                button.image.color = _preset == preset ? Active : Inactive;
            foreach (var (role, controls) in Roles)
            {
                controls.Button.image.color = role == _role ? Active : Inactive;
                controls.Swatch.color = Parse(palette[role]);
            }
            _preview.text = string.Join("\n", Samples.Select(line => line.Render(palette)));
            var hex = palette[_role];
            var color = Parse(hex);
            if (!_hex.isFocused) _hex.SetTextWithoutNotify(hex);
            _sample.color = color;
            for (var i = 0; i < 3; i++)
            {
                var value = i == 0 ? color.r : i == 1 ? color.g : color.b;
                Sliders[i].SetValueWithoutNotify(value);
                Inputs[i].SetTextWithoutNotify(value.ToString());
            }
        }
    }

    internal class LogColorWindowWatcher : MonoBehaviour
    {
        public LogColorWindowWatcher(IntPtr ptr) : base(ptr) { }

        public LogColorWindowWatcher() : base(ClassInjector.DerivedConstructorPointer<LogColorWindowWatcher>())
        {
            ClassInjector.DerivedConstructorBody(this);
        }

        private void OnDisable() => LogColorWindow.OnDisabled(gameObject);
    }
}
