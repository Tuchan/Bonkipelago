#if MELONLOADER
using Il2Cpp;
#endif
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.BounceFeatures.DeathLink;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.Packets;
using Archipelago.MultiClient.Net.Helpers;
using Archipelago.MultiClient.Net.MessageLog.Messages;
using Bonkipelago.UI;
using System.Linq;
using Newtonsoft.Json.Linq;
using Bonkipelago;

namespace Bonkipelago
{
    internal class Network
    {
        public static ArchipelagoSession session;
        public static DeathLinkService deathLinkService;
        public static LoginSuccessful currentLogin;
        public static string playerName;
        public static int deathLinkThreshold = 0;
        public static string deathLinkMessage = "{player} is ded, maybe him skill issue?";
        public static bool deathLinkResetOnReceive = true;
        public static bool deathLinkForcedDeath = false;
        private static int _deathCount = 0;
        private static bool _suppressNextSend;
        private static bool _deathHandled;
        private static float _deathLinkIgnoreUntil;
        private const float DeathLinkIgnoreSeconds = 5f;
        static int _burstReceipts;
        static bool _burstSummaryShown;
        static bool _collapseSummary;
        static int _burstExtendSeconds = 5;
        static string _burstItemName;
        static string _burstItemSource;
        private static long _releaseBurstUntilTicks;
        private const string QuestProgressKey = "bonkipelago_quest_progress";
        private static bool _storeQuestProgress;
        private static LinkState _linkState = LinkState.Disconnected;
        private static int _sessionGeneration;
        private static string _lastHost;
        private static int _lastPort;
        private static string _lastUsername;
        private static string _lastPassword;
        private static bool _awaitingReconnect;
        private static bool _pausedForPrompt;
        private static int _noticeAttempts;
        private static bool _awayReportOpen;
        private static int _savedItemIndex = -1;
        private static int _loginItemIndex;
        private static int _appliedItemEnd;
        private static bool _backlogSealed;
        private static float _itemQuietUntil;
        private static float _awayQuietUntil;
        private static float _awayDeadline;
        private static List<ReceivedRow> _awayItems;
        private const float AwayReportCapSeconds = 2f;
        private static string _roomSeed;
        private static int _roomSlot;
        private static bool _hasRoom;
        private static float _connectStartedAt;
        private static int _serverBannerIndex = -1;
        private static bool _awaitingLoginItems;
        private static readonly LoginActionGate _loginActions = new();
        public static bool ItemPopupsReady { get; private set; }
        public static bool QuestProgressDirty { get; set; }
        static Task _questStore;
        static float _questStoreRetryAt;
        static float _questLoadRetryAt;
        internal static bool MenuRefreshPending { get; set; }
        static readonly HashSet<long> _pendingChecks = new();
        static Task _checkSend;
        static float _checkRetryAt;
        static readonly long LogicVersion = LoadLogicVersion();
        internal static bool RoomConnected => _linkState == LinkState.Connected && IsSocketOpen();

        public static bool IsConnectionActive()
        {
            return _linkState != LinkState.Disconnected;
        }

        public static bool CanReconnect()
        {
            return _linkState == LinkState.Disconnected && OfflineQueue.HasCredentials();
        }

        class ReceivedRow
        {
            public string Player;
            public string Item;
            public bool FromServer;
            public bool ServerSlot;
        }

        private enum LinkState
        {
            Disconnected,
            Connecting,
            Connected
        }

        public static void BeginReleaseBurst()
        {
            _burstReceipts = 0;
            _burstSummaryShown = false;
            _collapseSummary = false;
            _burstExtendSeconds = 5;
            ArmReleaseBurst();
        }

        static void BeginCollectBurst()
        {
            _burstReceipts = 0;
            _burstSummaryShown = false;
            _collapseSummary = true;
            _burstExtendSeconds = 1;
            var until = DateTime.UtcNow.AddSeconds(1).Ticks;
            System.Threading.Interlocked.Exchange(ref _releaseBurstUntilTicks, until);
        }

        public static void NoteBurstReceipt(string itemName, string source)
        {
            if (!IsReleaseBurstActive() || _burstSummaryShown)
                return;
            _burstReceipts++;
            if (_burstReceipts == 1)
            {
                _burstItemName = itemName;
                _burstItemSource = source;
            }
        }

        public static void MarkBurstSummaryShown()
        {
            _burstSummaryShown = true;
            _burstReceipts = 0;
        }

        static void FlushBurstReceipts()
        {
            if (IsReleaseBurstActive() || _burstSummaryShown)
            {
                if (!IsReleaseBurstActive())
                    _burstReceipts = 0;
                return;
            }
            var count = _burstReceipts;
            var collapse = _collapseSummary;
            _collapseSummary = false;
            if (count <= 0 || (count <= 3 && !collapse))
            {
                _burstReceipts = 0;
                return;
            }
            var itemName = _burstItemName;
            var itemSource = _burstItemSource;
            MarkBurstSummaryShown();
            if (collapse && count == 1)
                LogWindow.ShowCatchUpItem(itemSource, itemName, false);
            else
                LogWindow.ShowCatchUpSummary(count);
        }

        public static bool IsReleaseBurstActive()
        {
            return DateTime.UtcNow.Ticks < System.Threading.Interlocked.Read(ref _releaseBurstUntilTicks);
        }

