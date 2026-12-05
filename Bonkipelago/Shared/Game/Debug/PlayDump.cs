#if MELONLOADER
using Il2Cpp;
using Il2CppAssets.Scripts.Actors.Player;
using Il2CppAssets.Scripts.Inventory__Items__Pickups.Items;
#else
using Assets.Scripts.Actors.Player;
using Assets.Scripts.Inventory__Items__Pickups.Items;
#endif
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Bonkipelago
{
    internal static class PlayDump
    {
        static readonly List<string> _descriptions = new();
        static int _openDescriptions;
        static string _lastDescription;
        static bool _announcedDescription;

        public static void Snapshot(string phase)
        {
            try
            {
                var text = new StringBuilder();
                text.AppendLine("=== " + phase + " " + DateTime.UtcNow.ToString("o") + " ===");
                text.AppendLine("mod " + ModVersion.Value + " " + LoaderName() + " game " + Application.version);
                text.AppendLine("scene " + SceneManager.GetActiveScene().name + " timeScale " + Time.timeScale);
                Section(text, "Connection", () => Connection(text));
                Section(text, "Settings", () => Settings(text));
                Section(text, "Trying to play", () => Attempt(text));
                Section(text, "Characters", () => Characters(text));
                Section(text, "Unlocks", () => Unlocks(text));
                Section(text, "Custom items", () => CustomItems(text));
                Section(text, "Game", () => Game(text));
                text.AppendLine("dump complete");
                var folder = Folder();
                Directory.CreateDirectory(folder);
                var path = Path.Combine(folder, "play.txt");
                File.WriteAllText(path, text.ToString());
                Log.Warning("Play snapshot: " + path);
            }
            catch (Exception exception)
            {
                Log.Warning("Play snapshot failed: " + exception.GetType().Name + ": " + exception.Message);
            }
        }

        public static void Mark(string phase)
        {
            try
            {
                var folder = Folder();
                Directory.CreateDirectory(folder);
                File.AppendAllText(Path.Combine(folder, "play.txt"), phase + " " + DateTime.UtcNow.ToString("o") + "\n");
            }
            catch (Exception exception)
            {
                Log.Warning("Play snapshot mark failed: " + exception.GetType().Name + ": " + exception.Message);
            }
        }

        public static void NoteItem(string method, ItemData item)
        {
            try
            {
                _openDescriptions++;
                var owned = false;
                foreach (var pair in Items.CustomItems)
                {
                    if (pair.Value == item)
                        owned = true;
                }
                var box = item as Il2CppObjectBase;
                var pointer = box != null ? box.Pointer.ToString("X") : "none";
                var defined = false;
                try
                {
                    defined = Enum.IsDefined(typeof(EItem), (int)item.eItem);
                }
                catch (Exception exception)
                {
                    defined = false;
                    pointer = pointer + " defined-failed " + exception.GetType().Name;
                }
                var record = "entering " + method
                    + "\neItem " + item.eItem + " (" + (int)item.eItem + ")"
                    + "\ndefined " + defined
                    + "\npointer " + pointer
                    + "\ncustomKey " + Items.CustomItems.ContainsKey(item.eItem)
                    + "\nsameObject " + owned
                    + "\nregistered " + Items.IsRegistered
                    + "\nrewardLabeled " + Items.RewardLabeled
                    + "\nrewardCard " + Items.RewardCard + " (" + (int)Items.RewardCard + ")"
                    + "\nscene " + SceneManager.GetActiveScene().name
                    + "\ntime " + DateTime.UtcNow.ToString("o");
                _descriptions.Add(record);
                if (_descriptions.Count > 8)
                    _descriptions.RemoveAt(0);
                var key = method + " " + (int)item.eItem + " " + pointer;
                if (key != _lastDescription)
                {
                    _lastDescription = key;
                    Mark("description " + key);
                }
                WriteDescriptions();
                var details = new StringBuilder();
                try
                {
                    var trace = new StackTrace(2, false);
                    var shown = 0;
                    for (var i = 0; i < trace.FrameCount && shown < 12; i++)
                    {
                        var frame = trace.GetFrame(i);
                        var caller = frame != null ? frame.GetMethod() : null;
                        if (caller == null)
                            continue;
                        details.AppendLine("at " + caller.DeclaringType + "." + caller.Name);
                        shown++;
                    }
                }
                catch (Exception exception)
                {
                    details.AppendLine("stack failed: " + exception.GetType().Name + ": " + exception.Message);
                }
                _descriptions[_descriptions.Count - 1] = record + "\n" + details;
                WriteDescriptions();
            }
            catch (Exception exception)
            {
                Log.Warning("Description trace failed: " + exception.GetType().Name + ": " + exception.Message);
            }
        }

        public static void NoteFinished(Exception exception, string result)
        {
            try
            {
                if (_openDescriptions <= 0 || _descriptions.Count == 0)
                    return;
                _openDescriptions--;
                var line = exception == null
                    ? "returned " + Preview(result)
                    : "exception " + exception.GetType().Name + ": " + exception.Message;
                _descriptions[_descriptions.Count - 1] = _descriptions[_descriptions.Count - 1] + "\n" + line;
                WriteDescriptions();
            }
            catch (Exception failure)
            {
                Log.Warning("Description trace finish failed: " + failure.GetType().Name + ": " + failure.Message);
            }
        }

        static void Connection(StringBuilder text)
        {
            text.AppendLine("connected " + Network.IsConnectionActive());
            text.AppendLine("player " + Network.playerName);
            text.AppendLine("slot " + (Network.currentLogin != null ? Network.currentLogin.Slot.ToString() : "(none)"));
            text.AppendLine("host " + BonkipelagoSettings.ServerHost + ":" + BonkipelagoSettings.ServerPort);
            text.AppendLine("slotName " + BonkipelagoSettings.SlotName);
            var session = Network.session;
            text.AppendLine("seed " + (session != null ? session.RoomState.Seed : "(none)"));
            if (session != null)
            {
                text.AppendLine("itemsReceived " + session.Items.AllItemsReceived.Count);
                text.AppendLine("locationsChecked " + session.Locations.AllLocationsChecked.Count + "/" + session.Locations.AllLocations.Count);
            }
            text.AppendLine("deathLink " + Network.deathLinkThreshold);
            text.AppendLine("mapMode " + MapProgression.Mode + " gate " + MapProgression.Gate + " startingTierFree " + MapProgression.StartingTierFree);
            text.AppendLine("slotProgress " + Utils.SlotProgress() + " charactersOwned " + SessionCache.Characters + " goalProgress " + Goals.ProgressPercent());
            text.AppendLine("itemCaps " + ItemCaps.Enabled);
            text.AppendLine("interactables shady " + RunInteractables.ShadyMode
                + " microwave " + RunInteractables.MicrowaveMode
                + " pots " + RunInteractables.PotMode
                + " chests " + RunInteractables.ChestMode
                + " difficulty " + RunInteractables.DifficultyMode
                + " moai " + RunInteractables.MoaiOn
                + " balance " + RunInteractables.BalanceOn
                + " succ " + RunInteractables.SuccOn
                + " crypt " + RunInteractables.CryptOn);
            var login = Network.currentLogin;
            if (login == null || login.SlotData == null)
            {
                text.AppendLine("slotData (none)");
                return;
            }
            foreach (var pair in login.SlotData)
            {
                var value = pair.Value == null ? "null" : pair.Value.ToString();
                if (value.Length > 200)
                    value = value.Substring(0, 200) + "...";
                text.AppendLine("slot " + pair.Key + "=" + value);
            }
        }

        static void Settings(StringBuilder text)
        {
            text.AppendLine("mod logOpacity " + BonkipelagoSettings.LogOpacity);
            text.AppendLine("mod streamerMode " + BonkipelagoSettings.StreamerModeEnabled);
            text.AppendLine("mod showItemDescriptions " + BonkipelagoSettings.ShowItemDescriptions);
            text.AppendLine("mod itemPopupSound " + BonkipelagoSettings.ItemPopupSoundEnabled);
            text.AppendLine("mod itemPopupCorner " + BonkipelagoSettings.ItemPopupCorner);
            text.AppendLine("mod itemPopupFade " + BonkipelagoSettings.ItemPopupFade);
            text.AppendLine("mod itemPopupStay " + BonkipelagoSettings.ItemPopupStay);
            text.AppendLine("mod debugLogging " + BonkipelagoSettings.DebugLoggingEnabled);
            text.AppendLine("mod steamAchievements " + BonkipelagoSettings.AllowSteamAchievements);
            text.AppendLine("mod betaUpdates " + BonkipelagoSettings.BetaUpdatesEnabled);
            var manager = SaveManager.Instance;
            if (manager == null || manager.config == null)
            {
                text.AppendLine("config missing");
                return;
            }
            var config = manager.config;
            text.AppendLine("version " + config.settingsVersion + " languageChosen " + config.hasSelectedLanguage);
            Values(text, "game", config.cfGameSettings);
            Values(text, "video", config.cfVideoSettings);
            Values(text, "audio", config.cfAudioSettings);
            Values(text, "controls", config.cfControlSettings);
            Values(text, "visuals", config.cfVisualsSettings);
            Values(text, "other", config.otherSettings);
            Values(text, "preferences", config.preferences);
        }

        static void Values(StringBuilder text, string group, object settings)
        {
            if (settings == null)
            {
                text.AppendLine(group + " missing");
                return;
            }
            var properties = settings.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
            Array.Sort(properties, (a, b) => string.CompareOrdinal(a.Name, b.Name));
            for (var i = 0; i < properties.Length; i++)
            {
                var property = properties[i];
                if (!property.CanRead || property.GetIndexParameters().Length != 0)
                    continue;
                var type = property.PropertyType;
                if (type != typeof(int) && type != typeof(float) && type != typeof(bool) && !type.IsEnum)
                    continue;
                try
                {
                    text.AppendLine(group + " " + property.Name + " " + property.GetValue(settings));
                }
                catch (Exception exception)
                {
                    text.AppendLine(group + " " + property.Name + " failed " + exception.GetType().Name);
                }
            }
        }

        static void Attempt(StringBuilder text)
        {
            var selected = CharacterMenu.selectedCharacter;
            text.AppendLine("menuCharacter " + selected + " (" + (int)selected + ")");
            text.AppendLine("uiCharacter " + UI.CharacterSelection.SelectedCharacterInternalName);
            text.AppendLine("menuCharacterUnlocked " + Save.IsCharacterUnlocked(selected.ToString()));
            Data.Initialize();
            CharacterData data = null;
            if (Data.CharacterData != null)
                Data.CharacterData.TryGetValue(selected, out data);
            if (data == null)
            {
                text.AppendLine("characterData missing");
            }
            else
            {
                var weapon = data.weapon;
                text.AppendLine("weapon " + (weapon != null ? weapon.eWeapon.ToString() : "none"));
                text.AppendLine("passive " + (data.passive != null ? data.passive.ePassive.ToString() : "none"));
                text.AppendLine("blackedOut " + data.IsBlackedOutInCharacterSelectionScreen());
                var modifiers = data.statModifiers;
                if (modifiers == null)
                {
                    text.AppendLine("stats (none)");
                }
                else
                {
                    for (var i = 0; i < modifiers.Count; i++)
                    {
                        var modifier = modifiers[i];
                        if (modifier == null)
                            continue;
                        text.AppendLine("stat " + modifier.stat + " " + modifier.modifyType + " " + modifier.modification);
                        if (modifier.stat.ToString() == "MaxHealth")
                            text.AppendLine("hp " + modifier.modification);
                    }
                }
            }

            MapSelectionUi window = null;
            var windows = Cache.FindAllObjects<MapSelectionUi>();
            for (var i = 0; i < windows.Length; i++)
            {
                if (windows[i] != null && windows[i].runConfig != null)
                {
                    window = windows[i];
                    break;
                }
            }
            if (window == null)
            {
                text.AppendLine("runConfig missing");
                return;
            }
            var config = window.runConfig;
            if (config.mapData == null)
            {
                text.AppendLine("map missing tierIndex " + config.mapTierIndex);
                return;
            }
            var map = config.mapData.eMap;
            var index = config.mapTierIndex;
            var tierName = "?";
            var tierCount = 0;
            if (QuestTiers.ByMap.TryGetValue(map.ToString(), out var tiers))
            {
                tierCount = tiers.Length;
                if (index >= 0 && index < tiers.Length)
                    tierName = tiers[index];
            }
            var unlockedTiers = MapProgression.UnlockedTierCount(map);
            text.AppendLine("map " + map + " open " + MapProgression.IsMapOpen(map));
            text.AppendLine("tierIndex " + index + " tier " + tierName + " unlockedTiers " + unlockedTiers + "/" + tierCount);
            var limited = MapProgression.IsTierLimited(map);
            text.AppendLine("tierLimited " + limited + " tierAllowed " + (!limited || (index >= 0 && index < unlockedTiers)));
            text.AppendLine("stage " + (config.stageData != null ? config.stageData.name : "none"));
            text.AppendLine("challenge " + (config.challenge != null ? config.challenge.internalName : "none"));
        }

        static void Characters(StringBuilder text)
        {
            Data.Initialize();
            if (Data.CharacterData == null)
            {
                text.AppendLine("(none)");
                return;
            }
            foreach (var pair in Data.CharacterData)
            {
                var weapon = pair.Value != null && pair.Value.weapon != null ? pair.Value.weapon.eWeapon.ToString() : "none";
                text.AppendLine(pair.Key + " " + (Save.IsCharacterUnlocked(pair.Key.ToString()) ? "unlocked" : "locked") + " weapon " + weapon);
            }
        }

        static void Unlocks(StringBuilder text)
        {
            var data = Save.Data;
            text.AppendLine("characters " + Join(data.unlockedCharacters));
            text.AppendLine("weapons " + Join(data.unlockedWeapons));
            text.AppendLine("tomes " + Join(data.unlockedTomes));
            text.AppendLine("passives " + Join(data.unlockedPassives));
            text.AppendLine("maps " + Join(data.unlockedMaps));
            text.AppendLine("hats " + Join(data.unlockedHats));
            text.AppendLine("skins " + Join(data.unlockedSkins));
            text.AppendLine("powerups " + Join(data.unlockedPowerups));
            text.AppendLine("shop " + Join(data.shopItemLevels));
            text.AppendLine("startingSlots " + Join(data.startingSlots));
            text.AppendLine("progressiveTiers " + Join(data.progressiveTiers));
            text.AppendLine("weaponSlots " + data.weaponSlots + " tomeSlots " + data.tomeSlots);
            text.AppendLine("mapVisible " + data.mapVisible + " fogProgress " + data.fogProgress);
            text.AppendLine("shrineCharge " + data.shrineCharge
                + " moai " + data.moaiUnlocked
                + " balance " + data.balanceShrineUnlocked
                + " shady " + data.shadyUnlocked
                + " microwave " + data.microwaveUnlocked
                + " succ " + data.succShrineUnlocked
                + " pots " + data.potsUnlocked
                + " chests " + data.chestsUnlocked
                + " crypt " + data.cryptUnlocked
                + " difficulty " + data.difficultyShrinesUnlocked);
            text.AppendLine("shadyColors " + Join(data.unlockedShadyColors));
            text.AppendLine("microwaveTiers " + Join(data.unlockedMicrowaveTiers));
            text.AppendLine("potTypes " + Join(data.unlockedPotTypes));
            text.AppendLine("chestKinds " + Join(data.unlockedChestKinds));
            text.AppendLine("difficultyKinds " + Join(data.unlockedDifficultyKinds));
            text.AppendLine("shrineStats " + Join(data.unlockedShrineStats));
            text.AppendLine("stageWins " + Join(data.stageWins));
            text.AppendLine("characterWins " + Join(data.characterWins));
        }

        static void CustomItems(StringBuilder text)
        {
            text.AppendLine("registered " + Items.IsRegistered + " count " + Items.CustomItems.Count);
            text.AppendLine("rewardLabeled " + Items.RewardLabeled + " rewardCard " + Items.RewardCard + " (" + (int)Items.RewardCard + ")");
            foreach (var pair in Items.CustomItems)
            {
                var data = pair.Value;
                if (data == null)
                {
                    text.AppendLine(pair.Key + " (" + (int)pair.Key + ") data missing");
                    continue;
                }
                var listed = false;
                var manager = DataManager.Instance;
                if (manager != null && manager.itemData != null)
                    listed = manager.itemData.ContainsKey(pair.Key);
                text.AppendLine(pair.Key + " (" + (int)pair.Key + ") field " + data.eItem + " (" + (int)data.eItem + ") match " + data.eItem.Equals(pair.Key) + " inDataManager " + listed + " name " + data.name);
            }
        }

        static void Game(StringBuilder text)
        {
            var game = GameManager.Instance;
            if (game == null)
            {
                text.AppendLine("GameManager missing");
                return;
            }
            text.AppendLine("playing " + game.IsPlaying() + " gameOver " + game.isGameOver);
            var player = MyPlayer.Instance;
            text.AppendLine("player " + (player != null ? player.character.ToString() : "none"));
        }

        static void Section(StringBuilder text, string title, Action fill)
        {
            text.AppendLine("[" + title + "]");
            try
            {
                fill();
            }
            catch (Exception exception)
            {
                text.AppendLine("failed: " + exception.GetType().Name + ": " + exception.Message);
            }
            text.AppendLine();
        }

        static string Join(List<string> values)
        {
            if (values == null || values.Count == 0)
                return "(none)";
            return string.Join(", ", values);
        }

        static string Join(Dictionary<string, int> values)
        {
            if (values == null || values.Count == 0)
                return "(none)";
            var parts = new List<string>();
            foreach (var pair in values)
                parts.Add(pair.Key + "=" + pair.Value);
            return string.Join(", ", parts);
        }

        static void WriteDescriptions()
        {
            var folder = Folder();
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, "description.txt");
            var text = new StringBuilder();
            text.AppendLine("open " + _openDescriptions);
            for (var i = 0; i < _descriptions.Count; i++)
            {
                text.AppendLine(_descriptions[i]);
                text.AppendLine();
            }
            File.WriteAllText(path, text.ToString());
            if (_announcedDescription)
                return;
            _announcedDescription = true;
            Log.Warning("Description trace: " + path);
        }

        static string Preview(string result)
        {
            if (result == null)
                return "null";
            var text = result.Replace("\r", " ").Replace("\n", " ");
            if (text.Length > 80)
                text = text.Substring(0, 80) + "...";
            return "length " + result.Length + " \"" + text + "\"";
        }

        internal static string Folder()
        {
            return Path.Combine(Application.persistentDataPath, "Bonkipelago", "Debug");
        }

        static string LoaderName()
        {
#if MELONLOADER
            return "MelonLoader";
#else
            return "BepInEx";
#endif
        }
    }

    [HarmonyPatch(typeof(MainMenu), "GoToCharacterSelection")]
    internal static class PlayDumpMenuPatch
    {
        public static void Prefix()
        {
            PlayDump.Snapshot("menu play");
        }
    }

    [HarmonyPatch(typeof(MapSelectionUi), "StartMap")]
    internal static class PlayDumpStartMapPatch
    {
        public static void Prefix(MapSelectionUi __instance)
        {
            PlayDump.Snapshot("map confirm");
            RunStartupDiagnostics.Begin(__instance);
        }
    }

    [HarmonyPatch(typeof(GameManager), "StartPlaying")]
    internal static class PlayDumpStartPlayingPatch
    {
        [HarmonyPriority(Priority.First)]
        public static void Prefix()
        {
            PlayDump.Mark("entered StartPlaying");
        }

        [HarmonyPriority(Priority.Last)]
        public static void Postfix()
        {
            PlayDump.Mark("left StartPlaying");
        }
    }
}
