#if MELONLOADER
using Il2Cpp;
#endif
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using Archipelago.MultiClient.Net;
using Bonkipelago.UI;

namespace Bonkipelago
{
    internal partial class Network
    {
        public static ArchipelagoSession session;
        public static LoginSuccessful currentLogin;
        public static string playerName;
        private static LinkState _linkState = LinkState.Disconnected;
        private static int _sessionGeneration;
        private static string _lastHost;
        private static int _lastPort;
        private static string _lastUsername;
        private static string _lastPassword;
        private static bool _awaitingReconnect;
        private static bool _pausedForPrompt;
        private static int _noticeAttempts;
        private static string _roomSeed;
        private static int _roomSlot;
        private static bool _hasRoom;
        private static float _connectStartedAt;
        private static readonly LoginActionGate _loginActions = new();
        internal static bool MenuRefreshPending { get; set; }
        internal static bool RoomConnected => _linkState == LinkState.Connected && IsSocketOpen();

        private enum LinkState
        {
            Disconnected,
            Connecting,
            Connected
        }

        public static bool IsConnectionActive()
        {
            return _linkState != LinkState.Disconnected;
        }

        public static bool CanReconnect()
        {
            return _linkState == LinkState.Disconnected && OfflineQueue.HasCredentials();
        }

        public static void RestoreLastConnection()
        {
            if (!OfflineQueue.HasCredentials())
                return;
            _lastHost = OfflineQueue.Host;
            _lastPort = OfflineQueue.Port;
            _lastUsername = OfflineQueue.Username;
            _lastPassword = OfflineQueue.Password;
        }

        public static void TickConnection()
        {
            Goals.TickReport();
            UpdateAwayReport();
            FlushBurstReceipts();
            if (_questLoadRetryAt > 0 && Time.unscaledTime >= _questLoadRetryAt && IsSocketOpen())
                LoadQuestProgress(_sessionGeneration);
            if (QuestProgressDirty && _storeQuestProgress && IsSocketOpen())
                FlushQuestProgress();
            if (session != null && IsSocketOpen() && Time.unscaledTime >= _checkRetryAt && _pendingChecks.Count > 0 && (_checkSend == null || _checkSend.IsCompleted))
            {
                var target = session;
                var checks = _pendingChecks.ToArray();
                var roomKnown = OfflineQueue.HasRoom();
                var roomSeed = OfflineQueue.Seed;
                var roomSlot = OfflineQueue.Slot;
                _pendingChecks.Clear();
                _checkSend = Task.Run(() => target.Locations.CompleteLocationChecks(checks));
                _checkSend.ContinueWith(task =>
                {
                    var error = task.Exception;
                    if (error != null || task.IsCanceled)
                        Utils.RunLater(() =>
                        {
                            if (target == session)
                            {
                                _checkRetryAt = Time.unscaledTime + 2f;
                                foreach (var check in checks) _pendingChecks.Add(check);
                                Log.Warning("Location-check send failed; retrying: " + (error?.GetBaseException().Message ?? "canceled"));
                            }
                        });
                    else if (roomKnown)
                        Utils.RunLater(() => OfflineQueue.RemoveChecks(roomSeed, roomSlot, checks));
                });
            }
            if (MenuRefreshPending)
            {
                var refreshStarted = System.Diagnostics.Stopwatch.GetTimestamp();
                CharacterCompletion.CheckProgress();
                MenuRefreshPending = false;
                if (currentLogin != null) SessionCache.SaveUnlocks();
                if (MenuVisibility.IsHomeVisible())
                {
                    QuickQuests.Refresh();
                    GoalPanel.Refresh();
                }
                if (MenuVisibility.IsCharacterVisible())
                {
                    CharacterSelection.RefreshCharacterGridHintIcons();
                    CharacterSelection.RefreshSelectedCharacter();
                }
                if (MenuVisibility.IsUnlocksVisible())
                {
                    UnlocksTab.RefreshItems();
                    UnlocksTab.RefreshFooter();
                }
                if (MenuVisibility.IsShopVisible())
                    ShopTab.RefreshOpen();
                QuestTabs.RefreshHints();
                if (MenuVisibility.IsMapsVisible())
                    MapProgression.RefreshOpenMapUi();
                Performance.LogElapsed("Menu refresh", refreshStarted);
            }

            if (_linkState == LinkState.Connected)
            {
                if (!IsSocketOpen())
                    FinishDisconnect(true);
                return;
            }

            if (_linkState == LinkState.Connecting && _awaitingReconnect && IsRunOpen()
                && Time.unscaledTime - _connectStartedAt >= 12f)
            {
                FinishDisconnect(false, true);
                LogWindow.AppendLine("<color=red><b>Reconnect timed out</b></color>");
            }
        }