        static void ArmReleaseBurst()
        {
            PushReleaseBurst(10);
        }

        static void ExtendReleaseBurst()
        {
            if (!IsReleaseBurstActive())
                return;
            PushReleaseBurst(_burstExtendSeconds);
        }

        static void PushReleaseBurst(int seconds)
        {
            var until = DateTime.UtcNow.AddSeconds(seconds).Ticks;
            long current;
            do
            {
                current = System.Threading.Interlocked.Read(ref _releaseBurstUntilTicks);
                if (current >= until)
                    return;
            }
            while (System.Threading.Interlocked.CompareExchange(ref _releaseBurstUntilTicks, until, current) != current);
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

        public static void connectToServer(string ipAddress, int port, string username, string password)
        {
            _lastHost = ipAddress;
            _lastPort = port;
            _lastUsername = username;
            _lastPassword = password;
            _sessionGeneration++;
            var generation = _sessionGeneration;
            _loginActions.Begin(generation);
            CloseCurrentSocket();

            _linkState = LinkState.Connecting;
            _serverBannerIndex = -1;
            _awaitingLoginItems = true;
            ItemPopupsReady = false;
            System.Threading.Interlocked.Exchange(ref _releaseBurstUntilTicks, 0);
            _burstReceipts = 0;
            _burstSummaryShown = false;
            _collapseSummary = false;
            _connectStartedAt = Time.unscaledTime;
            currentLogin = null;
            deathLinkService = null;
            _storeQuestProgress = false;
            ArchipelagoWindow.SetConnectionStatus("Connecting...", Color.yellow);
            ArchipelagoWindow.SetConnectButtonText("Disconnect");
            MenuButtons.SetPlayButtonState(false);

            try
            {
            OfflineQueue.Hold(_pendingChecks);
            ResetDeathLinkRuntime();
            _pendingChecks.Clear();
            _awayReportOpen = false;
            _awayItems = null;
            _savedItemIndex = -1;
            _loginItemIndex = 0;
            _appliedItemEnd = 0;
            _backlogSealed = false;
            _checkSend = null;
            _checkRetryAt = 0;
            QuestProgressDirty = false;
            _questStore = null;
            _questStoreRetryAt = 0;
            _questLoadRetryAt = 0;
            MenuRefreshPending = false;
            if (!IsRunOpen())
            {
                MapFog.Mode = FogMode.Off;
                MapFog.StartVision = 60;
                MapFog.Steps = 5;
                MapFog.Clear();
            }

            var connectingTo = BonkipelagoSettings.StreamerModeEnabled
                ? $"{Mask(ipAddress)}:{Mask(port.ToString())} as {Mask(username)}"
                : $"{ipAddress}:{port} as {username}";
            LogWindow.AppendLine($"<color={Utils.TextColors.UserColor}>Connecting to {connectingTo}...</color>");

            session = ArchipelagoSessionFactory.CreateSession(ipAddress, port);
            var connecting = session;
            connecting.Socket.SocketClosed += (reason) => Utils.RunLater(() => HandleSocketClosed(generation));
            connecting.Socket.PacketReceived += packet => OnPacketReceived(packet, connecting, generation);
            session.Items.ItemReceived += (receivedItemsHelper) =>
            {
                try
                {
                    var names = new List<string>();
                    while (receivedItemsHelper.Any())
                    {
                        var item = receivedItemsHelper.DequeueItem();
                        names.Add(item.ItemName);
                    }
                    if (names.Count == 0) return;
                    RunAfterLogin(generation, () =>
                    {
                        try
                        {
                            var anyNewUnlocks = false;
                            foreach (var itemName in names)
                            {
                                // Log.Msg($"Received {itemName}");
                                if (ArchipelagoItemApplication.TryApplyItem(itemName))
                                    anyNewUnlocks = true;
                            }
                            if (names.Any(name => name.Contains("Fog") && !name.StartsWith("Trap - ")))
                                MapFog.Sync();
                            Goals.Check();
                            if (anyNewUnlocks)
                                CharacterSelection.Refresh();
                            MenuRefreshPending = true;
                        }
                        catch (Exception e)
                        {
                            Log.Error("Exception applying received items: " + e.GetBaseException().Message);
                        }
                    });
                }
                catch (Exception e)
                {
                    Log.Error("Exception from receiving item: " + e.GetBaseException().Message);
                }
            };
            session.MessageLog.OnMessageReceived += (message) =>
            {
                if (message == null) return;
                RunAfterLogin(generation, () =>
                {
                    if (message is ReleaseLogMessage)
                        BeginReleaseBurst();
                    else if (message is CollectLogMessage collect && collect.IsActivePlayer)
                        BeginCollectBurst();
                    else if (message.GetType() == typeof(ItemSendLogMessage))
                        ExtendReleaseBurst();
                    LogWindow.HandleMessageLog(message);
                });
            };

            Task.Run(async () =>
            {
                LoginResult result;
                try
                {
                    result = await RoomRules.ConnectAndLoginAsync(connecting, username, password);
                }
                catch (Exception e) when (e is TimeoutException or OperationCanceledException)
                {
                    result = new LoginFailure("Connection timed out.");
                }
                catch (Exception e)
                {
                    result = new LoginFailure(e.GetBaseException().Message);
                }

                Utils.RunLater(() => OnLoginResult(result, ipAddress, username, generation));
            });
            }
            catch (Exception e)
            {
                ReportConnectFailure(e.ToString(), e.GetBaseException().Message);
            }
        }

        private static void OnLoginResult(LoginResult result, string ipAddress, string username, int generation)
        {
            if (generation != _sessionGeneration) return;

            if (!result.Successful)
            {
                LoginFailure failure = (LoginFailure)result;
                var errorMessage = new System.Text.StringBuilder();
                errorMessage.Append($"Failed to connect to {ipAddress} as {username}:");
                foreach (string error in failure.Errors)
                    errorMessage.Append($"\n    {error}");
                foreach (ConnectionRefusedError error in failure.ErrorCodes)
                    errorMessage.Append($"\n    [{error}]");
                ReportConnectFailure(errorMessage.ToString(), errorMessage.ToString());
                return;
            }

            if (!IsSocketOpen())
            {
                ReportConnectFailure("Login finished but the socket was already closed.", "Login finished but the socket was already closed.");
                return;
            }

            if (!IsSupportedLogic(((LoginSuccessful)result).SlotData))
            {
                Log.Error("Rejected seed logic version");
                ArchipelagoWindow.SetConnectionStatus("This seed uses unsupported logic", Color.red);
                ReportConnectFailure("Unsupported seed logic version", "Regenerate this seed with the matching APWorld and mod.");
                return;
            }
            ResetRunProgress();
            _linkState = LinkState.Connected;
            currentLogin = (LoginSuccessful)result;
            _serverBannerIndex = session.Items.Index;
            LogWindow.ClearLogs();
            Log.Msg("Connection successful");
            ArchipelagoWindow.SetConnectionStatus("Connected", Color.green);
            MenuButtons.SetPlayButtonState(true);
            ArchipelagoWindow.SetConnectButtonText("Disconnect");
            playerName = username;
            Log.Msg("Player: " + playerName);
            Log.Msg("Seed: " + session.RoomState.Seed);
            GameSaves.UseSession(session.RoomState.Seed, currentLogin.Slot);

            deathLinkThreshold = 0;
            deathLinkMessage = "{player} is ded, maybe him skill issue?";
            deathLinkResetOnReceive = true;
            deathLinkForcedDeath = false;
            ResetDeathLinkRuntime();

            var slotData = currentLogin.SlotData;
            if (slotData.TryGetValue("death_link_deaths", out var deathsObj) && deathsObj is long deathsVal)
                deathLinkThreshold = (int)deathsVal;
            if (slotData.TryGetValue("death_link_message", out var msgObj) && msgObj is string msgVal)
                deathLinkMessage = msgVal;
            if (slotData.TryGetValue("death_link_reset_on_receive", out var resetObj) && resetObj is long resetVal)
                deathLinkResetOnReceive = resetVal != 0;
            if (slotData.TryGetValue("death_link_forced_death", out var forcedObj) && forcedObj is long forcedVal)
                deathLinkForcedDeath = forcedVal != 0;
            if (slotData.TryGetValue("map_progression", out var mapProgObj) && mapProgObj is long mapProgVal)
            {
                var hasGate = slotData.TryGetValue("map_gate", out var mapGateObj) && mapGateObj is long;
                var gate = hasGate ? (long)mapGateObj : 0L;
                MapProgression.Apply(mapProgVal, gate, hasGate);
            }
            else
            {
                MapProgression.Mode = MapMode.Vanilla;
                MapProgression.Gate = MapGate.Items;
                MapProgression.StartingTierFree = false;
            }
            Utils.LoadProgressItems(slotData);
            if (slotData.TryGetValue("fogged_map", out var fogObj) && fogObj is long fogVal)
                MapFog.Mode = (FogMode)fogVal;
            else
                MapFog.Mode = FogMode.Off;
            if (slotData.TryGetValue("fog_vision", out var fogVisionObj) && fogVisionObj is long fogVisionVal)
                MapFog.StartVision = Mathf.Clamp((int)fogVisionVal, 25, 200);
            if (slotData.TryGetValue("fog_steps", out var fogStepsObj) && fogStepsObj is long fogStepsVal)
                MapFog.Steps = Mathf.Clamp((int)fogStepsVal, 2, 5);
            SlotUnlocks.Configure(
                SlotNumber(slotData, "starting_weapon_slots", 2),
                SlotNumber(slotData, "max_weapon_slots", 4),
                SlotNumber(slotData, "starting_tome_slots", 2),
                SlotNumber(slotData, "max_tome_slots", 4));

            if (slotData.TryGetValue("quests", out var questsObj) && questsObj != null)
            {
                var quests = GameData.ParseQuests(questsObj);
                GameData.SetQuests(quests);
                Log.Msg("Quests: " + (quests.Count == 0
                    ? "none"
                    : string.Join(", ", quests.Select(quest => quest.Description))));
            }

            ApplyCheckedQuestLocations(session.Locations.AllLocationsChecked);
            session.Locations.CheckedLocationsUpdated += OnCheckedQuestLocations;
            LoadQuestProgress(generation);
            Traps.Configure(slotData);
            ArchipelagoChests.Configure(slotData);
            var itemCaps = true;
            if (slotData.TryGetValue("item_stack_caps", out var itemCapsObj) && itemCapsObj is long itemCapsVal)
                itemCaps = itemCapsVal != 0;
            ItemCaps.SetCaps(itemCaps);
            var shopCharges = 6;
            if (slotData.TryGetValue("shop_charge_max", out var shopChargesObj) && shopChargesObj is long shopChargesVal)
                shopCharges = (int)shopChargesVal;
            int ShopChargeLimit(string key)
            {
                if (slotData.TryGetValue(key, out var value) && value is long limit)
                    return (int)limit;
                return shopCharges;
            }
            ShopUnlocks.Configure(ShopChargeLimit("shop_refresh_max"),
                ShopChargeLimit("shop_skip_max"), ShopChargeLimit("shop_banish_max"));
            ShopOffers.Configure(slotData);
            Powerups.Configure(slotData);
            Shrines.Configure(slotData);
            RunInteractables.Configure(slotData);
            var shuffleWeapons = true;
            if (slotData.TryGetValue("randomize_character_weapons", out var weaponShuffleObj) && weaponShuffleObj is long weaponShuffleVal)
                shuffleWeapons = weaponShuffleVal != 0;
            StartingWeapons.Apply(slotData);
            Log.Msg($"Character weapons: {(shuffleWeapons ? "shuffled" : "vanilla")}");
            Goals.Configure(slotData);
            Goals.BeginLoad();
            RoomRules.Begin(session);
            Traps.BeginIndexLoad();

            Log.Msg($"Death link config - threshold: {deathLinkThreshold}, reset on receive: {deathLinkResetOnReceive}, forced death: {deathLinkForcedDeath}, message: \"{deathLinkMessage}\"");
            Log.Msg($"Map progression mode: {MapProgression.Mode}");
            Log.Msg($"Map gate: {MapProgression.Gate}");
            Log.Msg($"Fogged map: {MapFog.Mode}, view {MapFog.StartVision}, steps {MapFog.Steps}");
            Log.Msg($"Slots: weapons {SlotUnlocks.WeaponStart}-{SlotUnlocks.WeaponMax}, tomes {SlotUnlocks.TomeStart}-{SlotUnlocks.TomeMax}");
            MapFog.Sync();
            MenuRefreshPending = true;

            if (deathLinkThreshold > 0)
            {
                deathLinkService = session.CreateDeathLinkService();
                deathLinkService.OnDeathLinkReceived += (deathLinkObject) =>
                {
                    Utils.RunLater(() => ReceiveDeathLink(deathLinkObject));
                };

                deathLinkService.EnableDeathLink();
            }

            var seed = session.RoomState.Seed;
            var slot = currentLogin.Slot;
            var differentRoom = _hasRoom && (_roomSeed != seed || _roomSlot != slot);
            _roomSeed = seed;
            _roomSlot = slot;
            _hasRoom = true;
            OfflineQueue.Remember(_lastHost, _lastPort, _lastUsername, _lastPassword, seed, slot);
            _savedItemIndex = OfflineQueue.ItemIndex();
            _loginItemIndex = session.Items.Index;
            _appliedItemEnd = 0;
            _backlogSealed = false;
            _awayItems = new List<ReceivedRow>();
            var openedAt = Time.unscaledTime;
            _itemQuietUntil = openedAt;
            _awayQuietUntil = openedAt + AwayReportCapSeconds;
            _awayDeadline = openedAt + AwayReportCapSeconds;
            _awayReportOpen = true;
            if (session.Items.Index > 0)
                _awaitingLoginItems = false;
            else
                Utils.RunNextFrame(ReleaseEmptyLoginPopups);
            _loginActions.Accept(generation);
            ItemPopupsReady = true;
            QueueSavedChecks();
            _awaitingReconnect = false;
            _noticeAttempts = 0;
            Utils.DismissChoiceWindow();
            if (IsRunOpen() && differentRoom)
            {
                _pausedForPrompt = false;
                Log.Msg("Different room. Leaving the run.");
                LeaveToMenu();
                return;
            }
            ReleaseRun();
            PauseMenuWindows.RefreshRestartButton();
        }

        static void ApplyReceivedItems(int start, List<string> names, List<ReceivedRow> rows)
        {
            if (_awayReportOpen)
                CollectLoginItems(start, rows);
            else
                PresentLiveItems(start, rows);
            Traps.Receive(start, names);
        }

        static void CollectLoginItems(int start, List<ReceivedRow> rows)
        {
            var end = start + rows.Count;
            if (start == 0 && end > _loginItemIndex)
                _loginItemIndex = end;
            var covered = _appliedItemEnd;
            if (_savedItemIndex > covered)
                covered = _savedItemIndex;
            if (start <= covered && end > _appliedItemEnd)
                _appliedItemEnd = end;
            _itemQuietUntil = Time.unscaledTime + 0.35f;

            var freshStart = -1;
            List<ReceivedRow> fresh = null;
            for (var i = 0; i < rows.Count; i++)
            {
                var index = start + i;
                var row = rows[i];
                if (index < _loginItemIndex)
                {
                    if (_savedItemIndex >= 0 && index >= _savedItemIndex)
                        _awayItems.Add(row);
                    continue;
                }
                if (_savedItemIndex >= 0)
                {
                    _awayItems.Add(row);
                    continue;
                }
                fresh ??= new List<ReceivedRow>();
                if (freshStart < 0)
                    freshStart = index;
                fresh.Add(row);
            }
            if (fresh != null)
                PresentLiveItems(freshStart, fresh);
        }

        static void PresentLiveItems(int start, List<ReceivedRow> rows)
        {
            var many = rows.Count > 3;
            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                LogWindow.HandleItemReceivedLog(row.Player, row.Item, !many && row.FromServer);
                OfflineQueue.NoteItemIndex(start + i + 1);
            }
            if (many && !(IsReleaseBurstActive() && _collapseSummary))
            {
                LogWindow.ShowCatchUpSummary(rows.Count);
                if (IsReleaseBurstActive())
                    MarkBurstSummaryShown();
            }
        }

