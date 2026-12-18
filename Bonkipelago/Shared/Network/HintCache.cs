using System;
using System.Collections.Generic;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Models;
using UnityEngine;

namespace Bonkipelago
{
    internal static class HintCache
    {
        internal const string NotHintedText = $"<color={Utils.TextColors.TextColor}>Not hinted yet!</color>";
        private static Dictionary<string, string> Hints => OfflineQueue.Hints.Known;
        private static Dictionary<string, List<string>> PendingHints => OfflineQueue.Hints.Pending;
        private static readonly List<string> NoPendingHints = new();
        private static readonly Dictionary<long, string> LocationHints = new();
        internal static bool HintsBulkFetched { get; set; }
        private static bool _hintsLoading;
        private static bool _refreshAfterFetch;
        private static int _hintGeneration;
        private static float _hintRetryAt;
        private static readonly HashSet<string> ResolvedSources = new();
        private static int _sourceRevision = -1;

        public static bool HasHint(string apItemName)
        {
            return Hints.ContainsKey(apItemName);
        }

        public static void EnsureHintsFetched()
        {
            if (!HintsBulkFetched) FetchAllHints();
        }

        internal static string LocationHint(long locationId)
        {
            return LocationHints.GetValueOrDefault(locationId);
        }

        internal static void RefreshHints()
        {
            HintsBulkFetched = false;
            _refreshAfterFetch = _hintsLoading;
            EnsureHintsFetched();
        }

        public static List<string> PendingHintTexts(string apItemName)
        {
            EnsureHintsFetched();
            if (string.IsNullOrEmpty(apItemName) || !PendingHints.TryGetValue(apItemName, out var texts))
                return NoPendingHints;
            return texts;
        }

        public static string GetHintText(string apItemName)
        {
            if (Hints.TryGetValue(apItemName, out var cached) && !string.IsNullOrEmpty(cached))
                return cached;

            if (HintsBulkFetched)
                return NotHintedText;

            FetchAllHints();
            if (Hints.TryGetValue(apItemName, out var result) && !string.IsNullOrEmpty(result))
                return result;

            return NotHintedText;
        }

        public static string GetUnlockDescriptionText(string apItemName, bool isUnlocked)
        {
            if (string.IsNullOrEmpty(apItemName))
                return "";

            if (!isUnlocked)
                return GetHintText(apItemName);

            OfflineQueue.Hints.Sources.TryGetValue(apItemName, out var received);
            if (!string.IsNullOrEmpty(received))
                return received;

            if (HasHint(apItemName))
                return GetHintText(apItemName);

            return "";
        }

        public static void SetHint(string apItemName, string hintText)
        {
            Hints[apItemName] = hintText;
            OfflineQueue.Save();
            RefreshHints();
        }

        internal static bool IsReceivingSlot(ArchipelagoSession session, int slot, int receivingSlot)
        {
            if (receivingSlot == slot) return true;
            var members = session.Players.GetPlayerInfo(receivingSlot)?.GetGroupMembers(session.Players);
            return members != null && members.Any(member => member.Slot == slot);
        }

        public static void ResetSession()
        {
            _hintGeneration++;
            _hintsLoading = false;
            _refreshAfterFetch = false;
            _hintRetryAt = 0;
            LocationHints.Clear();
            ResolvedSources.Clear();
            _sourceRevision = -1;
            HintsBulkFetched = false;
        }

        internal static void SyncDetails(ArchipelagoSession session, int revision)
        {
            var saved = OfflineQueue.Hints;
            var changed = false;
            if (Network.RoomConnected && (saved.Points != session.RoomState.HintPoints || saved.Cost != RoomRules.HintCost))
            {
                saved.Points = session.RoomState.HintPoints;
                saved.Cost = RoomRules.HintCost;
                changed = true;
            }

            if (_sourceRevision != revision)
            {
                foreach (var item in session.Items.AllItemsReceived)
                {
                    var name = item.ItemName ?? session.Items.GetItemName(item.ItemId);
                    if (string.IsNullOrEmpty(name) || item.Player == null || ResolvedSources.Contains(name)) continue;
                    var text = FormatFinderLocationText(session, item.Player.Slot, item.LocationId);
                    if (string.IsNullOrEmpty(text)) continue;
                    ResolvedSources.Add(name);
                    if (saved.Sources.TryGetValue(name, out var previous) && previous == text) continue;
                    saved.Sources[name] = text;
                    changed = true;
                }
                _sourceRevision = revision;
            }
            if (changed) OfflineQueue.Save();
        }

