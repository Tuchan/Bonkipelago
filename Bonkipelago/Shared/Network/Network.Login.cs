using System.IO;
using System.Reflection;
using UnityEngine;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.BounceFeatures.DeathLink;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.MessageLog.Messages;
using Newtonsoft.Json.Linq;
using Bonkipelago.UI;

namespace Bonkipelago
{
    internal partial class Network
    {
        static readonly long LogicVersion = LoadLogicVersion();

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
                    if (message is ServerChatLogMessage server)
                    {
                        var wasAllowed = RoomRules.CanUseCrowdControl();
                        if (RoomRules.HandleServerChat(server.Message))
                        {
                            var allowed = RoomRules.CanUseCrowdControl();
                            if (wasAllowed && !allowed)
                                TwitchPolls.Stop();
                            if (allowed)
                                SendChat("Crowd Control approved for this connection. Revoke with 'bonkcc revoke " + Network.playerName + "'");
                            else
                                SendChat("Crowd Control approval revoked. Approve with 'bonkcc approve " + Network.playerName + "'");
                        }
                    }
                    else if (message is ReleaseLogMessage)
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

            var login = (LoginSuccessful)result;
            var slotData = login.SlotData;
            if (!IsSupportedLogic(slotData))
            {
                Log.Error("Rejected seed logic version");
                ArchipelagoWindow.SetConnectionStatus("This seed uses unsupported logic", Color.red);
                ReportConnectFailure("Unsupported seed logic version", "Use a mod version that supports this seed's APWorld.");
                return;
            }
            slotData.TryGetValue("enabled_characters", out var characters);
            CharacterRoster.Configure(characters);
            ResetRunProgress();
            if (SlotNumber(slotData, "hats_in_pool", 1) == 0)
                foreach (var hat in ItemNames.HatIds)
                    Save.UnlockHat(hat);
            _linkState = LinkState.Connected;
            currentLogin = login;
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
            CharacterCompletion.Configure(
                SlotNumber(slotData, "character_completion", 0),
                SlotNumber(slotData, "character_completion_quests", 80),
                SlotNumber(slotData, "character_completion_chests", 80));
            var itemCaps = true;
            if (slotData.TryGetValue("item_stack_caps", out var itemCapsObj) && itemCapsObj is long itemCapsVal)
                itemCaps = itemCapsVal != 0;
            ItemCaps.SetCaps(itemCaps);
            RunStartItems.Configure((RunStartItemTiming)SlotNumber(slotData, "run_start_item_timing", 0));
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
            SortedDictionary<string, int> totals = null;
            try
            {
                totals = UnlockItemCatalog.ReadCounts(slotData);
                Save.ConfigureSkins(totals);
            }
            catch (Exception error)
            {
                Log.Warning("Could not read Other unlocks: " + error.Message);
            }
            OfflineQueue.Remember(_lastHost, _lastPort, _lastUsername, _lastPassword, seed, slot, totals);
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
            HintCache.EnsureHintsFetched();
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
            var version = raw switch
            {
                long whole => whole,
                int number => number,
                double precise => precise,
                JValue token when token.Type == JTokenType.Integer => token.Value<long>(),
                _ => -1
            };
            if (!data.ContainsKey("character_completion") || !data.ContainsKey("hats_in_pool"))
                return false;
            if (version == 5)
                return !data.ContainsKey("goal_tier_wins") && !data.ContainsKey("chest_check_tiers")
                    && SlotNumber(data, "goal_win_mode", 0) <= 2;
            return version == LogicVersion && data.ContainsKey("goal_win_size")
                && data.ContainsKey("goal_win_target") && data.ContainsKey("goal_tier_wins");
        }

        static int SlotNumber(System.Collections.Generic.IDictionary<string, object> slotData, string key, int fallback)
        {
            if (slotData.TryGetValue(key, out var obj) && obj is long value)
                return (int)value;
            return fallback;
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
    }
}