        public static bool IsQueueingAwayItems()
        {
            return _awayReportOpen && _savedItemIndex >= 0;
        }

        public static void NoteLoginFeed()
        {
            if (!_awayReportOpen)
                return;
            _awayQuietUntil = Time.unscaledTime + 0.75f;
        }

        static void UpdateAwayReport()
        {
            if (!_awayReportOpen || session == null)
                return;
            var now = Time.unscaledTime;
            if (_awaitingLoginItems)
                return;
            if (!_backlogSealed)
            {
                var target = session.Items.Index;
                if (_loginItemIndex > target)
                    target = _loginItemIndex;
                if (_appliedItemEnd < target || now < _itemQuietUntil)
                    return;
                _backlogSealed = true;
            }
            if (now < _awayQuietUntil && now < _awayDeadline)
                return;
            FlushAwayReport();
        }

        static void FlushAwayReport()
        {
            var away = _awayItems;
            var index = _appliedItemEnd;
            _awayReportOpen = false;
            _awayItems = null;
            _backlogSealed = false;
            if (away != null && away.Count > 0)
                ShowAwayReport(away);
            if (index >= 0)
                OfflineQueue.NoteItemIndex(index);
        }

        static void ShowAwayReport(List<ReceivedRow> rows)
        {
            LogWindow.AppendAwayHeader(rows.Count);
            foreach (var row in rows)
                LogWindow.AppendItemReceived(row.Player, row.Item);
            if (rows.Count > 3)
                LogWindow.ShowAwaySummary(rows.Count);
            else
            {
                foreach (var row in rows)
                    LogWindow.ShowCatchUpItem(row.Player, row.Item, row.ServerSlot);
            }
        }

