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
        private static readonly Dictionary<string, string> Hints = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, List<string>> PendingHints = new(StringComparer.Ordinal);
        private static readonly List<string> NoPendingHints = new();
        internal static bool HintsBulkFetched { get; set; }
        private static bool _hintsLoading;
        private static int _hintGeneration;
        private static float _hintRetryAt;
        private static Hint[] _hintSnapshot = Array.Empty<Hint>();

        public static bool HasHint(string apItemName)
        {
            return Hints.ContainsKey(apItemName);
        }

        public static void EnsureHintsFetched()
        {
            if (!HintsBulkFetched) FetchAllHints();
        }

        public static Dictionary<long, string> IndexLocationHints()
        {
            var index = new Dictionary<long, string>();
            var login = Network.currentLogin;
            var session = Network.session;
            if (login == null || session == null)
                return index;

            EnsureHintsFetched();
            var hints = _hintSnapshot;
            if (hints == null)
                return index;

            foreach (var h in hints)
            {
                if (h.FindingPlayer != login.Slot || h.Found || index.ContainsKey(h.LocationId))
                    continue;

                var receiver = session.Players.GetPlayerInfo(h.ReceivingPlayer);
                var itemName = session.Items.GetItemName(h.ItemId, receiver?.Game);
                if (string.IsNullOrEmpty(itemName))
                    continue;

                var who = session.Players.GetPlayerAlias(h.ReceivingPlayer)
                    ?? session.Players.GetPlayerName(h.ReceivingPlayer)
                    ?? "?";
                index[h.LocationId] = $"Unlocks {itemName} for {who}";
            }

            return index;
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

            var received = GetReceivedItemText(apItemName);
            if (!string.IsNullOrEmpty(received))
                return received;

            if (HasHint(apItemName))
                return GetHintText(apItemName);

            return "";
        }

        public static void SetHint(string apItemName, string hintText)
        {
            Hints[apItemName] = hintText;
            HintsBulkFetched = false;
        }

        internal static bool IsReceivingSlot(ArchipelagoSession session, int slot, int receivingSlot)
        {
            if (receivingSlot == slot) return true;
            var members = session.Players.GetPlayerInfo(receivingSlot)?.GetGroupMembers(session.Players);
            return members != null && members.Any(member => member.Slot == slot);
        }

        public static void ClearHints()
        {
            _hintGeneration++;
            _hintsLoading = false;
            _hintRetryAt = 0;
            _hintSnapshot = Array.Empty<Hint>();
            Hints.Clear();
            PendingHints.Clear();
            HintsBulkFetched = false;
        }

        private static string GetReceivedItemText(string apItemName)
        {
            var session = Network.session;
            if (session == null || string.IsNullOrEmpty(apItemName))
                return "";

            foreach (var item in session.Items.AllItemsReceived)
            {
                var itemName = item.ItemName ?? session.Items.GetItemName(item.ItemId);
                if (itemName != apItemName)
                    continue;

                if (item.Player?.Slot == 0)
                    return $"<color={Utils.TextColors.TextColor}>Unlocked by the server.</color>";

                if (item.Player != null)
                    return FormatFinderLocationText(session, item.Player.Slot, item.LocationId);
            }

            return "";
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
                    _hintSnapshot = task.Result ?? Array.Empty<Hint>();
                    ApplyHints(session, login.Slot);
                    Network.MenuRefreshPending = true;
                });
            });
        }

        private static void ApplyHints(ArchipelagoSession session, int slot)
        {
            var hints = _hintSnapshot;
            PendingHints.Clear();
            foreach (var h in hints)
            {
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
                    if (!PendingHints.TryGetValue(hintedItemName, out var pending))
                    {
                        pending = new List<string>();
                        PendingHints[hintedItemName] = pending;
                    }
                    pending.Add(hintText);
                }

                if (!Hints.ContainsKey(hintedItemName))
                    Hints[hintedItemName] = hintText;
            }

            HintsBulkFetched = true;
        }
    }
}