        private static string FormatFinderLocationText(ArchipelagoSession session, int finderSlot, long locationId)
        {
            if (finderSlot == 0)
                return $"<color={Utils.TextColors.TextColor}>Unlocked by the server.</color>";

            var finderInfo = session.Players.GetPlayerInfo(finderSlot);
            var finderGame = finderInfo?.Game;
            var locName = finderGame != null
                ? session.Locations.GetLocationNameFromId(locationId, finderGame)
                : session.Locations.GetLocationNameFromId(locationId);
            if (string.IsNullOrEmpty(locName))
                return "";

            var who = session.Players.GetPlayerAlias(finderSlot)
                ?? session.Players.GetPlayerName(finderSlot)
                ?? "?";

            return $"<color={Utils.TextColors.TextColor}>In <color={Utils.TextColors.UserColor}>{who}'s</color> <color={Utils.TextColors.ItemColor}>{locName}</color>.</color>";
        }

        private static void FetchAllHints()
        {
            var login = Network.currentLogin;
            var session = Network.session;
            if (login == null || session == null)
                return;

            if (_hintsLoading || Time.unscaledTime < _hintRetryAt)
                return;
            _hintsLoading = true;
            int generation = _hintGeneration;
            session.Hints.GetHintsAsync(login.Slot, login.Team).ContinueWith(task =>
            {
                var error = task.Exception;
                Utils.RunLater(() =>
                {
                    if (generation != _hintGeneration || session != Network.session)
                        return;
                    _hintsLoading = false;
                    if (task.IsCanceled || error != null)
                    {
                        _hintRetryAt = Time.unscaledTime + 5f;
                        return;
                    }
                    ApplyHints(session, login.Slot, task.Result ?? Array.Empty<Hint>());
                    if (_refreshAfterFetch) RefreshHints();
                    Network.MenuRefreshPending = true;
                });
            });
        }

        private static void ApplyHints(ArchipelagoSession session, int slot, Hint[] hints)
        {
            var known = new Dictionary<string, string>();
            var pendingHints = new Dictionary<string, List<string>>();
            LocationHints.Clear();
            foreach (var h in hints)
            {
                if (h.FindingPlayer == slot && !h.Found)
                {
                    var recipient = session.Players.GetPlayerInfo(h.ReceivingPlayer);
                    var reward = session.Items.GetItemName(h.ItemId, recipient?.Game);
                    var name = session.Players.GetPlayerAlias(h.ReceivingPlayer)
                        ?? session.Players.GetPlayerName(h.ReceivingPlayer) ?? "?";
                    if (!string.IsNullOrEmpty(reward))
                        LocationHints[h.LocationId] = $"Unlocks {reward} for {name}";
                }
                if (!IsReceivingSlot(session, slot, h.ReceivingPlayer))
                    continue;

                var hintedItemName = session.Items.GetItemName(h.ItemId);
                if (string.IsNullOrEmpty(hintedItemName))
                    continue;

                var hintText = FormatFinderLocationText(session, h.FindingPlayer, h.LocationId);
                if (string.IsNullOrEmpty(hintText))
                    continue;

                if (!h.Found)
                {
                    if (!pendingHints.TryGetValue(hintedItemName, out var pending))
                    {
                        pending = new List<string>();
                        pendingHints[hintedItemName] = pending;
                    }
                    pending.Add(hintText);
                }

                known.TryAdd(hintedItemName, hintText);
            }

            OfflineQueue.Hints.Known = known;
            OfflineQueue.Hints.Pending = pendingHints;
            OfflineQueue.Save();
            HintsBulkFetched = true;
        }
    }
}