        static void QueueSavedChecks()
        {
            var queued = OfflineQueue.PeekChecks();
            if (queued.Count == 0)
                return;
            foreach (var id in queued)
            {
                SessionCache.RecordCheck(id);
                _pendingChecks.Add(id);
            }
            LogWindow.AppendLine("Sending " + queued.Count + " saved " + (queued.Count == 1 ? "check" : "checks") + ".");
            foreach (var id in queued)
                LogWindow.AppendLine(LocationLabel(id));
        }

        static void ReleaseEmptyLoginPopups()
        {
            _awaitingLoginItems = false;
        }

        static void RunAfterLogin(int generation, Action action)
        {
            Utils.RunLater(() => _loginActions.Post(generation, () =>
            {
                try { action(); }
                catch (Exception e) { Log.Error("Login callback failed: " + e.GetBaseException().Message); }
            }));
        }

        private static void OnPacketReceived(ArchipelagoPacketBase packet, ArchipelagoSession source, int generation)
        {
            if (generation != _sessionGeneration)
                return;
            if (Log.isDebug)
                Log.Msg($"Received packet: {packet.ToString()}");
            try
            {
                var jObject = packet.ToJObject();
                if (jObject == null) return;

                var cmd = jObject["cmd"]?.ToString();

                if (packet is ReceivedItemsPacket)
                {
                    var items = jObject["items"] as JArray;
                    if (items != null)
                    {
                        var start = jObject["index"]?.Value<int>() ?? 0;
                        var received = new List<string>();
                        var rows = new List<ReceivedRow>();
                        var offset = 0;
                        var loginDump = start == 0 && _awaitingLoginItems;
                        if (loginDump)
                        {
                            _awaitingLoginItems = false;
                            var end = start + items.Count;
                            if (end > _serverBannerIndex)
                                _serverBannerIndex = end;
                        }
                        foreach (var item in items)
                        {
                            var playerSlot = item["player"]?.Value<int>() ?? 0;
                            var playerName = source.Players.GetPlayerName(playerSlot) ?? $"Slot {playerSlot}";
                            var itemId = item["item"]?.Value<long>() ?? 0;
                            var itemName = source.Items.GetItemName(itemId) ?? $"Item {itemId}";
                            received.Add(itemName);
                            var fromServer = !loginDump && _serverBannerIndex >= 0 && playerSlot == 0 && start + offset >= _serverBannerIndex;
                            rows.Add(new ReceivedRow
                            {
                                Player = playerName,
                                Item = itemName,
                                FromServer = fromServer,
                                ServerSlot = playerSlot == 0,
                            });
                            offset++;
                        }
                        var batchStart = start;
                        var batch = received;
                        var logged = rows;
                        RunAfterLogin(generation, () => ApplyReceivedItems(batchStart, batch, logged));
                    }
                    RunAfterLogin(generation, () =>
                    {
                        MenuRefreshPending = true;
                    });
                }
                else if (packet is HintPrintJsonPacket hintPacket)
                {
                    RunAfterLogin(generation, () =>
                    {
                        if (currentLogin == null || hintPacket.ReceivingPlayer != currentLogin.Slot)
                            return;
                        var itemName = source.Items.GetItemName(hintPacket.Item.Item);
                        if (!string.IsNullOrEmpty(itemName))
                        {
                            var finderInfo = source.Players.GetPlayerInfo(hintPacket.Item.Player);
                            var finderGame = finderInfo?.Game;
                            var locName = finderGame != null
                                ? source.Locations.GetLocationNameFromId(hintPacket.Item.Location, finderGame)
                                : source.Locations.GetLocationNameFromId(hintPacket.Item.Location);
                            var who = source.Players.GetPlayerAlias(hintPacket.Item.Player)
                                ?? source.Players.GetPlayerName(hintPacket.Item.Player)
                                ?? "?";
                            HintCache.SetHint(itemName, $"In <color={Utils.TextColors.UserColor}>{who}'s</color> <color={Utils.TextColors.ItemColor}>{locName}</color>.");
                        }
                        MenuRefreshPending = true;
                    });
                }
                else if (packet is ConnectedPacket connected)
                {
                    RunAfterLogin(generation, () =>
                    {
                        RoomRules.StartChecks(connected.LocationsChecked, connected.MissingChecks);
                        Goals.Check();
                    });
                }
                else if (packet is RoomUpdatePacket update)
                {
                    RunAfterLogin(generation, () =>
                    {
                        RoomRules.ConfirmChecks(update.CheckedLocations);
                        Goals.Check();
                        HintCache.HintsBulkFetched = false;
                        MenuRefreshPending = true;
                    });
                }
            }
            catch (Exception e)
            {
                Log.Error($"[AP Packet] Error logging packet: {e.GetBaseException().Message}");
            }
        }

