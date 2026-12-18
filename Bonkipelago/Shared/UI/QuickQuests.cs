#if MELONLOADER
using Il2Cpp;
#endif
using HarmonyLib;
using UnityEngine;

namespace Bonkipelago.UI
{
    [HarmonyPatch(typeof(QuickQuestsWindow), nameof(QuickQuestsWindow.Refresh))]
    internal static class QuickQuests
    {
        private static IReadOnlyList<QuestDef> _questSet;
        private static readonly List<(string Character, QuestGroup Group)> _groups = new();
        private static readonly QuestPreviews _previews = new();
        private static QuickQuestsWindow _window;

        private readonly record struct Entry(QuestDef Quest, string Character, bool Locked, int Current, int Target)
        {
            internal float Progress => Target > 0 ? Mathf.Clamp01((float)Current / Target) : 0f;
        }

        public static bool Prefix()
        {
            Network.MenuRefreshPending = true;
            return false;
        }

        internal static void Tick()
        {
            if (_questSet == null) return;
            if (_window == null)
                Reset();
            else
                _previews.Tick(_window.isActiveAndEnabled);
        }

        private static void Reset()
        {
            _previews.Dispose();
            _groups.Clear();
            _questSet = null;
            _window = null;
        }

        internal static void Refresh()
        {
            var window = Cache.FindObject<QuickQuestsWindow>(true);
            if (window == null)
                return;

            var quests = Network.RoomConnected ? GameData.Quests : null;
            if (_window != window || !ReferenceEquals(_questSet, quests))
            {
                Reset();
                _window = window;
                if (quests is { Count: > 0 })
                {
                    foreach (var character in CharacterRoster.Names().Prepend(null))
                        foreach (var group in QuestGroup.Collect(quests, character))
                            _groups.Add((character, group));
                }
                _questSet = quests;
            }

            window.gameObject.SetActive(_groups.Count > 0);
            if (_groups.Count == 0)
                return;

            var entries = new List<Entry>();
            foreach (var (character, group) in _groups)
            {
                group.SelectNextIncomplete(character);
                var (current, target, completed) = Quests.GetProgress(group.Current, character);
                if (completed)
                    continue;

                bool locked = character != null && !Save.IsCharacterUnlocked(character);
                entries.Add(new Entry(group.Current, character, locked, current, target));
            }

            window.TryInit();
            var frame = Cache.FindChild(window.transform, "WindowLayers").GetComponent<RectTransform>();
            frame.pivot = new Vector2(0.5f, 1f);
            window.allQuestsCompletedText.SetActive(entries.Count == 0);
            var rows = window.containers;
            int index = 0;
            foreach (var entry in entries.OrderBy(e => e.Locked).ThenByDescending(e => e.Progress).Take(rows.Count))
            {
                var row = rows[index++];
                var name = entry.Character == null
                    ? "Global"
                    : Data.CharacterData[Enum.Parse<ECharacter>(entry.Character)].GetName();
                row.t_name.text = entry.Locked ? $"{name} (locked)" : name;
                row.t_desc.text = entry.Quest.Description;
                _previews.Bind(row.icon, entry.Quest);
                row.t_progress.text = $"{entry.Current} / {entry.Target}";
                row.progress.transform.localScale = new Vector3(entry.Progress, 1f, 1f);
                row.gameObject.SetActive(true);
            }
            while (index < rows.Count)
            {
                var row = rows[index++];
                _previews.Bind(row.icon, null);
                row.gameObject.SetActive(false);
            }
        }
    }
}