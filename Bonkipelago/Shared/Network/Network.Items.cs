using System.Collections.Generic;
using UnityEngine;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Packets;
using Newtonsoft.Json.Linq;
using Bonkipelago.UI;

namespace Bonkipelago
{
    internal partial class Network
    {
        const int IndividualItemLimit = 3;
        static int _burstReceipts;
        static bool _burstSummaryShown;
        static bool _collapseSummary;
        static int _burstExtendSeconds = 5;
        static string _burstItemName;
        static string _burstItemSource;
        private static long _releaseBurstUntilTicks;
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
        private static bool _awaitingLoginItems;
        public static bool ItemPopupsReady { get; private set; }

        class ReceivedRow
        {
            public int PlayerSlot;
            public long Location;
            public string Player;
            public string Alias;
            public string Item;
            public bool FromServer;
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

        static void NoteBurstReceipt(string itemName, string source)
        {
            if (_burstSummaryShown)
                return;
            _burstReceipts++;
            if (_burstReceipts == 1)
            {
                _burstItemName = itemName;
                _burstItemSource = source;
            }
        }

        static void MarkBurstSummaryShown()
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
            if (count <= 0 || (count <= IndividualItemLimit && !collapse))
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
                    if (GroupCharacterReceipt(row))
                        LogWindow.AppendItemReceived(row.Player, row.Item);
                    else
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
            var end = start + rows.Count;
            var first = Math.Clamp(OfflineQueue.ItemIndex() - start, 0, rows.Count);
            if (first > 0)
                rows.RemoveRange(0, first);
            foreach (var row in rows)
                LogWindow.AppendItemReceived(row.Player, row.Item);
            OfflineQueue.NoteItemIndex(end);

            if (_characterChecks.Count > 0)
                rows.RemoveAll(GroupCharacterReceipt);
            var burst = IsReleaseBurstActive();
            if (rows.Count > IndividualItemLimit && !(burst && _collapseSummary))
            {
                LogWindow.ShowCatchUpSummary(rows.Count);
                if (burst)
                    MarkBurstSummaryShown();
                return;
            }

            foreach (var row in rows)
            {
                if (burst && !row.FromServer)
                    NoteBurstReceipt(row.Item, row.Alias);
                else
                    LogWindow.ShowCatchUpItem(row.Alias, row.Item, row.FromServer);
            }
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
            if (rows.Count > IndividualItemLimit)
                LogWindow.ShowAwaySummary(rows.Count);
            else
            {
                foreach (var row in rows)
                    LogWindow.ShowCatchUpItem(row.Player, row.Item, row.FromServer);
            }
        }

        static void ReleaseEmptyLoginPopups()
        {
            _awaitingLoginItems = false;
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
                        if (start == 0)
                            _awaitingLoginItems = false;
                        foreach (var item in items)
                        {
                            var playerSlot = item["player"]?.Value<int>() ?? 0;
                            var location = item["location"]?.Value<long>() ?? 0;
                            var playerName = source.Players.GetPlayerName(playerSlot) ?? $"Slot {playerSlot}";
                            var itemId = item["item"]?.Value<long>() ?? 0;
                            var itemName = source.Items.GetItemName(itemId) ?? $"Item {itemId}";
                            received.Add(itemName);
                            rows.Add(new ReceivedRow
                            {
                                PlayerSlot = playerSlot,
                                Location = location,
                                Player = playerName,
                                Alias = source.Players.GetPlayerAlias(playerSlot) ?? playerName,
                                Item = itemName,
                                FromServer = playerSlot == 0 || location == -1,
                            });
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
                        if (currentLogin == null)
                            return;
                        if (!HintCache.IsReceivingSlot(source, currentLogin.Slot, hintPacket.ReceivingPlayer))
                        {
                            if (hintPacket.Item.Player == currentLogin.Slot)
                                HintCache.RefreshHints();
                            return;
                        }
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
                        MenuRefreshPending = true;
                    });
                }
                else if (packet is RoomUpdatePacket update)
                {
                    RunAfterLogin(generation, () =>
                    {
                        RoomRules.ConfirmChecks(update.CheckedLocations);
                        ConfirmCharacterChecks(update.CheckedLocations);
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
    }
}