        internal static void SendChat(string message)
        {
            if (!RoomConnected) return;
            session.Socket.SendPacketAsync(new SayPacket { Text = message }).ContinueWith(task =>
            {
                var error = task.Exception;
                if (error != null)
                    Utils.RunLater(() => Log.Warning("Chat send failed: " + error.GetBaseException().Message));
            });
        }

        private static void FlushQuestProgress()
        {
            if (!_storeQuestProgress || session == null)
                return;

            if ((_questStore != null && !_questStore.IsCompleted) || Time.unscaledTime < _questStoreRetryAt)
                return;

            var target = session;
            var killsSnapshot = Save.Data.questKills.ToArray();
            var charactersSnapshot = Save.Data.characterQuests
                .Select(pair => new KeyValuePair<string, string[]>(pair.Key, pair.Value.ToArray())).ToArray();
            var tiersSnapshot = Save.Data.questTierClears
                .Select(pair => new KeyValuePair<string, string[]>(pair.Key, pair.Value.ToArray())).ToArray();
            QuestProgressDirty = false;
            _questStore = Task.Run(() =>
            {
                var kills = new JObject();
                foreach (var pair in killsSnapshot)
                    kills[pair.Key] = pair.Value;
                var characters = new JObject();
                foreach (var pair in charactersSnapshot)
                    characters[pair.Key] = new JArray(pair.Value);
                var tiers = new JObject();
                foreach (var pair in tiersSnapshot)
                    tiers[pair.Key] = new JArray(pair.Value);
                target.DataStorage[Scope.Slot, QuestProgressKey] = new JObject
                {
                    ["kills"] = kills,
                    ["characters"] = characters,
                    ["tiers"] = tiers,
                };
            });
            _questStore.ContinueWith(task =>
            {
                var error = task.Exception;
                if (error != null || task.IsCanceled)
                    Utils.RunLater(() =>
                    {
                        if (target != session) return;
                        QuestProgressDirty = true;
                        _questStoreRetryAt = Time.unscaledTime + 2f;
                        Log.Warning("Quest-progress storage failed; retrying: " + (error?.GetBaseException().Message ?? "canceled"));
                    });
            });
        }