        private static void HandleSocketClosed(int generation)
        {
            if (generation != _sessionGeneration) return;
            if (_linkState == LinkState.Connecting)
            {
                var duringRun = _awaitingReconnect && IsRunOpen();
                FinishDisconnect(false, true);
                LogWindow.AppendLine(duringRun
                    ? "<color=red><b>Reconnect failed</b></color>"
                    : "<color=red><b>Connection failed</b></color>");
                return;
            }
            if (_linkState == LinkState.Connected)
                FinishDisconnect(true);
        }

        public static void Disconnect()
        {
            FinishDisconnect(false);
        }

        private static void FinishDisconnect(bool unexpected, bool failed = false)
        {
            if (_linkState == LinkState.Disconnected) return;

            if (_linkState == LinkState.Connected)
            {
                SessionCache.SaveUnlocks();
                RememberItemIndex();
            }
            OfflineQueue.Hold(_pendingChecks);
            _linkState = LinkState.Disconnected;
            ItemPopupsReady = false;
            _awaitingLoginItems = false;
            _awayReportOpen = false;
            _awayItems = null;
            _savedItemIndex = -1;
            _loginItemIndex = 0;
            _appliedItemEnd = 0;
            _backlogSealed = false;
            _sessionGeneration++;
            _loginActions.Reset();
            CloseCurrentSocket();
            _storeQuestProgress = false;
            ResetDeathLinkRuntime();
            Traps.Reset();
            Rewards.Reset();
            _pendingChecks.Clear();
            _checkSend = null;
            _checkRetryAt = 0;
            QuestProgressDirty = false;
            _questStore = null;
            _questStoreRetryAt = 0;
            _questLoadRetryAt = 0;
            MenuRefreshPending = true;
            StartingWeapons.Restore();
            SlotUnlocks.Reset();
            currentLogin = null;
            deathLinkService = null;
            HintCache.ResetSession();
            ArchipelagoWindow.SetConnectionStatus(failed || unexpected ? "Something went wrong" : "Disconnected", Color.red);
            MenuButtons.OnDisconnect();
            ArchipelagoWindow.SetConnectButtonText("Connect");
            LogWindow.ClearLogs();
            if (!failed)
                LogWindow.AppendLine(unexpected
                    ? "<color=red><b>Something went wrong</b></color>"
                    : "<color=red><b>Disconnected</b></color>");
            if (IsRunOpen())
                MapFog.Keep();
            ArchipelagoChests.RefreshHud();
            CharacterSelection.RefreshSelectedCharacter();
            GameSaves.HideMenuSilver();
            PauseMenuWindows.RefreshRestartButton();
            if (IsRunOpen())
                _awaitingReconnect = true;
            if (unexpected && !failed && IsRunOpen())
                ShowDisconnectNotice();
        }

