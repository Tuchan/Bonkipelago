using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace Bonkipelago
{
    public class LogWindowRect
    {
        public float X { get; set; }
        public float Y { get; set; }
        public float Width { get; set; }
        public float Height { get; set; }
    }

    public enum PopupCorner
    {
        TopLeft,
        TopRight,
        BottomLeft,
        BottomRight,
    }

    public class BonkipelagoSettingsData
    {
        public LogColorPreset LogPreset { get; set; }
        public Dictionary<LogColorRole, string> CustomLogColors { get; set; }
        public float LogOpacity { get; set; } = 0.66f;
        public float VoteOpacity { get; set; } = 1f;
        public bool VoteParticles { get; set; } = true;
        public bool StreamerModeEnabled { get; set; } = false;
        public bool ShowItemDescriptions { get; set; } = false;
        public bool ShowSkinsInUnlocks { get; set; }
        public bool ShowShopItemNames { get; set; } = true;
        public bool ItemPopupSoundEnabled { get; set; } = true;
        public PopupCorner ItemPopupCorner { get; set; } = PopupCorner.BottomRight;
        public float ItemPopupFade { get; set; } = 0.5f;
        public float ItemPopupStay { get; set; } = 2f;
        public bool DebugLoggingEnabled { get; set; } = false;
        public bool AllowSteamAchievements { get; set; } = false;
        public bool BetaUpdatesEnabled { get; set; } = false;
        public string ServerHost { get; set; } = "";
        public string ServerPort { get; set; } = "";
        public string SlotName { get; set; } = "";
        public string ServerPassword { get; set; } = "";
        public Dictionary<string, string> EquippedModHats { get; set; } = new();
        public LogWindowRect GameLogRect { get; set; }
        public LogWindowRect MenuLogRect { get; set; }
        public LogWindowRect VoteRect { get; set; }
    }

    internal static class BonkipelagoSettings
    {
        private static string SettingsPath => Path.Combine(
            Loader.ModDirectory, "Saves", "bonkipelagoSettings.json");

        private static BonkipelagoSettingsData _data = new BonkipelagoSettingsData();
        private static object _saveCoroutine;

        internal static string GetEquippedModHat(string character) =>
            _data.EquippedModHats?.GetValueOrDefault(character);

        internal static void SetEquippedModHat(string character, string saveKey)
        {
            var hats = _data.EquippedModHats ??= new();
            if (saveKey == null)
            {
                if (hats.Remove(character))
                    Save();
                return;
            }

            if (hats.GetValueOrDefault(character) == saveKey)
                return;
            hats[character] = saveKey;
            Save();
        }

        internal static LogColorPreset LogPreset => _data.LogPreset;
        internal static LogPalette LogColors { get; private set; } = LogPalette.Archipelago;
        internal static LogPalette CustomLogColors => LogPalette.Custom(_data.CustomLogColors);

        internal static void SetLogColors(LogColorPreset preset, LogPalette custom)
        {
            _data.LogPreset = preset;
            _data.CustomLogColors = custom.Copy();
            LogColors = LogPalette.Select(preset, custom);
            Save();
        }

        public static float LogOpacity
        {
            get => _data.LogOpacity;
            set
            {
                _data.LogOpacity = (float)Math.Round(Math.Clamp(value, 0f, 1f), 2);
            }
        }

        public static void SetLogOpacity(float value, bool saveImmediately)
        {
            LogOpacity = value;
            if (saveImmediately)
                Save();
            else
                ScheduleSave();
        }

        public static float VoteOpacity => _data.VoteOpacity;
        public static bool VoteParticles => _data.VoteParticles;

        public static void SetVoteOpacity(float value, bool saveImmediately)
        {
            _data.VoteOpacity = (float)Math.Round(Math.Clamp(value, 0f, 1f), 2);
            if (saveImmediately)
                Save();
            else
                ScheduleSave();
        }

        public static void SetVoteParticles(bool enabled)
        {
            _data.VoteParticles = enabled;
            Save();
        }

        public static bool StreamerModeEnabled
        {
            get => _data.StreamerModeEnabled;
            set => _data.StreamerModeEnabled = value;
        }

        public static void SetStreamerModeEnabled(bool value, bool saveImmediately)
        {
            StreamerModeEnabled = value;
            if (saveImmediately)
                Save();
            else
                ScheduleSave();
        }

        public static bool ShowItemDescriptions
        {
            get => _data.ShowItemDescriptions;
            set => _data.ShowItemDescriptions = value;
        }

        public static void SetShowItemDescriptions(bool value, bool saveImmediately)
        {
            ShowItemDescriptions = value;
            if (saveImmediately)
                Save();
            else
                ScheduleSave();
        }

        public static bool ShowSkinsInUnlocks => _data.ShowSkinsInUnlocks;

        public static void SetShowSkinsInUnlocks(bool value)
        {
            _data.ShowSkinsInUnlocks = value;
            Save();
        }

        public static bool ShowShopItemNames => _data.ShowShopItemNames;

        public static void SetShowShopItemNames(bool value)
        {
            _data.ShowShopItemNames = value;
            Save();
        }

        public static bool ItemPopupSoundEnabled
        {
            get => _data.ItemPopupSoundEnabled;
            set => _data.ItemPopupSoundEnabled = value;
        }

        public static void SetItemPopupSoundEnabled(bool value, bool saveImmediately)
        {
            ItemPopupSoundEnabled = value;
            AchievementPopup.ApplyAchievementPopupSound();
            if (saveImmediately)
                Save();
            else
                ScheduleSave();
        }

        public static PopupCorner ItemPopupCorner
        {
            get => _data.ItemPopupCorner;
            set => _data.ItemPopupCorner = value;
        }

        public static void SetItemPopupCorner(PopupCorner value, bool saveImmediately)
        {
            ItemPopupCorner = value;
            AchievementPopupCorner.Park();
            if (saveImmediately)
                Save();
            else
                ScheduleSave();
        }

        public static float ItemPopupFade
        {
            get => _data.ItemPopupFade;
            set => _data.ItemPopupFade = RoundSeconds(value, 2f);
        }

        public static void SetItemPopupFade(float value, bool saveImmediately)
        {
            ItemPopupFade = value;
            if (saveImmediately)
                Save();
            else
                ScheduleSave();
        }

        public static float ItemPopupStay
        {
            get => _data.ItemPopupStay;
            set => _data.ItemPopupStay = RoundSeconds(value, 10f);
        }

        public static void SetItemPopupStay(float value, bool saveImmediately)
        {
            ItemPopupStay = value;
            if (saveImmediately)
                Save();
            else
                ScheduleSave();
        }

        private static float RoundSeconds(float value, float max)
        {
            return (float)Math.Round(Math.Clamp(value, 0f, max), 2);
        }

        public static bool DebugLoggingEnabled
        {
            get => _data.DebugLoggingEnabled;
            set
            {
                _data.DebugLoggingEnabled = value;
                Log.isDebug = value;
            }
        }

        public static void SetDebugLoggingEnabled(bool value, bool saveImmediately)
        {
            DebugLoggingEnabled = value;
            if (saveImmediately)
                Save();
            else
                ScheduleSave();
        }

        public static bool AllowSteamAchievements
        {
            get => _data.AllowSteamAchievements;
            set => _data.AllowSteamAchievements = value;
        }

        public static void SetAllowSteamAchievements(bool value, bool saveImmediately)
        {
            AllowSteamAchievements = value;
            if (saveImmediately)
                Save();
            else
                ScheduleSave();
        }

        public static bool BetaUpdatesEnabled
        {
            get => _data.BetaUpdatesEnabled;
            set => _data.BetaUpdatesEnabled = value;
        }

        public static void SetBetaUpdatesEnabled(bool value, bool saveImmediately)
        {
            BetaUpdatesEnabled = value;
            if (saveImmediately)
                Save();
            else
                ScheduleSave();
        }

        public static string ServerHost => _data.ServerHost ?? "";
        public static string ServerPort => _data.ServerPort ?? "";
        public static string SlotName => _data.SlotName ?? "";
        public static string ServerPassword => _data.ServerPassword ?? "";

        public static void SetConnection(string host, string port, string slot, string password)
        {
            host ??= "";
            port ??= "";
            slot ??= "";
            password ??= "";
            if (_data.ServerHost == host && _data.ServerPort == port && _data.SlotName == slot && _data.ServerPassword == password)
                return;
            _data.ServerHost = host;
            _data.ServerPort = port;
            _data.SlotName = slot;
            _data.ServerPassword = password;
            Save();
        }

        public static LogWindowRect GameLogRect => _data.GameLogRect;
        public static LogWindowRect MenuLogRect => _data.MenuLogRect;
        public static LogWindowRect VoteRect => _data.VoteRect;

        public static void SetVoteRect(float x, float y, float width, float height)
        {
            _data.VoteRect = width > 0f && height > 0f ? MakeLogRect(x, y, width, height) : null;
            Save();
        }

        public static void SetGameLogRect(float x, float y, float width, float height)
        {
            _data.GameLogRect = MakeLogRect(x, y, width, height);
            Save();
        }

        public static void SetMenuLogRect(float x, float y, float width, float height)
        {
            _data.MenuLogRect = MakeLogRect(x, y, width, height);
            Save();
        }

        private static LogWindowRect MakeLogRect(float x, float y, float width, float height)
        {
            return new LogWindowRect
            {
                X = RoundFraction(x),
                Y = RoundFraction(y),
                Width = RoundFraction(width),
                Height = RoundFraction(height),
            };
        }

        private static float RoundFraction(float value)
        {
            return (float)Math.Round(Math.Clamp(value, 0f, 1f), 4);
        }

        private static void ScheduleSave()
        {
            if (_saveCoroutine != null)
                Loader.StopCoroutine(_saveCoroutine);
            _saveCoroutine = Loader.StartCoroutine(DebouncedSaveCoroutine());
        }

        private static IEnumerator DebouncedSaveCoroutine()
        {
            yield return new WaitForSeconds(0.5f);
            _saveCoroutine = null;
            Save();
        }

        public static void Load()
        {
            try
            {
                if (!File.Exists(SettingsPath))
                    return;

                var json = File.ReadAllText(SettingsPath);
                var loaded = JsonConvert.DeserializeObject<BonkipelagoSettingsData>(json);
                if (loaded != null)
                {
                    _data = loaded;
                    if (!Enum.IsDefined(_data.LogPreset))
                        _data.LogPreset = LogColorPreset.Archipelago;
                    LogColors = LogPalette.Select(LogPreset, CustomLogColors);
                    _data.LogOpacity = (float)Math.Round(Math.Clamp(_data.LogOpacity, 0f, 1f), 2);
                    _data.VoteOpacity = (float)Math.Round(Math.Clamp(_data.VoteOpacity, 0f, 1f), 2);
                    if (!Enum.IsDefined(typeof(PopupCorner), _data.ItemPopupCorner))
                        _data.ItemPopupCorner = PopupCorner.BottomRight;
                    _data.ItemPopupFade = RoundSeconds(_data.ItemPopupFade, 2f);
                    _data.ItemPopupStay = RoundSeconds(_data.ItemPopupStay, 10f);
                    Log.isDebug = _data.DebugLoggingEnabled;
                    AchievementPopup.ApplyAchievementPopupSound();
                    AchievementPopupCorner.Park();
                }
            }
            catch (Exception e)
            {
                Log.Warning($"Failed to load bonkipelago settings: {e.Message}");
            }
        }

        public static void Save()
        {
            try
            {
                var dir = Path.GetDirectoryName(SettingsPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                _data.LogOpacity = (float)Math.Round(_data.LogOpacity, 2);
                var json = JsonConvert.SerializeObject(_data, Formatting.Indented);
                File.WriteAllText(SettingsPath, json);
            }
            catch (Exception e)
            {
                Log.Warning($"Failed to save bonkipelago settings: {e.Message}");
            }
        }
    }
}