        private static void OnCheckedQuestLocations(System.Collections.ObjectModel.ReadOnlyCollection<long> locations)
        {
            Utils.RunLater(() =>
            {
                ApplyCheckedQuestLocations(locations);
                ArchipelagoChests.RefreshHud();
                ArchipelagoChests.SnapPriceButton();

                Goals.Check();
                MenuRefreshPending = true;
            });
        }

        private static void ApplyCheckedQuestLocations(IEnumerable<long> locations)
        {
            var pending = new HashSet<long>(locations);
            foreach (var def in GameData.Quests)
            {
                if (string.IsNullOrEmpty(def.Id))
                    continue;
                if (def.Locations != null)
                {
                    foreach (var loc in def.Locations)
                    {
                        if (pending.Contains(loc.LocationId))
                            Save.CompleteCharacterQuest(loc.Character, def.Id);
                    }
                    continue;
                }
                if (def.HasLocationId && pending.Contains(def.LocationId))
                    Save.CompleteQuest(def.Id);
            }
        }

        private static void LoadQuestProgress(int generation)
        {
            _questLoadRetryAt = 0;
            session.DataStorage[Scope.Slot, QuestProgressKey].GetAsync().ContinueWith(task =>
            {
                var error = task.Exception;
                Utils.RunLater(() =>
                {
                    if (generation != _sessionGeneration)
                        return;
                    if (error != null || task.IsCanceled)
                    {
                        _questLoadRetryAt = Time.unscaledTime + 2f;
                        Log.Warning("Quest progress load failed; retrying: " + (error?.GetBaseException().Message ?? "canceled"));
                        return;
                    }

                    FinishQuestProgressLoad(task.Result);
                });
            });
        }

