using UnityEngine;
using Archipelago.MultiClient.Net.Enums;
using Newtonsoft.Json.Linq;

namespace Bonkipelago
{
    internal partial class Network
    {
        private const string QuestProgressKey = "bonkipelago_quest_progress";
        private static bool _storeQuestProgress;
        public static bool QuestProgressDirty { get; set; }
        static Task _questStore;
        static float _questStoreRetryAt;
        static float _questLoadRetryAt;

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
    }
}
