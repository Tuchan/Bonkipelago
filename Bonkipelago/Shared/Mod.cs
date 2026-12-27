using Il2CppInterop.Runtime.Injection;
using System;
using System.IO;
using Bonkipelago.UI;

namespace Bonkipelago
{
    internal static class Mod
    {
        public static void Initialize()
        {
            GameSaves.InitializeStorage();
            DebugLogHistory.StartSession(PlayDump.Folder());
            OfflineQueue.Load();

            BonkipelagoSettings.Load();
            Network.RestoreLastConnection();
            Streamer.ApplyAutoStreamerMode();
            TwitchAuth.Initialize();

            ClassInjector.RegisterTypeInIl2Cpp<PlayButtonOverlayChecker>();
            ClassInjector.RegisterTypeInIl2Cpp<ChoiceWindowWatcher>();
            ClassInjector.RegisterTypeInIl2Cpp<LogColorWindowWatcher>();
        }

        public static void Update()
        {
            RunStartupDiagnostics.Tick();
            DeathDiagnostics.Tick();
            PauseMenuWindows.Tick();
            MenuVisibility.Tick();
            Utils.DrainMainThreadQueue();
            Network.TickDeathLink();
            Network.TickConnection();
            UnlocksRelease.Tick();
            UnlocksOther.Tick();
            QuickQuests.Tick();
            QuestTabs.Tick();
            Objectives.SampleTomeLevels();
            Funfacts.Tick();
            TwitchAuth.Tick();
            CrowdControlWindow.Tick();
            TwitchPolls.Tick();
            Traps.Tick();
            Rewards.Tick();
            LogWindow.UpdatePlacement();
            LogWindow.Refresh();
        }

        public static void LateUpdate()
        {
            ChatVoteOverlay.UpdateLayout();
            Utils.KeepScores();
            MainMenuIntro.KeepCovered();
            LogWindow.KeepResizeCursor();
            RunInteractables.FaceLocked();
        }

        public static void SceneLoaded(int buildIndex, string sceneName)
        {
            RunStartupDiagnostics.SceneLoaded(sceneName);
            DeathDiagnostics.Scene("scene loaded", sceneName);
            CrowdControlWindow.Close();
            LogColorWindow.Close();
            if (LogWindow.IsEditing()) LogWindow.EndEdit();
            TwitchPolls.Stop();
            ChatVoteOverlay.Objective = null;
            Rewards.SuspendDelivery();
            Traps.ClearWarp();
            if (sceneName == "MainMenu")
                MainMenuIntro.Begin();
            else
                MainMenuIntro.Dismiss();
        }

        public static void SceneInitialized(int buildIndex, string sceneName)
        {
            DeathDiagnostics.Write("scene initialization starting: " + sceneName);
            if (sceneName == "MainMenu")
            {
                MainMenuIntro.Begin();
                MapFog.Clear();
                Data.Initialize();
                Items.RegisterCustomItems();
                ModHats.Preload();
                Quests.Register();
                Log.Msg("Menu steps starting");
                RunMenuStep("Main menu", MainMenuOther.Initialize);
                RunMenuStep("Credits", Credits.Initialize);
                RunMenuStep("Logo", Logo.Initialize);
                RunMenuStep("Fun facts", Funfacts.Initialize);
                RunMenuStep("Archipelago window", ArchipelagoWindow.Initialize);
                RunMenuStep("Menu buttons", MenuButtons.Initialize);
                RunMenuStep("Settings tab", SettingsTab.PrepareInMainMenu);
                RunMenuStep("Log window", LogWindow.Initialize);
                RunMenuStep("Map selection", MapSelection.Initialize);
                LogWindow.UpdatePlacement();
                MenuButtons.CheckPlayButtonState();
                if (!Network.IsConnectionActive())
                    GameSaves.HideMenuSilver();
                MainMenuIntro.RevealWhenReady();
                Bonkipelago.Update.CheckForUpdates();
                Utils.RunNextFrame(() =>
                {
                    Streamer.ShowAutoStreamerModeReminder();
                    try { PauseMenuWindows.Capture(); }
                    catch (Exception e) { Log.Error("Pause menu capture failed: " + e); }
                });
                Log.Msg("Main menu ready");
            }
            if (sceneName != "MainMenu")
                MainMenuIntro.Dismiss();
            if (sceneName == "GeneratedMap" || sceneName == "FinalBossMap")
            {
                RunMenuStep("Pause settings tab", SettingsTab.PrepareInGame);
                LogWindow.UpdatePlacement();
                PauseMenuWindows.Prepare();
                MainMenuOther.PlaceInRun();
            }
            DeathDiagnostics.Scene("scene initialized", sceneName);
        }

        private static void RunMenuStep(string name, Action step)
        {
            Log.Msg("Menu step: " + name);
            try
            {
                step();
            }
            catch (Exception e)
            {
                Log.Error(name + " setup failed: " + e);
            }
        }
    }
}