        private static void FinishQuestProgressLoad(JToken token)
        {
            if (token is JObject progress)
            {
                if (progress["kills"] is JObject kills)
                {
                    foreach (var pair in kills.Properties())
                        Save.TryRaiseQuestCount(pair.Name, pair.Value.Value<int>());
                }
                if (progress["tiers"] is JObject tiers)
                {
                    foreach (var pair in tiers.Properties())
                    {
                        foreach (var name in pair.Value)
                        {
                            var tier = name.Value<string>();
                            if (!string.IsNullOrEmpty(tier))
                                Save.MarkTierCleared(pair.Name, tier);
                        }
                    }
                }
                if (progress["characters"] is JObject characters)
                {
                    foreach (var pair in characters.Properties())
                    {
                        foreach (var id in pair.Value)
                            Save.CompleteCharacterQuest(pair.Name, id.Value<string>());
                    }
                }
            }

            Save.MigrateQuestTierClears();
            _storeQuestProgress = true;
            Quests.CompleteRestoredQuests();
            QuestProgressDirty = true;
            MenuRefreshPending = true;

            if (IsInRun())
                Objectives.SampleRunLevel();
        }

        public static void CompleteLocationCheck(string archipelagoItemName)
        {
            if (!GameData.LocationIds.TryGetValue(archipelagoItemName, out var locationId))
            {
                Log.Warning($"Unknown location: {archipelagoItemName}");
                return;
            }
            QueueCheck(locationId, archipelagoItemName);
        }

        public static void CompleteLocationId(long locationId)
        {
            QueueCheck(locationId, LocationLabel(locationId));
        }

        static void QueueCheck(long locationId, string label)
        {
            Log.Msg("Completing location: " + label + " (id: " + locationId + ")");
            SessionCache.RecordCheck(locationId);
            var saved = OfflineQueue.AddCheck(locationId);
            if (!IsSocketOpen())
            {
                if (!saved)
                    Log.Warning("Check was not saved because there is no connected room.");
                else
                    LogWindow.AppendLine("<color=yellow>Saved until reconnect:</color> " + label);
                MenuRefreshPending = true;
                return;
            }
            _pendingChecks.Add(locationId);
            MenuRefreshPending = true;
        }

        static string LocationLabel(long locationId)
        {
            if (session != null)
            {
                var name = session.Locations.GetLocationNameFromId(locationId, "Megabonk");
                if (!string.IsNullOrEmpty(name))
                    return name;
            }
            foreach (var pair in GameData.LocationIds)
            {
                if (pair.Value == locationId)
                    return pair.Key;
            }
            return "location " + locationId;
        }