        public static void Reconnect()
        {
            if (_linkState != LinkState.Disconnected)
                return;
            if (!OfflineQueue.HasCredentials())
            {
                LogWindow.AppendLine("<color=red><b>Reconnect failed</b>: no saved server.</color>");
                return;
            }
            if (IsRunOpen())
                _awaitingReconnect = true;
            connectToServer(OfflineQueue.Host, OfflineQueue.Port, OfflineQueue.Username, OfflineQueue.Password);
        }

        static void ShowDisconnectNotice()
        {
            if (!IsRunOpen() || _linkState == LinkState.Connected)
                return;
            _noticeAttempts = 0;
            HoldRun();
            Utils.RunNextFrame(OpenDisconnectNotice);
        }

        static void OpenDisconnectNotice()
        {
            if (!IsRunOpen() || _linkState == LinkState.Connected)
                return;
            HoldRun();
            PauseMenuWindows.RefreshRestartButton();
            if (Utils.ShowChoiceWindow(
                "Disconnected",
                "You have been disconnected from the server. You can finish this run. Found checks are saved until you reconnect.",
                "Keep playing",
                new Color(0.29f, 0.73f, 0.48f, 1f),
                ReleaseRun,
                "Reconnect",
                new Color(0.23843002f, 0.606765f, 0.8867924f, 1f),
                Reconnect,
                () => { }))
                return;
            if (++_noticeAttempts < 10)
                Utils.RunNextFrame(OpenDisconnectNotice);
        }

        static void HoldRun()
        {
            if (!IsRunOpen())
                return;
            var pause = FindPause();
            if (pause == null || pause.IsPaused())
                return;
            _pausedForPrompt = true;
            pause.Pause();
        }

        static void ReleaseRun()
        {
            if (!_pausedForPrompt)
                return;
            _pausedForPrompt = false;
            var pause = FindPause();
            if (pause != null && pause.IsPaused())
                pause.Resume();
        }

        static void LeaveToMenu()
        {
            _awaitingReconnect = false;
            _pausedForPrompt = false;
            Utils.DismissChoiceWindow();
            Time.timeScale = 1f;
            try
            {
                var nested = typeof(PauseUi).GetNestedType("__c", BindingFlags.Public | BindingFlags.NonPublic);
                var owner = nested.GetProperty("__9", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).GetValue(null);
                var method = nested.GetMethod("_Exit_b__12_0", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                method.Invoke(owner, null);
            }
            catch (Exception e)
            {
                Log.Error("Leave failed: " + e.GetBaseException().Message);
                TransitionUI.Instance.LoadMenu();
            }
        }

        static void ResetRunProgress()
        {
            Traps.Reset();
            Rewards.Reset();
            Save.Reset();
            RunInteractables.Reset();
            SlotUnlocks.Reset();
            MapProgression.Mode = MapMode.Vanilla;
            MapProgression.Gate = MapGate.Items;
            MapProgression.StartingTierFree = false;
            HintCache.ResetSession();
        }

        static PauseUi FindPause()
        {
            var found = Cache.FindObjects<PauseUi>(true);
            if (found.Length == 0)
                return null;
            return found[0];
        }

        static bool IsRunOpen()
        {
            var scene = SceneManager.GetActiveScene().name;
            return scene != "MainMenu" && scene != "BootScene" && scene != "";
        }

        private static bool IsSocketOpen()
        {
            try
            {
                return session != null && session.Socket.Connected;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void CloseCurrentSocket()
        {
            RoomRules.Reset();
            NotificationWindow.Reset();
            _characterChecks.Clear();
            TwitchPolls.Stop();
            try
            {
                if (session != null && session.Socket.Connected)
                    session.Socket.DisconnectAsync();
            }
            catch (Exception e)
            {
                Log.Error("Disconnect failed: " + e.GetBaseException().Message);
            }
        }

        static void RunAfterLogin(int generation, Action action)
        {
            Utils.RunLater(() => _loginActions.Post(generation, () =>
            {
                try { action(); }
                catch (Exception e) { Log.Error("Login callback failed: " + e.GetBaseException().Message); }
            }));
        }
    }
}