        static int SlotNumber(System.Collections.Generic.IDictionary<string, object> slotData, string key, int fallback)
        {
            if (slotData.TryGetValue(key, out var obj) && obj is long value)
                return (int)value;
            return fallback;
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
                MenuRefreshPending = false;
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

        static void ReportConnectFailure(string fullMessage, string cause)
        {
            Log.Error(fullMessage);
            if (_linkState != LinkState.Disconnected)
                FinishDisconnect(IsRunOpen(), true);
            else
            {
                ArchipelagoWindow.SetConnectButtonText("Connect");
                MenuButtons.SetPlayButtonState(false);
                ArchipelagoWindow.SetConnectionStatus("Something went wrong", Color.red);
                LogWindow.ClearLogs();
            }
            var shown = RedactConnectionDetails(cause);
            if (string.IsNullOrWhiteSpace(shown))
                LogWindow.AppendLine("<color=red><b>Something went wrong</b></color>");
            else
                LogWindow.AppendLine("<color=red>" + shown.Trim() + "</color>");
        }

        static string RedactConnectionDetails(string text)
        {
            if (!BonkipelagoSettings.StreamerModeEnabled || string.IsNullOrEmpty(text))
                return text;

            var host = _lastHost ?? "";
            var slot = _lastUsername ?? "";
            var port = _lastPort > 0 ? _lastPort.ToString() : "";
            if (host.Length > 0 && port.Length > 0)
                text = ReplaceIgnoreCase(text, host + ":" + port, Mask(host) + ":" + Mask(port));
            if (host.Length >= slot.Length)
            {
                if (host.Length > 0)
                    text = ReplaceIgnoreCase(text, host, Mask(host));
                if (slot.Length > 0)
                    text = ReplaceIgnoreCase(text, slot, Mask(slot));
            }
            else
            {
                text = ReplaceIgnoreCase(text, slot, Mask(slot));
                if (host.Length > 0)
                    text = ReplaceIgnoreCase(text, host, Mask(host));
            }
            if (port.Length > 0)
                text = ReplaceStandalonePort(text, port);
            return text;
        }

        static string Mask(string value)
        {
            if (string.IsNullOrEmpty(value))
                return "";
            return new string('*', value.Length);
        }

        static string ReplaceIgnoreCase(string text, string token, string replacement)
        {
            var builder = new System.Text.StringBuilder(text.Length);
            var index = 0;
            while (index < text.Length)
            {
                var found = text.IndexOf(token, index, StringComparison.OrdinalIgnoreCase);
                if (found < 0)
                {
                    builder.Append(text, index, text.Length - index);
                    break;
                }
                builder.Append(text, index, found - index);
                builder.Append(replacement);
                index = found + token.Length;
            }
            return builder.ToString();
        }

        static string ReplaceStandalonePort(string text, string port)
        {
            var builder = new System.Text.StringBuilder(text.Length);
            var index = 0;
            while (index < text.Length)
            {
                var found = text.IndexOf(port, index, StringComparison.Ordinal);
                if (found < 0)
                {
                    builder.Append(text, index, text.Length - index);
                    break;
                }
                var before = found > 0 ? text[found - 1] : '\0';
                var afterIndex = found + port.Length;
                var after = afterIndex < text.Length ? text[afterIndex] : '\0';
                if (char.IsDigit(before) || char.IsDigit(after))
                {
                    builder.Append(text, index, afterIndex - index);
                    index = afterIndex;
                    continue;
                }
                builder.Append(text, index, found - index);
                builder.Append('*', port.Length);
                index = afterIndex;
            }
            return builder.ToString();
        }

        public static void Disconnect()
        {
            FinishDisconnect(false);
        }

        static long LoadLogicVersion()
        {
            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("archipelago.json");
            using var reader = new StreamReader(stream);
            var token = JObject.Parse(reader.ReadToEnd())["logic_version"];
            if (token is not { Type: JTokenType.Integer })
                throw new InvalidOperationException("archipelago.json logic_version must be an integer");
            return token.Value<long>();
        }

        static bool IsSupportedLogic(object slotData)
        {
            if (slotData is not IDictionary<string, object> data || !data.TryGetValue("logic_version", out var raw) || raw == null)
                return false;
            if (raw is long whole)
                return whole == LogicVersion;
            if (raw is int number)
                return number == LogicVersion;
            if (raw is double precise)
                return precise == LogicVersion;
            if (raw is JValue token && token.Type == JTokenType.Integer)
                return token.Value<long>() == LogicVersion;
            return false;
        }

        private static void FinishDisconnect(bool unexpected, bool failed = false)
        {
            if (_linkState == LinkState.Disconnected) return;

            if (_linkState == LinkState.Connected)
                RememberItemIndex();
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
            HintCache.ClearHints();
            ArchipelagoWindow.SetConnectionStatus(failed || unexpected ? "Something went wrong" : "Disconnected", Color.red);
            MenuButtons.SetPlayButtonState(false);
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

        static PauseUi FindPause()
        {
            var found = Cache.FindObjects<PauseUi>(true);
            if (found.Length == 0)
                return null;
            return found[0];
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

        static void RememberItemIndex()
        {
            try
            {
                if (_awayReportOpen || session == null)
                    return;
                OfflineQueue.NoteItemIndex(session.Items.Index);
            }
            catch (Exception e)
            {
                Log.Warning("Could not store the item index: " + e.Message);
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
            HintCache.ClearHints();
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

        public static void OnRunStarted()
        {
            _deathHandled = false;
        }

        private static void ResetDeathLinkRuntime()
        {
            _deathCount = 0;
            _suppressNextSend = false;
            _deathHandled = false;
            _deathLinkIgnoreUntil = 0f;
        }

        private static void ReceiveDeathLink(DeathLink deathLink)
        {
            if (Time.unscaledTime < _deathLinkIgnoreUntil) return;
            if (!IsInRun()) return;

            var cause = string.IsNullOrEmpty(deathLink.Cause) ? deathLink.Source + " died" : deathLink.Cause;
            Log.Msg("Death link received: " + cause);
            LogWindow.AppendLine($"<color=red>{cause}</color>");
            if (deathLinkResetOnReceive)
                _deathCount = 0;
            KillFromDeathLink();
        }

        private static void KillFromDeathLink()
        {
            _deathLinkIgnoreUntil = Time.unscaledTime + DeathLinkIgnoreSeconds;
            _suppressNextSend = true;
            GameManager.Instance.OnDied();
        }

        private static bool IsInRun()
        {
            var game = GameManager.Instance;
            return game != null && game.IsPlaying() && !game.isGameOver;
        }

        public static void SendDeathLink()
        {
            if (_suppressNextSend)
            {
                _suppressNextSend = false;
                _deathHandled = true;
                return;
            }
            if (_deathHandled || Time.unscaledTime < _deathLinkIgnoreUntil) return;
            if (deathLinkService == null) return;
            var gameManager = GameManager.Instance;
            if (gameManager == null || !gameManager.IsPlaying()) return;
            if (!deathLinkForcedDeath && gameManager.IsFinalSwarm()) return;

            _deathHandled = true;
            _deathCount++;
            Log.Msg($"Death count: {_deathCount}/{deathLinkThreshold}");
            if (_deathCount < deathLinkThreshold) return;

            _deathCount = 0;
            _deathLinkIgnoreUntil = Time.unscaledTime + DeathLinkIgnoreSeconds;
            var message = deathLinkMessage.Replace("{player}", playerName);
            deathLinkService.SendDeathLink(new DeathLink(playerName, message));
            LogWindow.AppendLine($"<color=red>{message}</color>");
            Log.Msg($"Sent death link: {message}");
        }
    }
}
